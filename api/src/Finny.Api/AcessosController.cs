using Finny.Application;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api;

/// <summary>Quem a ADM deixa entrar no Finny. O e-mail vai no corpo do pedido, para não ficar em endereço nem em log.</summary>
[ApiController, Route("/api/acessos")]
public sealed class AcessosController(ContaLocal conta, IAcessosDoResponsavel acessos) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<QuemAcessa>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<QuemAcessa> Listar(CancellationToken cancelamento) => acessos.ListarAsync(conta.Id, cancelamento);

    [HttpPost]
    [ProducesResponseType<AcessoLiberado>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AcessoLiberado>> Liberar(PedidoDeAcesso pedido, CancellationToken cancelamento)
    {
        if (EmailDeAcesso.Recusar(pedido.Email) is { } motivo)
        {
            ModelState.AddModelError("email", motivo);
            return ValidationProblem();
        }
        var gravacao = await acessos.LiberarAsync(conta.Id, pedido.ResponsavelId, EmailDeAcesso.Normalizar(pedido.Email),
            pedido.ContaQueEntrou, cancelamento);
        return gravacao.Resultado switch
        {
            ResultadoDoAcesso.NaoEncontrado => NotFound(),
            ResultadoDoAcesso.Conflito => Problem(statusCode: StatusCodes.Status409Conflict, detail: "Este e-mail já tem acesso a estes cartões."),
            ResultadoDoAcesso.ContaMudou => Problem(statusCode: StatusCodes.Status409Conflict, detail: "Esta conta mudou. Confira a lista e escolha de novo."),
            _ => gravacao.Acesso!,
        };
    }

    [HttpPost("{id:guid}/remover")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remover(Guid id, PedidoDeRemocaoDeAcesso pedido, CancellationToken cancelamento) =>
        await acessos.RemoverAsync(conta.Id, id, pedido.VersaoEsperada, cancelamento) switch
        {
            ResultadoDoAcesso.NaoEncontrado => NotFound(),
            ResultadoDoAcesso.Conflito => Conflict(),
            _ => NoContent(),
        };

    /// <summary>Apaga da lista uma conta que entrou e não acessa nada. Ela volta se entrar de novo.</summary>
    [HttpPost("contas/{id:guid}/remover")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Esquecer(Guid id, CancellationToken cancelamento) =>
        await acessos.EsquecerAsync(conta.Id, id, cancelamento) switch
        {
            ResultadoDoAcesso.NaoEncontrado => NotFound(),
            ResultadoDoAcesso.Conflito => Conflict(),
            _ => NoContent(),
        };
}
