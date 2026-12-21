using System.Text;

namespace Finny.Domain;

/// <summary>Quem responde pelo valor de um lançamento. É independente de quem tem acesso ao Finny.</summary>
public sealed record Responsavel(Guid Id, string Nome)
{
    private const int TamanhoMaximo = 60;

    /// <summary>Existe em toda conta sem cadastro. Recebe o que não foi atribuído a outra pessoa.</summary>
    public static readonly Responsavel Voce = new(Guid.Empty, "Você");

    /// <summary>Nomes com a mesma chave indicam o mesmo responsável.</summary>
    public static string Chave(string nome) => Aparar(nome).ToUpperInvariant();

    /// <summary>A grafia guardada no cadastro, com os acentos e as maiúsculas de quem digitou.</summary>
    public static string Aparar(string nome) => nome.Normalize(NormalizationForm.FormC).Trim();

    /// <summary>O motivo para recusar o nome ou nulo quando ele é válido.</summary>
    public static string? RecusarNome(string nome) =>
        nome.Any(char.IsControl) ? "Use só letras, números e sinais no nome."
        : Aparar(nome).Length == 0 ? "Digite um nome."
        : Aparar(nome).Length > TamanhoMaximo ? $"Use até {TamanhoMaximo} caracteres."
        : Chave(nome) == Chave(Voce.Nome) ? "Você já está na lista. Digite outro nome."
        : null;
}
