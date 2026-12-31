using System.Security.Claims;
using Finny.Application;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Finny.Api.Auth;

internal static class AutenticacaoDoFinny
{
    public const string Sessao = "Finny";
    public const string Google = "Google";
    public const string CookieDaSessao = "finny.sessao";
    public const string CookieDaTentativa = "finny.tentativa";
    public const string ItemDaTentativa = "finny.tentativa";
    /// <summary>A política das rotas que também atendem a convidada. Elas leem o <see cref="Alcance"/> em <c>HttpContext.Features</c>.</summary>
    public const string ComAlcance = "ComAlcance";

    public static void AddLoginGoogle(this IServiceCollection services)
    {
        services.AddDataProtection().SetApplicationName("Finny");
        services.AddOptions<KeyManagementOptions>().Configure<IServiceScopeFactory, ConfiguracaoDoBanco>((chaves, escopos, banco) =>
        {
            chaves.XmlRepository = new ChavesNoBanco(escopos);
            chaves.XmlEncryptor = new CifraDasChaves(banco);
        });
        services.AddScoped<ChavesDeProtecao>();

        services.AddScoped<TentativasDeLogin>();
        services.AddScoped<EntradaComGoogle>();
        services.AddSingleton<ITicketStore, TicketsNoBanco>();
        services.AddScoped<SessoesDoFinny>();
        services.AddScoped<AlcanceDaSessao>();
        services.AddAntiforgery(antifalsificacao =>
        {
            antifalsificacao.HeaderName = "X-Finny-Antifalsificacao";
            antifalsificacao.Cookie.Name = "finny.antifalsificacao";
            antifalsificacao.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        });

        services.AddAuthentication(Sessao).AddCookie(Sessao, ConfigurarSessao).AddOpenIdConnect(Google, _ => { });
        services.AddOptions<CookieAuthenticationOptions>(Sessao)
            .Configure<ITicketStore>((cookie, tickets) => cookie.SessionStore = tickets);
        services.AddOptions<OpenIdConnectOptions>(Google).Configure<ConfiguracaoDoLogin>(ConfigurarGoogle);

        // Toda rota exige a sessão da ADM, exceto as marcadas como públicas. Uma rota nova já nasce fechada para as outras contas.
        services.AddAuthorization();
        services.AddOptions<AuthorizationOptions>().Configure<ConfiguracaoDoLogin>((autorizacao, login) =>
        {
            autorizacao.DefaultPolicy = autorizacao.FallbackPolicy = new AuthorizationPolicyBuilder(Sessao).RequireAuthenticatedUser()
                .RequireAssertion(pedido => login.EhAdm(pedido.User.FindFirst("sub")?.Value)).Build();
            autorizacao.AddPolicy(ComAlcance, politica => politica.AddAuthenticationSchemes(Sessao).RequireAuthenticatedUser()
                .RequireAssertion(AlcancarAsync));
        });
    }

    /// <summary>Lê o alcance uma vez por chamada e o entrega à rota, para ela não decidir com outra leitura.</summary>
    private static async Task<bool> AlcancarAsync(AuthorizationHandlerContext pedido)
    {
        if (pedido.Resource is not HttpContext http) return false;
        var alcance = await http.RequestServices.GetRequiredService<AlcanceDaSessao>().LerAsync(pedido.User, http.RequestAborted);
        http.Features.Set(alcance);
        return alcance.EhAdm || alcance.Responsaveis.Count > 0;
    }

    /// <summary>As escritas da API exigem o token antifalsificação da identidade atual.</summary>
    public static void UseProtecaoDasEscritas(this WebApplication app) => app.Use(async (http, proximo) =>
    {
        var leitura = HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method);
        if (!leitura && !await http.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(http))
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        await proximo(http);
    });

    private static void ConfigurarSessao(CookieAuthenticationOptions cookie)
    {
        cookie.Cookie.Name = CookieDaSessao;
        cookie.Cookie.HttpOnly = true;
        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.Cookie.SameSite = SameSiteMode.Lax;
        cookie.SlidingExpiration = false;
        cookie.Events.OnRedirectToLogin = contexto => Responder(contexto, StatusCodes.Status401Unauthorized);
        cookie.Events.OnRedirectToAccessDenied = contexto => Responder(contexto, StatusCodes.Status403Forbidden);
        // Uma sessão antiga da ADM não guarda e-mail, então deixa de valer se o operador trocar ou remover a ADM configurada.
        cookie.Events.OnValidatePrincipal = contexto =>
        {
            var login = contexto.HttpContext.RequestServices.GetRequiredService<ConfiguracaoDoLogin>();
            var deOutraConta = login.Completa && contexto.Principal?.FindFirst(AlcanceDaSessao.Email) is not null;
            if (!deOutraConta && !login.EhAdm(contexto.Principal?.FindFirst("sub")?.Value)) contexto.RejectPrincipal();
            return Task.CompletedTask;
        };
    }

    private static Task Responder(RedirectContext<CookieAuthenticationOptions> contexto, int status)
    {
        contexto.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    private static void ConfigurarGoogle(OpenIdConnectOptions google, ConfiguracaoDoLogin login)
    {
        google.Authority = "https://accounts.google.com";
        // O middleware exige um cliente mesmo sem configuração. Nesse caso, a API não abre tentativas.
        google.ClientId = login.Completa ? login.ClientId : "nao-configurado";
        google.ClientSecret = login.ClientSecret;
        google.ResponseType = OpenIdConnectResponseType.Code;
        google.ResponseMode = OpenIdConnectResponseMode.Query;
        google.UsePkce = true;
        google.Prompt = "select_account";
        google.Scope.Clear();
        google.Scope.Add("openid");
        // Sem este escopo, o Google não envia o e-mail nem diz se ele foi verificado.
        google.Scope.Add("email");
        google.MapInboundClaims = false;
        google.SaveTokens = false;
        google.RemoteAuthenticationTimeout = login.PrazoDaTentativa;
        google.ProtocolValidator.NonceLifetime = login.PrazoDaTentativa;
        google.CorrelationCookie.SameSite = SameSiteMode.Lax;
        google.NonceCookie.SameSite = SameSiteMode.Lax;
        google.Events.OnTicketReceived = async contexto =>
        {
            if (IdDaTentativa(contexto.Properties) is { } id)
                await Entrada(contexto.HttpContext).ReceberIdentidadeAsync(id, Vinculo(contexto.HttpContext),
                    Conta(contexto.Principal), CancellationToken.None);
            contexto.HandleResponse();
            await PaginaDaJanela.EscreverAsync(contexto.HttpContext);
        };
        google.Events.OnRemoteFailure = async contexto =>
        {
            if (IdDaTentativa(contexto.Properties) is { } id)
                await Entrada(contexto.HttpContext).FalharAsync(id, Vinculo(contexto.HttpContext), CancellationToken.None);
            contexto.HandleResponse();
            await PaginaDaJanela.EscreverAsync(contexto.HttpContext);
        };
    }

    private static ContaDoGoogle? Conta(ClaimsPrincipal? google)
    {
        if (google?.FindFirst("sub")?.Value is not { Length: > 0 } sub) return null;
        var verificado = string.Equals(google.FindFirst("email_verified")?.Value, "true", StringComparison.OrdinalIgnoreCase);
        var email = verificado ? google.FindFirst("email")?.Value : null;
        return new(sub, string.IsNullOrWhiteSpace(email) ? null : EmailDeAcesso.Normalizar(email));
    }

    public static string? Vinculo(HttpContext http) => http.Request.Cookies[CookieDaTentativa];

    private static string? IdDaTentativa(AuthenticationProperties? propriedades) =>
        propriedades?.Items.TryGetValue(ItemDaTentativa, out var id) == true ? id : null;

    private static EntradaComGoogle Entrada(HttpContext http) =>
        http.RequestServices.GetRequiredService<EntradaComGoogle>();
}
