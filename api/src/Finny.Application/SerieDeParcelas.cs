using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// <c>Conflitante</c> indica que os dados locais dizem que a mesma fatura está aberta e fechada.
/// </summary>
public enum SituacaoDaParcela { Editavel, Fechada, Pendente, Conflitante }

public sealed record ParcelaDaSerie(Ocorrencia Ocorrencia, SituacaoDaParcela Situacao);

/// <summary>
/// As cobranças importadas que parecem ser da mesma compra parcelada. Duas compras iguais no mesmo dia têm a mesma
/// chave. Se os números não se repetirem, elas são editadas juntas.
/// </summary>
public sealed class SerieDeParcelas
{
    public sealed record Chave(
        string Conexao, string Credito, string Final, string Loja, DateOnly DataCompra, int TotalParcelas);

    private SerieDeParcelas(Chave identidade, ParcelaDaSerie[] parcelas) =>
        (Identidade, Parcelas) = (identidade, parcelas);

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
            ? null : new(chave, [.. candidatas.Select(item => new ParcelaDaSerie(item, Situar(leitura, item)))]);
    }

    public string Rotular(Ocorrencia parcela) => $"{parcela.Cobranca.Parcela}/{Identidade.TotalParcelas}";

    private static Chave? Identificar(Ocorrencia item) => item.Manual ? null : Identificar(item.Cobranca);

    internal static Chave? Identificar(CobrancaBancaria cobranca) =>
        cobranca is { Natureza: Natureza.Compra, Final: { } final, DataCompra: { } data, TotalParcelas: > 1 and int total } &&
            EstornosParcelados.Loja(cobranca) is { Length: > 0 } loja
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
