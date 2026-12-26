using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Finny.Tests;

/// <summary>Provedor OpenID Connect em memória. Responde pelo Google ao middleware do servidor.</summary>
internal sealed class ProvedorDeTeste : HttpMessageHandler
{
    public const string ClientId = "cliente-de-teste";
    private const string Emissor = "https://accounts.google.com";
    // O .NET só gera a chave no primeiro uso. Com os parâmetros exportados aqui, duas suítes em paralelo usam a mesma.
    private static readonly RsaSecurityKey Chave = new(RSA.Create(2048).ExportParameters(true)) { KeyId = "teste" };
    private readonly ConcurrentDictionary<string, (Dictionary<string, string> Pedido, string Sub, string Email, bool Verificado)> codigos = new();

    public bool ForaDoAr { get; set; }

    /// <summary>A pessoa escolhe a conta. Devolve o endereço de retorno que o Google abriria.</summary>
    public string Autorizar(Uri desafio, string sub, string email = "pessoa@exemplo.com", bool verificado = false)
    {
        var pedido = LerPedido(desafio);
        var codigo = Guid.NewGuid().ToString("N");
        codigos[codigo] = (pedido, sub, email, verificado);
        return QueryHelpers.AddQueryString(pedido["redirect_uri"], new Dictionary<string, string?>
        {
            ["code"] = codigo, ["state"] = pedido["state"],
        });
    }

    public static string Recusar(Uri desafio) => QueryHelpers.AddQueryString(LerPedido(desafio)["redirect_uri"],
        new Dictionary<string, string?> { ["error"] = "server_error", ["state"] = LerPedido(desafio)["state"] });

    public static Dictionary<string, string> LerPedido(Uri desafio) =>
        QueryHelpers.ParseQuery(desafio.Query).ToDictionary(item => item.Key, item => item.Value.ToString());

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
    {
        if (ForaDoAr) throw new HttpRequestException("Provedor fora do ar.");
        switch (pedido.RequestUri!.AbsolutePath)
        {
            case "/.well-known/openid-configuration":
                return Json(new
                {
                    issuer = Emissor, authorization_endpoint = Emissor + "/o/oauth2/v2/auth",
                    token_endpoint = Emissor + "/token", jwks_uri = Emissor + "/certs",
                });
            case "/certs":
                var publica = Chave.Parameters;
                return Json(new { keys = new[] { new { kty = "RSA", use = "sig", alg = "RS256", kid = Chave.KeyId,
                    n = Base64UrlEncoder.Encode(publica.Modulus), e = Base64UrlEncoder.Encode(publica.Exponent) } } });
            case "/token":
                var formulario = QueryHelpers.ParseQuery(await pedido.Content!.ReadAsStringAsync(cancelamento));
                if (!codigos.TryRemove(formulario["code"].ToString(), out var autorizacao) ||
                    Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(formulario["code_verifier"].ToString())))
                        != autorizacao.Pedido["code_challenge"])
                    return Json(new { error = "invalid_grant" }, HttpStatusCode.BadRequest);
                return Json(new { access_token = "acesso", token_type = "Bearer", expires_in = 300, id_token = Assinar(autorizacao) });
            default:
                return new(HttpStatusCode.NotFound);
        }
    }

    private static string Assinar((Dictionary<string, string> Pedido, string Sub, string Email, bool Verificado) autorizacao) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Emissor,
            Audience = ClientId,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Subject = new ClaimsIdentity([new("sub", autorizacao.Sub), new("email", autorizacao.Email),
                new("email_verified", autorizacao.Verificado ? "true" : "false", ClaimValueTypes.Boolean),
                new("nonce", autorizacao.Pedido["nonce"])]),
            SigningCredentials = new(Chave, SecurityAlgorithms.RsaSha256),
        });

    private static HttpResponseMessage Json(object corpo, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = JsonContent.Create(corpo) };
}
