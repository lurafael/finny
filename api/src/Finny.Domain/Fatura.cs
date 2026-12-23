namespace Finny.Domain;

public readonly record struct ContaId(Guid Valor);

public enum Natureza { Compra, Encargo, Estorno, Pagamento }

public sealed record CicloBancario(
    string Conexao, string Credito, string Instituicao, string? Final, string? Bandeira, string Mes,
    DateOnly? Vencimento, bool Aberto = true, bool DadosConfirmados = false,
    DateTimeOffset? UltimaLeituraUtil = null, DateTimeOffset? UltimaLeituraConfirmada = null)
{
    /// <summary>O nome do banco para exibir, agrupar e ordenar.</summary>
    public string Banco => NomeDoBanco.De(Instituicao);
}

/// <summary>
/// A origem entrega <c>Lancamento</c>, o dia em que o banco lançou a cobrança na fatura, e <c>MesPrevisto</c>, a previsão
/// dele. O <c>Mes</c> é decidido depois, com todas as cobranças da conta. <c>HoraCompra</c> separa compras iguais do mesmo dia.
/// </summary>
public sealed record CobrancaBancaria(
    string Conexao, string Credito, string Referencia, string? IdentificadorInstituicao,
    string? Final, string? Bandeira, string Descricao, DateOnly Data, long Centavos, Natureza Natureza,
    string? Mes, string? FaturaOficial, int? Parcela, int? TotalParcelas, string? DescricaoOrigem,
    DateOnly? DataCompra = null, DateOnly? Lancamento = null, string? MesPrevisto = null, TimeOnly? HoraCompra = null);

/// <summary>Uma fatura que o banco já fechou. Ela é da conta de crédito, com todos os cartões.</summary>
public sealed record FaturaFechada(
    string Conexao, string Credito, string Referencia, DateOnly Vencimento, DateOnly? Fechamento, long? TotalCentavos)
{
    public string Mes => Vencimento.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
}

public sealed record CartaoDaConta(string? Final, string? Bandeira);

/// <summary>Uma conta de crédito com os cartões que o banco informou. O vencimento é o da fatura atual.</summary>
public sealed record ContaDeCredito(
    string Conexao, string Credito, string Instituicao, DateOnly? Vencimento, IReadOnlyList<CartaoDaConta> Cartoes);

public sealed record CoberturaBancaria(
    string Conexao, string? Credito, string Nome, bool Completa, string? Motivo);

public sealed record LeituraBancaria(
    IReadOnlyList<CicloBancario> Ciclos, IReadOnlyList<CobrancaBancaria> Cobrancas,
    IReadOnlyList<CoberturaBancaria> Cobertura)
{
    public IReadOnlyList<FaturaFechada> Faturas { get; init; } = [];
    public IReadOnlyList<ContaDeCredito> Contas { get; init; } = [];
}
