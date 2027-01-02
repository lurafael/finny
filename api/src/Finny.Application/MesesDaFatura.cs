using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Finny.Application;

/// <summary>Um mês que a seta ou o botão do banco fechado abre. O nome vem em minúsculas, para entrar no meio de um texto.</summary>
public sealed record MesVizinho(string Id, string Nome);

/// <summary>
/// O mês da tela, com o nome das compras. <c>Id</c> é o do vencimento: <c>2027-01</c> é <b>Dezembro</b>, que vence em janeiro.
/// <c>Anterior</c> e <c>Proximo</c> ficam nulos quando o mês não pode ser aberto. <c>TodasFechadas</c> considera o mês inteiro,
/// mesmo na aba de uma pessoa.
/// </summary>
public sealed record MesDaTela(string Id, string Nome, string NomeComAno, string Vencimento,
    MesVizinho? Anterior, MesVizinho? Proximo, bool Inicial, bool TodasFechadas);

/// <summary>Recusa com 400 o mês do endereço que não está no formato. Sem mês, vale o inicial.</summary>
[AttributeUsage(AttributeTargets.Parameter)]
public sealed class MesValidoAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? valor, ValidationContext contexto) =>
        MesesDaFatura.Recusar(valor as string) is { } recusa ? new(recusa.Motivo, [recusa.Campo]) : ValidationResult.Success;
}

/// <summary>Diz quais meses podem ser abertos, qual é o inicial e o nome de cada um.</summary>
public static class MesesDaFatura
{
    /// <summary>O campo e o motivo da recusa ou nulo quando o mês está no formato <c>2027-01</c> ou não foi informado.</summary>
    public static (string Campo, string Motivo)? Recusar(string? mes) => string.IsNullOrEmpty(mes) ||
        DateOnly.TryParseExact(mes + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? null : ("mes", "Informe o mês no formato 2027-01.");

    /// <summary>O mês mais antigo com uma fatura aberta ou, sem nenhuma, o mais novo que fechou.</summary>
    public static string? Inicial(LeituraPersistida leitura) => ConsultarFaturas.MesAberto(leitura) ??
        leitura.Ciclos.Where(ciclo => leitura.Acompanha(ciclo.Conexao)).Select(ciclo => ciclo.Mes).Order(StringComparer.Ordinal).LastOrDefault();

    /// <summary>
    /// Do primeiro mês com ciclo salvo até dezembro do ano atual, para a ADM ver e editar as próximas parcelas. Perto da virada
    /// do ano, vale também o seguinte ao inicial. Uma conta que já está mais adiante estende o limite até o primeiro mês aberto dela.
    /// </summary>
    public static bool PodeAbrir(LeituraPersistida leitura, string mes)
    {
        if (Inicial(leitura) is not { } inicial) return false;
        var ciclos = leitura.Ciclos.Where(ciclo => leitura.Acompanha(ciclo.Conexao)).ToArray();
        var primeiro = ciclos.Select(ciclo => ciclo.Mes).Order(StringComparer.Ordinal).First();
        var ultimo = ciclos.Where(ciclo => ciclo.Aberto).GroupBy(ciclo => (ciclo.Conexao, ciclo.Credito))
            .Select(conta => conta.Select(ciclo => ciclo.Mes).Order(StringComparer.Ordinal).First())
            .Append(MesDaFatura.Somar(inicial, 1)).Append(DezembroDe(leitura.Hoje.Year)).Order(StringComparer.Ordinal).Last();
        return string.CompareOrdinal(primeiro, mes) <= 0 && string.CompareOrdinal(mes, ultimo) <= 0;
    }

    /// <summary>O vencimento de <b>Dezembro</b>, que é em janeiro do ano seguinte.</summary>
    private static string DezembroDe(int ano) => MesDaFatura.Somar($"{ano:0000}-12", 1);

    internal static MesDaTela Exibir(LeituraPersistida leitura, string mes, IReadOnlyCollection<CartaoDoMes> cartoes)
    {
        var nome = Nome(mes);
        return new(mes, char.ToUpper(nome[0], Exibicao.Portugues) + nome[1..], NomeComAno(mes), Escrever(mes, "MMMM"),
            Vizinho(-1), Vizinho(1), mes == Inicial(leitura), cartoes.Count > 0 && cartoes.All(cartao => cartao.Fechada is not null));

        MesVizinho? Vizinho(int distancia) =>
            MesDaFatura.Somar(mes, distancia) is var vizinho && PodeAbrir(leitura, vizinho) ? new(vizinho, Nome(vizinho)) : null;
    }

    /// <summary>O mês das compras, um antes do vencimento.</summary>
    internal static string Nome(string mes) => Escrever(MesDaFatura.Somar(mes, -1), "MMMM");

    private static string NomeComAno(string mes)
    {
        var nome = Escrever(MesDaFatura.Somar(mes, -1), "MMMM 'de' yyyy");
        return char.ToUpper(nome[0], Exibicao.Portugues) + nome[1..];
    }

    internal static string Escrever(string mes, string formato) =>
        DateOnly.ParseExact(mes + "-01", "yyyy-MM-dd").ToString(formato, Exibicao.Portugues);
}
