using System.Globalization;
using System.Text;

namespace Finny.Domain;

public static class TextoBancario
{
    public static string Normalizar(string texto)
    {
        var semAcentos = string.Concat(texto.Normalize(NormalizationForm.FormD)
            .Where(letra => CharUnicodeInfo.GetUnicodeCategory(letra) != UnicodeCategory.NonSpacingMark));
        return string.Join(' ', semAcentos.ToUpperInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
