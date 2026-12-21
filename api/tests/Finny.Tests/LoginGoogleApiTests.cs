using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Finny.Tests;

public sealed class LoginGoogleApiTests : IDisposable
{
    private const string Adm = "sub-da-adm";
    private const string EmailDaAdm = "adm@exemplo.com";
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-login-{Guid.NewGuid():N}.db");
    private readonly ProvedorDeTeste google = new();
    private readonly OrigemContada origem = new();
    private readonly RelogioDeTeste relogio = new();

    [Fact(DisplayName = "AUTH-03 a conta ADM recebe uma sessão própria e consulta a fatura")]
    public async Task EntrarComoAdm()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        var tentativa = await AbrirNoGoogle(navegador);
        var pedido = ProvedorDeTeste.LerPedido(tentativa.Desafio);
        Assert.Equal("code", pedido["response_type"]);
        Assert.Equal("openid", pedido["scope"]);
        Assert.Equal("https://localhost/signin-oidc", pedido["redirect_uri"]);

        using var janela = await navegador.GetAsync(google.Autorizar(tentativa.Desafio, Adm));
        Assert.Equal(HttpStatusCode.OK, janela.StatusCode);
        Assert.DoesNotContain(Adm, await janela.Content.ReadAsStringAsync());
        Assert.Equal("autorizada", await Estado(navegador, tentativa.Id));
        Assert.Equal("ausente", (await Sessao(navegador)).GetProperty("estado").GetString());

        using var conclusao = await Escrever(navegador, $"/api/auth/tentativas/{tentativa.Id}/concluir");
        Assert.Equal(HttpStatusCode.NoContent, conclusao.StatusCode);
        var cookie = Assert.Single(conclusao.Headers.GetValues("Set-Cookie"), item => item.StartsWith("finny.sessao="));
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.DoesNotContain("domain", cookie);

        var sessao = await Sessao(navegador);
        Assert.Equal("autenticada", sessao.GetProperty("estado").GetString());
        Assert.Equal(relogio.Agora.AddHours(8).ToUnixTimeSeconds(), sessao.GetProperty("expiraEm").GetDateTimeOffset().ToUnixTimeSeconds());
        using var fatura = await navegador.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.OK, fatura.StatusCode);
        Assert.True(fatura.Headers.CacheControl!.NoStore);
        using var atualizacao = await Escrever(navegador, "/api/pluggy/atualizacoes");
        Assert.Equal(HttpStatusCode.OK, atualizacao.StatusCode);
        Assert.Equal(1, origem.Leituras);
    }

    [Fact(DisplayName = "AUTH-09 leitura e atualização sem sessão respondem 401 sem dados nem importação")]
    public async Task RecusarSemSessao()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        using var leitura = await navegador.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.Unauthorized, leitura.StatusCode);
        Assert.Empty(await leitura.Content.ReadAsByteArrayAsync());
        using var direta = await navegador.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.Unauthorized, direta.StatusCode);
        using var comToken = await Escrever(navegador, "/api/pluggy/atualizacoes");
        Assert.Equal(HttpStatusCode.Unauthorized, comToken.StatusCode);
        Assert.Empty(await comToken.Content.ReadAsByteArrayAsync());
        Assert.Equal(0, origem.Leituras);
    }

    [Fact(DisplayName = "AUTH-09 escrita com sessão e sem token antifalsificação não executa a importação")]
    public async Task ExigirAntifalsificacao()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        await Entrar(navegador);
        using var resposta = await navegador.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(0, origem.Leituras);
    }

    private async Task Entrar(HttpClient navegador)
    {
        var tentativa = await AbrirNoGoogle(navegador);
        using var janela = await navegador.GetAsync(google.Autorizar(tentativa.Desafio, Adm, EmailDaAdm));
        using var conclusao = await Escrever(navegador, $"/api/auth/tentativas/{tentativa.Id}/concluir");
        Assert.Equal(HttpStatusCode.NoContent, conclusao.StatusCode);
    }

    private static async Task<(string Id, Uri Desafio)> AbrirNoGoogle(HttpClient navegador)
    {
        using var criada = await Escrever(navegador, "/api/auth/tentativas");
        Assert.Equal(HttpStatusCode.OK, criada.StatusCode);
        var tentativa = await criada.Content.ReadFromJsonAsync<JsonElement>();
        using var desafio = await navegador.GetAsync(tentativa.GetProperty("janela").GetString());
        Assert.Equal(HttpStatusCode.Redirect, desafio.StatusCode);
        return (tentativa.GetProperty("id").GetString()!, desafio.Headers.Location!);
    }

    private static async Task<JsonElement> Sessao(HttpClient navegador) =>
        await navegador.GetFromJsonAsync<JsonElement>("/api/auth/sessao");

    private static async Task<string?> Estado(HttpClient navegador, string id) =>
        (await navegador.GetFromJsonAsync<JsonElement>($"/api/auth/tentativas/{id}")).GetProperty("estado").GetString();

    private static async Task<HttpResponseMessage> Escrever(HttpClient navegador, string caminho)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, caminho);
        pedido.Headers.Add("X-Finny-Antifalsificacao", (await Sessao(navegador)).GetProperty("antifalsificacao").GetString());
        return await navegador.SendAsync(pedido);
    }

    private static HttpClient Navegador(WebApplicationFactory<Program> host) => host.CreateClient(
        new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });

    private WebApplicationFactory<Program> Host(string subDaAdm = Adm) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Finny:Banco", banco);
            builder.UseSetting("Finny:Chaves", banco + "-chaves");
            builder.UseSetting("GOOGLE_CLIENT_ID", ProvedorDeTeste.ClientId);
            builder.UseSetting("GOOGLE_CLIENT_SECRET", "segredo-de-teste");
            builder.UseSetting("GOOGLE_ADM_SUB", subDaAdm);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IOrigemCobrancas>();
                services.AddSingleton<IOrigemCobrancas>(origem);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(relogio);
                services.Configure<OpenIdConnectOptions>("Google", opcoes => opcoes.BackchannelHttpHandler = google);
            });
        });

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var arquivo in new[] { banco, banco + "-wal", banco + "-shm" }) File.Delete(arquivo);
        if (Directory.Exists(banco + "-chaves")) Directory.Delete(banco + "-chaves", recursive: true);
    }

    private sealed class RelogioDeTeste : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private sealed class OrigemContada : IOrigemCobrancas
    {
        public int Leituras { get; private set; }

        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento)
        {
            Leituras++;
            return Task.FromResult(new LeituraBancaria([], [], [new("item", "credito", "Banco Exemplo", true, null)]));
        }
    }
}
