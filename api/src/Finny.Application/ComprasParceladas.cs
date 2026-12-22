using System.Globalization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>Uma compra parcelada. O horário só vem quando há compras iguais no mesmo dia.</summary>
public sealed record CompraParcelada(SerieDeParcelas.Chave Chave, TimeOnly? Horario)
{
    /// <summary>A chave e, quando há compras iguais no mesmo dia, o horário dizem se a parcela é desta compra.</summary>
    internal bool Reune(SerieDeParcelas.Chave? chave, TimeOnly? horario) => chave == Chave && (Horario is null || horario == Horario);

    /// <summary>A identidade da compra em texto, para o banco de dados aceitar uma só calculada por número.</summary>
    public string Texto => string.Join('|', Chave.Conexao, Chave.Credito, Chave.Final, Chave.Loja,
        Chave.DataCompra.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Chave.TotalParcelas.ToString(CultureInfo.InvariantCulture),
        Horario?.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
}

/// <summary>De qual compra é cada parcela do banco. As que não dá para identificar ficam de fora.</summary>
public sealed class ComprasParceladas
{
    private readonly Dictionary<Guid, CompraParcelada> compras = [];

    public ComprasParceladas(IEnumerable<(Guid Id, CobrancaBancaria Cobranca)> cobrancas)
    {
        foreach (var iguais in cobrancas.Where(item => Numerada(item.Cobranca)).GroupBy(item => SerieDeParcelas.Identificar(item.Cobranca)!))
            foreach (var (horario, parcelas) in Separar([.. iguais], item => item.Cobranca) ?? [])
                foreach (var parcela in parcelas) compras[parcela.Id] = new(iguais.Key, horario);
    }

    public CompraParcelada? De(Guid cobranca) => compras.GetValueOrDefault(cobranca);

    /// <summary>A compra do banco que esta parcela calculada continua. Nulo quando a compra deixou de ser identificada.</summary>
    public CompraParcelada? DaCalculada(CobrancaBancaria calculada)
    {
        var chave = SerieDeParcelas.Identificar(calculada);
        return compras.Values.FirstOrDefault(compra => compra.Reune(chave, calculada.HoraCompra));
    }

    /// <summary>
    /// Separa as compras de mesma chave quando um número se repete. Devolve nulo quando nem o horário as distingue.
    /// O horário pode mudar entre as parcelas de uma compra. Por isso, dois horários sem nenhum número em comum podem ser
    /// da mesma compra e não provam a separação.
    /// </summary>
    internal static IReadOnlyList<(TimeOnly? Horario, T[] Parcelas)>? Separar<T>(T[] iguais, Func<T, CobrancaBancaria> cobranca)
    {
        if (SemRepetir(iguais)) return [(null, iguais)];
        var horarios = iguais.GroupBy(item => cobranca(item).HoraCompra).Select(grupo => (grupo.Key, Parcelas: grupo.ToArray())).ToArray();
        var numeros = horarios.Select(grupo => grupo.Parcelas.Select(item => cobranca(item).Parcela).ToHashSet()).ToArray();
        var distintas = horarios.All(grupo => grupo.Key is not null && SemRepetir(grupo.Parcelas)) &&
            numeros.All(uns => numeros.All(outros => uns.Overlaps(outros)));
        return distintas ? horarios : null;

        bool SemRepetir(T[] parcelas) => parcelas.DistinctBy(item => cobranca(item).Parcela).Count() == parcelas.Length;
    }

    private static bool Numerada(CobrancaBancaria cobranca) => cobranca.Parcela is > 0 && cobranca.Parcela <= cobranca.TotalParcelas &&
        SerieDeParcelas.Identificar(cobranca) is not null;
}
