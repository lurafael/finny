using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api.Auth;

public sealed record SessaoAtual(string Estado, DateTimeOffset? ExpiraEm, string Antifalsificacao);
public sealed record TentativaCriada(string Id, string Janela, DateTimeOffset ExpiraEm);
public sealed record ResultadoDaTentativa(string Estado);

[ApiController, AllowAnonymous, Route("/api/auth"), Produces("application/json")]
public sealed class AuthController(IServiceProvider servicos) : ControllerBase
{
    private readonly TentativasDeLogin tentativas = servicos.GetRequiredService<TentativasDeLogin>();
    private readonly ConfiguracaoDoLogin login = servicos.GetRequiredService<ConfiguracaoDoLogin>();

    private string? Vinculo => AutenticacaoDoFinny.Vinculo(HttpContext);

    [HttpGet("sessao")]
    public async Task<SessaoAtual> Consultar([FromServices] IAntiforgery antifalsificacao)
    {
        var sessao = await HttpContext.AuthenticateAsync(AutenticacaoDoFinny.Sessao);
        // O navegador ainda envia o cookie de uma sessão que o servidor deixou de aceitar.
        var estado = sessao.Succeeded ? "autenticada"
            : Request.Cookies.ContainsKey(AutenticacaoDoFinny.CookieDaSessao) ? "expirada" : "ausente";
        return new(estado, sessao.Properties?.ExpiresUtc, antifalsificacao.GetAndStoreTokens(HttpContext).RequestToken!);
    }

    [HttpPost("tentativas")]
    [ProducesResponseType<TentativaCriada>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public ActionResult<TentativaCriada> Abrir()
    {
        if (!login.Completa)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "O login com Google não está configurado.");
        var tentativa = tentativas.Abrir(Vinculo);
        Response.Cookies.Append(AutenticacaoDoFinny.CookieDaTentativa, tentativa.Vinculo, new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, IsEssential = true, MaxAge = login.PrazoDaTentativa,
        });
        return new TentativaCriada(tentativa.Id, $"/api/auth/tentativas/{tentativa.Id}/google", tentativa.ExpiraEm);
    }

    [HttpGet("tentativas/{id}/google")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task IrParaGoogle(string id)
    {
        if (tentativas.IniciarGoogle(id, Vinculo))
        {
            try
            {
                var propriedades = new AuthenticationProperties { RedirectUri = "/" };
                propriedades.Items[AutenticacaoDoFinny.ItemDaTentativa] = id;
                await HttpContext.ChallengeAsync(AutenticacaoDoFinny.Google, propriedades);
                return;
            }
            catch (Exception) when (!Response.HasStarted)
            {
                // O desafio consulta o Google. Se ele não responde, a aba recebe a falha da tentativa.
                tentativas.Falhar(id, Vinculo);
            }
        }
        await PaginaDaJanela.EscreverAsync(HttpContext);
    }

    [HttpGet("tentativas/{id}")]
    [ProducesResponseType<ResultadoDaTentativa>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<ResultadoDaTentativa> ConsultarTentativa(string id) => Resultado(id);

    [HttpPost("tentativas/{id}/concluir")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Concluir(string id, [FromServices] TimeProvider relogio)
    {
        if (!tentativas.Concluir(id, Vinculo)) return Conflict();
        var adm = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", login.SubDaAdm!)], AutenticacaoDoFinny.Sessao));
        var agora = relogio.GetUtcNow();
        await HttpContext.SignInAsync(AutenticacaoDoFinny.Sessao, adm, new AuthenticationProperties
        {
            IssuedUtc = agora, ExpiresUtc = agora + login.PrazoDaSessao, AllowRefresh = false,
        });
        return NoContent();
    }

    [HttpPost("tentativas/{id}/cancelar")]
    [ProducesResponseType<ResultadoDaTentativa>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<ResultadoDaTentativa> Cancelar(string id)
    {
        tentativas.Cancelar(id, Vinculo);
        return Resultado(id);
    }

    /// <summary>Remove o ticket no servidor. Vale também para uma sessão que já terminou.</summary>
    [HttpPost("sair")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Sair()
    {
        await HttpContext.SignOutAsync(AutenticacaoDoFinny.Sessao);
        return NoContent();
    }

    private ActionResult<ResultadoDaTentativa> Resultado(string id) => tentativas.Consultar(id, Vinculo) switch
    {
        null => NotFound(),
        EstadoDaTentativa.Aberta or EstadoDaTentativa.NoGoogle => new ResultadoDaTentativa("aguardando"),
        EstadoDaTentativa.Autorizada => new ResultadoDaTentativa("autorizada"),
        EstadoDaTentativa.Recusada => new ResultadoDaTentativa("recusada"),
        EstadoDaTentativa.Cancelada => new ResultadoDaTentativa("cancelada"),
        EstadoDaTentativa.Concluida => new ResultadoDaTentativa("concluida"),
        _ => new ResultadoDaTentativa("falha"),
    };
}
