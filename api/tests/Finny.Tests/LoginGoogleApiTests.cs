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
        Assert.Equal("openid email", pedido["scope"]);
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

    [Theory(DisplayName = "AUTH-09 confirmar e desfazer estorno exigem sessão ADM e token antifalsificação")]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task ProtegerAjusteDeEstorno(string metodo)
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        var caminho = $"/api/faturas/aberta/estornos-sugeridos/{Guid.NewGuid()}";
        var metodoHttp = new HttpMethod(metodo);

        using var semSessao = await Escrever(navegador, caminho, metodoHttp);
        Assert.Equal(HttpStatusCode.Unauthorized, semSessao.StatusCode);
        Assert.Empty(await semSessao.Content.ReadAsByteArrayAsync());

        await Entrar(navegador);
        using var pedidoSemToken = new HttpRequestMessage(metodoHttp, caminho);
        using var semToken = await navegador.SendAsync(pedidoSemToken);
        Assert.Equal(HttpStatusCode.BadRequest, semToken.StatusCode);

        using var comToken = await Escrever(navegador, caminho, metodoHttp);
        Assert.Equal(HttpStatusCode.Conflict, comToken.StatusCode);

        using var saida = await Escrever(navegador, "/api/auth/sair");
        Assert.Equal(HttpStatusCode.NoContent, saida.StatusCode);
        using var aposSaida = await Escrever(navegador, caminho, metodoHttp);
        Assert.Equal(HttpStatusCode.Unauthorized, aposSaida.StatusCode);
        Assert.Empty(await aposSaida.Content.ReadAsByteArrayAsync());
    }

    [Fact(DisplayName = "AUTH-02 o sub configurado identifica a ADM mesmo com outro e-mail")]
    public async Task ReconhecerPeloSub()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        var tentativa = await AbrirNoGoogle(navegador);
        using var janela = await navegador.GetAsync(google.Autorizar(tentativa.Desafio, Adm, "novo-endereco@exemplo.com"));
        Assert.Equal("autorizada", await Estado(navegador, tentativa.Id));
    }

    [Fact(DisplayName = "AUTH-02 sem ADM configurada nenhuma conta abre tentativa nem é promovida")]
    public async Task ExigirAdmConfigurada()
    {
        await using var host = Host(subDaAdm: "");
        using var navegador = Navegador(host);
        using var criada = await Escrever(navegador, "/api/auth/tentativas");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, criada.StatusCode);
        using var fatura = await navegador.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.Unauthorized, fatura.StatusCode);
    }

    [Theory(DisplayName = "AUTH-04 outra identidade não recebe sessão, mesmo com o e-mail da ADM")]
    [InlineData("outra-conta")]
    [InlineData("SUB-DA-ADM")]
    public async Task RecusarOutraConta(string sub)
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        var tentativa = await AbrirNoGoogle(navegador);
        using var janela = await navegador.GetAsync(google.Autorizar(tentativa.Desafio, sub, EmailDaAdm));
        Assert.Equal("recusada", await Estado(navegador, tentativa.Id));
        await ExigirSemSessao(navegador, tentativa.Id);

        await Entrar(navegador);
        Assert.Equal("autenticada", (await Sessao(navegador)).GetProperty("estado").GetString());
    }

    [Fact(DisplayName = "AUTH-05 um retorno inválido do Google não cria sessão")]
    public async Task RecusarRetornoInvalido()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        var tentativa = await AbrirNoGoogle(navegador);
        var pedido = ProvedorDeTeste.LerPedido(tentativa.Desafio);
        foreach (var retorno in new[]
        {
            "/signin-oidc",
            "/signin-oidc?code=inventado",
            "/signin-oidc?code=inventado&state=inventado",
            $"/signin-oidc?code=inventado&state={Uri.EscapeDataString(pedido["state"])}",
        })
        {
            using var janela = await navegador.GetAsync(retorno);
        }
        Assert.Equal("falha", await Estado(navegador, tentativa.Id));
        await ExigirSemSessao(navegador, tentativa.Id);
    }

    [Fact(DisplayName = "AUTH-05 o retorno de outra tentativa ou de outro navegador é rejeitado")]
    public async Task RecusarRetornoNaoCorrelacionado()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        using var estranho = Navegador(host);
        var tentativa = await AbrirNoGoogle(navegador);
        var retorno = google.Autorizar(tentativa.Desafio, Adm);

        var propria = await AbrirNoGoogle(estranho);
        using var janela = await estranho.GetAsync(retorno);
        Assert.Equal("aguardando", await Estado(estranho, propria.Id));
        await ExigirSemSessao(estranho, propria.Id);
        await ExigirSemSessao(estranho, tentativa.Id);
        using var espiada = await estranho.GetAsync($"/api/auth/tentativas/{tentativa.Id}");
        Assert.Equal(HttpStatusCode.NotFound, espiada.StatusCode);
        Assert.Equal("aguardando", await Estado(navegador, tentativa.Id));
    }

    [Fact(DisplayName = "AUTH-05 repetir o retorno ou a conclusão não abre outra sessão")]
    public async Task ConsumirUmaVez()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        var tentativa = await AbrirNoGoogle(navegador);
        var retorno = google.Autorizar(tentativa.Desafio, Adm);
        using var primeira = await navegador.GetAsync(retorno);
        using var repetida = await navegador.GetAsync(retorno);
        Assert.Equal("autorizada", await Estado(navegador, tentativa.Id));

        var token = (await Sessao(navegador)).GetProperty("antifalsificacao").GetString()!;
        var respostas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
        {
            var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/auth/tentativas/{tentativa.Id}/concluir");
            pedido.Headers.Add("X-Finny-Antifalsificacao", token);
            return navegador.SendAsync(pedido);
        }));
        Assert.Single(respostas, item => item.IsSuccessStatusCode);
        Assert.Equal(1, await ContarSessoes());

        using var tardia = await navegador.GetAsync(retorno);
        using var novaConclusao = await Escrever(navegador, $"/api/auth/tentativas/{tentativa.Id}/concluir");
        Assert.Equal(HttpStatusCode.Conflict, novaConclusao.StatusCode);
        Assert.Equal(1, await ContarSessoes());
    }

    [Theory(DisplayName = "AUTH-07 o retorno de uma tentativa cancelada não cria sessão")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RejeitarRetornoAposCancelar(bool retornoAntes)
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        var tentativa = await AbrirNoGoogle(navegador);
        var retorno = google.Autorizar(tentativa.Desafio, Adm);
        if (retornoAntes) (await navegador.GetAsync(retorno)).Dispose();
        for (var vez = 0; vez < 2; vez++)
        {
            using var cancelada = await Escrever(navegador, $"/api/auth/tentativas/{tentativa.Id}/cancelar");
            Assert.Equal("cancelada", (await cancelada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("estado").GetString());
        }
        if (!retornoAntes) (await navegador.GetAsync(retorno)).Dispose();
        Assert.Equal("cancelada", await Estado(navegador, tentativa.Id));
        await ExigirSemSessao(navegador, tentativa.Id);
    }

    [Fact(DisplayName = "AUTH-08 o erro do Google encerra a tentativa e permite outra")]
    public async Task RecuperarErroDoGoogle()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        var tentativa = await AbrirNoGoogle(navegador);
        using var janela = await navegador.GetAsync(ProvedorDeTeste.Recusar(tentativa.Desafio));
        Assert.Equal("falha", await Estado(navegador, tentativa.Id));
        await ExigirSemSessao(navegador, tentativa.Id);
        await Entrar(navegador);
    }

    [Fact(DisplayName = "AUTH-08 o Google fora do ar encerra a tentativa com falha")]
    public async Task InformarGoogleForaDoAr()
    {
        google.ForaDoAr = true;
        await using var host = Host();
        using var navegador = Navegador(host);
        using var criada = await Escrever(navegador, "/api/auth/tentativas");
        var tentativa = await criada.Content.ReadFromJsonAsync<JsonElement>();
        using var janela = await navegador.GetAsync(tentativa.GetProperty("janela").GetString());
        Assert.Equal(HttpStatusCode.OK, janela.StatusCode);
        Assert.Equal("falha", await Estado(navegador, tentativa.GetProperty("id").GetString()!));
    }

    [Theory(DisplayName = "AUTH-08 a tentativa vencida falha e rejeita retorno e conclusão")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EncerrarNoPrazo(bool retornoAntes)
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        var tentativa = await AbrirNoGoogle(navegador);
        var retorno = google.Autorizar(tentativa.Desafio, Adm);
        if (retornoAntes) (await navegador.GetAsync(retorno)).Dispose();
        relogio.Agora += TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(1);
        Assert.Equal(retornoAntes ? "autorizada" : "aguardando", await Estado(navegador, tentativa.Id));
        relogio.Agora += TimeSpan.FromSeconds(1);
        Assert.Equal("falha", await Estado(navegador, tentativa.Id));
        if (!retornoAntes) (await navegador.GetAsync(retorno)).Dispose();
        await ExigirSemSessao(navegador, tentativa.Id);
        await Entrar(navegador);
    }

    [Fact(DisplayName = "AUTH-11 Sair revoga a sessão também para outra aba e permite novo login")]
    public async Task RevogarAoSair()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        using var outraAba = host.CreateClient(new() { BaseAddress = new("https://localhost"), HandleCookies = false });
        outraAba.DefaultRequestHeaders.Add("Cookie", await Entrar(navegador));
        using (var antes = await outraAba.GetAsync("/api/faturas/aberta")) Assert.Equal(HttpStatusCode.OK, antes.StatusCode);

        for (var vez = 0; vez < 2; vez++)
        {
            using var saida = await Escrever(navegador, "/api/auth/sair");
            Assert.Equal(HttpStatusCode.NoContent, saida.StatusCode);
        }
        using var depois = await outraAba.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.Unauthorized, depois.StatusCode);
        Assert.Equal("ausente", (await Sessao(navegador)).GetProperty("estado").GetString());
        Assert.Equal(0, await ContarSessoes());

        await Entrar(navegador);
        using var novamente = await navegador.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.OK, novamente.StatusCode);
    }

    [Fact(DisplayName = "AUTH-12 a sessão termina no prazo absoluto, mesmo em uso")]
    public async Task ExpirarNoPrazo()
    {
        await using var host = Host();
        using var navegador = Navegador(host);
        await Entrar(navegador);
        relogio.Agora += TimeSpan.FromHours(8) - TimeSpan.FromSeconds(2);
        using (var emUso = await navegador.GetAsync("/api/faturas/aberta")) Assert.Equal(HttpStatusCode.OK, emUso.StatusCode);
        relogio.Agora += TimeSpan.FromSeconds(2);
        using var expirada = await navegador.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.Unauthorized, expirada.StatusCode);
        using var escrita = await Escrever(navegador, "/api/pluggy/atualizacoes");
        Assert.Equal(HttpStatusCode.Unauthorized, escrita.StatusCode);
        Assert.Equal(0, origem.Leituras);
        Assert.Equal("expirada", (await Sessao(navegador)).GetProperty("estado").GetString());

        await Entrar(navegador);
        Assert.Equal(1, await ContarSessoes());
    }

    [Fact(DisplayName = "AUTH-12 a sessão válida continua após reiniciar com o mesmo banco e as mesmas chaves")]
    public async Task PreservarNoReinicio()
    {
        string cookie;
        await using (var host = Host())
        {
            using var navegador = Navegador(host);
            cookie = await Entrar(navegador);
        }
        async Task<HttpStatusCode> ConsultarEm(string subDaAdm)
        {
            await using var host = Host(subDaAdm);
            using var cliente = host.CreateClient(new() { BaseAddress = new("https://localhost"), HandleCookies = false });
            cliente.DefaultRequestHeaders.Add("Cookie", cookie);
            using var fatura = await cliente.GetAsync("/api/faturas/aberta");
            return fatura.StatusCode;
        }
        Assert.Equal(HttpStatusCode.OK, await ConsultarEm(Adm));
        // Trocar a ADM configurada encerra o acesso da anterior.
        Assert.Equal(HttpStatusCode.Unauthorized, await ConsultarEm("outra-adm"));
        relogio.Agora += TimeSpan.FromHours(8);
        Assert.Equal(HttpStatusCode.Unauthorized, await ConsultarEm(Adm));
    }

    private async Task ExigirSemSessao(HttpClient navegador, string tentativa)
    {
        using var conclusao = await Escrever(navegador, $"/api/auth/tentativas/{tentativa}/concluir");
        Assert.Equal(HttpStatusCode.Conflict, conclusao.StatusCode);
        Assert.Equal("ausente", (await Sessao(navegador)).GetProperty("estado").GetString());
        using var fatura = await navegador.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.Unauthorized, fatura.StatusCode);
        Assert.Equal(0, await ContarSessoes());
    }

    private async Task<long> ContarSessoes()
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var consulta = conexao.CreateCommand();
        consulta.CommandText = "SELECT COUNT(*) FROM sessoes";
        return (long)(await consulta.ExecuteScalarAsync())!;
    }

    /// <summary>Faz o login completo e devolve o cookie da sessão, para outra aba ou outro processo.</summary>
    private async Task<string> Entrar(HttpClient navegador)
    {
        var tentativa = await AbrirNoGoogle(navegador);
        using var janela = await navegador.GetAsync(google.Autorizar(tentativa.Desafio, Adm, EmailDaAdm));
        using var conclusao = await Escrever(navegador, $"/api/auth/tentativas/{tentativa.Id}/concluir");
        Assert.Equal(HttpStatusCode.NoContent, conclusao.StatusCode);
        return conclusao.Headers.GetValues("Set-Cookie").Single(item => item.StartsWith("finny.sessao=")).Split(';')[0];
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

    private static async Task<HttpResponseMessage> Escrever(HttpClient navegador, string caminho, HttpMethod? metodo = null)
    {
        using var pedido = new HttpRequestMessage(metodo ?? HttpMethod.Post, caminho);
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
                services.AddSingleton<IOrigemCobrancas>(new OrigemComPrevisao(origem));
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
