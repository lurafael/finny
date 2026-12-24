using Finny.Domain;

namespace Finny.Application;

/// <summary>Uma compra que termina. <c>Valor</c> é só a parte da pessoa, com o estorno da parcela já descontado.</summary>
public sealed record UltimaParcela(Guid Id, string Descricao, ValorExibido Valor);

/// <summary>As compras que terminam em um mês e quanto a fatura do mês seguinte alivia. Os nomes vêm em minúsculas.</summary>
public sealed record GrupoDeUltimasParcelas(string TerminamEm, string Alivia, ValorExibido Total, IReadOnlyList<UltimaParcela> Compras);

/// <summary>
/// Diz quanto deixa de vir nas próximas duas faturas de uma pessoa, porque a última parcela está no mês da tela ou no seguinte.
/// O valor é informativo e não entra em nenhum total.
/// </summary>
internal static class UltimasParcelas
{
    /// <summary>Um grupo por mês com alguma compra. Nulo quando nenhuma termina nos dois.</summary>
    /// <param name="marcados">Os cartões escolhidos no filtro. Nulo, valem os da pessoa e os de outras pessoas.</param>
    public static IReadOnlyList<GrupoDeUltimasParcelas>? Projetar(
        LeituraPersistida leitura, Guid pessoa, string mes, IReadOnlySet<ChaveDoCartao>? marcados)
    {
        GrupoDeUltimasParcelas[] grupos = [.. new[] { mes, MesDaFatura.Somar(mes, 1) }
            .Select(termino => Agrupar(leitura, pessoa, termino, marcados)).OfType<GrupoDeUltimasParcelas>()];
        return grupos.Length == 0 ? null : grupos;
    }

    private static GrupoDeUltimasParcelas? Agrupar(
        LeituraPersistida leitura, Guid pessoa, string mes, IReadOnlySet<ChaveDoCartao>? marcados)
    {
        var fatura = ConsultarFaturas.LancamentosDoMes(leitura, mes).ToArray();
        // A distribuição parte da fatura inteira, como nos totais, para a compra ter as mesmas partes.
        var distribuicao = new DistribuicaoPorResponsavel(leitura, fatura);
        var compras = fatura
            .Where(item => EUltima(item.Cobranca) && (marcados is null || marcados.Contains(ChaveDoCartao.De(item.Cobranca))))
            .Select(item => (Item: item, Centavos: distribuicao.PartesNoTotal(item)
                .Where(parte => parte.Responsavel.Id == pessoa).Sum(parte => (decimal)parte.Centavos)))
            .GroupBy(parte => (object?)SerieDeParcelas.ChaveDaCompra(parte.Item.Cobranca) ?? parte.Item.Id)
            .SelectMany(DescontarEstornos)
            .OrderByDescending(compra => compra.Centavos)
            .ThenBy(compra => compra.Nome, StringComparer.Create(Exibicao.Portugues, ignoreCase: true)).ThenBy(compra => compra.Id)
            .ToArray();
        return compras.Length == 0 ? null : new(
            MesesDaFatura.Nome(mes), MesesDaFatura.Nome(MesDaFatura.Somar(mes, 1)), Exibicao.Dinheiro(compras.Sum(compra => compra.Centavos)),
            [.. compras.Select(compra => new UltimaParcela(compra.Id, compra.Nome, Exibicao.Dinheiro(compra.Centavos)))]);
    }

    /// <summary>A última parcela de uma compra ou o estorno dela.</summary>
    private static bool EUltima(CobrancaBancaria cobranca) =>
        cobranca is { Natureza: Natureza.Compra or Natureza.Estorno, TotalParcelas: > 1 } && cobranca.Parcela == cobranca.TotalParcelas;

    /// <summary>
    /// Uma linha por compra. Entre compras iguais no mesmo dia, o estorno não diz de qual é, e elas viram uma linha só com o
    /// valor líquido. O que fica zerado ou negativo não alivia nada.
    /// </summary>
    private static IEnumerable<(Guid Id, string Nome, decimal Centavos)> DescontarEstornos(
        IEnumerable<(Ocorrencia Item, decimal Centavos)> parcela)
    {
        var porNatureza = parcela.ToLookup(parte => parte.Item.Cobranca.Natureza);
        var compras = porNatureza[Natureza.Compra].Where(parte => parte.Centavos > 0)
            .Select(parte => (parte.Item.Id, Nome: EstornosParcelados.NomeSemParcela(parte.Item.Cobranca), parte.Centavos)).ToArray();
        var estornado = porNatureza[Natureza.Estorno].Sum(parte => parte.Centavos);
        if (compras.Length == 0 || estornado == 0) return compras;
        var liquido = compras.Sum(compra => compra.Centavos) + estornado;
        return liquido > 0 ? [compras[0] with { Centavos = liquido }] : [];
    }
}
