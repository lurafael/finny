using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>Grava as parcelas de <see cref="ParcelasCalculadas"/> e passa a linha delas para o banco quando ele as envia.</summary>
internal sealed class CalculadasPersistidas(BancoFinny banco, ContaId conta, ResponsavelNaChegada chegada)
{
    public static CalculadaSalva[] Salvas(IEnumerable<CobrancaPersistida> cobrancas) =>
        [.. cobrancas.Where(item => item.Calculada).Select(item => new CalculadaSalva(item.Id, item.CompraChave, item.ParaDominio().Cobranca, item.Desfecho is not null))];

    /// <summary>
    /// A cobrança do banco assume a linha da calculada, com o responsável, a divisão e o tipo que apontam para ela. O mês
    /// calculado continua até uma leitura completa decidir.
    /// </summary>
    public static void PassarParaOBanco(CobrancaPersistida calculada, string referencia)
    {
        calculada.Referencia = referencia;
        calculada.Calculada = false;
        calculada.CompraChave = null;
        calculada.Desfecho = null;
        calculada.FaturaOficial = null;
        calculada.DescricaoOrigem = null;
    }

    /// <summary>
    /// Cria, ajusta ou suspende as calculadas das contas lidas por completo e devolve as planejadas. A descartada de um mês
    /// não fechado volta, e <see cref="Conferir"/> decide de novo. Uma calculada de fatura já fechada fica como está.
    /// </summary>
    public async Task<CobrancaPersistida[]> CompletarAsync(Dictionary<Guid, CobrancaPersistida> cobrancas, FaturasDoBanco faturas,
        HashSet<(string, string?)> completos, CancellationToken cancelamento)
    {
        var daConta = cobrancas.Values.Where(item => !item.Manual && completos.Contains((item.Conexao, item.Credito))).ToArray();
        // Uma cobrança em conciliação pode ser a cópia de outra parcela.
        var plano = ParcelasCalculadas.Planejar(faturas,
            [.. daConta.Where(item => !item.Calculada && item.MotivoPendente != "identidade").Select(item => item.ParaDominio())]).ToArray();
        var salvas = Salvas(daConta);
        var planejadas = new HashSet<Guid>();
        var novas = new List<(CobrancaPersistida Nova, Guid Anterior)>();
        foreach (var (compra, anterior, cobranca) in plano)
        {
            if (CalculadaSalva.Encontrar(salvas, compra, cobranca.Parcela) is { } salva)
            {
                var existente = cobrancas[salva.Id];
                await AjustarDivisaoAsync(existente, cobranca.Centavos, cancelamento);
                Preencher(existente, compra, cobranca);
                existente.Desfecho = null;
                planejadas.Add(existente.Id);
                continue;
            }
            var id = Guid.NewGuid();
            var nova = new CobrancaPersistida
            {
                Id = id, ContaId = conta.Valor, Conexao = cobranca.Conexao, Credito = cobranca.Credito,
                Referencia = $"calculada:{id}", Natureza = Natureza.Compra, Calculada = true,
            };
            Preencher(nova, compra, cobranca);
            banco.Cobrancas.Add(nova);
            cobrancas.Add(id, nova);
            planejadas.Add(id);
            novas.Add((nova, anterior));
        }
        await HerdarEdicoesAsync(novas, cancelamento);

        foreach (var sobra in daConta.Where(item => item is { Calculada: true, Desfecho: null } && !planejadas.Contains(item.Id) &&
            !faturas.Fechou((item.Conexao, item.Credito), item.Mes!)))
            sobra.Desfecho = DesfechoDoAjuste.Suspensa;
        return [.. planejadas.Select(id => cobrancas[id])];
    }

    /// <summary>
    /// Confirma ou descarta as calculadas das contas lidas por completo, conforme o total das faturas fechadas. Devolve as
    /// faturas que não decidiram.
    /// </summary>
    public static IReadOnlyList<FaturaSemConfirmacao> Conferir(Dictionary<Guid, CobrancaPersistida> cobrancas, HashSet<Guid> recebidas,
        FaturasDoBanco faturas, HashSet<(string, string?)> completos)
    {
        var resultado = ConferenciaDaFatura.Conferir(faturas, [.. cobrancas.Values.Where(item => !item.ForaDoCartao &&
                completos.Contains((item.Conexao, item.Credito)) &&
                (item.Desfecho is null || item is { Calculada: true, Desfecho: DesfechoDoAjuste.Descartada }))
            .Select(item => new CobrancaAConferir(item.ParaDominio(), recebidas.Contains(item.Id), item.Desfecho is not null))]);
        foreach (var (id, referencia) in resultado.Confirmadas) cobrancas[id].FaturaOficial = referencia;
        foreach (var id in resultado.Descartadas) cobrancas[id].Desfecho = DesfechoDoAjuste.Descartada;
        return resultado.SemConfirmacao;
    }

    /// <summary>Conserva a proporção da divisão quando o valor da parcela muda. Deve vir antes de trocar o valor.</summary>
    public async Task AjustarDivisaoAsync(CobrancaPersistida parcela, long centavos, CancellationToken cancelamento)
    {
        if (parcela.Centavos == centavos || await banco.Divisoes.FindAsync([conta.Valor, parcela.Id], cancelamento) is not { } divisao) return;
        if (divisao.ParaDominio().ParaValor(centavos) is { } partes)
            (divisao.PrimeiraParteCentavos, divisao.SegundaParteCentavos) = (partes.PrimeiraParteCentavos, partes.SegundaParteCentavos);
        else
            banco.Divisoes.Remove(divisao);
    }

    private static void Preencher(CobrancaPersistida item, CompraParcelada compra, CobrancaBancaria cobranca)
    {
        item.CompraChave = compra.Texto;
        item.Final = cobranca.Final;
        item.Bandeira = cobranca.Bandeira;
        item.Descricao = cobranca.Descricao;
        item.DescricaoOrigem = cobranca.DescricaoOrigem;
        item.Data = cobranca.Data;
        item.DataCompra = cobranca.DataCompra;
        item.HoraCompra = cobranca.HoraCompra;
        item.Centavos = cobranca.Centavos;
        item.Mes = cobranca.Mes;
        item.Parcela = cobranca.Parcela;
        item.TotalParcelas = cobranca.TotalParcelas;
    }

    /// <summary>O responsável, a divisão e o tipo da parcela anterior. Sem atribuição na anterior, vale o responsável do cartão.</summary>
    private async Task HerdarEdicoesAsync(List<(CobrancaPersistida Nova, Guid Anterior)> novas, CancellationToken cancelamento)
    {
        if (novas.Count == 0) return;
        var atribuicoes = await banco.Atribuicoes.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .ToDictionaryAsync(item => item.LancamentoId, cancelamento);
        var divisoes = await banco.Divisoes.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .ToDictionaryAsync(item => item.LancamentoId, cancelamento);
        var tipos = await banco.Tipos.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .ToDictionaryAsync(item => item.LancamentoId, cancelamento);
        foreach (var (nova, anterior) in novas)
        {
            if (atribuicoes.TryGetValue(anterior, out var atribuicao))
                banco.Atribuicoes.Add(new() { ContaId = conta.Valor, LancamentoId = nova.Id, ResponsavelId = atribuicao.ResponsavelId, Versao = 1 });
            else
                chegada.Atribuir(nova);
            if (divisoes.TryGetValue(anterior, out var divisao) && divisao.ParaDominio().ParaValor(nova.Centavos) is { } partes)
                banco.Divisoes.Add(new()
                {
                    ContaId = conta.Valor, LancamentoId = nova.Id, PrimeiroResponsavelId = divisao.PrimeiroResponsavelId,
                    SegundoResponsavelId = divisao.SegundoResponsavelId, PrimeiraParteCentavos = partes.PrimeiraParteCentavos,
                    SegundaParteCentavos = partes.SegundaParteCentavos,
                });
            if (tipos.TryGetValue(anterior, out var tipo))
                banco.Tipos.Add(new() { ContaId = conta.Valor, LancamentoId = nova.Id, Tipo = tipo.Tipo, Versao = 1 });
        }
    }
}
