using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// Uma cobrança do banco, um ajuste manual ou uma parcela calculada. <c>Recebida</c> diz se ela veio nesta leitura, e
/// <c>Descartada</c>, se uma conferência anterior já tirou a calculada da conta.
/// </summary>
public sealed record CobrancaAConferir(Ocorrencia Ocorrencia, bool Recebida, bool Descartada = false);

/// <summary>Uma fatura que não provou quais calculadas foram cobradas. A diferença é nula quando o banco não informa o total.</summary>
public sealed record FaturaSemConfirmacao(DateOnly Vencimento, long? DiferencaCentavos);

/// <summary><c>Confirmadas</c> leva cada calculada à referência da fatura que a cobrou.</summary>
public sealed record ResultadoDaConferencia(
    IReadOnlyDictionary<Guid, string> Confirmadas, IReadOnlySet<Guid> Descartadas, IReadOnlyList<FaturaSemConfirmacao> SemConfirmacao);

/// <summary>
/// Usa o total das faturas fechadas para saber quais parcelas calculadas o banco cobrou. Só as faturas com calculadas ainda
/// sem decisão são conferidas.
/// </summary>
public static class ConferenciaDaFatura
{
    /// <summary>Recebe todas as cobranças das contas lidas por completo, sem as calculadas suspensas nem os gastos fora do cartão.</summary>
    public static ResultadoDaConferencia Conferir(FaturasDoBanco faturas, IReadOnlyList<CobrancaAConferir> cobrancas)
    {
        var calculadas = SeriesCalculadas.De(cobrancas);
        var semConfirmacao = new List<FaturaSemConfirmacao>();
        foreach (var conta in calculadas.Contas)
        {
            // Uma conta não deve ter duas faturas no mesmo mês. Se tiver, só um total igual nas duas serve de prova.
            var fechadas = faturas.DaConta(conta).GroupBy(fatura => fatura.Mes).Select(mes =>
                mes.Select(fatura => fatura.TotalCentavos).Distinct().Count() == 1 ? mes.Last() : mes.Last() with { TotalCentavos = null }).ToArray();
            for (var indice = 0; indice < fechadas.Length; indice++)
            {
                var (fatura, anterior) = (fechadas[indice], indice > 0 ? fechadas[indice - 1] : null);
                var pendentes = calculadas.Pendentes(conta, fatura.Mes);
                if (pendentes.Length == 0) continue;

                CobrancaAConferir[] daFatura = [.. cobrancas.Where(item => EstaNaFatura(item, fatura) && !calculadas.Contem(item))];
                var faltas = Faltas(fatura, anterior, daFatura, calculadas.Confirmadas(conta, fatura.Mes));
                if (faltas.Length > 0 && !daFatura.Any(item => item.Ocorrencia.MotivoPendente is not null) &&
                    Cobradas(pendentes, faltas) is { } cobradas)
                {
                    calculadas.Decidir(pendentes, cobradas, fatura.Referencia);
                    continue;
                }
                semConfirmacao.Add(new(fatura.Vencimento, faltas.Length == 0 ? null : (long)faltas[0]));
                if (anterior is not null) calculadas.EncerrarSemConfirmacao(conta, anterior.Mes, pendentes);
            }
        }
        return new(calculadas.Referencias, calculadas.Descartadas, semConfirmacao);
    }

    /// <summary>
    /// A cobrança sem fatura informada só está nela se o banco ainda a envia. Do contrário, ela pode ter sido cancelada ou
    /// recriada em outro mês.
    /// </summary>
    private static bool EstaNaFatura(CobrancaAConferir item, FaturaFechada fatura)
    {
        var cobranca = item.Ocorrencia.Cobranca;
        return (cobranca.Conexao, cobranca.Credito, cobranca.Mes) == (fatura.Conexao, fatura.Credito, fatura.Mes) &&
            cobranca.Natureza != Natureza.Pagamento && (cobranca.FaturaOficial is not null || item.Recebida || item.Ocorrencia.Manual);
    }

    /// <summary>
    /// Quanto falta para o total do banco sem as calculadas pendentes. O segundo valor deixa de fora os créditos que podem
    /// ter abatido a fatura anterior. Vazio quando o banco não informa o total.
    /// </summary>
    private static decimal[] Faltas(FaturaFechada fatura, FaturaFechada? anterior, CobrancaAConferir[] daFatura, decimal confirmadas)
    {
        if (fatura.TotalCentavos is not { } total) return [];
        var falta = total - confirmadas - daFatura.Sum(item => (decimal)item.Ocorrencia.Cobranca.Centavos);
        var creditos = daFatura.Select(item => item.Ocorrencia.Cobranca)
            .Where(item => item.Centavos < 0 && item.Lancamento <= anterior?.Vencimento).Sum(item => (decimal)item.Centavos);
        return [falta, falta + creditos];
    }

    /// <summary>
    /// As calculadas que completam o total: nenhuma, todas, todas menos uma ou uma só, nessa ordem. Devolve nulo quando nada
    /// bate ou quando há mais de um jeito.
    /// </summary>
    private static Calculada[]? Cobradas(Calculada[] pendentes, decimal[] faltas)
    {
        Calculada[][][] tentativas =
        [
            [[]],
            [pendentes],
            [.. pendentes.Select(fora => pendentes.Where(item => item != fora).ToArray())],
            [.. pendentes.Select(item => new[] { item })],
        ];
        return tentativas.Select(grupos => grupos.Where(grupo => faltas.Contains(grupo.Sum(item => (decimal)item.Centavos))).ToArray())
            .FirstOrDefault(batem => batem.Length > 0) is [var unico] ? unico : null;
    }

    private sealed record Calculada(Guid Id, (string Conexao, string Credito) Conta, string Mes, int Numero, long Centavos, CompraParcelada? Compra);

    /// <summary>As parcelas calculadas de cada compra e o que a conferência já decidiu sobre elas.</summary>
    private sealed class SeriesCalculadas
    {
        private readonly Calculada[] parcelas;
        private readonly HashSet<Guid> ids;
        /// <summary>Os números que o banco cobrou em cada compra. O cálculo recomeça depois de cada um.</summary>
        private readonly Dictionary<CompraParcelada, HashSet<int>> cobrados;
        private readonly Dictionary<Guid, string> referencias = [];
        private readonly HashSet<Guid> descartadas;

        public static SeriesCalculadas De(IReadOnlyList<CobrancaAConferir> cobrancas) => new(cobrancas);

        private SeriesCalculadas(IReadOnlyList<CobrancaAConferir> cobrancas)
        {
            // Uma cobrança em conciliação pode ser a cópia de outra parcela.
            var doBanco = cobrancas.Select(item => item.Ocorrencia)
                .Where(item => item is { Calculada: false, Manual: false } && item.MotivoPendente != "identidade").ToArray();
            var compras = new ComprasParceladas(doBanco.Select(item => (item.Id, item.Cobranca)));
            cobrados = doBanco.Where(item => compras.De(item.Id) is not null).GroupBy(item => compras.De(item.Id)!)
                .ToDictionary(compra => compra.Key, compra => compra.Select(item => item.Cobranca.Parcela!.Value).ToHashSet());

            var calculadas = cobrancas.Where(item => item.Ocorrencia.Calculada).ToArray();
            parcelas = [.. calculadas.Select(item => item.Ocorrencia).Select(item => new Calculada(item.Id,
                (item.Cobranca.Conexao, item.Cobranca.Credito), item.Cobranca.Mes!, item.Cobranca.Parcela!.Value, item.Cobranca.Centavos,
                compras.DaCalculada(item.Cobranca))).OrderBy(item => item.Numero)];
            ids = [.. parcelas.Select(item => item.Id)];
            descartadas = [.. calculadas.Where(item => item.Descartada).Select(item => item.Ocorrencia.Id)];
            foreach (var item in calculadas.Select(item => item.Ocorrencia).Where(item => item.Cobranca.FaturaOficial is not null))
                Confirmar(parcelas.First(parcela => parcela.Id == item.Id), item.Cobranca.FaturaOficial!);
            // As seguintes voltam a ser calculadas a cada leitura e continuam fora enquanto o banco não enviar outra parcela.
            foreach (var parcela in parcelas.Where(item => descartadas.Contains(item.Id)).ToArray()) DescartarSeguintes(parcela);
        }

        public IEnumerable<(string Conexao, string Credito)> Contas => parcelas.Select(item => item.Conta).Distinct();
        public IReadOnlyDictionary<Guid, string> Referencias => referencias;
        public IReadOnlySet<Guid> Descartadas => descartadas;

        public bool Contem(CobrancaAConferir item) => ids.Contains(item.Ocorrencia.Id);

        public Calculada[] Pendentes((string, string) conta, string mes) =>
            [.. parcelas.Where(item => item.Conta == conta && item.Mes == mes && Pendente(item))];

        public decimal Confirmadas((string, string) conta, string mes) =>
            parcelas.Where(item => item.Conta == conta && item.Mes == mes && referencias.ContainsKey(item.Id)).Sum(item => (decimal)item.Centavos);

        public void Decidir(Calculada[] pendentes, Calculada[] cobradas, string referencia)
        {
            foreach (var parcela in cobradas) Confirmar(parcela, referencia);
            foreach (var parcela in pendentes.Except(cobradas))
            {
                descartadas.Add(parcela.Id);
                DescartarSeguintes(parcela);
            }
        }

        /// <summary>Encerra as compras que também ficaram sem confirmação na fatura anterior, sem nenhuma parcela do banco entre as duas.</summary>
        public void EncerrarSemConfirmacao((string, string) conta, string mesAnterior, Calculada[] pendentes)
        {
            var anteriores = Pendentes(conta, mesAnterior);
            foreach (var parcela in pendentes.Where(item => anteriores.Any(anterior =>
                anterior.Compra == item.Compra && anterior.Numero < item.Numero && ProximaCobrada(anterior) > item.Numero)))
                DescartarSeguintes(parcela);
        }

        private bool Pendente(Calculada parcela) => !referencias.ContainsKey(parcela.Id) && !descartadas.Contains(parcela.Id);

        private void Confirmar(Calculada parcela, string referencia)
        {
            referencias[parcela.Id] = referencia;
            if (parcela.Compra is { } compra) cobrados[compra].Add(parcela.Numero);
        }

        private void DescartarSeguintes(Calculada parcela)
        {
            var proxima = ProximaCobrada(parcela);
            descartadas.UnionWith(parcelas.Where(item => parcela.Compra is not null && item.Compra == parcela.Compra &&
                item.Numero > parcela.Numero && item.Numero < proxima && Pendente(item)).Select(item => item.Id));
        }

        private int ProximaCobrada(Calculada parcela) => parcela.Compra is not { } compra ? 0
            : cobrados[compra].Where(numero => numero > parcela.Numero).DefaultIfEmpty(int.MaxValue).Min();
    }
}
