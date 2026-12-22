using System.Globalization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>As faturas que o banco já fechou em cada conta de crédito.</summary>
public sealed class FaturasDoBanco(IEnumerable<FaturaFechada> faturas)
{
    private readonly ILookup<(string Conexao, string Credito), FaturaFechada> porConta =
        faturas.OrderBy(item => item.Vencimento).ToLookup(item => (item.Conexao, item.Credito));

    public IEnumerable<FaturaFechada> DaConta((string Conexao, string Credito) conta) => porConta[conta];

    /// <summary>O mês da última fatura do banco na conta e todos os anteriores estão fechados.</summary>
    public bool Fechou((string Conexao, string Credito) conta, string mes) =>
        porConta[conta].LastOrDefault() is { } ultima && string.CompareOrdinal(mes, ultima.Mes) <= 0;
}

/// <summary>
/// Uma cobrança com o mês que ela já tem salvo, sem a resposta da pessoa. Sem <c>Reavaliar</c>, só a fatura informada pelo
/// banco muda esse mês.
/// </summary>
public sealed record CobrancaADecidir(Guid Id, string? MesSalvo, Ocorrencia Ocorrencia, bool Reavaliar);

/// <summary>
/// Decide em qual fatura cada cobrança entra. A ordem é a fatura informada pelo banco, a resposta da pessoa, a previsão do
/// banco, a sequência das parcelas e o fechamento. Sem nenhum desses dados, a compra fica sem mês e a pessoa responde.
/// </summary>
public static class MesDaFatura
{
    /// <summary>Até onde os fechamentos são estimados. Uma data além disso é um erro da origem.</summary>
    private const int MesesEstimados = 24;

    /// <summary>Recebe todas as cobranças de uma conta de crédito, porque uma parcela depende das anteriores.</summary>
    public static IReadOnlyDictionary<Guid, string?> Decidir(FaturasDoBanco faturas, IReadOnlyList<CobrancaADecidir> cobrancas)
    {
        var decididos = new Dictionary<Guid, string?>();
        if (cobrancas.Count == 0) return decididos;
        var primeira = cobrancas[0].Ocorrencia.Cobranca;
        var conta = (primeira.Conexao, primeira.Credito);
        var fechadas = faturas.DaConta(conta).ToArray();
        var oficiais = fechadas.ToDictionary(item => item.Referencia, item => item.Mes);
        var confiavel = PrevisaoConfiavel(cobrancas, oficiais);
        var anteriores = new ParcelasAnteriores(cobrancas);

        foreach (var item in cobrancas.OrderBy(item => item.Ocorrencia.Cobranca.Parcela))
        {
            var cobranca = item.Ocorrencia.Cobranca;
            var mes = cobranca.FaturaOficial is { } oficial ? (oficiais.TryGetValue(oficial, out var informado) ? informado : item.MesSalvo)
                : !item.Reavaliar ? item.MesSalvo
                : Previsto(cobranca) ?? anteriores.Seguir(cobranca) ?? PeloFechamento(cobranca);
            decididos[item.Id] = mes;
            anteriores.Registrar(item.Ocorrencia, ComResposta(mes, null, item.Ocorrencia.Resposta).Mes);
        }
        return decididos;

        string? Previsto(CobrancaBancaria cobranca) =>
            confiavel && cobranca.MesPrevisto is { } previsto && !faturas.Fechou(conta, previsto) ? previsto : null;

        // Lançada no dia do fechamento, a cobrança já é da fatura seguinte.
        string? PeloFechamento(CobrancaBancaria cobranca)
        {
            if (cobranca.Lancamento is not { } lancamento ||
                fechadas.LastOrDefault(item => item.Fechamento is not null) is not { Fechamento: { } fechamento } ultima)
                return null;
            return Enumerable.Range(1, MesesEstimados).Where(meses => fechamento.AddMonths(meses) > lancamento)
                .Select(meses => Somar(ultima.Mes, meses)).FirstOrDefault(mes => !faturas.Fechou(conta, mes));
        }
    }

    /// <summary>
    /// A resposta vale só para o vencimento dela. <b>É desta fatura</b> põe a compra nele. <b>É de outra</b> a tira dele e
    /// aceita qualquer outro mês decidido.
    /// </summary>
    public static (string? Mes, string? Motivo) ComResposta(string? mes, string? motivo, RespostaDoVencimento? resposta) => resposta switch
    {
        { DaFatura: true } => (resposta.Mes, null),
        { DaFatura: false } when resposta.Mes == mes => (null, ComprasSemVencimento.Motivo),
        _ => (mes, motivo),
    };

    /// <summary>Compara a previsão com as faturas já conhecidas. Em alguns bancos, ela não é o mês da fatura.</summary>
    private static bool PrevisaoConfiavel(IEnumerable<CobrancaADecidir> cobrancas, Dictionary<string, string> oficiais)
    {
        var iguais = cobrancas.Select(item => item.Ocorrencia.Cobranca)
            .Where(item => item is { FaturaOficial: not null, MesPrevisto: not null } && oficiais.ContainsKey(item.FaturaOficial))
            .Select(item => oficiais[item.FaturaOficial!] == item.MesPrevisto).ToArray();
        return iguais.Count(igual => !igual) <= iguais.Count(igual => igual);
    }

    private static string Somar(string mes, int meses) => DateOnly.ParseExact(mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture)
        .AddMonths(meses).ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>As parcelas já decididas de cada compra. Com um número repetido, não dá para saber de qual compra é cada uma.</summary>
    private sealed class ParcelasAnteriores(IEnumerable<CobrancaADecidir> cobrancas)
    {
        private readonly HashSet<SerieDeParcelas.Chave> repetidas = [.. cobrancas.Select(item => item.Ocorrencia).Where(Numerada)
            .GroupBy(item => (Serie: SerieDeParcelas.Identificar(item.Cobranca)!, item.Cobranca.Parcela))
            .Where(parcela => parcela.Count() > 1).Select(parcela => parcela.Key.Serie)];
        private readonly Dictionary<SerieDeParcelas.Chave, (int Numero, string Mes)> ultimas = [];

        public void Registrar(Ocorrencia item, string? mes)
        {
            if (mes is not null && Numerada(item))
                ultimas[SerieDeParcelas.Identificar(item.Cobranca)!] = (item.Cobranca.Parcela!.Value, mes);
        }

        /// <summary>O mês da maior parcela anterior mais a diferença entre os números.</summary>
        public string? Seguir(CobrancaBancaria cobranca) =>
            cobranca.Parcela is { } numero && numero <= cobranca.TotalParcelas && SerieDeParcelas.Identificar(cobranca) is { } serie &&
            !repetidas.Contains(serie) && ultimas.TryGetValue(serie, out var anterior) && anterior.Numero < numero
                ? Somar(anterior.Mes, numero - anterior.Numero) : null;

        // Uma cobrança em conciliação pode ser a cópia de outra parcela.
        private static bool Numerada(Ocorrencia item) => item.MotivoPendente != "identidade" && item.Cobranca.Parcela is > 0 &&
            item.Cobranca.Parcela <= item.Cobranca.TotalParcelas && SerieDeParcelas.Identificar(item.Cobranca) is not null;
    }
}
