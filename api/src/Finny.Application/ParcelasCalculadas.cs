using System.Globalization;
using System.Text.RegularExpressions;
using Finny.Domain;

namespace Finny.Application;

/// <summary>Uma parcela que o banco ainda não enviou. O valor e o nome vêm da anterior, e as edições dela são herdadas.</summary>
public sealed record ParcelaCalculada(CompraParcelada Compra, Guid AnteriorId, CobrancaBancaria Cobranca);

/// <summary>Uma parcela calculada já gravada, contando ou não.</summary>
public sealed record CalculadaSalva(Guid Id, string? CompraChave, CobrancaBancaria Cobranca, bool Fora)
{
    private readonly SerieDeParcelas.Chave? chave = SerieDeParcelas.Identificar(Cobranca);

    /// <summary>
    /// A calculada desta compra e número. A chave gravada muda quando chega outra compra igual no mesmo dia, e aí o horário
    /// diz de qual das duas ela é.
    /// </summary>
    public static CalculadaSalva? Encontrar(IEnumerable<CalculadaSalva> salvas, CompraParcelada compra, int? numero) =>
        salvas.Where(item => item.Cobranca.Parcela == numero && compra.Reune(item.chave, item.Cobranca.HoraCompra))
            .OrderBy(item => item.CompraChave != compra.Texto).ThenBy(item => item.Fora).FirstOrDefault();
}

/// <summary>
/// Completa as compras parceladas com as parcelas que faltam. Alguns bancos só enviam cada parcela quando a fatura fecha.
/// </summary>
public static class ParcelasCalculadas
{
    /// <summary>Quanto o banco pode atrasar a fatura antes de a parcela calculada deixar de contar.</summary>
    private const int DiasDepoisDoVencimento = 10;

    /// <summary>
    /// As parcelas que faltam depois da primeira com mês conhecido, uma por mês, nas faturas ainda não fechadas. Recebe
    /// todas as cobranças do banco. A compra estornada em parcelas ou não identificada não gera nenhuma.
    /// </summary>
    public static IEnumerable<ParcelaCalculada> Planejar(FaturasDoBanco faturas, IReadOnlyList<Ocorrencia> doBanco)
    {
        var compras = new ComprasParceladas(doBanco.Select(item => (item.Id, item.Cobranca)));
        var estornos = doBanco.Where(item => item.Cobranca.Natureza == Natureza.Estorno && SerieDeParcelas.ChaveDaCompra(item.Cobranca) is not null)
            .ToLookup(item => SerieDeParcelas.ChaveDaCompra(item.Cobranca)!, item => item.Cobranca.HoraCompra);
        var series = doBanco.Where(item => compras.De(item.Id) is not null).ToLookup(item => compras.De(item.Id)!);
        var horarios = series.ToLookup(serie => serie.Key.Chave, serie => serie.Key.Horario);

        foreach (var serie in series.Where(serie => !Estornada(serie.Key)))
        {
            var enviadas = serie.Select(item => item.Cobranca.Parcela!.Value).ToHashSet();
            var conhecidas = serie.Where(item => item.Cobranca is { Mes: not null, Centavos: > 0 }).OrderBy(item => item.Cobranca.Parcela).ToArray();
            if (conhecidas.Length == 0) continue;
            var primeira = conhecidas[0].Cobranca.Parcela!.Value;
            var (conexao, credito) = (serie.Key.Chave.Conexao, serie.Key.Chave.Credito);
            foreach (var numero in Enumerable.Range(primeira, serie.Key.Chave.TotalParcelas - primeira + 1).Where(numero => !enviadas.Contains(numero)))
            {
                var anterior = conhecidas.Last(item => item.Cobranca.Parcela < numero);
                var mes = MesDaFatura.Somar(anterior.Cobranca.Mes!, numero - anterior.Cobranca.Parcela!.Value);
                if (!faturas.Fechou((conexao, credito), mes))
                    yield return new(serie.Key, anterior.Id, Seguinte(anterior.Cobranca, numero, mes));
            }
        }

        // Entre compras iguais no mesmo dia, o estorno só poupa as outras quando o horário diz de qual ele é.
        bool Estornada(CompraParcelada compra) => estornos[compra.Chave].Any(horario =>
            horario == compra.Horario || !horarios[compra.Chave].Contains(horario));
    }

    /// <summary>
    /// Tira da leitura as calculadas de uma fatura que o banco deixou de enviar ou de uma conexão que saiu da configuração,
    /// com os meses que só elas mantinham abertos. A confirmada pelo total do banco fica. Nada muda no banco de dados, por isso elas voltam se a situação mudar.
    /// </summary>
    /// <param name="conexoes">As conexões configuradas. Vazia, a configuração não está disponível e nenhuma é recusada.</param>
    public static LeituraPersistida SemAsVencidas(
        LeituraPersistida leitura, FaturasDoBanco faturas, IReadOnlyCollection<string> conexoes)
    {
        var calculadas = leitura.Cobrancas.Where(item => item.Calculada).ToArray();
        if (calculadas.Length == 0) return leitura;
        var mesesCalculados = calculadas.Select(item => MesDa(item.Cobranca)).ToHashSet();
        var contam = calculadas.Where(SemConfirmacao).Select(item => MesDa(item.Cobranca)).Distinct()
            .Where(item => conexoes.Contains(item.Conexao) &&
            leitura.Hoje <= Vencimento(leitura, faturas, item).AddDays(DiasDepoisDoVencimento)).ToHashSet();
        Ocorrencia[] cobrancas = [.. leitura.Cobrancas.Where(item => !item.Calculada ||
            (SemConfirmacao(item) ? contam.Contains(MesDa(item.Cobranca)) : conexoes.Contains(item.Cobranca.Conexao)))];
        var comCobranca = cobrancas.Where(item => !item.Manual && item.Cobranca is { Mes: not null, FaturaOficial: null })
            .Select(item => MesDa(item.Cobranca)).ToHashSet();
        return leitura with
        {
            Cobrancas = cobrancas,
            Ciclos = [.. leitura.Ciclos.Where(ciclo => !ciclo.Aberto || !mesesCalculados.Contains((ciclo.Conexao, ciclo.Credito, ciclo.Mes)) ||
                comCobranca.Contains((ciclo.Conexao, ciclo.Credito, ciclo.Mes)))],
        };
    }

    private static bool SemConfirmacao(Ocorrencia item) => item is { Calculada: true, Cobranca.FaturaOficial: null };

    private static (string Conexao, string Credito, string Mes) MesDa(CobrancaBancaria cobranca) => (cobranca.Conexao, cobranca.Credito, cobranca.Mes!);

    /// <summary>O vencimento informado ou o mesmo dia da última fatura. Sem nenhum dos dois, o último dia do mês.</summary>
    private static DateOnly Vencimento(LeituraPersistida leitura, FaturasDoBanco faturas, (string Conexao, string Credito, string Mes) fatura)
    {
        if (leitura.Ciclos.FirstOrDefault(ciclo => ciclo.Vencimento is not null && ciclo.Mes == fatura.Mes &&
            ciclo.Conexao == fatura.Conexao && ciclo.Credito == fatura.Credito) is { Vencimento: { } informado }) return informado;
        var primeiro = DateOnly.ParseExact(fatura.Mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var ultimoDia = DateTime.DaysInMonth(primeiro.Year, primeiro.Month);
        var dia = faturas.DaConta((fatura.Conexao, fatura.Credito)).LastOrDefault()?.Vencimento.Day ?? ultimoDia;
        return primeiro.AddDays(Math.Min(dia, ultimoDia) - 1);
    }

    /// <summary>A anterior com o número e o mês da seguinte, sem os dados que só valem para a cobrança do banco.</summary>
    private static CobrancaBancaria Seguinte(CobrancaBancaria anterior, int numero, string mes) => anterior with
    {
        Referencia = "", IdentificadorInstituicao = null, FaturaOficial = null, Lancamento = null, MesPrevisto = null,
        Parcela = numero, Mes = mes, Descricao = Renumerar(anterior.Descricao, anterior, numero),
        DescricaoOrigem = anterior.DescricaoOrigem is { } origem ? Renumerar(origem, anterior, numero) : null,
    };

    /// <summary>Troca o número no fim do nome e conserva o zero à esquerda. Um nome sem número continua igual.</summary>
    private static string Renumerar(string nome, CobrancaBancaria anterior, int numero) =>
        Regex.Replace(nome, $@"0?{anterior.Parcela}(?=/0?{anterior.TotalParcelas}\s*$)",
            escrito => numero.ToString(escrito.Length > 1 ? "D2" : "D", CultureInfo.InvariantCulture));
}
