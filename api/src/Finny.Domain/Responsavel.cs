namespace Finny.Domain;

/// <summary>Quem responde pelo valor de um lançamento. É independente de quem tem acesso ao Finny.</summary>
public sealed record Responsavel(Guid Id, string Nome)
{
    /// <summary>Existe em toda conta sem cadastro. Recebe o que não foi atribuído a outra pessoa.</summary>
    public static readonly Responsavel Voce = new(Guid.Empty, "Você");
}
