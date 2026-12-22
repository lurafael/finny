namespace Finny.Domain;

/// <summary>Identifica o mesmo cartão em qualquer vencimento. Sem final informado, vale o agrupamento da conta de crédito.</summary>
public sealed record ChaveDoCartao
{
    public ChaveDoCartao(string conexao, string credito, string? final) =>
        (Conexao, Credito, Final) = (conexao, credito, final ?? "");

    public string Conexao { get; }
    public string Credito { get; }
    public string Final { get; }

    /// <summary>O identificador opaco que a API expõe.</summary>
    public string Id => $"{Conexao}/{Credito}/{Final}";

    public static ChaveDoCartao De(CicloBancario ciclo) => new(ciclo.Conexao, ciclo.Credito, ciclo.Final);
    public static ChaveDoCartao De(CobrancaBancaria cobranca) => new(cobranca.Conexao, cobranca.Credito, cobranca.Final);
}

/// <summary>Quem costuma pagar o cartão. Nulo indica Sem responsável, que é diferente de Você.</summary>
public sealed record VinculoDoCartao(Guid? ResponsavelId, int Versao)
{
    public static readonly VinculoDoCartao Inicial = new(null, 0);
}
