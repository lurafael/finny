using System.Globalization;

namespace Finny.Application;

/// <summary>Formata em português do Brasil os valores que a API entrega prontos.</summary>
internal static class Exibicao
{
    public static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    public static ValorExibido Dinheiro(decimal centavos)
    {
        var valor = centavos / 100m;
        return new(valor.ToString("F2", CultureInfo.InvariantCulture),
            valor.ToString("C2", Portugues).Replace('\u00a0', ' '));
    }
}
