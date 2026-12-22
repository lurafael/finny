using System.Globalization;
using System.Text.RegularExpressions;
using Finny.Domain;

namespace Finny.Application;

/// <summary>As categorias de Totais e dos filtros. Cada ocorrência pertence a uma só.</summary>
public sealed record CategoriaDaFatura(string Chave, string Nome)
{
    /// <summary>O valor de consulta que não restringe a categoria.</summary>
    public const string ChaveDeTodos = "todos";

    public static readonly CategoriaDaFatura Parcelados = new("parcelados-e-recorrentes", "Parcelados e recorrentes");
    public static readonly CategoriaDaFatura ComprasDoMes = new("compras-do-mes", "Compras do mês");
    public static readonly CategoriaDaFatura EstornosEEncargos = new("estornos-e-encargos", "Estornos e encargos");
    public static readonly IReadOnlyList<CategoriaDaFatura> Todas = [Parcelados, ComprasDoMes, EstornosEEncargos];

    public static CategoriaDaFatura De(Ocorrencia item) =>
        item.Cobranca.Natureza is Natureza.Estorno or Natureza.Encargo ? EstornosEEncargos
            : item.Cobranca.TotalParcelas > 1 || ClassificarCompra.EhRecorrente(item) ? Parcelados : ComprasDoMes;
}

/// <summary>O que a ADM procura na lista. Sem busca nem categoria, a lista é integral.</summary>
public sealed class CriteriosDaRevisao
{
    public static readonly CriteriosDaRevisao Nenhum = new(null, null);

    private readonly string texto;
    private readonly BuscaPorValor? valor;

    public CriteriosDaRevisao(string? busca, CategoriaDaFatura? categoria)
    {
        texto = TextoBancario.Normalizar(busca ?? "");
        valor = BuscaPorValor.Ler(texto);
        Categoria = categoria;
    }

    public CategoriaDaFatura? Categoria { get; }
    public bool TemBusca => texto.Length > 0;
    public bool Ativos => TemBusca || Categoria is not null;

    /// <summary>Lê os parâmetros da consulta ou devolve nulo quando a categoria não existe.</summary>
    public static CriteriosDaRevisao? Ler(string? busca, string? categoria)
    {
        if (string.IsNullOrEmpty(categoria) || categoria == CategoriaDaFatura.ChaveDeTodos) return new(busca, null);
        var escolhida = CategoriaDaFatura.Todas.FirstOrDefault(item => item.Chave == categoria);
        return escolhida is null ? null : new(busca, escolhida);
    }

    public bool CorrespondeADescricao(string descricao) => TextoBancario.Normalizar(descricao).Contains(texto, StringComparison.Ordinal);

    public bool CorrespondeAoValor(decimal centavos) => valor?.Corresponde(centavos) ?? false;
}

/// <summary>Um valor digitado em reais, comparado com o início do valor do lançamento.</summary>
internal sealed record BuscaPorValor(string Digitado, bool SoCreditos)
{
    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    public static BuscaPorValor? Ler(string texto)
    {
        var partes = Regex.Match(texto, @"^(?<sinal>[-−])?\s*(?:R\$)?\s*(?<sinal>[-−])?\s*(?<valor>[0-9][0-9.,]*)$");
        return partes.Success ? new(partes.Groups["valor"].Value, partes.Groups["sinal"].Success) : null;
    }

    public bool Corresponde(decimal centavos)
    {
        if (SoCreditos && centavos >= 0) return false;
        var reais = Math.Abs(centavos) / 100m;
        string[] grafias = [reais.ToString("N2", Portugues), reais.ToString("F2", Portugues), reais.ToString("F2", CultureInfo.InvariantCulture)];
        return grafias.Any(grafia => grafia.StartsWith(Digitado, StringComparison.Ordinal));
    }
}

/// <summary>Uma linha da lista com as ocorrências que ela reúne. Sem dia, ela fica em Parcelas.</summary>
internal sealed record LinhaDaRevisao(LancamentoExibido Exibida, IReadOnlyList<Ocorrencia> Itens, DateOnly? Dia)
{
    /// <summary>O valor que a linha mostra, mesmo quando ele fica fora da soma.</summary>
    public decimal Centavos => Exibida.Itens is null ? Itens[0].Cobranca.Centavos : Somar(Itens);

    public bool TemCategoria(CategoriaDaFatura categoria) => Itens.Any(item => Pertence(item, categoria));

    /// <summary>
    /// As ocorrências que atendem à categoria e à busca ao mesmo tempo. O nome da compra agrupada vale para todas
    /// as ocorrências dela. O resultado do grupo só vale em Todos, porque reúne categorias diferentes.
    /// </summary>
    public Ocorrencia[] Correspondentes(CriteriosDaRevisao criterios)
    {
        var elegiveis = Itens.Where(item => criterios.Categoria is not { } categoria || Pertence(item, categoria));
        return [.. criterios.TemBusca && !CorrespondeInteira(criterios)
            ? elegiveis.Where(item => criterios.CorrespondeADescricao(item.Cobranca.Descricao) ||
                (!item.Sugestao && criterios.CorrespondeAoValor(item.Cobranca.Centavos)))
            : elegiveis];
    }

    /// <summary>O que foi encontrado está nos detalhes do grupo, e não na linha que o resume.</summary>
    public bool EncontradaNosDetalhes(CriteriosDaRevisao criterios) => Exibida.Itens is not null &&
        (criterios.Categoria is not null || (criterios.TemBusca && !CorrespondeInteira(criterios)));

    private bool CorrespondeInteira(CriteriosDaRevisao criterios) =>
        criterios.CorrespondeADescricao(Exibida.Descricao) || (criterios.Categoria is null && Exibida.Itens is not null &&
            criterios.CorrespondeAoValor(Somar(Itens)));

    /// <summary>Soma só o que está na fatura. Sugestões e ajustes em conferência ficam fora.</summary>
    public static decimal Somar(IEnumerable<Ocorrencia> itens) =>
        itens.Where(Contabilizada).Sum(item => (decimal)item.Cobranca.Centavos);

    private static bool Pertence(Ocorrencia item, CategoriaDaFatura categoria) =>
        Contabilizada(item) && CategoriaDaFatura.De(item) == categoria;

    private static bool Contabilizada(Ocorrencia item) => !item.Sugestao && item.MotivoPendente is null;
}

/// <summary>Um cartão da fatura integral, com todas as linhas, antes de aplicar a busca e a categoria.</summary>
internal sealed record CartaoDaRevisao(CartaoExibido Exibido, IReadOnlyList<LinhaDaRevisao> Linhas)
{
    /// <summary>O subtotal integral. Fica nulo quando o banco não entregou o valor.</summary>
    public decimal? Centavos => Exibido.Subtotal is null ? null : Linhas.Sum(linha => LinhaDaRevisao.Somar(linha.Itens));

    public bool Vazio => Linhas.Count == 0 && Exibido.Subtotal is not null;
}

/// <summary>Escolhe as linhas visíveis. Os valores integrais dos cartões passam sem alteração.</summary>
internal static class RevisaoDaFatura
{
    public static (RevisaoExibida Revisao, CartaoExibido[] Cartoes, BancoDaLista[] Bancos) Projetar(
        IReadOnlyList<CartaoDaRevisao> cartoes, CriteriosDaRevisao criterios, Func<decimal, ValorExibido> dinheiro)
    {
        var linhas = cartoes.SelectMany(cartao => cartao.Linhas).ToArray();
        var visiveis = 0;
        var subtotal = 0m;
        var projetados = new List<(CartaoExibido Cartao, decimal Visivel)>(cartoes.Count);
        foreach (var cartao in cartoes)
        {
            var encontradas = cartao.Linhas.Select(linha => (Linha: linha, Itens: linha.Correspondentes(criterios)))
                .Where(item => item.Itens.Length > 0).ToArray();
            if (criterios.Ativos && encontradas.Length == 0) continue;

            var valores = encontradas.Select(item => (item.Linha, Visivel: LinhaDaRevisao.Somar(item.Itens))).ToArray();
            var subtotalDoCartao = valores.Sum(item => item.Visivel);
            visiveis += encontradas.Length;
            subtotal += subtotalDoCartao;
            projetados.Add((cartao.Exibido with
            {
                Lancamentos = [.. encontradas.Select(item => item.Linha.Exibida with
                    { AbertoPelaBusca = item.Linha.EncontradaNosDetalhes(criterios) })],
                Partes = ListaPorBanco.Separar(valores, dinheiro),
                QuantidadeTotal = cartao.Linhas.Count,
                QuantidadeVisivel = encontradas.Length,
                SubtotalVisivel = cartao.Exibido.Subtotal is null ? null : dinheiro(subtotalDoCartao),
            }, subtotalDoCartao));
        }

        var categorias = CategoriaDaFatura.Todas.Select(categoria =>
            new ContagemDaCategoria(categoria.Chave, categoria.Nome, linhas.Count(linha => linha.TemCategoria(categoria))));
        return (new(linhas.Length, visiveis, [.. categorias], dinheiro(subtotal)),
            [.. projetados.Select(item => item.Cartao)], ListaPorBanco.Agrupar(cartoes, projetados, dinheiro));
    }
}
