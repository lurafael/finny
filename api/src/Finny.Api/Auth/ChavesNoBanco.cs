using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Finny.Infrastructure;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace Finny.Api.Auth;

/// <summary>Adapta as chaves do banco ao contrato do ASP.NET Core, para todo servidor ler o cookie que outro emitiu.</summary>
internal sealed class ChavesNoBanco(IServiceScopeFactory escopos) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var escopo = escopos.CreateScope();
        return [.. escopo.ServiceProvider.GetRequiredService<ChavesDeProtecao>().Listar().Select(xml => XElement.Parse(xml))];
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var escopo = escopos.CreateScope();
        escopo.ServiceProvider.GetRequiredService<ChavesDeProtecao>().Guardar(element.ToString(SaveOptions.DisableFormatting));
    }
}

/// <summary>
/// Cifra cada chave com o segredo do <c>.env</c>, que não está no banco. Uma cópia do banco sozinha não permite criar uma sessão.
/// </summary>
internal sealed class CifraDasChaves(ConfiguracaoDoBanco configuracao) : IXmlEncryptor
{
    private const int Nonce = 12, Marca = 16;

    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        var texto = Encoding.UTF8.GetBytes(plaintextElement.ToString(SaveOptions.DisableFormatting));
        var cifrado = new byte[Nonce + Marca + texto.Length];
        RandomNumberGenerator.Fill(cifrado.AsSpan(0, Nonce));
        using var aes = Abrir(configuracao);
        aes.Encrypt(cifrado.AsSpan(0, Nonce), texto, cifrado.AsSpan(Nonce + Marca), cifrado.AsSpan(Nonce, Marca));
        return new(new XElement("chaveCifrada", Convert.ToBase64String(cifrado)), typeof(DecifraDasChaves));
    }

    public static XElement Decifrar(XElement elemento, ConfiguracaoDoBanco configuracao)
    {
        var cifrado = Convert.FromBase64String(elemento.Value);
        var texto = new byte[cifrado.Length - Nonce - Marca];
        using var aes = Abrir(configuracao);
        aes.Decrypt(cifrado.AsSpan(0, Nonce), cifrado.AsSpan(Nonce + Marca), cifrado.AsSpan(Nonce, Marca), texto);
        return XElement.Parse(Encoding.UTF8.GetString(texto));
    }

    private static AesGcm Abrir(ConfiguracaoDoBanco configuracao) => new(HKDF.DeriveKey(HashAlgorithmName.SHA256,
        Encoding.UTF8.GetBytes(configuracao.SegredoDasChaves), 32, info: "finny.chaves.v1"u8.ToArray()), Marca);
}

/// <summary>O ASP.NET Core cria esta classe pelo nome gravado junto da chave, com este construtor.</summary>
internal sealed class DecifraDasChaves(IServiceProvider servicos) : IXmlDecryptor
{
    public XElement Decrypt(XElement encryptedElement) =>
        CifraDasChaves.Decifrar(encryptedElement, servicos.GetRequiredService<ConfiguracaoDoBanco>());
}
