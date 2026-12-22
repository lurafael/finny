namespace Finny.Domain;

/// <summary>Duas partes positivas, em centavos, de uma mesma compra.</summary>
public sealed record Divisao(
    Guid PrimeiroResponsavelId, Guid SegundoResponsavelId, long PrimeiraParteCentavos, long SegundaParteCentavos)
{
    /// <summary>
    /// Reparte um crédito da compra na proporção das partes. O empate do arredondamento fica com a primeira, e a
    /// segunda recebe o saldo, por isso a soma é sempre o crédito inteiro.
    /// </summary>
    public (long Primeira, long Segunda) Ratear(long credito)
    {
        var total = (decimal)PrimeiraParteCentavos + SegundaParteCentavos;
        var primeira = (long)Math.Round(credito * (decimal)PrimeiraParteCentavos / total, MidpointRounding.AwayFromZero);
        return (primeira, credito - primeira);
    }

    /// <summary>A mesma proporção em outro valor. Nulo quando ele não comporta duas partes positivas.</summary>
    public Divisao? ParaValor(long centavos)
    {
        if (centavos < 2) return null;
        var primeira = Math.Clamp(Ratear(centavos).Primeira, 1, centavos - 1);
        return this with { PrimeiraParteCentavos = primeira, SegundaParteCentavos = centavos - primeira };
    }
}
