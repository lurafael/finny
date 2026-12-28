using System.Security.Cryptography;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.DataProtection;

namespace Finny.Api;

/// <summary>
/// Assina o <see cref="ComprovanteDoDesfazer"/> que a convidada recebe ao salvar. Ele só volta a ser lido na mesma conta, pela
/// mesma pessoa e por 10 minutos.
/// </summary>
public sealed class ComprovantesDoDesfazer(IDataProtectionProvider protecao, TimeProvider relogio)
{
    private static readonly TimeSpan Validade = TimeSpan.FromMinutes(10);
    private readonly IDataProtector protetor = protecao.CreateProtector("Finny.Desfazer.v1");

    private sealed record Assinado(Guid Conta, string Sub, DateTimeOffset ValidoAte, ComprovanteDoDesfazer Comprovante);

    public string Assinar(ContaId conta, string sub, ComprovanteDoDesfazer comprovante) => protetor.Protect(
        JsonSerializer.Serialize(new Assinado(conta.Valor, sub, relogio.GetUtcNow() + Validade, comprovante)));

    /// <summary>Um texto alterado, vencido ou de outra pessoa vale o mesmo que nenhum.</summary>
    public ComprovanteDoDesfazer? Ler(ContaId conta, string sub, string? texto)
    {
        if (string.IsNullOrEmpty(texto)) return null;
        try
        {
            var assinado = JsonSerializer.Deserialize<Assinado>(protetor.Unprotect(texto))!;
            return assinado.Conta == conta.Valor && assinado.Sub == sub && relogio.GetUtcNow() < assinado.ValidoAte ? assinado.Comprovante : null;
        }
        catch (Exception erro) when (erro is CryptographicException or FormatException) { return null; }
    }
}
