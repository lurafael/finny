using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>A resposta da pessoa sobre uma compra que o banco enviou sem vencimento. Vale só para o vencimento perguntado.</summary>
public sealed record RespostaDoVencimento(string Mes, bool DaFatura);

/// <summary><c>DaFatura</c> nulo desfaz a resposta. <c>Vencimento</c> é o que a tela mostrava, no formato 2027-01.</summary>
public sealed record EscolhaDoVencimento(
    [property: JsonRequired] string Vencimento, [property: JsonRequired] bool? DaFatura);

/// <summary>Uma compra fora do total, à espera de resposta ou já marcada como de outra fatura.</summary>
public sealed record CompraSemVencimento(
    Guid Id, string Descricao, string Data, string Cartao, string? Parcela, ValorExibido Valor, bool OutraFatura);

/// <summary>
/// O banco pode enviar uma compra sem dizer em qual fatura ela entra. Ela fica fora do total até a pessoa responder.
/// Quando o banco informa o vencimento, vale o do banco.
/// </summary>
public static class ComprasSemVencimento
{
    public const string Motivo = "vencimento";

    /// <summary>Só uma compra de cartão conhecido aceita resposta. Um estorno poderia descontar em dobro com o ajuste manual.</summary>
    public static bool AceitaResposta(LeituraPersistida leitura, Ocorrencia item, string mes) =>
        item is { Manual: false, Cobranca: { Natureza: Natureza.Compra, Centavos: > 0, Final: not null, FaturaOficial: null } } &&
        (item.MotivoPendente == Motivo || item.Resposta is { DaFatura: true } resposta && resposta.Mes == mes) &&
        leitura.Acompanha(item.Cobranca.Conexao) && !CartoesDoMes.Fechou(leitura, item.Cobranca.Conexao, item.Cobranca.Credito, mes);

    /// <summary>As compras do banco sem vencimento, com as que esperam resposta primeiro. As perguntas só valem para o mês inicial.</summary>
    public static CompraSemVencimento[] Exibir(LeituraPersistida leitura, string? mes, Func<ChaveDoCartao, bool> naVisao) =>
        mes is null || mes != ConsultarFaturas.MesAberto(leitura) ? [] : [.. leitura.Cobrancas
            .Where(item => item.MotivoPendente is not null && AceitaResposta(leitura, item, mes) && naVisao(ChaveDoCartao.De(item.Cobranca)))
            .Select(item => (item.Cobranca, Exibida: Exibir(leitura, item, mes)))
            .OrderBy(item => item.Exibida.OutraFatura).ThenByDescending(item => item.Cobranca.Data).ThenBy(item => item.Exibida.Id)
            .Select(item => item.Exibida)];

    /// <summary>
    /// Um cartão pode não ter fatura em aberto no banco. A compra confirmada abre o cartão no vencimento atual,
    /// sem gravar um ciclo que o banco não informou.
    /// </summary>
    public static LeituraPersistida AbrirCartoesConfirmados(LeituraPersistida leitura)
    {
        if (ConsultarFaturas.MesAberto(leitura) is not { } mes) return leitura;
        var abertos = ConsultarFaturas.CiclosAbertos(leitura).Select(ChaveDoCartao.De).ToHashSet();
        var novos = leitura.Cobrancas.Where(item => item.Resposta is { DaFatura: true } && item.Cobranca.Mes == mes &&
                AceitaResposta(leitura, item, mes) && !abertos.Contains(ChaveDoCartao.De(item.Cobranca)))
            .DistinctBy(item => ChaveDoCartao.De(item.Cobranca)).Select(item => Abrir(leitura, item.Cobranca, mes)).ToArray();
        return novos.Length == 0 ? leitura : leitura with { Ciclos = [.. leitura.Ciclos, .. novos] };
    }

    /// <summary>O cartão que o banco não listou no mês, com o nome e a leitura da conta dele.</summary>
    internal static CicloBancario Abrir(LeituraPersistida leitura, CobrancaBancaria cobranca, string mes)
    {
        var lidoPorCompleto = SerieDeParcelas.TemCoberturaCompleta(leitura, cobranca);
        return new(cobranca.Conexao, cobranca.Credito, NomeDaOrigem(leitura, cobranca), cobranca.Final, cobranca.Bandeira, mes, null,
            UltimaLeituraUtil: leitura.UltimaLeituraUtil, UltimaLeituraConfirmada: lidoPorCompleto ? leitura.UltimaTentativa : null);
    }

    private static CompraSemVencimento Exibir(LeituraPersistida leitura, Ocorrencia item, string mes)
    {
        var cobranca = item.Cobranca;
        return new(item.Id, cobranca.Descricao, (cobranca.DataCompra ?? cobranca.Data).ToString("dd/MM/yyyy", Exibicao.Portugues),
            $"{NomeDoBanco.De(NomeDaOrigem(leitura, cobranca))} · Final {cobranca.Final}",
            cobranca is { Parcela: { } parcela, TotalParcelas: > 1 and { } total } ? $"Parcela {parcela}/{total}" : null,
            Exibicao.Dinheiro(cobranca.Centavos), item.Resposta?.Mes == mes);
    }

    private static string NomeDaOrigem(LeituraPersistida leitura, CobrancaBancaria cobranca) =>
        leitura.Ciclos.FirstOrDefault(ciclo => ciclo.Conexao == cobranca.Conexao && ciclo.Credito == cobranca.Credito)?.Instituicao ??
        leitura.Cobertura.FirstOrDefault(origem => origem.Conexao == cobranca.Conexao && origem.Credito == cobranca.Credito)?.Nome ?? "Pluggy";
}
