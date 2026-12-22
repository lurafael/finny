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

public sealed record CobrancaBancaria(
    string Conexao, string Credito, string Referencia, string? IdentificadorInstituicao,
    string? Final, string? Bandeira, string Descricao, DateOnly Data, long Centavos, Natureza Natureza,
    string? Mes, string? FaturaOficial, int? Parcela, int? TotalParcelas, string? DescricaoOrigem,
    DateOnly? DataCompra = null);

public sealed record CoberturaBancaria(
    string Conexao, string? Credito, string Nome, bool Completa, string? Motivo);

public sealed record LeituraBancaria(
    IReadOnlyList<CicloBancario> Ciclos, IReadOnlyList<CobrancaBancaria> Cobrancas,
    IReadOnlyList<CoberturaBancaria> Cobertura);
