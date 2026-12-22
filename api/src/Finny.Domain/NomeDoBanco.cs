using System.Globalization;
using System.Text;

namespace Finny.Domain;

/// <summary>O nome curto que a tela mostra. A origem manda "itau", "BANCO INTER" ou "Nu Pagamentos S.A.", e esse texto continua salvo como veio.</summary>
public static class NomeDoBanco
{
    private static readonly Dictionary<string, string> Conhecidos = new()
    {
        ["itau"] = "Itaú", ["inter"] = "Inter", ["nubank"] = "Nubank", ["nu"] = "Nubank", ["santander"] = "Santander", ["c6"] = "C6",
    };

    /// <summary>Reconhece o banco pela primeira palavra, sem contar "Banco". Um banco desconhecido mantém o nome da origem.</summary>
    public static string De(string instituicao)
    {
        var palavras = SemAcentos(instituicao).ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var primeira = palavras.FirstOrDefault(palavra => palavra != "banco");
        return primeira is not null && Conhecidos.TryGetValue(primeira, out var nome) ? nome : instituicao;
    }

    private static string SemAcentos(string texto) => string.Concat(texto.Normalize(NormalizationForm.FormD)
        .Where(letra => CharUnicodeInfo.GetUnicodeCategory(letra) != UnicodeCategory.NonSpacingMark));
}
