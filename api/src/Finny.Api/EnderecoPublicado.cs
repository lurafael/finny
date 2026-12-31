using System.Net;

namespace Finny.Api;

/// <summary>
/// O endereço em que o Finny atende. Publicado, ele vem de <c>FINNY_ENDERECO</c>, e a hospedagem cuida do HTTPS. Sem essa
/// variável, o Finny só atende neste computador.
/// </summary>
internal sealed class EnderecoPublicado
{
    private readonly HostString? publicado;

    private EnderecoPublicado(HostString? publicado) => this.publicado = publicado;

    public static EnderecoPublicado Ler(IConfiguration configuracao)
    {
        if (configuracao["FINNY_ENDERECO"] is not { } texto || string.IsNullOrWhiteSpace(texto)) return new(null);
        if (!Uri.TryCreate(texto.Trim(), UriKind.Absolute, out var endereco) || endereco.Scheme != Uri.UriSchemeHttps ||
            endereco.PathAndQuery != "/" || endereco.UserInfo.Length > 0)
            throw new InvalidOperationException("Informe em FINNY_ENDERECO só o endereço publicado, como https://exemplo.vercel.app.");
        return new(new HostString(endereco.Authority));
    }

    public void Configurar(WebApplicationBuilder builder)
    {
        if (publicado is null)
        {
            builder.WebHost.ConfigureKestrel(kestrel => kestrel.ListenLocalhost(
                builder.Configuration.GetValue("Finny:Porta", 5183), endereco => endereco.UseHttps()));
            return;
        }
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Any, builder.Configuration.GetValue("PORT", 80)));
        // Os logs saem deste computador. Ficam os avisos, sem o detalhe de cada pedido nem diferenças de valor da fatura.
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.Logging.AddFilter("Finny", LogLevel.Warning);
    }

    /// <summary>Aceita só o próprio endereço. Publicado, o pedido chega sem o HTTPS que a hospedagem já tratou, e volta a tê-lo aqui.</summary>
    public bool Reconhecer(HttpRequest pedido)
    {
        if (publicado is not { } endereco) return pedido.Host.Host.ToLowerInvariant() is "localhost" or "127.0.0.1" or "[::1]" or "::1";
        if (!string.Equals(pedido.Host.Value, endereco.Value, StringComparison.OrdinalIgnoreCase)) return false;
        pedido.Scheme = Uri.UriSchemeHttps;
        return true;
    }
}
