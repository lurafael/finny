using System.Globalization;
using System.Text.RegularExpressions;
using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// As categorias dos filtros da lista e as dos valores de gasto. Nos filtros, o estorno tem um lugar próprio, para ser encontrado.
/// Nos valores, ele desconta do gasto, em <see cref="DoGasto"/>.
/// </summary>
public sealed record CategoriaDaFatura(string Chave, string Nome)
{
    /// <summary>O valor de consulta que não restringe a categoria.</summary>
    public const string ChaveDeTodos = "todos";

    public static readonly CategoriaDaFatura Parcelados = new("parcelados-e-recorrentes", "Parcelados e recorrentes");
    public static readonly CategoriaDaFatura ComprasDoMes = new("compras-do-mes", "Compras do mês");
    public static readonly CategoriaDaFatura EstornosEEncargos = new("estornos-e-encargos", "Estornos e encargos");
    /// <summary>Só nos valores de gasto, onde o estorno já descontou das outras duas.</summary>
    public static readonly CategoriaDaFatura Encargos = new("encargos", "Encargos");
    /// <summary>Só filtra a lista. O oculto continua na categoria dele e não soma em Totais.</summary>
    public static readonly CategoriaDaFatura Ocultos = new("ocultos", "Ocultos");
    public static readonly IReadOnlyList<CategoriaDaFatura> Todas = [Parcelados, ComprasDoMes, EstornosEEncargos];
    public static readonly IReadOnlyList<CategoriaDaFatura> DosGastos = [Parcelados, ComprasDoMes, Encargos];

    public static CategoriaDaFatura De(Ocorrencia item) =>
        item.Cobranca.Natureza is Natureza.Estorno or Natureza.Encargo ? EstornosEEncargos : DoGasto(item);

    /// <summary>
    /// Onde o valor conta em Totais, nas colunas da pessoa e no limite. O estorno desconta: o parcelado em
    /// <see cref="Parcelados"/> e o à vista em <see cref="ComprasDoMes"/>, porque o banco não diz de qual compra ele é.
    /// </summary>
    public static CategoriaDaFatura DoGasto(Ocorrencia item) =>
        item.Cobranca.Natureza == Natureza.Encargo ? Encargos
            : item.Cobranca.TotalParcelas > 1 || ClassificarCompra.EhRecorrente(item) ? Parcelados : ComprasDoMes;
}

/// <summary>
/// De onde vem o que a lista mostra: dos cartões da visão, do que fica à parte da fatura ou dos dois. Na aba de uma pessoa,
/// <c>pix-e-outros</c> reúne <see cref="PixEOutros"/> e <see cref="OutrosCartoes"/>, e <c>da-pessoa</c> deixa só o que tem parte dela.
/// </summary>
public static class OrigemDaLista
{
    public const string Tudo = "tudo";
    public const string Cartoes = "cartoes";
    public const string PixEOutros = "pix-e-outros";
    public const string DaPessoa = "da-pessoa";
}

/// <summary>O que a ADM procura na lista. Sem busca, categoria nem origem, a lista é integral.</summary>
public sealed class CriteriosDaRevisao
{
    public static readonly CriteriosDaRevisao Nenhum = new(null, null);

    private readonly string origem;

    private readonly string texto;
    private readonly BuscaPorValor? valor;

    public CriteriosDaRevisao(string? busca, CategoriaDaFatura? categoria, string origem = OrigemDaLista.Tudo)
    {
        texto = TextoBancario.Normalizar(busca ?? "");
        valor = BuscaPorValor.Ler(texto);
        Categoria = categoria;
        this.origem = origem;
    }

    public CategoriaDaFatura? Categoria { get; }
    public bool TemBusca => texto.Length > 0;
    /// <summary>A lista mostra só o que cabe à pessoa da aba, com o valor da parte dela.</summary>
    public bool SoDaPessoa => origem == OrigemDaLista.DaPessoa;
    /// <summary>O cartão sem resultado sai da lista. Escolher só <c>cartoes</c> não esconde nenhum.</summary>
    public bool EscondemCartaoSemResultado => TemBusca || Categoria is not null || SoDaPessoa;

    /// <summary>O campo e o motivo da recusa ou nulo quando os parâmetros da consulta existem.</summary>
    public static (string Campo, string Motivo)? Recusar(string? categoria, string? origem, Guid? aba) =>
        !string.IsNullOrEmpty(categoria) && categoria != CategoriaDaFatura.ChaveDeTodos && Encontrar(categoria) is null
            ? ("categoria", "Escolha uma categoria da lista.")
        : !string.IsNullOrEmpty(origem) && origem is not (OrigemDaLista.Tudo or OrigemDaLista.Cartoes or OrigemDaLista.PixEOutros or OrigemDaLista.DaPessoa)
            ? ("origem", "Escolha Tudo, Cartões ou Pix e outros.")
        : origem == OrigemDaLista.DaPessoa && aba is null
            ? ("origem", "Abra a aba de uma pessoa para ver só os lançamentos dela.")
        : null;

    /// <summary>Lê parâmetros que <see cref="Recusar"/> aceitou.</summary>
    public static CriteriosDaRevisao Ler(string? busca, string? categoria, string? origem) =>
        new(busca, Encontrar(categoria), string.IsNullOrEmpty(origem) ? OrigemDaLista.Tudo : origem);

    private static CategoriaDaFatura? Encontrar(string? categoria) =>
        CategoriaDaFatura.Todas.Append(CategoriaDaFatura.Ocultos).FirstOrDefault(item => item.Chave == categoria);

    /// <summary>A origem escolhida inclui os cartões da visão ou, com <paramref name="foraDaFatura"/>, o que fica à parte da fatura dela.</summary>
    public bool Mostra(bool foraDaFatura) => origem is OrigemDaLista.Tudo or OrigemDaLista.DaPessoa || (origem == OrigemDaLista.PixEOutros) == foraDaFatura;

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
    /// <summary>Só nas linhas de <see cref="OutrosCartoes"/>: quanto de cada ocorrência cabe à pessoa da aba.</summary>
    public Func<Ocorrencia, decimal>? ParteDaPessoa { get; init; }

    /// <summary>Na aba de uma pessoa, quanto da ocorrência cabe a ela. Fica nulo quando ela não tem parte. Só vale com <see cref="CriteriosDaRevisao.SoDaPessoa"/>.</summary>
    public Func<Ocorrencia, decimal?> ParteNaAba { get; init; } = _ => null;

    /// <summary>O valor que a linha mostra, mesmo quando ele fica fora da soma.</summary>
    public decimal Centavos => ParteDaPessoa is { } parte ? Itens.Sum(parte) : Exibida.Itens is null || Exibida.OcultaDoTotal
        ? Itens.Where(item => !item.Sugestao).Sum(item => (decimal)item.Cobranca.Centavos) : Somar(Itens);

    public bool TemCategoria(CategoriaDaFatura categoria) => Itens.Any(item => Pertence(item, categoria));

    /// <summary>
    /// As ocorrências que atendem à origem, à categoria e à busca ao mesmo tempo. O nome da compra agrupada vale para todas
    /// as ocorrências dela. O resultado do grupo só vale em Todos, porque reúne categorias diferentes.
    /// No filtro da pessoa, o estorno sugerido não traz a compra, porque ainda não é de ninguém.
    /// </summary>
    public Ocorrencia[] Correspondentes(CriteriosDaRevisao criterios)
    {
        if (!criterios.Mostra(ParteDaPessoa is not null || Itens[0].ForaDoCartao)) return [];
        if (ParteDaPessoa is not null) return CorrespondeSemDetalhes(criterios) ? [.. Itens] : [];
        var elegiveis = Itens.Where(item => (criterios.Categoria is not { } categoria || Pertence(item, categoria)) &&
            (!criterios.SoDaPessoa || (!item.Sugestao && ParteNaAba(item) is not null)));
        return [.. criterios.TemBusca && !CorrespondeInteira(criterios)
            ? elegiveis.Where(item => criterios.CorrespondeADescricao(item.Cobranca.Descricao) ||
                (!item.Sugestao && (criterios.CorrespondeAoValor(item.Cobranca.Centavos) ||
                    (criterios.SoDaPessoa && ParteNaAba(item) is { } parte && criterios.CorrespondeAoValor(parte)))))
            : elegiveis];
    }

    /// <summary>A linha como a lista a mostra. No filtro da pessoa, a parte dela acompanha o valor inteiro, que a edição usa.</summary>
    public LancamentoExibido Exibir(CriteriosDaRevisao criterios) => (criterios.SoDaPessoa ? Exibida with
    {
        ParteDaPessoa = Exibicao.Dinheiro(ParteMostrada),
        Itens = Exibida.Itens is null ? null : [.. Exibida.Itens.Zip(Itens, (exibido, item) =>
            exibido with { ParteDaPessoa = ParteNaAba(item) is { } parte ? Exibicao.Dinheiro(parte) : null })],
    } : Exibida) with { AbertoPelaBusca = EncontradaNosDetalhes(criterios) };

    /// <summary>A parte da pessoa na linha inteira. O oculto mostra o valor dele, mas o grupo só conta o que está no total.</summary>
    private decimal ParteMostrada => Itens.Where(item => Exibida.Itens is null || (Contabilizada(item) && (Exibida.OcultaDoTotal || !item.OcultaDoTotal)))
        .Sum(item => ParteNaAba(item) ?? 0);

    /// <summary>Quanto as ocorrências encontradas somam nos subtotais visíveis.</summary>
    public decimal SomarVisivel(IEnumerable<Ocorrencia> encontradas, CriteriosDaRevisao criterios) => criterios.SoDaPessoa
        ? encontradas.Where(item => Contabilizada(item) && !item.OcultaDoTotal).Sum(item => ParteNaAba(item) ?? 0) : Somar(encontradas);

    /// <summary>Quanto as ocorrências ocultas tiram do total, na mesma medida que a lista mostra.</summary>
    public decimal SomarOcultas(CriteriosDaRevisao criterios) => Itens.Where(item => item.OcultaDoTotal)
        .Sum(item => criterios.SoDaPessoa ? ParteNaAba(item) ?? 0 : item.Cobranca.Centavos);

    /// <summary>A linha de outro cartão não abre os detalhes. A busca olha só o que ela mostra: o nome, a parte e o valor da compra.</summary>
    private bool CorrespondeSemDetalhes(CriteriosDaRevisao criterios) =>
        (criterios.Categoria is not { } categoria || TemCategoria(categoria)) &&
        (!criterios.TemBusca || criterios.CorrespondeADescricao(Exibida.Descricao) ||
            criterios.CorrespondeAoValor(Centavos) || criterios.CorrespondeAoValor(Somar(Itens)));

    /// <summary>O que foi encontrado está nos detalhes do grupo, e não na linha que o resume.</summary>
    public bool EncontradaNosDetalhes(CriteriosDaRevisao criterios) => Exibida.Itens is not null &&
        (SeparaOGrupo(criterios) || (criterios.TemBusca && !CorrespondeInteira(criterios)));

    private bool CorrespondeInteira(CriteriosDaRevisao criterios) =>
        criterios.CorrespondeADescricao(Exibida.Descricao) || (!SeparaOGrupo(criterios) && Exibida.Itens is not null &&
            (criterios.CorrespondeAoValor(Itens.Where(Contabilizada).Sum(item => (decimal)item.Cobranca.Centavos)) ||
                (criterios.SoDaPessoa && criterios.CorrespondeAoValor(ParteMostrada))));

    /// <summary>A categoria mostra uma parte da compra agrupada. Em Ocultos ela aparece inteira, porque é ocultada inteira.</summary>
    private static bool SeparaOGrupo(CriteriosDaRevisao criterios) =>
        criterios.Categoria is { } categoria && categoria != CategoriaDaFatura.Ocultos;

    /// <summary>Soma só o que está na fatura. Sugestões e ajustes em conferência ficam fora.</summary>
    public static decimal Somar(IEnumerable<Ocorrencia> itens) =>
        itens.Where(Contabilizada).Sum(item => (decimal)item.CentavosNoTotal);

    private static bool Pertence(Ocorrencia item, CategoriaDaFatura categoria) =>
        categoria == CategoriaDaFatura.Ocultos ? item.OcultaDoTotal : Contabilizada(item) && CategoriaDaFatura.De(item) == categoria;

    private static bool Contabilizada(Ocorrencia item) => !item.Sugestao && item.MotivoPendente is null;
}

/// <summary>Um cartão da fatura integral, com todas as linhas, antes de aplicar a busca e a categoria.</summary>
internal sealed record CartaoDaRevisao(CartaoExibido Exibido, IReadOnlyList<LinhaDaRevisao> Linhas)
{
    /// <summary>O subtotal integral. Fica nulo quando o banco não entregou o valor.</summary>
    public decimal? Centavos => Exibido.Subtotal is null ? null : Linhas.Sum(linha => LinhaDaRevisao.Somar(linha.Itens));

    public bool Vazio => Linhas.Count == 0 && Exibido.Subtotal is not null;
}

/// <summary>
/// Escolhe as linhas visíveis dos cartões. Os valores integrais passam sem alteração. As contagens incluem o que fica à
/// parte da fatura, e o subtotal é só dela.
/// </summary>
internal static class RevisaoDaFatura
{
    public static (RevisaoExibida Revisao, CartaoExibido[] Cartoes, BancoDaLista[] Bancos) Projetar(
        IReadOnlyList<CartaoDaRevisao> cartoes, IReadOnlyList<LinhaDaRevisao> foraDaFatura, CriteriosDaRevisao criterios, Func<decimal, ValorExibido> dinheiro)
    {
        var linhas = cartoes.SelectMany(cartao => cartao.Linhas).Concat(foraDaFatura).ToArray();
        var visiveis = foraDaFatura.Count(linha => linha.Correspondentes(criterios).Length > 0);
        var subtotal = 0m;
        var projetados = new List<(CartaoExibido Cartao, decimal Visivel)>(cartoes.Count);
        foreach (var cartao in cartoes)
        {
            var encontradas = cartao.Linhas.Select(linha => (Linha: linha, Itens: linha.Correspondentes(criterios)))
                .Where(item => item.Itens.Length > 0).ToArray();
            if (!criterios.Mostra(foraDaFatura: false) || (criterios.EscondemCartaoSemResultado && encontradas.Length == 0)) continue;

            var valores = encontradas.Select(item => (item.Linha, Visivel: item.Linha.SomarVisivel(item.Itens, criterios))).ToArray();
            var subtotalDoCartao = valores.Sum(item => item.Visivel);
            visiveis += encontradas.Length;
            subtotal += subtotalDoCartao;
            projetados.Add((cartao.Exibido with
            {
                Lancamentos = [.. encontradas.Select(item => item.Linha.Exibir(criterios))],
                Partes = ListaPorBanco.Separar(valores, dinheiro),
                QuantidadeTotal = cartao.Linhas.Count,
                QuantidadeVisivel = encontradas.Length,
                SubtotalVisivel = cartao.Exibido.Subtotal is null ? null : dinheiro(subtotalDoCartao),
            }, subtotalDoCartao));
        }

        var categorias = CategoriaDaFatura.Todas.Select(categoria =>
            new ContagemDaCategoria(categoria.Chave, categoria.Nome, linhas.Count(linha => linha.TemCategoria(categoria))));
        // O filtro Ocultos só existe enquanto há algum.
        if (linhas.Count(linha => linha.TemCategoria(CategoriaDaFatura.Ocultos)) is > 0 and var quantos)
            categorias = categorias.Append(new(CategoriaDaFatura.Ocultos.Chave, CategoriaDaFatura.Ocultos.Nome, quantos));
        // A compra com estorno é ocultada e devolvida inteira, mesmo quando a busca encontra só uma parte dela, e conta como um lançamento.
        var ocultos = linhas.Where(linha => linha.Correspondentes(criterios).Length > 0)
            .Where(linha => linha.Itens.Any(item => item.OcultaDoTotal)).ToArray();
        var foraDoTotal = ocultos.Length == 0 ? null : new ForaDoTotal(ocultos.Length,
            dinheiro(ocultos.Sum(linha => linha.SomarOcultas(criterios))));
        return (new(linhas.Length, visiveis, [.. categorias], dinheiro(subtotal), foraDoTotal),
            [.. projetados.Select(item => item.Cartao)], ListaPorBanco.Agrupar(cartoes, projetados, dinheiro));
    }
}
