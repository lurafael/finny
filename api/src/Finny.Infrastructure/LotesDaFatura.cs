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
            return anterior.Referencia == comando.Referencia ? Responder(anterior) : ConflitoDoLote("Este identificador já foi usado.");

        if (await LerAsync(conta, cancelamento) is not { } leitura) return LoteNaoEncontrado;
        var resposta = SelecionarLancamentos.Planejar(leitura, previa.Pedido, previa.Completa, atualizando);
        if (resposta.Valor is not { } plano) return new(resposta.Resultado, Motivo: resposta.Motivo);
        var antes = JsonSerializer.Serialize(plano);
        if (antes != JsonSerializer.Serialize(previa.Plano))
            return ConflitoDoLote("O alcance ou os lançamentos mudaram. Confira a seleção e tente de novo.");

        var depois = plano.Acao == PedidoDePrevia.Atribuir
            ? await AtribuirLoteAsync(conta, leitura, previa.Pedido.Escolha, plano, cancelamento)
            : await OcultarOuMostrarAsync(conta, plano, cancelamento);

        var registro = new OperacaoDeLancamentos
        {
            ContaId = conta.Valor, Id = comando.OperacaoId, Referencia = comando.Referencia, Antes = antes,
            Depois = JsonSerializer.Serialize(depois),
        };
        banco.OperacoesDeLancamentos.Add(registro);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return Responder(registro);
    }

    private async Task<PlanoDoLote> AtribuirLoteAsync(ContaId conta, LeituraPersistida leitura,
        EscolhaDeResponsavel escolha, PlanoDoLote plano, CancellationToken cancelamento)
    {
        var destino = AtribuirCompra.Resolver(escolha, leitura.Responsaveis)!;
        CadastrarSeForNovo(conta, leitura, destino);
        var estado = new EstadoDaParcela(destino.Id, null);
        var compras = leitura.Cobrancas.Where(AtribuirCompra.Aceita).Select(item => item.Id).ToHashSet();
        var alterados = new List<AlvoDoLote>();
        foreach (var alvo in plano.Alvos)
        {
            var gravado = estado with { Propria = !compras.Contains(alvo.Id) };
            var versao = await GravarEstadoAsync(conta, alvo.Id, gravado, cancelamento);
            alterados.Add(alvo with { Estado = gravado, Versao = versao });
        }
        foreach (var proximo in plano.Proximos)
            GravarProximos(await RecorrenciaAsync(conta, proximo.Id, cancelamento), estado);
        return plano with
        {
            Alvos = [.. alterados],
            Proximos = [.. plano.Proximos.Select(item => item with { Estado = estado, Versao = item.Versao + 1 })],
        };
    }

    private async Task<PlanoDoLote> OcultarOuMostrarAsync(ContaId conta, PlanoDoLote plano, CancellationToken cancelamento)
    {
        var ocultar = plano.Acao == PedidoDePrevia.Ocultar;
        var alterados = new List<AlvoDoLote>();
        foreach (var alvo in plano.Alvos)
        {
            var versao = await GravarOcultacaoAsync(conta, alvo.Id, ocultar, cancelamento);
            alterados.Add(alvo with { OcultaDoTotal = ocultar, Versao = versao });
        }
        return plano with { Alvos = [.. alterados] };
    }

    private async Task<int> GravarOcultacaoAsync(ContaId conta, Guid id, bool ocultar, CancellationToken cancelamento)
    {
        var revisao = await AvancarVersaoAsync(conta, id, cancelamento);
        revisao.OcultaDoTotal = ocultar;
        return revisao.Versao;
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
        var atribuicao = gravado.Acao == PedidoDePrevia.Atribuir;
        var doRecorte = ConsultarFaturas.LancamentosDoRecorte(leitura).ToArray();
        var permitidas = (atribuicao
            ? leitura.Cobrancas.Where(item => item.ForaDoCartao || SerieDeParcelas.Situar(leitura, item) == SituacaoDaParcela.Editavel)
                .Concat(doRecorte.Where(item => !AtribuirCompra.Aceita(item)))
            : doRecorte.Concat(PixEOutros.DoMes(leitura))).DistinctBy(item => item.Id).ToDictionary(item => item.Id);
        if (gravado.Alvos.Any(alvo => !permitidas.TryGetValue(alvo.Id, out var item) ||
                SelecionarLancamentos.Retratar(leitura, item) != alvo) ||
            gravado.Proximos.Any(alvo => !leitura.Recorrencias.TryGetValue(alvo.Id, out var item) ||
                SelecionarLancamentos.Retratar(item) != alvo))
            return ConflitoDoLote("Um lançamento ou uma recorrência mudou depois da edição.");

        var antes = JsonSerializer.Deserialize<PlanoDoLote>(registro.Antes)!;
        foreach (var alvo in antes.Alvos)
        {
            if (atribuicao) await GravarEstadoAsync(conta, alvo.Id, alvo.Estado, cancelamento);
            else await GravarOcultacaoAsync(conta, alvo.Id, alvo.OcultaDoTotal, cancelamento);
        }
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
