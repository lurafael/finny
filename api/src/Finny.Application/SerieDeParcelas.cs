using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// <c>Conflitante</c> indica que os dados locais dizem que a mesma fatura está aberta e fechada.
/// </summary>
public enum SituacaoDaParcela { Editavel, Fechada, Pendente, Conflitante }

public sealed record ParcelaDaSerie(Ocorrencia Ocorrencia, SituacaoDaParcela Situacao);

/// <summary>
/// As cobranças importadas que parecem ser da mesma compra parcelada. Duas compras iguais no mesmo dia têm a mesma
/// chave, por isso a ADM confere a lista antes de gravar.
/// </summary>
public sealed class SerieDeParcelas
{
    public sealed record Chave(
        string Conexao, string Credito, string Final, string Loja, DateOnly DataCompra, int TotalParcelas);

    private SerieDeParcelas(Ocorrencia ancora, Chave identidade, ParcelaDaSerie[] parcelas) =>
        (Ancora, Identidade, Parcelas) = (ancora, identidade, parcelas);

    /// <summary>A parcela em que a ADM abriu o menu.</summary>
    public Ocorrencia Ancora { get; }
    public Chave Identidade { get; }
    /// <summary>Em ordem de número, com as parcelas de qualquer vencimento.</summary>
    public IReadOnlyList<ParcelaDaSerie> Parcelas { get; }

    public bool TemNumeroRepetido =>
        Parcelas.DistinctBy(item => item.Ocorrencia.Cobranca.Parcela).Count() < Parcelas.Count;

    /// <summary>Devolve nulo quando os dados não identificam a compra ou o número de alguma parcela.</summary>
    public static SerieDeParcelas? Resolver(LeituraPersistida leitura, Ocorrencia ancora)
    {
        if (Identificar(ancora) is not { } chave) return null;
        var candidatas = leitura.Cobrancas.Where(item => Identificar(item) == chave)
            .OrderBy(item => item.Cobranca.Parcela).ThenBy(item => item.Id).ToArray();
        return candidatas.Any(item => item.Cobranca.Parcela is not { } numero || numero < 1 || numero > chave.TotalParcelas)
            ? null : new(ancora, chave, [.. candidatas.Select(item => new ParcelaDaSerie(item, Situar(leitura, item)))]);
    }

    public string Rotular(Ocorrencia parcela) => $"{parcela.Cobranca.Parcela}/{Identidade.TotalParcelas}";

    public IEnumerable<ParcelaForaDaEdicao> ForaDaEdicao()
    {
        var importadas = Parcelas.ToDictionary(item => item.Ocorrencia.Cobranca.Parcela!.Value);
        for (var numero = 1; numero <= Identidade.TotalParcelas; numero++)
        {
            if (!importadas.TryGetValue(numero, out var parcela))
                yield return new(numero, "ausente", null, "Não importada");
            else if (parcela.Situacao != SituacaoDaParcela.Editavel)
            {
                var vencimento = parcela.Ocorrencia.Cobranca.Mes is { } mes ? ConsultarFaturas.ExibirMes(mes) : null;
                yield return parcela.Situacao == SituacaoDaParcela.Fechada
                    ? new(numero, "fechada", vencimento, "Fatura fechada")
                    : new(numero, "pendente", vencimento, "Pendente de conferência");
            }
        }
    }

    private static Chave? Identificar(Ocorrencia item) =>
        item is { Manual: false, Cobranca: { Natureza: Natureza.Compra, Final: { } final, DataCompra: { } data,
            TotalParcelas: > 1 and int total } cobranca } && EstornosParcelados.Loja(cobranca) is { Length: > 0 } loja
            ? new(cobranca.Conexao, cobranca.Credito, final, loja, data, total) : null;

    /// <summary>A última tentativa leu por completo a conta de crédito e a conexão dela.</summary>
    public static bool TemCoberturaCompleta(LeituraPersistida leitura, CobrancaBancaria cobranca)
    {
        var origens = leitura.Cobertura.Where(item => item.Conexao == cobranca.Conexao &&
            (item.Credito is null || item.Credito == cobranca.Credito)).ToArray();
        return origens.Any(item => item.Credito is not null) && origens.All(item => item.Completa);
    }

    public static SituacaoDaParcela Situar(LeituraPersistida leitura, Ocorrencia item)
    {
        if (!AtribuirCompra.Aceita(item)) return SituacaoDaParcela.Pendente;
        var cobranca = item.Cobranca;
        var ciclos = leitura.Ciclos.Where(ciclo => ciclo.Conexao == cobranca.Conexao &&
            ciclo.Credito == cobranca.Credito && ciclo.Mes == cobranca.Mes).ToArray();
        var aberta = ciclos.Any(ciclo => ciclo.Aberto && ciclo.Final == cobranca.Final);
        var fechada = cobranca.FaturaOficial is not null || ciclos.Any(ciclo => !ciclo.Aberto);
        return (aberta, fechada) switch
        {
            (true, true) => SituacaoDaParcela.Conflitante,
            (true, false) => SituacaoDaParcela.Editavel,
            (false, true) => SituacaoDaParcela.Fechada,
            _ => SituacaoDaParcela.Pendente,
        };
    }
}
