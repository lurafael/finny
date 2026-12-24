using Finny.Domain;

namespace Finny.Application;

/// <summary>O banco já fechou a fatura. <c>Data</c>, como <c>30/12</c>, fica nula quando ele não informa o dia.</summary>
public sealed record FechamentoExibido(string? Data);

/// <summary>Um cartão em um mês. <c>Fechada</c> fica nula enquanto a fatura dele está aberta.</summary>
internal sealed record CartaoDoMes(CicloBancario Ciclo, FechamentoDoCartao? Fechada);
internal sealed record FechamentoDoCartao(DateOnly? Data)
{
    public FechamentoExibido Exibir() => new(Data?.ToString("dd/MM", Exibicao.Portugues));
}

/// <summary>
/// Reúne os cartões de um mês, com a fatura aberta ou fechada. Um banco que fechou continua no mês e no total até a ADM pagar.
/// </summary>
internal static class CartoesDoMes
{
    /// <summary>Os cartões na ordem do filtro e de Configurações.</summary>
    public static CartaoDoMes[] De(LeituraPersistida leitura, string? mes)
    {
        if (mes is null) return [];
        var salvos = leitura.Ciclos.Where(ciclo => ciclo.Mes == mes && leitura.Acompanha(ciclo.Conexao)).ToArray();
        var ciclos = ConsultarFaturas.OrdenarCiclos(salvos.Concat(SemCiclo(leitura, mes, salvos)));
        return [.. ciclos.Select(ciclo => new CartaoDoMes(ciclo, Fechamento(leitura, ciclo)))];
    }

    /// <summary>O banco fechou a fatura da conta naquele mês, ou uma posterior.</summary>
    public static bool Fechou(LeituraPersistida leitura, string conexao, string credito, string mes) =>
        leitura.Faturas.Fechou((conexao, credito), mes) ||
        leitura.Ciclos.Any(ciclo => !ciclo.Aberto && (ciclo.Conexao, ciclo.Credito, ciclo.Mes) == (conexao, credito, mes));

    /// <summary>A cobrança soma na fatura do mês. O pagamento da fatura e o que espera conciliação ficam fora.</summary>
    public static bool Conta(Ocorrencia item, string? mes) => mes is not null && item.MotivoPendente is null &&
        item.Cobranca.Mes == mes && item.Cobranca.Natureza != Natureza.Pagamento;

    /// <summary>
    /// O cartão que só tem cobrança na fatura fechada e o que a ADM pôs no mês com <b>É desta fatura</b> não têm ciclo do banco.
    /// </summary>
    private static IEnumerable<CicloBancario> SemCiclo(LeituraPersistida leitura, string mes, CicloBancario[] salvos)
    {
        var comCiclo = salvos.Select(ChaveDoCartao.De).ToHashSet();
        return leitura.Cobrancas.Where(item => Conta(item, mes) && leitura.Acompanha(item.Cobranca.Conexao) &&
                !comCiclo.Contains(ChaveDoCartao.De(item.Cobranca)) &&
                (item.Resposta is { DaFatura: true } || Fechou(leitura, item.Cobranca.Conexao, item.Cobranca.Credito, mes)))
            .DistinctBy(item => ChaveDoCartao.De(item.Cobranca))
            .Select(item => ComprasSemVencimento.Abrir(leitura, item.Cobranca, mes) with
                { Vencimento = FaturaDoMes(leitura, item.Cobranca.Conexao, item.Cobranca.Credito, mes)?.Vencimento });
    }

    private static FechamentoDoCartao? Fechamento(LeituraPersistida leitura, CicloBancario ciclo) =>
        Fechou(leitura, ciclo.Conexao, ciclo.Credito, ciclo.Mes)
            ? new(FaturaDoMes(leitura, ciclo.Conexao, ciclo.Credito, ciclo.Mes)?.Fechamento) : null;

    private static FaturaFechada? FaturaDoMes(LeituraPersistida leitura, string conexao, string credito, string mes) =>
        leitura.Faturas.DaConta((conexao, credito)).LastOrDefault(fatura => fatura.Mes == mes);
}
