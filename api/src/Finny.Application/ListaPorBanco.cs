using System.Globalization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// As compras ou as parcelas de um cartão, com o que está visível. O tipo é <c>compras</c> ou <c>parcelas</c>.
/// <c>LancamentoIds</c> traz as linhas na ordem de exibição, e a compra agrupada conta como uma.
/// </summary>
public sealed record ParteDoCartao(string Tipo, int Quantidade, ValorExibido TotalVisivel, IReadOnlyList<Guid> LancamentoIds);

/// <summary>
/// Um painel da lista, com os cartões na ordem de exibição. O total é o da fatura integral e fica nulo quando nenhum cartão
/// do banco entregou o valor. <c>Fechada</c> só vem quando o banco fechou a fatura de todos os cartões da visão.
/// </summary>
public sealed record BancoDaLista(string Nome, ValorExibido? Total, ValorExibido TotalVisivel, IReadOnlyList<string> CartaoIds,
    FechamentoExibido? Fechada = null);

/// <summary>Escolhe a ordem dos bancos, dos cartões e das linhas, e separa as compras das parcelas.</summary>
internal static class ListaPorBanco
{
    private static readonly StringComparer Alfabetica = StringComparer.Create(Exibicao.Portugues, ignoreCase: true);

    /// <summary>O dia em que a linha aparece. Sem dia, ela fica em Parcelas.</summary>
    public static DateOnly? DiaDaLinha(EstornosParcelados.Bloco bloco)
    {
        if (bloco.Agrupado) return null;
        var cobranca = bloco.Itens[0].Cobranca;
        if (!ConsultarFaturas.EParcelada(cobranca)) return cobranca.Data;
        // O banco pode omitir a data da compra. O dia da transação evita um grupo sem data.
        return cobranca is { Natureza: Natureza.Compra, Parcela: 1 } ? cobranca.DataCompra ?? cobranca.Data : null;
    }

    /// <summary>
    /// As compras primeiro e as parcelas no fim. Nas duas partes, vale a data exibida, da mais recente para a mais antiga.
    /// Na mesma data, o maior valor vem primeiro. A parcela sem data da compra fica por último.
    /// </summary>
    public static LinhaDaRevisao[] OrdenarLinhas(IEnumerable<LinhaDaRevisao> linhas) =>
        [.. linhas.OrderByDescending(linha => linha.Dia is not null)
            .ThenByDescending(linha => linha.Exibida.Dia ?? DateOnly.MinValue)
            .ThenByDescending(linha => linha.Centavos).ThenBy(linha => linha.Exibida.Id)];

    /// <summary>
    /// O banco com o maior total vem primeiro. Em cada banco, os cartões ficam juntos por responsável, a partir de quem tem o cartão
    /// de maior subtotal, e do maior para o menor em cada pessoa. No empate, Você vem primeiro e Sem responsável por último.
    /// Os cartões sem lançamentos ficam no fim. O cartão que o banco não entregou não conta como vazio.
    /// A ordem usa a fatura integral, para a busca não trocar os cartões de lugar.
    /// </summary>
    public static CartaoDaRevisao[] OrdenarCartoes(
        IEnumerable<(CicloBancario Ciclo, CartaoDaRevisao Cartao)> cartoes, IReadOnlyList<Responsavel> responsaveis, Func<CicloBancario, Guid?> dono)
    {
        var posicoes = responsaveis.Select((responsavel, posicao) => (responsavel.Id, posicao)).ToDictionary(item => item.Id, item => item.posicao);
        return [.. cartoes.GroupBy(item => item.Ciclo.Banco, Alfabetica)
            .OrderByDescending(banco => banco.Sum(item => item.Cartao.Centavos ?? 0)).ThenBy(banco => banco.Key, Alfabetica)
            .SelectMany(banco => banco.GroupBy(item => (item.Cartao.Vazio, Dono: dono(item.Ciclo)))
                .OrderBy(grupo => grupo.Key.Vazio)
                .ThenByDescending(grupo => grupo.Max(item => item.Cartao.Centavos ?? decimal.MinValue))
                .ThenBy(grupo => grupo.Key.Dono is { } id ? posicoes.GetValueOrDefault(id, int.MaxValue) : int.MaxValue)
                .SelectMany(grupo => grupo.OrderByDescending(item => item.Cartao.Centavos ?? decimal.MinValue)
                    .ThenBy(item => item.Cartao.Exibido.Id, StringComparer.Ordinal)))
            .Select(item => item.Cartao)];
    }

    /// <summary>
    /// Reúne em painéis os cartões visíveis, já ordenados. Os totais contam também os cartões que a busca escondeu.
    /// O cartão sem lançamentos fica fora, e o banco só com cartões assim também. O que o banco não entregou continua na lista.
    /// </summary>
    public static BancoDaLista[] Agrupar(
        IReadOnlyList<CartaoDaRevisao> cartoes, IReadOnlyList<(CartaoExibido Cartao, decimal Visivel)> visiveis, Func<decimal, ValorExibido> dinheiro)
    {
        var naLista = cartoes.Where(cartao => !cartao.Vazio).ToArray();
        var integrais = naLista.ToLookup(cartao => cartao.Exibido.Banco, cartao => cartao.Centavos, Alfabetica);
        var ids = naLista.Select(cartao => cartao.Exibido.Id).ToHashSet();
        var fechamentos = cartoes.ToLookup(cartao => cartao.Exibido.Banco, cartao => cartao.Exibido.Fechada, Alfabetica);
        return [.. visiveis.Where(item => ids.Contains(item.Cartao.Id)).GroupBy(item => item.Cartao.Banco, Alfabetica).Select(banco =>
        {
            var conhecidos = integrais[banco.Key].OfType<decimal>().ToArray();
            return new BancoDaLista(banco.Key, conhecidos.Length == 0 ? null : dinheiro(conhecidos.Sum()),
                dinheiro(banco.Sum(item => item.Visivel)), [.. banco.Select(item => item.Cartao.Id)], Fechamento(fechamentos[banco.Key]));
        })];
    }

    /// <summary>Duas contas do mesmo banco podem fechar em dias diferentes. Nesse caso, a data fica só em cada cartão.</summary>
    private static FechamentoExibido? Fechamento(IEnumerable<FechamentoExibido?> cartoes) => cartoes.Distinct().ToArray() switch
    {
        [var unico] => unico,
        var varios => varios.Contains(null) ? null : new(null),
    };

    /// <summary>As partes das linhas visíveis, já ordenadas, com o valor que cada linha soma na revisão. A parte sem linhas não aparece.</summary>
    public static ParteDoCartao[] Separar(
        IEnumerable<(LinhaDaRevisao Linha, decimal Visivel)> linhas, Func<decimal, ValorExibido> dinheiro) =>
        [.. linhas.GroupBy(item => item.Linha.Dia is null ? "parcelas" : "compras").Select(parte =>
            new ParteDoCartao(parte.Key, parte.Count(), dinheiro(parte.Sum(item => item.Visivel)), [.. parte.Select(item => item.Linha.Exibida.Id)]))];
}
