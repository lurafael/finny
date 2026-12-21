using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api;

public sealed record ContaLocal(ContaId Id);

[ApiController]
public sealed class FaturaController(ContaLocal conta, ConsultarFaturas consultar, AtualizacoesEmAndamento atualizacoes) : ControllerBase
{
    [HttpGet("/api/faturas/aberta")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public Task<FaturaAberta> Consultar(CancellationToken cancelamento) =>
        consultar.ExecutarAsync(conta.Id, cancelamento);

    [HttpPost("/api/pluggy/atualizacoes")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FaturaAberta> Atualizar(CancellationToken cancelamento) =>
        atualizacoes.AtualizarAsync(conta.Id, cancelamento);
}
