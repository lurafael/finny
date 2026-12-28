using System.Security.Cryptography;
using System.Text.Json;
using Finny.Api.Auth;
using Finny.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Finny.Api;

public sealed partial class FaturaController
{
    [HttpPost("/api/faturas/aberta/lancamentos/lote/previa"), Authorize(AutenticacaoDoFinny.ComAlcance)]
    [ProducesResponseType<PreviaDoLote>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<PreviaDoLote>> PrepararLote(PedidoDePrevia pedido, CancellationToken cancelamento)
    {
        if (pedido.Recusar() is { } recusa) return Recusar(recusa);
        // A aba da tela vem nos filtros.
        if (LerQuem(pedido.Filtros.ResponsavelId) is not { } quem) return NotFound();
        var (destino, nome) = LerDestino(quem, pedido.ResponsavelId, pedido.Nome);
        pedido = pedido with { ResponsavelId = destino, Nome = nome };
        var leitura = await leituras.ConsultarAsync(conta.Id, cancelamento);
        if (leitura is null) return NotFound();
        var atualizando = await fila.OcupadaAsync(conta.Id, cancelamento);
        var mes = SelecionarLancamentos.Planejar(quem, leitura, pedido, completa: false, atualizando);
        if (mes.Valor is not { } nesteMes) return RecusarLote(mes.Resultado, mes.Motivo);
        var completa = nesteMes.ExigeConfirmacao
            ? SelecionarLancamentos.Planejar(quem, leitura, pedido, completa: true, atualizando) : null;
        return new PreviaDoLote(Proteger(nesteMes, false), completa?.Valor is { } plano ? Proteger(plano, true) : null,
            nesteMes.ExigeConfirmacao, completa?.Motivo);

        OpcaoDoLote Proteger(PlanoDoLote plano, bool tudo) => new(ProtetorDoLote().Protect(
            JsonSerializer.Serialize(new PreviaProtegida(conta.Id.Valor, pedido, tudo, plano))), plano.Alvos, plano.Proximos.Length);
    }

    [HttpPost("/api/faturas/aberta/lancamentos/lote"), Authorize(AutenticacaoDoFinny.ComAlcance)]
    [ProducesResponseType<OperacaoDeParcelas>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<OperacaoDeParcelas>> AplicarLote(
        ConfirmacaoDoLote comando, [FromQuery, MesValido] string? mes, [FromQuery] Guid? responsavelId, CancellationToken cancelamento)
    {
        if (comando.OperacaoId == Guid.Empty) return Recusar(("operacaoId", "Informe o identificador da operação."));
        if (LerPrevia(comando.Referencia) is not { } previa) return Recusar(("referencia", "Solicite uma nova prévia."));
        if (previa.Conta != conta.Id.Valor) return Forbid();
        if (previa.Plano.ExigeConfirmacao && !comando.Confirmada)
            return Recusar(("confirmada", "Confirme o alcance da edição."));
        if (LerQuem(responsavelId) is not { } quem) return NotFound();
        return await ResponderLote(quem, comando.OperacaoId, await lotes.GravarLoteAsync(quem, comando, previa,
            await fila.OcupadaAsync(conta.Id, cancelamento), cancelamento), mes, cancelamento);
    }

    [HttpPost("/api/faturas/aberta/lancamentos/lote/{id:guid}/desfazer"), Authorize(AutenticacaoDoFinny.ComAlcance)]
    [ProducesResponseType<OperacaoDeParcelas>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(403)]
    [ProducesResponseType(404)]
    [ProducesResponseType<ProblemDetails>(409)]
    public async Task<ActionResult<OperacaoDeParcelas>> DesfazerLote(
        Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DesfazimentoDoLote? pedido,
        [FromQuery, MesValido] string? mes, [FromQuery] Guid? responsavelId, CancellationToken cancelamento)
    {
        if (LerQuem(responsavelId, pedido?.Comprovante) is not { } quem) return NotFound();
        return await ResponderLote(quem, id, await lotes.DesfazerLoteAsync(quem, id, await fila.OcupadaAsync(conta.Id, cancelamento), cancelamento), mes, cancelamento);
    }

    private async Task<ActionResult<OperacaoDeParcelas>> ResponderLote(QuemEdita quem, Guid id, RespostaDeParcelas<GravacaoDeParcelas> resposta,
        string? mes, CancellationToken cancelamento) => resposta.Valor is { } gravacao
            ? new OperacaoDeParcelas(id, gravacao.Estado, gravacao.QuantidadeAlterada,
                await LerDepoisAsync(quem, mes, cancelamento, EdicaoComDesfazer.Lote, id, gravacao.Marcas))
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
