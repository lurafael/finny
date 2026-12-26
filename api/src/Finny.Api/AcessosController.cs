using Finny.Application;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api;

/// <summary>Quem a ADM deixa entrar no Finny. O e-mail vai no corpo do pedido, para não ficar em endereço nem em log.</summary>
[ApiController, Route("/api/acessos")]
public sealed class AcessosController(ContaLocal conta, IAcessosDoResponsavel acessos) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AcessoLiberado>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IReadOnlyList<AcessoLiberado>> Listar(CancellationToken cancelamento) => acessos.ListarAsync(conta.Id, cancelamento);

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
        var gravacao = await acessos.LiberarAsync(conta.Id, pedido.ResponsavelId, EmailDeAcesso.Normalizar(pedido.Email), cancelamento);
        return gravacao.Resultado switch
        {
            ResultadoDoAcesso.NaoEncontrado => NotFound(),
            ResultadoDoAcesso.Conflito => Problem(statusCode: StatusCodes.Status409Conflict, detail: "Este e-mail já tem acesso a estes cartões."),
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
}
