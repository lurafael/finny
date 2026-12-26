using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// Um e-mail do Google que a ADM liberou para os cartões de um responsável. <c>JaEntrou</c> diz se uma conta já usou esta
/// liberação. A partir daí, só essa conta entra por ela.
/// </summary>
public sealed record AcessoLiberado(Guid Id, Guid ResponsavelId, string Email, bool JaEntrou, int Versao);

public sealed record PedidoDeAcesso([property: JsonRequired] Guid ResponsavelId, [property: JsonRequired] string Email);
public sealed record PedidoDeRemocaoDeAcesso([property: JsonRequired] int VersaoEsperada);
public enum ResultadoDoAcesso { Salvo, NaoEncontrado, Conflito }
public sealed record GravacaoDoAcesso(ResultadoDoAcesso Resultado, AcessoLiberado? Acesso = null);

/// <summary>A conta que o Google confirmou. O <c>Sub</c> a identifica. O e-mail só vem quando o Google o verificou.</summary>
public sealed record ContaDoGoogle(string Sub, string? EmailVerificado);

public interface IAcessosDoResponsavel
{
    Task<IReadOnlyList<AcessoLiberado>> ListarAsync(ContaId conta, CancellationToken cancelamento);

    /// <summary>Libera um e-mail já normalizado. Repetir o mesmo e-mail no mesmo responsável é conflito.</summary>
    Task<GravacaoDoAcesso> LiberarAsync(ContaId conta, Guid responsavel, string email, CancellationToken cancelamento);

    Task<ResultadoDoAcesso> RemoverAsync(ContaId conta, Guid acesso, int versaoEsperada, CancellationToken cancelamento);

    /// <summary>
    /// Os responsáveis que a conta do Google alcança agora. A liberação que ninguém usou passa a ser da primeira conta que
    /// chega com o mesmo e-mail verificado.
    /// </summary>
    Task<IReadOnlyList<Responsavel>> AlcancadosAsync(ContaId conta, ContaDoGoogle google, CancellationToken cancelamento);
}

/// <summary>O e-mail de uma conta Google, comparado sem espaços nas pontas nem diferença entre maiúsculas e minúsculas.</summary>
public static partial class EmailDeAcesso
{
    private const int TamanhoMaximo = 254;

    public static string Normalizar(string email) => email.Trim().ToLowerInvariant();

    /// <summary>O motivo para recusar o e-mail ou nulo quando ele é válido.</summary>
    public static string? Recusar(string email) =>
        Normalizar(email) is { Length: <= TamanhoMaximo } normalizado && Completo().IsMatch(normalizado)
            ? null : "Digite o e-mail completo, como nome@exemplo.com.";

    [GeneratedRegex(@"^[^\s@\p{C}]+@[^\s@\p{C}]+\.[^\s@.\p{C}]{2,}\z")]
    private static partial Regex Completo();
}
