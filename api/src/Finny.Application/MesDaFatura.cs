using System.Globalization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>As faturas que o banco já fechou em cada conta de crédito.</summary>
public sealed class FaturasDoBanco(IEnumerable<FaturaFechada> faturas)
{
    private readonly ILookup<(string Conexao, string Credito), FaturaFechada> porConta =
        faturas.OrderBy(item => item.Vencimento).ToLookup(item => (item.Conexao, item.Credito));

    public IEnumerable<FaturaFechada> DaConta((string Conexao, string Credito) conta) => porConta[conta];

    /// <summary>A fatura que o banco informou já chegou. Ela pode vir em uma leitura depois da cobrança.</summary>
    public bool Conhece((string Conexao, string Credito) conta, string referencia) => porConta[conta].Any(item => item.Referencia == referencia);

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
/// banco, a sequência das parcelas e o fechamento. A previsão que repete a fatura da parcela anterior cede à sequência, salvo
/// na antecipação e na compra estornada. Sem nenhum desses dados, a compra fica sem mês e a pessoa responde.
/// Na virada, a fatura e a referência dela nas cobranças podem chegar em leituras diferentes. Até as duas baterem, vale o mês salvo.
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
        var referidas = cobrancas.Select(item => item.Ocorrencia.Cobranca)
            .Where(cobranca => cobranca is { FaturaOficial: not null, Natureza: not Natureza.Pagamento }).Select(cobranca => cobranca.FaturaOficial!).ToHashSet();
        var confiavel = PrevisaoConfiavel(cobrancas, oficiais);
        var anteriores = new ParcelasAnteriores(cobrancas);

        foreach (var item in cobrancas.OrderBy(item => item.Ocorrencia.Cobranca.Parcela))
        {
            var cobranca = item.Ocorrencia.Cobranca;
            var mes = cobranca.FaturaOficial is { } oficial ? (oficiais.TryGetValue(oficial, out var informado) ? informado : item.MesSalvo)
                : !item.Reavaliar || Virando(item.MesSalvo) ? item.MesSalvo
                : Previsto(cobranca) is { } previsto && !anteriores.Repete(item, previsto) ? previsto
                : anteriores.Seguir(item) ?? PeloFechamento(cobranca);
            decididos[item.Id] = mes;
            anteriores.Registrar(item, ComResposta(mes, null, item.Ocorrencia.Resposta).Mes);
        }
        return decididos;

        // A fatura que fechou o mês chegou, e nenhuma cobrança traz ainda a referência dela. O pagamento pode citar outra fatura.
        bool Virando(string? mes) => mes is not null &&
            fechadas.FirstOrDefault(item => string.CompareOrdinal(mes, item.Mes) <= 0) is { } fechou &&
            !fechadas.Any(item => item.Mes == fechou.Mes && referidas.Contains(item.Referencia));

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

    internal static string Somar(string mes, int meses) => DateOnly.ParseExact(mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture)
        .AddMonths(meses).ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>As parcelas já decididas de cada compra. Uma parcela não identificada não segue nenhuma.</summary>
    private sealed class ParcelasAnteriores
    {
        private readonly ComprasParceladas compras;
        private readonly HashSet<Guid> juntas;
        private readonly Dictionary<CompraParcelada, (int Numero, string Mes)> ultimas = [];

        public ParcelasAnteriores(IReadOnlyList<CobrancaADecidir> cobrancas)
        {
            // Uma cobrança em conciliação pode ser a cópia de outra parcela.
            compras = new(cobrancas.Where(item => item.Ocorrencia.MotivoPendente != "identidade")
                .Select(item => (item.Id, item.Ocorrencia.Cobranca)));
            // O banco põe na mesma fatura as parcelas antecipadas, que têm a mesma data, e as de uma compra estornada.
            var estornadas = cobrancas.Select(item => item.Ocorrencia.Cobranca).Where(cobranca => cobranca.Natureza == Natureza.Estorno)
                .Select(SerieDeParcelas.ChaveDaCompra).OfType<SerieDeParcelas.Chave>().ToHashSet();
            juntas = [.. cobrancas.Where(item => compras.De(item.Id) is not null)
                .GroupBy(item => (Compra: compras.De(item.Id)!, item.Ocorrencia.Cobranca.Data))
                .Where(grupo => grupo.Count() > 1 || estornadas.Contains(grupo.Key.Compra.Chave)).SelectMany(grupo => grupo).Select(item => item.Id)];
        }

        public void Registrar(CobrancaADecidir item, string? mes)
        {
            if (mes is not null && compras.De(item.Id) is { } compra)
                ultimas[compra] = (item.Ocorrencia.Cobranca.Parcela!.Value, mes);
        }

        /// <summary>O mês já tem a parcela anterior da compra, e o banco não juntou as duas de propósito.</summary>
        public bool Repete(CobrancaADecidir item, string mes) => !juntas.Contains(item.Id) &&
            compras.De(item.Id) is { } compra && ultimas.TryGetValue(compra, out var anterior) &&
            anterior.Numero < item.Ocorrencia.Cobranca.Parcela && string.CompareOrdinal(mes, anterior.Mes) <= 0;

        /// <summary>O mês da maior parcela anterior mais a diferença entre os números.</summary>
        public string? Seguir(CobrancaADecidir item) =>
            compras.De(item.Id) is { } compra && ultimas.TryGetValue(compra, out var anterior) &&
            item.Ocorrencia.Cobranca.Parcela is { } numero && anterior.Numero < numero ? Somar(anterior.Mes, numero - anterior.Numero) : null;
    }
}
