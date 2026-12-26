using System.Security.Claims;
using Finny.Application;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Finny.Api.Auth;

internal static class AutenticacaoDoFinny
{
    public const string Sessao = "Finny";
    public const string Google = "Google";
    public const string CookieDaSessao = "finny.sessao";
    public const string CookieDaTentativa = "finny.tentativa";
    public const string ItemDaTentativa = "finny.tentativa";

    public static void AddLoginGoogle(this IServiceCollection services, string diretorioDasChaves)
    {
        var chaves = services.AddDataProtection().SetApplicationName("Finny")
            .PersistKeysToFileSystem(new DirectoryInfo(diretorioDasChaves));
        if (OperatingSystem.IsWindows()) chaves.ProtectKeysWithDpapi();

        services.AddSingleton<TentativasDeLogin>();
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
            autorizacao.DefaultPolicy = autorizacao.FallbackPolicy = new AuthorizationPolicyBuilder(Sessao).RequireAuthenticatedUser()
                .RequireAssertion(pedido => login.EhAdm(pedido.User.FindFirst("sub")?.Value)).Build());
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
        google.Events.OnTicketReceived = contexto =>
        {
            if (IdDaTentativa(contexto.Properties) is { } id)
                Tentativas(contexto.HttpContext).ReceberIdentidade(id, Vinculo(contexto.HttpContext),
                    Conta(contexto.Principal));
            contexto.HandleResponse();
            return PaginaDaJanela.EscreverAsync(contexto.HttpContext);
        };
        google.Events.OnRemoteFailure = contexto =>
        {
            if (IdDaTentativa(contexto.Properties) is { } id)
                Tentativas(contexto.HttpContext).Falhar(id, Vinculo(contexto.HttpContext));
            contexto.HandleResponse();
            return PaginaDaJanela.EscreverAsync(contexto.HttpContext);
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

    private static TentativasDeLogin Tentativas(HttpContext http) =>
        http.RequestServices.GetRequiredService<TentativasDeLogin>();
}
