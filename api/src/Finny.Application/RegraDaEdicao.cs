using Finny.Domain;

namespace Finny.Application;

/// <summary>O que cada ação propõe para uma parcela e quais ajustes já feitos impedem a edição da série.</summary>
internal sealed class RegraDaEdicao(
    LeituraPersistida leitura, SerieDeParcelas serie, EdicaoDeParcelas edicao, Responsavel? destino)
{
    private readonly EstadoDaParcela ancora = PlanoDeParcelas.Estado(leitura, serie.Ancora.Id);

    /// <summary>A parcela em que a ADM abriu o menu precisa continuar como estava na tela.</summary>
    public string? RecusarAncora()
    {
        var confere = edicao.Acao switch
        {
            EdicaoDeParcelas.Atribuir => ancora.Divisao is null,
            EdicaoDeParcelas.Dividir => ancora.Divisao is null && ancora.ResponsavelId == edicao.PrimeiroResponsavelId,
            EdicaoDeParcelas.EditarDivisao => ancora.Divisao is not null &&
                serie.Ancora.Cobranca.Centavos == edicao.ValorDoLancamentoCentavos,
            _ => ancora.Divisao is not null,
        };
        return confere ? null : $"A parcela {serie.Rotular(serie.Ancora)} mudou. Feche e escolha de novo.";
    }

    /// <summary>O estado proposto ou o motivo que recusa a série inteira.</summary>
    public (EstadoDaParcela? Proposto, string? Recusa) Propor(Ocorrencia item, int versao)
    {
        var centavos = item.Cobranca.Centavos;
        if (edicao.Acao is EdicaoDeParcelas.Dividir or EdicaoDeParcelas.EditarDivisao && centavos < 2)
            return (null, $"A parcela {serie.Rotular(item)} vale menos de R$ 0,02 e não pode ser dividida.");

        var atual = PlanoDeParcelas.Estado(leitura, item.Id);
        var proposto = edicao.Acao switch
        {
            EdicaoDeParcelas.Atribuir => new(destino!.Id, null),
            EdicaoDeParcelas.Dividir => atual with { Divisao = Partes(DividirSerie.Metade(centavos), centavos) },
            EdicaoDeParcelas.EditarDivisao => atual with { Divisao = Partes(DividirSerie.PrimeiraParte(
                edicao.PrimeiraParteCentavos!.Value, edicao.ValorDoLancamentoCentavos!.Value, centavos), centavos) },
            _ => atual with { Divisao = null },
        };
        return atual == proposto || Recusar(item, atual, versao) is not { } recusa ? (proposto, null) : (null, recusa);
    }

    private Divisao Partes(long primeira, long centavos) => new(
        edicao.PrimeiroResponsavelId!.Value, edicao.SegundoResponsavelId!.Value, primeira, centavos - primeira);

    private string? Recusar(Ocorrencia item, EstadoDaParcela atual, int versao)
    {
        var rotulo = serie.Rotular(item);
        if (edicao.Acao is EdicaoDeParcelas.EditarDivisao or EdicaoDeParcelas.DesfazerDivisao)
            return atual.Divisao is null ? $"A parcela {rotulo} não está dividida. Edite uma parcela por vez."
                : DividirSerie.MesmaDivisao(ancora.Divisao!, atual.Divisao) ? null
                : $"A parcela {rotulo} tem uma divisão diferente. Edite uma parcela por vez.";
        if (atual.Divisao is not null)
            return $"A parcela {rotulo} está dividida. Desfaça a divisão antes de editar todas.";
        return versao == 0 || atual.ResponsavelId == ancora.ResponsavelId ? null
            : $"A parcela {rotulo} já foi atribuída a {PlanoDeParcelas.Pessoas(leitura)
                .First(pessoa => pessoa.Id == atual.ResponsavelId).Nome}. Revise essa parcela antes de editar todas.";
    }
}

/// <summary>A divisão de uma parcela na proporção de outra. As frações de centavo ficam com a primeira pessoa.</summary>
public static class DividirSerie
{
    public static long Metade(long centavos) => centavos - centavos / 2;

    /// <summary>Aplica a razão entre a primeira parte e o valor de referência, com pelo menos um centavo para cada pessoa.</summary>
    public static long PrimeiraParte(long primeira, long referencia, long centavos) =>
        (long)Int128.Clamp(((Int128)primeira * centavos + referencia - 1) / referencia, 1, centavos - 1);

    /// <summary>
    /// As mesmas pessoas, na mesma ordem, com partes que podem vir de uma só proporção. Comparar as proporções
    /// possíveis, e não as partes, aceita a diferença de um centavo que o arredondamento cria entre valores.
    /// </summary>
    public static bool MesmaDivisao(Divisao uma, Divisao outra) =>
        uma.PrimeiroResponsavelId == outra.PrimeiroResponsavelId && uma.SegundoResponsavelId == outra.SegundoResponsavelId &&
        ComecaAntes(uma, outra) && ComecaAntes(outra, uma);

    /// <summary>
    /// Uma parte p de um valor v resulta das proporções maiores que (p - 1) / v e de até p / v. Com um centavo
    /// reservado à segunda pessoa, o limite vai até o valor inteiro.
    /// </summary>
    private static bool ComecaAntes(Divisao uma, Divisao outra)
    {
        var valorDaUma = (Int128)uma.PrimeiraParteCentavos + uma.SegundaParteCentavos;
        var valorDaOutra = (Int128)outra.PrimeiraParteCentavos + outra.SegundaParteCentavos;
        var limite = outra.SegundaParteCentavos == 1 ? valorDaOutra : outra.PrimeiraParteCentavos;
        return (uma.PrimeiraParteCentavos - 1) * valorDaOutra < limite * valorDaUma;
    }
}
