using Finny.Domain;

namespace Finny.Application;

/// <summary>As pessoas que não couberam nas colunas, com a soma delas.</summary>
public sealed record RestanteDaDistribuicao(int Quantidade, ValorExibido Valor, IReadOnlyList<ParteExibida> Pessoas);
/// <summary>
/// Quanto cabe à pessoa em uma categoria, já com os estornos descontados. O valor é nulo quando a leitura não permite afirmar que é zero. <c>Limite</c> fica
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
            (Categoria: CategoriaDaFatura.DoGasto(item), item.Cobranca.Natureza, parte.Responsavel, Centavos: (decimal)parte.Centavos)).ToArray();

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
            var daPessoa = partes.Where(parte => parte.Categoria == categoria && parte.Responsavel == pessoa).ToArray();
            var conhecido = daPessoa.Length > 0 || leituraCompleta;
            return new GastoDaPessoa(categoria.Nome, conhecido ? Exibicao.Dinheiro(daPessoa.Sum(parte => parte.Centavos)) : null,
                conhecido && limites?.De(categoria) is { } limite ? UsoDoLimite.Comparar(limite,
                    daPessoa.Where(parte => parte.Natureza != Natureza.Estorno).Sum(parte => parte.Centavos),
                    daPessoa.Where(parte => parte.Natureza == Natureza.Estorno).Sum(parte => parte.Centavos),
                    emOutrosCartoes.Sum(linha => linha.Itens.Where(item => CategoriaDaFatura.DoGasto(item) == categoria).Sum(linha.ParteDaPessoa!))) : null);
        });

        return new([.. pessoas[..diretas].Select(Exibir)],
            restantes.Length == 0 ? null : new(restantes.Length, Exibicao.Dinheiro(restantes.Sum(saldo => saldo.Centavos)), [.. restantes.Select(Exibir)]),
            [.. gastos], temTotal ? Exibicao.Dinheiro(partes.Sum(parte => parte.Centavos) + foraDosCartoes) : null);
    }

    private static ParteExibida Exibir((Responsavel Responsavel, decimal Centavos) saldo) =>
        new(saldo.Responsavel.Id, saldo.Responsavel.Nome, Exibicao.Dinheiro(saldo.Centavos));
}
