using Finny.Application;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api;

[ApiController]
public sealed class ConfiguracoesController(
    ContaLocal conta, ConsultarCartoes consultar, IVinculosDeCartao vinculos, ILimitesDosResponsaveis limites) : ControllerBase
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

    [HttpPost("/api/configuracoes/responsaveis/{id:guid}/limites")]
    [ProducesResponseType<LimitesExibidos>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<LimitesExibidos>> Limitar(Guid id, PedidoDeLimites pedido, CancellationToken cancelamento)
    {
        if (LimitesDoResponsavel.Recusar(pedido.ParceladosCentavos) is { } parcelados) ModelState.AddModelError("parceladosCentavos", parcelados);
        if (LimitesDoResponsavel.Recusar(pedido.ComprasDoMesCentavos) is { } compras) ModelState.AddModelError("comprasDoMesCentavos", compras);
        if (!ModelState.IsValid) return ValidationProblem();
        var gravacao = await limites.LimitarAsync(conta.Id, id, pedido, cancelamento);
        return gravacao.Resultado switch
        {
            ResultadoDosLimites.NaoEncontrado => NotFound(),
            ResultadoDosLimites.Conflito => Conflict(),
            _ => gravacao.Limites!,
        };
    }
}
