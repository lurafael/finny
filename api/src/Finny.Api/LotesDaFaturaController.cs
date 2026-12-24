using System.Security.Cryptography;
using System.Text.Json;
using Finny.Application;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api;

public sealed partial class FaturaController
{
    [HttpPost("/api/faturas/aberta/lancamentos/lote/previa")]
    [ProducesResponseType<PreviaDoLote>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<PreviaDoLote>> PrepararLote(PedidoDePrevia pedido, CancellationToken cancelamento)
    {
        if (pedido.Recusar() is { } recusa) return Recusar(recusa);
        var leitura = await leituras.ConsultarAsync(conta.Id, cancelamento);
        if (leitura is null) return NotFound();
        var atualizando = atualizacoes.EmAndamento(conta.Id);
        var mes = SelecionarLancamentos.Planejar(leitura, pedido, completa: false, atualizando);
        if (mes.Valor is not { } nesteMes) return RecusarLote(mes.Resultado, mes.Motivo);
        var completa = nesteMes.ExigeConfirmacao
            ? SelecionarLancamentos.Planejar(leitura, pedido, completa: true, atualizando) : null;
        return new PreviaDoLote(Proteger(nesteMes, false), completa?.Valor is { } plano ? Proteger(plano, true) : null,
            nesteMes.ExigeConfirmacao, completa?.Motivo);

        OpcaoDoLote Proteger(PlanoDoLote plano, bool tudo) => new(ProtetorDoLote().Protect(
            JsonSerializer.Serialize(new PreviaProtegida(conta.Id.Valor, pedido, tudo, plano))), plano.Alvos, plano.Proximos.Length);
    }

    [HttpPost("/api/faturas/aberta/lancamentos/lote")]
    [ProducesResponseType<OperacaoDeParcelas>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<OperacaoDeParcelas>> AplicarLote(
        ConfirmacaoDoLote comando, [FromQuery, MesValido] string? mes, CancellationToken cancelamento)
    {
        if (comando.OperacaoId == Guid.Empty) return Recusar(("operacaoId", "Informe o identificador da operação."));
        if (LerPrevia(comando.Referencia) is not { } previa) return Recusar(("referencia", "Solicite uma nova prévia."));
        if (previa.Conta != conta.Id.Valor) return Forbid();
        if (previa.Plano.ExigeConfirmacao && !comando.Confirmada)
            return Recusar(("confirmada", "Confirme o alcance da edição."));
        return await ResponderLote(comando.OperacaoId, await lotes.GravarLoteAsync(conta.Id, comando, previa,
            atualizacoes.EmAndamento(conta.Id), cancelamento), mes, cancelamento);
    }

    [HttpPost("/api/faturas/aberta/lancamentos/lote/{id:guid}/desfazer")]
    [ProducesResponseType<OperacaoDeParcelas>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<OperacaoDeParcelas>> DesfazerLote(
        Guid id, [FromQuery, MesValido] string? mes, CancellationToken cancelamento) =>
        await ResponderLote(id, await lotes.DesfazerLoteAsync(conta.Id, id, atualizacoes.EmAndamento(conta.Id), cancelamento), mes, cancelamento);

    private async Task<ActionResult<OperacaoDeParcelas>> ResponderLote(Guid id, RespostaDeParcelas<GravacaoDeParcelas> resposta,
        string? mes, CancellationToken cancelamento) => resposta.Valor is { } gravacao
            ? new OperacaoDeParcelas(id, gravacao.Estado, gravacao.QuantidadeAlterada, await consultar.ExecutarAsync(conta.Id, mes, cancelamento))
            : RecusarLote(resposta.Resultado, resposta.Motivo);

    private ActionResult RecusarLote(ResultadoDaAtribuicao resultado, string? motivo) =>
        resultado == ResultadoDaAtribuicao.NaoEncontrada ? NotFound()
            : Problem(motivo, statusCode: 409, title: "Não deu para concluir a edição em lote.");

    private IDataProtector ProtetorDoLote() => protecao.CreateProtector("Finny.PreviaDoLote.v1");

    private PreviaProtegida? LerPrevia(string? referencia)
    {
        if (string.IsNullOrEmpty(referencia)) return null;
        try { return JsonSerializer.Deserialize<PreviaProtegida>(ProtetorDoLote().Unprotect(referencia)); }
        catch (CryptographicException) { return null; }
        catch (FormatException) { return null; }
    }
}
