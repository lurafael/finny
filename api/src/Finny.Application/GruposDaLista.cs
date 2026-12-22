using System.Globalization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// Um cabeçalho da lista do cartão. O tipo é <c>dia</c>, com a data civil, ou <c>parcelas</c>, sem data.
/// <c>LancamentoIds</c> traz as linhas na ordem de exibição.
/// </summary>
public sealed record GrupoDeLancamentos(
    string Tipo, string? Data, string Titulo, string? Apoio, ValorExibido SubtotalVisivel, IReadOnlyList<Guid> LancamentoIds);

/// <summary>Escolhe a ordem dos cartões na lista e separa as linhas de cada um por dia, com as parcelas no fim.</summary>
internal static class GruposDaLista
{
    /// <summary>O dia em que a linha aparece. Sem dia, ela fica em Parcelas.</summary>
    public static DateOnly? DiaDaLinha(EstornosParcelados.Bloco bloco)
    {
        if (bloco.Agrupado) return null;
        var cobranca = bloco.Itens[0].Cobranca;
        if (!ConsultarFaturas.EParcelada(cobranca)) return cobranca.Data;
        // O banco pode omitir a data da compra. O dia da transação evita um grupo sem data.
        return cobranca is { Natureza: Natureza.Compra, Parcela: 1 } ? cobranca.DataCompra ?? cobranca.Data : null;
    }

    /// <summary>Os dias mais recentes primeiro e Parcelas no fim. Em cada grupo, o maior valor vem primeiro.</summary>
    public static LinhaDaRevisao[] OrdenarLinhas(IEnumerable<LinhaDaRevisao> linhas) =>
        [.. linhas.OrderByDescending(linha => linha.Dia ?? DateOnly.MinValue)
            .ThenByDescending(linha => linha.Centavos).ThenBy(linha => linha.Exibida.Id)];

    /// <summary>
    /// O banco com o maior total vem primeiro. Em cada banco, o maior subtotal vem primeiro e os cartões sem lançamentos ficam no fim.
    /// O responsável desempata, com Você primeiro e Sem responsável por último. O cartão que o banco não entregou não conta como vazio.
    /// A ordem usa a fatura integral, para a busca não trocar os cartões de lugar.
    /// </summary>
    public static CartaoDaRevisao[] OrdenarCartoes(
        IEnumerable<(CicloBancario Ciclo, CartaoDaRevisao Cartao)> cartoes, IReadOnlyList<Responsavel> responsaveis, Func<CicloBancario, Guid?> dono)
    {
        var posicoes = responsaveis.Select((responsavel, posicao) => (responsavel.Id, posicao)).ToDictionary(item => item.Id, item => item.posicao);
        var alfabetica = StringComparer.Create(Exibicao.Portugues, ignoreCase: true);
        return [.. cartoes.GroupBy(item => item.Ciclo.Instituicao, alfabetica)
            .OrderByDescending(banco => banco.Sum(item => item.Cartao.Centavos ?? 0)).ThenBy(banco => banco.Key, alfabetica)
            .SelectMany(banco => banco.OrderBy(item => item.Cartao.Vazio)
                .ThenByDescending(item => item.Cartao.Centavos ?? decimal.MinValue)
                .ThenBy(item => dono(item.Ciclo) is { } id ? posicoes.GetValueOrDefault(id, int.MaxValue) : int.MaxValue)
                .ThenBy(item => item.Cartao.Exibido.Id, StringComparer.Ordinal))
            .Select(item => item.Cartao)];
    }

    /// <summary>Os cabeçalhos das linhas visíveis, já ordenadas, com o valor que cada uma soma na revisão.</summary>
    public static GrupoDeLancamentos[] Agrupar(
        IEnumerable<(LinhaDaRevisao Linha, decimal Visivel)> linhas, Func<decimal, ValorExibido> dinheiro) =>
        [.. linhas.GroupBy(item => item.Linha.Dia).Select(grupo =>
        {
            var subtotal = dinheiro(grupo.Sum(item => item.Visivel));
            Guid[] ids = [.. grupo.Select(item => item.Linha.Exibida.Id)];
            return grupo.Key is { } dia
                ? new GrupoDeLancamentos("dia", dia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    dia.ToString("d 'de' MMMM", Exibicao.Portugues), dia.ToString("dddd", Exibicao.Portugues), subtotal, ids)
                : new GrupoDeLancamentos("parcelas", null, "Parcelas", "de compras anteriores", subtotal, ids);
        })];
}
