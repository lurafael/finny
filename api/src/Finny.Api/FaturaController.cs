using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api;

public sealed record ContaLocal(ContaId Id);

[ApiController]
public sealed class FaturaController(ContaLocal conta, ConsultarFaturas consultar, AtualizacoesEmAndamento atualizacoes,
    ILeiturasFatura leituras, EditarParcelas editarParcelas) : ControllerBase
{
    [HttpGet("/api/faturas/aberta")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<FaturaAberta>> Consultar(
        [FromQuery] string? busca, [FromQuery] string? categoria, CancellationToken cancelamento)
    {
        if (CriteriosDaRevisao.Ler(busca, categoria) is { } criterios)
            return await consultar.ExecutarAsync(conta.Id, criterios, cancelamento);
        ModelState.AddModelError("categoria", "Escolha uma categoria da lista.");
        return ValidationProblem();
    }

    [HttpPost("/api/faturas/aberta/estornos-sugeridos/{id:guid}")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FaturaAberta>> ConfirmarEstorno(Guid id, CancellationToken cancelamento)
    {
        if (!await leituras.ConfirmarEstornoAsync(conta.Id, id, cancelamento)) return Conflict();
        return await consultar.ExecutarAsync(conta.Id, cancelamento);
    }

    [HttpDelete("/api/faturas/aberta/estornos-sugeridos/{id:guid}")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FaturaAberta>> DesfazerEstorno(Guid id, CancellationToken cancelamento)
    {
        if (!await leituras.DesfazerEstornoAsync(conta.Id, id, cancelamento)) return Conflict();
        return await consultar.ExecutarAsync(conta.Id, cancelamento);
    }

    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/atribuicao")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FaturaAberta>> Atribuir(
        Guid id, EscolhaDeResponsavel escolha, CancellationToken cancelamento)
    {
        if (AtribuirCompra.Recusar(escolha) is { } recusa)
        {
            ModelState.AddModelError(recusa.Campo, recusa.Motivo);
            return ValidationProblem();
        }
        return await leituras.AtribuirAsync(conta.Id, id, escolha, cancelamento) switch
        {
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            ResultadoDaAtribuicao.Conflito => Conflict(),
            _ => await consultar.ExecutarAsync(conta.Id, cancelamento),
        };
    }

    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/divisao")]
    [ProducesResponseType<DivisaoConfirmada>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DivisaoConfirmada>> Dividir(
        Guid id, EscolhaDeDivisao escolha, CancellationToken cancelamento)
    {
        if (DividirLancamento.Recusar(escolha) is { } recusa)
        {
            ModelState.AddModelError(recusa.Campo, recusa.Motivo);
            return ValidationProblem();
        }
        return await Responder(await leituras.DividirAsync(conta.Id, id, escolha, cancelamento), cancelamento);
    }

    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/divisao/desfazer")]
    [ProducesResponseType<DivisaoConfirmada>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DivisaoConfirmada>> DesfazerDivisao(
        Guid id, DesfazimentoDaDivisao pedido, CancellationToken cancelamento) =>
        await Responder(await leituras.DesfazerDivisaoAsync(conta.Id, id, pedido, cancelamento), cancelamento);

    private async Task<ActionResult<DivisaoConfirmada>> Responder(
        GravacaoDaDivisao gravacao, CancellationToken cancelamento) => gravacao.Resultado switch
        {
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            ResultadoDaAtribuicao.Conflito => Conflict(),
            _ => new DivisaoConfirmada(gravacao.Versao, await consultar.ExecutarAsync(conta.Id, cancelamento)),
        };

    /// <summary>As parcelas que a edição alcança, para a ADM conferir antes de gravar.</summary>
    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/parcelas/previa")]
    [ProducesResponseType<PreviaDeParcelas>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PreviaDeParcelas>> PreverParcelas(
        Guid id, EdicaoDeParcelas edicao, CancellationToken cancelamento) => edicao.Recusar() is { } recusa
            ? Recusar(recusa) : Responder(await editarParcelas.PreverAsync(conta.Id, id, edicao, cancelamento));

    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/parcelas")]
    [ProducesResponseType<OperacaoDeParcelas>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OperacaoDeParcelas>> ConfirmarParcelas(
        Guid id, ConfirmacaoDeParcelas pedido, CancellationToken cancelamento) => pedido.Recusar() is { } recusa
            ? Recusar(recusa) : Responder(await editarParcelas.ConfirmarAsync(conta.Id, id, pedido, cancelamento));

    /// <summary>Restaura todas as parcelas da operação ou nenhuma.</summary>
    [HttpPost("/api/faturas/aberta/operacoes-de-parcelas/{id:guid}/desfazer")]
    [ProducesResponseType<OperacaoDeParcelas>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OperacaoDeParcelas>> DesfazerParcelas(Guid id, CancellationToken cancelamento) =>
        Responder(await editarParcelas.DesfazerAsync(conta.Id, id, cancelamento));

    private ActionResult Recusar((string Campo, string Motivo) recusa)
    {
        ModelState.AddModelError(recusa.Campo, recusa.Motivo);
        return ValidationProblem();
    }

    private ActionResult<T> Responder<T>(RespostaDeParcelas<T> resposta) where T : class => resposta.Resultado switch
    {
        ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
        ResultadoDaAtribuicao.Conflito => Problem(resposta.Motivo, statusCode: StatusCodes.Status409Conflict,
            title: "Não deu para editar todas as parcelas."),
        _ => resposta.Valor!,
    };

    [HttpPost("/api/pluggy/atualizacoes")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FaturaAberta> Atualizar(CancellationToken cancelamento) =>
        atualizacoes.AtualizarAsync(conta.Id, cancelamento);
}
