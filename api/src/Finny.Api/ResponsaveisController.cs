using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api;

[ApiController]
public sealed class ResponsaveisController(ContaLocal conta, ICadastroDeResponsaveis responsaveis) : ControllerBase
{
    [HttpPost("/api/responsaveis")]
    [ProducesResponseType<Responsavel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<Responsavel>> Cadastrar(PedidoDeResponsavel pedido, CancellationToken cancelamento)
    {
        if (Responsavel.RecusarNome(pedido.Nome) is { } motivo)
        {
            ModelState.AddModelError("nome", motivo);
            return ValidationProblem();
        }
        var gravacao = await responsaveis.CadastrarAsync(conta.Id, pedido.Nome, cancelamento);
        return gravacao.Resultado switch
        {
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            ResultadoDaAtribuicao.Conflito => Conflict(),
            _ => gravacao.Responsavel!,
        };
    }
}
