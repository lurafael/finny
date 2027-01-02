using System.Globalization;
using System.Text.Json.Serialization;

namespace Finny.Application;

/// <summary>
/// Um gasto de <see cref="PixEOutros"/> que se repete na mesma data. Cada mês tem o próprio lançamento, gravado uma vez.
/// <c>Proximos</c> é o responsável e a divisão com que os próximos meses nascem. <c>MesesGravados</c> inclui os que a ADM
/// removeu, para eles não voltarem. Sem <c>UltimoMes</c>, o gasto continua se repetindo.
/// </summary>
public sealed record Recorrencia(Guid Id, string Descricao, long Centavos, DateOnly PrimeiraData, string Frequencia,
    EstadoDaParcela Proximos, string? UltimoMes, IReadOnlySet<string> MesesGravados)
{
    public int VersaoDosProximos { get; init; }

    public const string TodoMes = "mes";
    public const string TodoAno = "ano";

    public bool Repete => UltimoMes is null;

    public static string MesDe(DateOnly data) => data.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>
    /// As datas que ainda não têm lançamento, até dezembro do ano atual, que é até onde a tela abre
    /// (<see cref="MesesDaFatura.PodeAbrir"/>). Um mês mais curto usa o último dia dele.
    /// </summary>
    public IEnumerable<DateOnly> Faltam(DateOnly hoje)
    {
        var dezembro = MesDe(new(hoje.Year, 12, 1));
        var ultimo = UltimoMes is { } encerrada && string.CompareOrdinal(encerrada, dezembro) < 0 ? encerrada : dezembro;
        // Cada data parte da primeira. A partir de 31/01, março volta ao dia 31 depois do 28 de fevereiro.
        return Enumerable.Range(0, int.MaxValue)
            .Select(vez => Frequencia == TodoAno ? PrimeiraData.AddYears(vez) : PrimeiraData.AddMonths(vez))
            .TakeWhile(data => string.CompareOrdinal(MesDe(data), ultimo) <= 0)
            .Where(data => !MesesGravados.Contains(MesDe(data)));
    }
}

/// <summary>Até onde vai a edição ou a remoção de um gasto que se repete. Os meses anteriores nunca mudam.</summary>
public static class AlcanceDoGasto
{
    public const string Este = "este";
    public const string EsteEProximos = "este-e-proximos";

    public static readonly (string Campo, string Motivo) Recusa = ("alcance", "Escolha Só este ou Este e os próximos.");

    /// <summary>A recusa de um valor desconhecido. Sem alcance, só o gasto que se repete é recusado, ao gravar.</summary>
    public static (string Campo, string Motivo)? Recusar(string? alcance) => alcance is null or Este or EsteEProximos ? null : Recusa;

    /// <summary>Por que o alcance não serve para o lançamento, ou nulo quando serve. Só o gasto que se repete tem próximos.</summary>
    public static ResultadoDaAtribuicao? Conferir(Recorrencia? repeticao, string? alcance) =>
        repeticao is not null && alcance is null ? ResultadoDaAtribuicao.FaltaAlcance
        : repeticao is null && alcance == EsteEProximos ? ResultadoDaAtribuicao.Conflito : null;
}

/// <summary>O que tirar da lista. O alcance é obrigatório no gasto que se repete.</summary>
public sealed record RemocaoDoGasto(string? Alcance = null, string? Comprovante = null);

/// <summary>A versão que a edição de Este e os próximos gravou no gasto.</summary>
public sealed record DesfazimentoDoAlcance([property: JsonRequired] int Versao, string? Comprovante = null);
