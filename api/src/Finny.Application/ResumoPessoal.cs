using Finny.Domain;

namespace Finny.Application;

/// <summary>As pessoas que não couberam nas colunas, com a soma delas.</summary>
public sealed record RestanteDaDistribuicao(int Quantidade, ValorExibido Valor, IReadOnlyList<ParteExibida> Pessoas);
/// <summary>
/// Quanto cabe à pessoa em uma categoria. O valor é nulo quando a leitura não permite afirmar que é zero. <c>Limite</c> fica
/// nulo quando a categoria não tem limite, o valor é desconhecido ou só alguns cartões estão marcados.
/// </summary>
public sealed record GastoDaPessoa(string Nome, ValorExibido? Valor, UsoDoLimite? Limite = null);
/// <summary>
/// O que a aba de uma pessoa mostra no lugar da tabela Totais. <c>Distribuicao</c> fica vazia quando menos de duas
/// pessoas têm saldo, e <c>Restante</c> só existe quando elas não cabem nas colunas. <c>Total</c> soma a fatura dos cartões da
/// pessoa com <see cref="OutrosCartoes"/> e Pix. Com só alguns cartões marcados, ele fica apenas com eles.
/// </summary>
public sealed record ResumoPessoal(
    IReadOnlyList<ParteExibida> Distribuicao, RestanteDaDistribuicao? Restante, IReadOnlyList<GastoDaPessoa> Gastos,
    ValorExibido? Total)
{
    private const int Colunas = 4;
    private static readonly CategoriaDaFatura[] CategoriasDaFaixa = [CategoriaDaFatura.Parcelados, CategoriaDaFatura.ComprasDoMes];

    /// <summary>Resume as ocorrências dos cartões selecionados. A busca e a categoria da lista não entram aqui.</summary>
    /// <param name="foraDosCartoes">O que a pessoa tem em outros cartões e Pix, em centavos, para somar ao total e à parte dela.</param>
    /// <param name="limites">Nulo quando a pessoa não tem limite ou quando só alguns cartões estão marcados.</param>
    /// <param name="emOutrosCartoes">As linhas da pessoa em cartões que não são dela. Só entram na conta do limite.</param>
    internal static ResumoPessoal Projetar(
        Responsavel pessoa, IReadOnlyList<Ocorrencia> recorte, DistribuicaoPorResponsavel distribuicao, bool leituraCompleta,
        bool temTotal, decimal foraDosCartoes, LimitesDoResponsavel? limites, IReadOnlyList<LinhaDaRevisao> emOutrosCartoes)
    {
        var partes = recorte.SelectMany(distribuicao.PartesNoTotal, (item, parte) =>
            (Categoria: CategoriaDaFatura.De(item), parte.Responsavel, Centavos: (decimal)parte.Centavos)).ToArray();

        var saldos = partes.Select(parte => (parte.Responsavel, parte.Centavos)).Append((Responsavel: pessoa, Centavos: foraDosCartoes))
            .ToLookup(parte => parte.Responsavel, parte => parte.Centavos);
        // A ordenação é estável, então o empate mantém a ordem de Totais.
        var pessoas = ConsultarFaturas.Ordenar(saldos.Select(saldo => saldo.Key))
            .Select(responsavel => (Responsavel: responsavel, Centavos: saldos[responsavel].Sum()))
            .Where(saldo => saldo.Centavos != 0)
            .OrderByDescending(saldo => saldo.Responsavel == pessoa).ThenByDescending(saldo => saldo.Centavos).ToArray();
        if (pessoas.Length < 2) pessoas = [];
        var diretas = pessoas.Length <= Colunas ? pessoas.Length : Colunas - 1;
        var restantes = pessoas[diretas..];

        var gastos = CategoriasDaFaixa.Select(categoria =>
        {
            var valores = partes.Where(parte => parte.Categoria == categoria && parte.Responsavel == pessoa)
                .Select(parte => parte.Centavos).ToArray();
            var conhecido = valores.Length > 0 || leituraCompleta;
            return new GastoDaPessoa(categoria.Nome, conhecido ? Exibicao.Dinheiro(valores.Sum()) : null,
                conhecido && limites?.De(categoria) is { } limite ? Comparar(categoria, limite) : null);
        });

        return new([.. pessoas[..diretas].Select(Exibir)],
            restantes.Length == 0 ? null : new(restantes.Length, Exibicao.Dinheiro(restantes.Sum(saldo => saldo.Centavos)), [.. restantes.Select(Exibir)]),
            [.. gastos], temTotal ? Exibicao.Dinheiro(partes.Sum(parte => parte.Centavos) + foraDosCartoes) : null);

        UsoDoLimite Comparar(CategoriaDaFatura categoria, long limite)
        {
            return UsoDoLimite.Comparar(limite, NosDela(Natureza.Compra), NosOutros(Natureza.Compra), NosDela(Natureza.Estorno) + NosOutros(Natureza.Estorno));

            bool Conta(Ocorrencia item, Natureza natureza) => item.Cobranca.Natureza == natureza && CategoriaNoLimite(item, distribuicao) == categoria;
            decimal NosDela(Natureza natureza) => recorte.Where(item => Conta(item, natureza)).SelectMany(distribuicao.PartesNoTotal)
                .Where(parte => parte.Responsavel == pessoa).Sum(parte => (decimal)parte.Centavos);
            decimal NosOutros(Natureza natureza) => emOutrosCartoes.Sum(linha =>
                linha.Itens.Where(item => Conta(item, natureza)).Sum(linha.ParteDaPessoa!));
        }
    }

    /// <summary>
    /// A categoria em que a ocorrência conta no limite. O estorno devolve o valor à categoria da compra dele, também
    /// quando a parcela dele foi cobrada em outra fatura. Nulo quando ela
    /// não conta: um encargo, um estorno sem compra conhecida ou o estorno de uma compra oculta do total.
    /// </summary>
    private static CategoriaDaFatura? CategoriaNoLimite(Ocorrencia item, DistribuicaoPorResponsavel distribuicao) =>
        item.Cobranca.Natureza switch
        {
            Natureza.Compra => CategoriaDaFatura.De(item),
            Natureza.Estorno when distribuicao.CompraDoEstorno(item) is { OcultaDoTotal: false } compra => CategoriaDaFatura.De(compra),
            _ => null,
        };

    private static ParteExibida Exibir((Responsavel Responsavel, decimal Centavos) saldo) =>
        new(saldo.Responsavel.Id, saldo.Responsavel.Nome, Exibicao.Dinheiro(saldo.Centavos));
}
