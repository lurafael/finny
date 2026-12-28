using System.Security.Claims;
using Finny.Application;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api.Auth;

/// <summary>
/// <c>Papel</c> é <c>adm</c>, <c>convidada</c> ou <c>semAcesso</c>, e fica nulo sem sessão. <c>Nome</c> diz de quem são os cartões
/// liberados. <c>Email</c> é o da própria conta. Os dois ficam nulos para a ADM.
/// </summary>
public sealed record SessaoAtual(string Estado, DateTimeOffset? ExpiraEm, string Antifalsificacao,
    string? Papel = null, string? Nome = null, string? Email = null);
public sealed record TentativaCriada(string Id, string Janela, DateTimeOffset ExpiraEm);
public sealed record ResultadoDaTentativa(string Estado);

[ApiController, AllowAnonymous, Route("/api/auth"), Produces("application/json")]
public sealed class AuthController(IServiceProvider servicos) : ControllerBase
{
    private readonly EntradaComGoogle entrada = servicos.GetRequiredService<EntradaComGoogle>();
    private readonly ConfiguracaoDoLogin login = servicos.GetRequiredService<ConfiguracaoDoLogin>();

    private string? Vinculo => AutenticacaoDoFinny.Vinculo(HttpContext);

    [HttpGet("sessao")]
    public async Task<SessaoAtual> Consultar([FromServices] IAntiforgery antifalsificacao, CancellationToken cancelamento)
    {
        var sessao = await HttpContext.AuthenticateAsync(AutenticacaoDoFinny.Sessao);
        // O navegador ainda envia o cookie de uma sessão que o servidor deixou de aceitar.
        var estado = sessao.Succeeded ? "autenticada"
            : Request.Cookies.ContainsKey(AutenticacaoDoFinny.CookieDaSessao) ? "expirada" : "ausente";
        var alcance = sessao.Succeeded
            ? await servicos.GetRequiredService<AlcanceDaSessao>().LerAsync(sessao.Principal, cancelamento) : null;
        return new(estado, sessao.Properties?.ExpiresUtc, antifalsificacao.GetAndStoreTokens(HttpContext).RequestToken!,
            alcance?.Papel, alcance?.Nome, sessao.Principal?.FindFirst(AlcanceDaSessao.Email)?.Value);
    }

    [HttpPost("tentativas")]
    [ProducesResponseType<TentativaCriada>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<TentativaCriada>> Abrir(CancellationToken cancelamento)
    {
        if (!login.Completa)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "O login com Google não está configurado.");
        var tentativa = await entrada.AbrirAsync(Vinculo, cancelamento);
        Response.Cookies.Append(AutenticacaoDoFinny.CookieDaTentativa, tentativa.Vinculo, new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, IsEssential = true, MaxAge = login.PrazoDaTentativa,
        });
        return new TentativaCriada(tentativa.Id, $"/api/auth/tentativas/{tentativa.Id}/google", tentativa.ExpiraEm);
    }

    [HttpGet("tentativas/{id}/google")]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task IrParaGoogle(string id, CancellationToken cancelamento)
    {
        if (await entrada.IniciarGoogleAsync(id, Vinculo, cancelamento))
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
                await entrada.FalharAsync(id, Vinculo, CancellationToken.None);
            }
        }
        await PaginaDaJanela.EscreverAsync(HttpContext);
    }

    [HttpGet("tentativas/{id}")]
    [ProducesResponseType<ResultadoDaTentativa>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<ResultadoDaTentativa>> ConsultarTentativa(string id, CancellationToken cancelamento) => ResultadoAsync(id, cancelamento);

    [HttpPost("tentativas/{id}/concluir")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Concluir(string id, [FromServices] TimeProvider relogio, CancellationToken cancelamento)
    {
        if (await entrada.ConcluirAsync(id, Vinculo, cancelamento) is not { } conta) return Conflict();
        // O e-mail só serve para achar a liberação. A ADM é reconhecida pelo sub, e a sessão dela não o guarda.
        var identidade = new ClaimsIdentity([new Claim("sub", conta.Sub)], AutenticacaoDoFinny.Sessao);
        if (!login.EhAdm(conta.Sub))
        {
            identidade.AddClaim(new(AlcanceDaSessao.Email, conta.EmailVerificado!));
            await servicos.GetRequiredService<IAcessosDoResponsavel>().RegistrarEntradaAsync(
                servicos.GetRequiredService<ContaLocal>().Id, conta, cancelamento);
        }
        var agora = relogio.GetUtcNow();
        await HttpContext.SignInAsync(AutenticacaoDoFinny.Sessao, new ClaimsPrincipal(identidade), new AuthenticationProperties
        {
            IssuedUtc = agora, ExpiresUtc = agora + login.PrazoDaSessao, AllowRefresh = false,
        });
        return NoContent();
    }

    [HttpPost("tentativas/{id}/cancelar")]
    [ProducesResponseType<ResultadoDaTentativa>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResultadoDaTentativa>> Cancelar(string id, CancellationToken cancelamento)
    {
        await entrada.CancelarAsync(id, Vinculo, cancelamento);
        return await ResultadoAsync(id, cancelamento);
    }

    /// <summary>Remove o ticket no servidor. Vale também para uma sessão que já terminou.</summary>
    [HttpPost("sair")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Sair()
    {
        await HttpContext.SignOutAsync(AutenticacaoDoFinny.Sessao);
        return NoContent();
    }

    private async Task<ActionResult<ResultadoDaTentativa>> ResultadoAsync(string id, CancellationToken cancelamento) =>
        await entrada.ConsultarAsync(id, Vinculo, cancelamento) switch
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
