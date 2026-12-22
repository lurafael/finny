using Finny.Application;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api;

[ApiController]
public sealed class ConfiguracoesController(ContaLocal conta, ConsultarCartoes consultar, IVinculosDeCartao vinculos) : ControllerBase
{
    [HttpGet("/api/configuracoes/cartoes")]
    [ProducesResponseType<CartoesConfigurados>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<CartoesConfigurados> Consultar(CancellationToken cancelamento) => consultar.ExecutarAsync(conta.Id, cancelamento);

    [HttpPost("/api/configuracoes/cartoes/vinculo")]
    [ProducesResponseType<VinculoConfirmado>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<VinculoConfirmado>> Vincular(PedidoDeVinculo pedido, CancellationToken cancelamento)
    {
        var gravacao = await vinculos.VincularAsync(conta.Id, pedido, cancelamento);
        return gravacao.Resultado switch
        {
            ResultadoDoVinculo.NaoEncontrado => NotFound(),
            ResultadoDoVinculo.Conflito => Conflict(),
            _ => gravacao.Vinculo!,
        };
    }
}
