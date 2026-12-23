using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

internal sealed class OperacaoDeLancamentos
{
    public Guid ContaId { get; set; }
    public Guid Id { get; set; }
    public string Referencia { get; set; } = "";
    public string Antes { get; set; } = "";
    public string Depois { get; set; } = "";
    public bool Desfeita { get; set; }
}

public sealed partial class LeiturasFatura
{
    public async Task<RespostaDeParcelas<GravacaoDeParcelas>> GravarLoteAsync(ContaId conta, ConfirmacaoDoLote comando,
        PreviaProtegida previa, bool atualizando, CancellationToken cancelamento)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        var anterior = await OperacaoAsync(conta, comando.OperacaoId, cancelamento);
        if (anterior is not null)
            return anterior.Referencia == comando.Referencia ? Responder(anterior) : ConflitoDoLote("Este identificador j? foi usado.");

        if (await LerAsync(conta, cancelamento) is not { } leitura) return LoteNaoEncontrado;
        var resposta = SelecionarLancamentos.Planejar(leitura, previa.Pedido, previa.Completa, atualizando);
        if (resposta.Valor is not { } plano) return new(resposta.Resultado, Motivo: resposta.Motivo);
        var antes = JsonSerializer.Serialize(plano);
        if (antes != JsonSerializer.Serialize(previa.Plano))
            return ConflitoDoLote("O alcance ou os lançamentos mudaram. Confira a seleção e tente de novo.");

        var destino = AtribuirCompra.Resolver(previa.Pedido.Escolha, leitura.Responsaveis)!;
        CadastrarSeForNovo(conta, leitura, destino);
        var estado = new EstadoDaParcela(destino.Id, null);
        var alterados = new List<AlvoDoLote>();
        foreach (var alvo in plano.Alvos)
        {
            var versao = await GravarEstadoAsync(conta, alvo.Id, estado, cancelamento);
            alterados.Add(alvo with { Estado = estado, Versao = versao });
        }
        foreach (var proximo in plano.Proximos)
            GravarProximos(await RecorrenciaAsync(conta, proximo.Id, cancelamento), estado);

        var registro = new OperacaoDeLancamentos
        {
            ContaId = conta.Valor, Id = comando.OperacaoId, Referencia = comando.Referencia, Antes = antes,
            Depois = JsonSerializer.Serialize(plano with
            {
                Alvos = [.. alterados], Proximos = [.. plano.Proximos.Select(item => item with { Estado = estado, Versao = item.Versao + 1 })],
            }),
        };
        banco.OperacoesDeLancamentos.Add(registro);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return Responder(registro);
    }

    public async Task<RespostaDeParcelas<GravacaoDeParcelas>> DesfazerLoteAsync(ContaId conta, Guid id,
        bool atualizando, CancellationToken cancelamento)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        if (await OperacaoAsync(conta, id, cancelamento) is not { } registro) return LoteNaoEncontrado;
        if (registro.Desfeita) return Responder(registro);
        if (atualizando) return ConflitoDoLote("Espere a atualização do banco terminar.");
        if (await LerAsync(conta, cancelamento) is not { } leitura) return LoteNaoEncontrado;

        var gravado = JsonSerializer.Deserialize<PlanoDoLote>(registro.Depois)!;
        var cobrancas = leitura.Cobrancas.ToDictionary(item => item.Id);
        if (gravado.Alvos.Any(alvo => !cobrancas.TryGetValue(alvo.Id, out var item) ||
                (!item.ForaDoCartao && SerieDeParcelas.Situar(leitura, item) != SituacaoDaParcela.Editavel) ||
                SelecionarLancamentos.Retratar(leitura, item) != alvo) ||
            gravado.Proximos.Any(alvo => !leitura.Recorrencias.TryGetValue(alvo.Id, out var item) ||
                SelecionarLancamentos.Retratar(item) != alvo))
            return ConflitoDoLote("Um lançamento ou uma recorrência mudou depois da edição.");

        var antes = JsonSerializer.Deserialize<PlanoDoLote>(registro.Antes)!;
        foreach (var alvo in antes.Alvos)
            await GravarEstadoAsync(conta, alvo.Id, alvo.Estado, cancelamento);
        foreach (var proximo in antes.Proximos)
            GravarProximos(await RecorrenciaAsync(conta, proximo.Id, cancelamento), proximo.Estado);
        registro.Desfeita = true;
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return Responder(registro);
    }

    private Task<OperacaoDeLancamentos?> OperacaoAsync(ContaId conta, Guid id, CancellationToken cancelamento) =>
        banco.OperacoesDeLancamentos.SingleOrDefaultAsync(item => item.ContaId == conta.Valor && item.Id == id, cancelamento);

    private static RespostaDeParcelas<GravacaoDeParcelas> Responder(OperacaoDeLancamentos registro) =>
        new(ResultadoDaAtribuicao.Salva, new(registro.Desfeita ? EstadoDaOperacao.Desfeita : EstadoDaOperacao.Confirmada,
            JsonSerializer.Deserialize<PlanoDoLote>(registro.Antes)!.Alvos.Length));

    private static RespostaDeParcelas<GravacaoDeParcelas> LoteNaoEncontrado => RespostaDeParcelas<GravacaoDeParcelas>.NaoEncontrada;
    private static RespostaDeParcelas<GravacaoDeParcelas> ConflitoDoLote(string motivo) =>
        RespostaDeParcelas<GravacaoDeParcelas>.Conflito(motivo);
}
