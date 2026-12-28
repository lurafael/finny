using System.Net;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.WebUtilities;
using Npgsql;

namespace Finny.Tests;

/// <summary>Spec 09 · S4b. O Finny no endereço publicado. Os casos levam o número do critério.</summary>
public sealed partial class LoginGoogleApiTests
{
    private const string Publicado = "https://finny-ficticio.vercel.app";

    [Fact(DisplayName = "25 publicado, o login, a sessão e as escritas funcionam atrás do HTTPS da hospedagem")]
    public async Task EntrarPublicado()
    {
        await using var host = HostPublicado();
        // A hospedagem entrega o pedido em HTTP. O cliente guarda os cookies como o navegador faria no HTTPS.
        using var navegador = host.CreateDefaultClient(new Uri(Publicado), new CookieContainerHandler(), new SemHttps());
        var tentativa = await AbrirNoGoogle(navegador);
        Assert.Equal(Publicado + "/signin-oidc", QueryHelpers.ParseQuery(tentativa.Desafio.Query)["redirect_uri"].ToString());
        (await navegador.GetAsync(google.Autorizar(tentativa.Desafio, Adm))).Dispose();
        using var conclusao = await Escrever(navegador, $"/api/auth/tentativas/{tentativa.Id}/concluir");
        Assert.Equal(HttpStatusCode.NoContent, conclusao.StatusCode);
        var cookie = Assert.Single(conclusao.Headers.GetValues("Set-Cookie"), item => item.StartsWith("finny.sessao="));
        Assert.Contains("secure", cookie);
        Assert.Contains("httponly", cookie);
        using var fatura = await navegador.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.OK, fatura.StatusCode);
    }

    [Theory(DisplayName = "25 publicado, só o próprio endereço atende e só ele pode gravar")]
    [InlineData("https://finny-ficticio.vercel.app", null, HttpStatusCode.OK)]
    [InlineData("https://localhost", null, HttpStatusCode.BadRequest)]
    [InlineData("https://finny-previa.vercel.app", null, HttpStatusCode.BadRequest)]
    [InlineData("https://finny-ficticio.vercel.app:8080", null, HttpStatusCode.BadRequest)]
    [InlineData("https://finny-ficticio.vercel.app", "https://outro.vercel.app", HttpStatusCode.Forbidden)]
    [InlineData("https://finny-ficticio.vercel.app", "http://finny-ficticio.vercel.app", HttpStatusCode.Forbidden)]
    public async Task AceitarSoOEndereco(string endereco, string? origemDoPedido, HttpStatusCode esperado)
    {
        await using var host = HostPublicado();
        using var cliente = host.CreateClient(new() { BaseAddress = new Uri(endereco) });
        using var pedido = new HttpRequestMessage(origemDoPedido is null ? HttpMethod.Get : HttpMethod.Post,
            origemDoPedido is null ? "/api/auth/sessao" : "/api/auth/sair");
        if (origemDoPedido is not null) pedido.Headers.Add("Origin", origemDoPedido);
        using var resposta = await cliente.SendAsync(pedido);
        Assert.Equal(esperado, resposta.StatusCode);
    }

    [Theory(DisplayName = "25 um endereço publicado incompleto ou sem HTTPS não abre")]
    [InlineData("finny-ficticio.vercel.app")]
    [InlineData("http://finny-ficticio.vercel.app")]
    [InlineData("https://finny-ficticio.vercel.app/entrar")]
    public async Task RecusarEnderecoErrado(string endereco)
    {
        await using var host = Host().WithWebHostBuilder(builder => builder.UseSetting("FINNY_ENDERECO", endereco));
        Assert.Contains("FINNY_ENDERECO", Assert.Throws<InvalidOperationException>(() => host.CreateClient()).Message);
    }

    [Fact(DisplayName = "36 depois da pausa, o primeiro pedido abre mesmo com as conexões antigas fechadas pelo banco")]
    public async Task AbrirDepoisDaPausa()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        await Entrar(navegador);
        (await navegador.GetAsync("/api/faturas/aberta")).EnsureSuccessStatusCode().Dispose();
        await banco.Executar("SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = current_database() AND pid <> pg_backend_pid()");
        relogio.Agora += TimeSpan.FromMinutes(5);
        var respostas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => navegador.GetAsync("/api/faturas/aberta")));
        Assert.All(respostas, resposta => Assert.Equal(HttpStatusCode.OK, resposta.StatusCode));
    }

    [Fact(DisplayName = "25 a conexão copiada do Neon é aceita, cifrada e com o certificado conferido")]
    public void LerConexaoDoNeon()
    {
        var lida = new NpgsqlConnectionStringBuilder(ConexaoDoBanco.Ler(
            "postgresql://dono:se%40nha%3Aficticia@ep-ficticio.sa-east-1.aws.neon.tech/finny?sslmode=require&channel_binding=require"));
        Assert.Equal(("ep-ficticio.sa-east-1.aws.neon.tech", 5432, "finny", "dono", "se@nha:ficticia"),
            (lida.Host, lida.Port, lida.Database, lida.Username, lida.Password));
        Assert.Equal(SslMode.VerifyFull, lida.SslMode);
        Assert.Equal(SslMode.VerifyFull, new NpgsqlConnectionStringBuilder(ConexaoDoBanco.Ler("Host=banco.exemplo.com;SSL Mode=Disable")).SslMode);
        foreach (var errada in new[] { "senha-ficticia", "Hots=x;Password=senha-ficticia", "postgresql://" })
            Assert.DoesNotContain("senha-ficticia", Assert.Throws<InvalidOperationException>(() => ConexaoDoBanco.Ler(errada)).Message);
    }

    private WebApplicationFactory<Program> HostPublicado() =>
        Host().WithWebHostBuilder(builder => builder.UseSetting("FINNY_ENDERECO", Publicado));

    private sealed class SemHttps : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
        {
            var original = pedido.RequestUri!;
            pedido.RequestUri = new UriBuilder(original) { Scheme = "http", Port = 80 }.Uri;
            var resposta = await base.SendAsync(pedido, cancelamento);
            pedido.RequestUri = original;
            return resposta;
        }
    }
}
