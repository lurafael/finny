using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Finny.Tests;

/// <summary>Spec 09 · S1. A ADM libera um e-mail, e outra conta do Google entra. Os casos levam o número do critério.</summary>
public sealed partial class AcessosApiTests : IDisposable
{
    private const string Adm = "sub-da-adm";
    private const string ContaDaGabi = "sub-da-gabi";
    private const string Email = "gabi@exemplo.com";
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-acessos-{Guid.NewGuid():N}.db");
    private readonly ProvedorDeTeste google = new();
    private readonly LogDeTeste log = new();

    [Fact(DisplayName = "1 2 4 5 o e-mail liberado aparece sem entrada, abre a sessão da pessoa e guarda a conta dela")]
    public async Task LiberarEEntrar()
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        Assert.Equal("adm", (await Sessao(adm)).GetProperty("papel").GetString());
        var gabi = await Cadastrar(adm, "Gabi");
        Assert.Equal(HttpStatusCode.OK, await Liberar(adm, gabi, $"  Gabi@Exemplo.com "));
        var liberado = Assert.Single(await Listar(adm));
        Assert.Equal((gabi, Email, false), (liberado.ResponsavelId, liberado.Email, liberado.JaEntrou));

        using var pessoa = await Entrar(host, ContaDaGabi, "GABI@exemplo.com");
        Assert.Equal(("convidada", "Gabi", Email), await Papel(pessoa));
        Assert.True(Assert.Single(await Listar(adm)).JaEntrou);
        using var fatura = await adm.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.OK, fatura.StatusCode);
    }

    [Theory(DisplayName = "3 o e-mail incompleto é recusado com o motivo no campo")]
    [InlineData("")]
    [InlineData("gabi")]
    [InlineData("gabi@exemplo")]
    [InlineData("gabi@@exemplo.com")]
    [InlineData("gabi silva@exemplo.com")]
    [InlineData("gabi@exemplo.com, mae@exemplo.com")]
    public async Task RecusarEmail(string email)
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        using var recusa = await Escrever(adm, "/api/acessos", new { responsavelId = gabi, email });
        Assert.Equal(HttpStatusCode.BadRequest, recusa.StatusCode);
        Assert.NotEmpty((await recusa.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").GetProperty("email")[0].GetString()!);
        Assert.Empty(await Listar(adm));
    }

    [Fact(DisplayName = "3 repetir o e-mail na mesma coluna é recusado, e em outra coluna ele vale")]
    public async Task RecusarRepetido()
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        await Liberar(adm, gabi, Email);
        using var repetido = await Escrever(adm, "/api/acessos", new { responsavelId = gabi, email = " GABI@exemplo.com" });
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Equal("Este e-mail já tem acesso a estes cartões.",
            (await repetido.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.NotFound, await Liberar(adm, Guid.NewGuid(), Email));
        Assert.Equal(HttpStatusCode.OK, await Liberar(adm, Guid.Empty, Email));

        using var pessoa = await Entrar(host, ContaDaGabi, Email);
        // A ADM aparece como Lucas para as outras contas (AD-104).
        Assert.Equal(("convidada", "Lucas e Gabi", Email), await Papel(pessoa));
    }

    [Fact(DisplayName = "5 outra conta com o mesmo e-mail não herda o acesso, e a primeira o mantém se o e-mail mudar")]
    public async Task ManterNaPrimeiraConta()
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        var mae = await Cadastrar(adm, "Mãe");
        await Liberar(adm, gabi, Email);
        using var primeira = await Entrar(host, ContaDaGabi, Email);
        Assert.Equal("convidada", (await Papel(primeira)).Papel);

        using var segunda = await Entrar(host, "outra-conta", Email);
        Assert.Equal(("semAcesso", null, Email), await Papel(segunda));
        // Uma liberação nova do mesmo e-mail continua sendo de quem já entrou com ele.
        await Liberar(adm, mae, Email);
        Assert.Equal("semAcesso", (await Papel(segunda)).Papel);
        Assert.Equal("Gabi e Mãe", (await Papel(primeira)).Nome);

        using var comOutroEmail = await Entrar(host, ContaDaGabi, "gabi.nova@exemplo.com");
        Assert.Equal(("convidada", "Gabi e Mãe", "gabi.nova@exemplo.com"), await Papel(comOutroEmail));
    }

    [Fact(DisplayName = "5 duas contas que chegam juntas com o mesmo e-mail não dividem o acesso")]
    public async Task LigarUmaVez()
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        using var primeira = await Entrar(host, ContaDaGabi, Email);
        using var segunda = await Entrar(host, "outra-conta", Email);
        await Liberar(adm, gabi, Email);
        var papeis = await Task.WhenAll(Papel(primeira), Papel(segunda), Papel(primeira), Papel(segunda));
        Assert.Equal(2, papeis.Count(item => item.Papel == "convidada"));
        Assert.Equal(papeis[0].Papel, papeis[2].Papel);
    }

    [Fact(DisplayName = "6 7 com a sessão aberta, liberar abre, remover fecha na chamada seguinte e liberar de novo reabre")]
    public async Task AcompanharASessaoAberta()
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        using var pessoa = await Entrar(host, ContaDaGabi, Email);
        Assert.Equal(("semAcesso", null, Email), await Papel(pessoa));

        await Liberar(adm, gabi, Email);
        var antesDaEntrada = Assert.Single(await Listar(adm));
        Assert.Equal("convidada", (await Papel(pessoa)).Papel);
        // A pessoa entrou depois que a ADM abriu a tela.
        Assert.Equal(HttpStatusCode.Conflict, await Remover(adm, antesDaEntrada));
        Assert.Equal("convidada", (await Papel(pessoa)).Papel);

        var emUso = Assert.Single(await Listar(adm));
        Assert.Equal(HttpStatusCode.NoContent, await Remover(adm, emUso));
        Assert.Equal(("semAcesso", null, Email), await Papel(pessoa));
        Assert.Equal("autenticada", (await Sessao(pessoa)).GetProperty("estado").GetString());
        Assert.Equal(HttpStatusCode.NotFound, await Remover(adm, emUso));

        await Liberar(adm, gabi, Email);
        Assert.Equal("convidada", (await Papel(pessoa)).Papel);
    }

    [Theory(DisplayName = "6 7 15 22 23 nenhuma rota privada responde a outra conta, salvo a fatura e as próprias configurações para quem tem cartões liberados")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FecharAsRotas(bool liberada)
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        if (liberada) await Liberar(adm, await Cadastrar(adm, "Gabi"), Email);
        using var pessoa = await Entrar(host, ContaDaGabi, Email);
        Assert.Equal(liberada ? "convidada" : "semAcesso", (await Papel(pessoa)).Papel);
        var antes = (await Listar(adm)).Count;

        var rotas = host.Services.GetServices<EndpointDataSource>().SelectMany(fonte => fonte.Endpoints).OfType<RouteEndpoint>().ToArray();
        var publicas = rotas.Where(rota => rota.Metadata.GetMetadata<IAllowAnonymous>() is not null).Select(rota => "/" + rota.RoutePattern.RawText!.TrimStart('/'));
        Assert.All(publicas, rota => Assert.Matches("^/(api/auth/|openapi/|configuracoes$)", rota));

        var privadas = rotas.Where(rota => rota.Metadata.GetMetadata<IAllowAnonymous>() is null).ToArray();
        Assert.True(privadas.Length > 15);
        // As rotas abertas à convidada. Cada exceção nova entra aqui de propósito (AD-108).
        string[] daConvidada = liberada ? RotasDaConvidada : [];
        Assert.All(daConvidada, aberta => Assert.Contains(privadas, rota => aberta.EndsWith(" /" + rota.RoutePattern.RawText!.TrimStart('/'))));
        foreach (var rota in privadas)
            foreach (var metodo in rota.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods)
            {
                var caminho = "/" + Regex.Replace(rota.RoutePattern.RawText!.TrimStart('/'), @"\{[^}]+\}", Guid.NewGuid().ToString());
                using var resposta = await Escrever(pessoa, caminho, new { }, new(metodo));
                if (daConvidada.Contains($"{metodo} /{rota.RoutePattern.RawText!.TrimStart('/')}"))
                {
                    // O identificador inventado e o corpo vazio só passam da entrada. O que ela alcança está em EdicaoDaConvidadaTests.
                    Assert.True(resposta.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest or HttpStatusCode.NotFound,
                        $"{metodo} {caminho} respondeu {resposta.StatusCode}");
                    continue;
                }
                Assert.True(resposta.StatusCode == HttpStatusCode.Forbidden, $"{metodo} {caminho} respondeu {resposta.StatusCode}");
                Assert.Empty(await resposta.Content.ReadAsByteArrayAsync());
            }
        Assert.Equal(antes, (await Listar(adm)).Count);

        using var saida = await Escrever(pessoa, "/api/auth/sair");
        Assert.Equal(HttpStatusCode.NoContent, saida.StatusCode);
        Assert.Equal("ausente", (await Sessao(pessoa)).GetProperty("estado").GetString());
    }

    [Fact(DisplayName = "7 9 14 16 a convidada recebe só a aba dela, 404 no que é de outra pessoa e 403 sem o acesso")]
    public async Task ConsultarSoOAlcance()
    {
        await using var host = Host(new OrigemComDoisCartoes());
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        await Vincular(adm, "item/itau/1234", gabi);
        await Vincular(adm, "item/nubank/5530", Guid.Empty);
        await Liberar(adm, gabi, Email);
        using var pessoa = await Entrar(host, ContaDaGabi, Email);

        var texto = await pessoa.GetStringAsync("/api/faturas/aberta");
        var fatura = JsonDocument.Parse(texto).RootElement;
        Assert.Equal((gabi, "30.00"), (fatura.GetProperty("abaAtiva").GetGuid(), fatura.GetProperty("total").GetProperty("decimal").GetString()));
        Assert.DoesNotContain("Nubank", texto);
        Assert.DoesNotContain("777", Regex.Replace(texto, "[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}", ""));
        Assert.Equal(HttpStatusCode.OK, await Abrir(pessoa, "?origem=da-pessoa"));
        foreach (var alheio in new[] { "?responsavelId=" + Guid.Empty, "?responsavelId=" + Guid.NewGuid(), "?cartaoId=item/nubank/5530",
            $"?responsavelId={gabi}&cartaoId=item/nubank/5530", "?mes=2020-01" })
            Assert.Equal(HttpStatusCode.NotFound, await Abrir(pessoa, alheio));

        await Vincular(adm, "item/itau/1234", Guid.Empty, versao: 1);
        Assert.Equal("semCartoesNoMes", (await pessoa.GetFromJsonAsync<JsonElement>("/api/faturas/aberta")).GetProperty("situacao").GetString());
        await Remover(adm, Assert.Single(await Listar(adm)));
        Assert.Equal(HttpStatusCode.Forbidden, await Abrir(pessoa, ""));
        Assert.Contains("Nubank", await adm.GetStringAsync("/api/faturas/aberta"));
    }

    [Fact(DisplayName = "8 o e-mail e a conta do Google não aparecem no log")]
    public async Task NaoRegistrarOEmail()
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        await Liberar(adm, gabi, Email);
        await Liberar(adm, gabi, Email);
        await Liberar(adm, gabi, "gabi@exemplo");
        using var pessoa = await Entrar(host, ContaDaGabi, Email);
        await Papel(pessoa);
        (await pessoa.GetAsync("/api/faturas/aberta")).Dispose();
        await Remover(adm, Assert.Single(await Listar(adm)));
        var entrada = Assert.Single(await Entraram(adm));
        await Escolher(adm, gabi, entrada);
        await Esquecer(adm, entrada);

        Assert.NotEmpty(log.Linhas);
        Assert.DoesNotContain(log.Linhas, linha => linha.Contains("gabi@", StringComparison.OrdinalIgnoreCase) || linha.Contains(ContaDaGabi));
    }

    [Fact(DisplayName = "26 27 quem entrou aparece com o e-mail atual, sem a ADM, e escolher libera só essa conta")]
    public async Task EscolherQuemEntrou()
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        Assert.Empty(await Entraram(adm));
        using var antes = await Entrar(host, ContaDaGabi, "antigo@exemplo.com");
        using var pessoa = await Entrar(host, ContaDaGabi, "GABI@exemplo.com");
        using var rafael = await Entrar(host, "sub-do-rafael", "rafael@exemplo.com");
        var entraram = await Entraram(adm);
        Assert.Equal([Email, "rafael@exemplo.com"], entraram.Select(item => item.Email));
        Assert.All(entraram, item => Assert.Empty(item.Alcanca));
        Assert.DoesNotContain("sub-d", await adm.GetStringAsync("/api/acessos"));
        Assert.Equal("semAcesso", (await Papel(pessoa)).Papel);

        Assert.Equal(HttpStatusCode.OK, await Escolher(adm, gabi, entraram[0]));
        Assert.True(Assert.Single(await Listar(adm)).JaEntrou);
        Assert.Equal([gabi], (await Entraram(adm))[0].Alcanca);
        Assert.Equal(HttpStatusCode.Conflict, await Escolher(adm, gabi, entraram[0]));
        Assert.Equal(HttpStatusCode.OK, await Escolher(adm, Guid.Empty, entraram[0]));
        Assert.Equal("Lucas e Gabi", (await Papel(pessoa)).Nome);
        Assert.Equal("semAcesso", (await Papel(rafael)).Papel);
    }

    [Fact(DisplayName = "27 28 se o e-mail muda de conta, a escolha antiga é recusada, e a conta nova só aparece sem acesso da anterior")]
    public async Task NaoTrocarDePessoa()
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        using var primeira = await Entrar(host, ContaDaGabi, Email);
        var daPrimeira = Assert.Single(await Entraram(adm));
        using var segunda = await Entrar(host, "outra-conta", Email);
        var daSegunda = Assert.Single(await Entraram(adm));
        Assert.NotEqual(daPrimeira.Id, daSegunda.Id);
        using var recusa = await Escrever(adm, "/api/acessos", new { responsavelId = gabi, email = Email, contaQueEntrou = daPrimeira.Id });
        Assert.Equal(HttpStatusCode.Conflict, recusa.StatusCode);
        Assert.Equal("Esta conta mudou. Confira a lista e escolha de novo.",
            (await recusa.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.Conflict, await Escolher(adm, gabi, daSegunda with { Email = "rafael@exemplo.com" }));
        Assert.Empty(await Listar(adm));

        // A primeira usa o acesso, e a segunda volta a entrar com o mesmo e-mail.
        await Liberar(adm, gabi, Email);
        Assert.Equal("convidada", (await Papel(primeira)).Papel);
        using var deNovo = await Entrar(host, "outra-conta", Email);
        Assert.Empty(await Entraram(adm));
        Assert.Equal(HttpStatusCode.Conflict, await Escolher(adm, Guid.Empty, daSegunda));
        Assert.Equal("semAcesso", (await Papel(deNovo)).Papel);

        await Remover(adm, Assert.Single(await Listar(adm)));
        Assert.Equal(HttpStatusCode.OK, await Escolher(adm, gabi, Assert.Single(await Entraram(adm))));
        Assert.Equal("convidada", (await Papel(deNovo)).Papel);
        Assert.Equal("semAcesso", (await Papel(primeira)).Papel);
    }

    [Fact(DisplayName = "26 29 apagar vale só para quem não acessa nada, e entrar de novo devolve à lista")]
    public async Task EsquecerQuemEntrou()
    {
        await using var host = Host();
        using var adm = await EntrarComoAdm(host);
        var gabi = await Cadastrar(adm, "Gabi");
        using var pessoa = await Entrar(host, ContaDaGabi, Email);
        var entrada = Assert.Single(await Entraram(adm));
        // A liberação digitada já conta, mesmo antes da próxima chamada da pessoa.
        await Liberar(adm, gabi, Email);
        Assert.Equal([gabi], Assert.Single(await Entraram(adm)).Alcanca);
        Assert.Equal(HttpStatusCode.Conflict, await Esquecer(adm, entrada));
        await Remover(adm, Assert.Single(await Listar(adm)));
        Assert.Equal(HttpStatusCode.NoContent, await Esquecer(adm, entrada));
        Assert.Equal(HttpStatusCode.NotFound, await Esquecer(adm, entrada));
        Assert.Empty(await Entraram(adm));
        Assert.Equal(HttpStatusCode.Conflict, await Escolher(adm, gabi, entrada));
        using var deNovo = await Entrar(host, ContaDaGabi, Email);
        Assert.Equal(Email, Assert.Single(await Entraram(adm)).Email);
    }

    private async Task<HttpClient> EntrarComoAdm(WebApplicationFactory<Program> host)
    {
        var adm = await Entrar(host, Adm, "adm@exemplo.com");
        // A conta do Finny nasce na primeira leitura.
        using var leitura = await Escrever(adm, "/api/pluggy/atualizacoes");
        Assert.Equal(HttpStatusCode.OK, leitura.StatusCode);
        return adm;
    }

    private async Task<HttpClient> Entrar(WebApplicationFactory<Program> host, string sub, string email)
    {
        var navegador = host.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
        using var criada = await Escrever(navegador, "/api/auth/tentativas");
        var tentativa = await criada.Content.ReadFromJsonAsync<JsonElement>();
        using var desafio = await navegador.GetAsync(tentativa.GetProperty("janela").GetString());
        using var janela = await navegador.GetAsync(google.Autorizar(desafio.Headers.Location!, sub, email, verificado: true));
        using var conclusao = await Escrever(navegador, $"/api/auth/tentativas/{tentativa.GetProperty("id").GetString()}/concluir");
        Assert.Equal(HttpStatusCode.NoContent, conclusao.StatusCode);
        return navegador;
    }

    private static async Task<Guid> Cadastrar(HttpClient adm, string nome)
    {
        using var resposta = await Escrever(adm, "/api/responsaveis", new { nome });
        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<HttpStatusCode> Liberar(HttpClient adm, Guid responsavelId, string email)
    {
        using var resposta = await Escrever(adm, "/api/acessos", new { responsavelId, email });
        return resposta.StatusCode;
    }

    private static async Task<HttpStatusCode> Abrir(HttpClient navegador, string consulta)
    {
        using var resposta = await navegador.GetAsync("/api/faturas/aberta" + consulta);
        return resposta.StatusCode;
    }

    private static async Task Vincular(HttpClient adm, string cartaoId, Guid responsavelId, int versao = 0)
    {
        using var resposta = await Escrever(adm, "/api/configuracoes/cartoes/vinculo", new { cartaoId, responsavelId, versaoEsperada = versao });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static async Task<HttpStatusCode> Remover(HttpClient adm, AcessoLiberado acesso)
    {
        using var resposta = await Escrever(adm, $"/api/acessos/{acesso.Id}/remover", new { versaoEsperada = acesso.Versao });
        return resposta.StatusCode;
    }

    private static async Task<List<AcessoLiberado>> Listar(HttpClient adm) =>
        [.. (await adm.GetFromJsonAsync<QuemAcessa>("/api/acessos"))!.Liberados];

    private static async Task<IReadOnlyList<ContaQueEntrou>> Entraram(HttpClient adm) =>
        (await adm.GetFromJsonAsync<QuemAcessa>("/api/acessos"))!.Entraram;

    private static async Task<HttpStatusCode> Escolher(HttpClient adm, Guid responsavelId, ContaQueEntrou conta)
    {
        using var resposta = await Escrever(adm, "/api/acessos", new { responsavelId, email = conta.Email, contaQueEntrou = conta.Id });
        return resposta.StatusCode;
    }

    private static async Task<HttpStatusCode> Esquecer(HttpClient adm, ContaQueEntrou conta)
    {
        using var resposta = await Escrever(adm, $"/api/acessos/contas/{conta.Id}/remover");
        return resposta.StatusCode;
    }

    private static async Task<(string? Papel, string? Nome, string? Email)> Papel(HttpClient navegador)
    {
        var sessao = await Sessao(navegador);
        return (sessao.GetProperty("papel").GetString(), sessao.GetProperty("nome").GetString(), sessao.GetProperty("email").GetString());
    }

    private static async Task<JsonElement> Sessao(HttpClient navegador) =>
        await navegador.GetFromJsonAsync<JsonElement>("/api/auth/sessao");

    private static async Task<HttpResponseMessage> Escrever(HttpClient navegador, string caminho, object? corpo = null, HttpMethod? metodo = null)
    {
        using var pedido = new HttpRequestMessage(metodo ?? HttpMethod.Post, caminho);
        pedido.Headers.Add("X-Finny-Antifalsificacao", (await Sessao(navegador)).GetProperty("antifalsificacao").GetString());
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        return await navegador.SendAsync(pedido);
    }

    private WebApplicationFactory<Program> Host(IOrigemCobrancas? origem = null, TimeProvider? relogio = null) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseSetting("Finny:Banco", banco);
        builder.UseSetting("Finny:Chaves", banco + "-chaves");
        builder.UseSetting("GOOGLE_CLIENT_ID", ProvedorDeTeste.ClientId);
        builder.UseSetting("GOOGLE_CLIENT_SECRET", "segredo-de-teste");
        builder.UseSetting("GOOGLE_ADM_SUB", Adm);
        builder.ConfigureLogging(registros => registros.AddProvider(log));
        builder.ConfigureServices(services =>
        {
            if (relogio is not null) services.RemoveAll<TimeProvider>().AddSingleton(relogio);
            services.RemoveAll<IOrigemCobrancas>();
            services.AddSingleton<IOrigemCobrancas>(new OrigemComPrevisao(origem ?? new OrigemVazia()));
            services.Configure<OpenIdConnectOptions>("Google", opcoes => opcoes.BackchannelHttpHandler = google);
        });
    });

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var arquivo in new[] { banco, banco + "-wal", banco + "-shm" }) File.Delete(arquivo);
        if (Directory.Exists(banco + "-chaves")) Directory.Delete(banco + "-chaves", recursive: true);
    }

    private sealed class OrigemVazia : IOrigemCobrancas
    {
        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) =>
            Task.FromResult(new LeituraBancaria([], [], [new("item", "credito", "Banco Exemplo", true, null)]));
    }

    /// <summary>Uma compra de R$ 30,00 no Itaú e uma de R$ 777,00 no Nubank.</summary>
    private sealed class OrigemComDoisCartoes : IOrigemCobrancas
    {
        private const string Mes = "2027-01";

        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) => Task.FromResult(new LeituraBancaria(
            [Ciclo("itau", "Itaú", "1234"), Ciclo("nubank", "Nubank", "5530")],
            [Compra("itau", "1234", "Padaria", 3000), Compra("nubank", "5530", "Oficina", 77700)],
            [new("item", "itau", "Itaú", true, null), new("item", "nubank", "Nubank", true, null)]));

        private static CicloBancario Ciclo(string credito, string banco, string final) => new("item", credito, banco, final, null, Mes, null);
        private static CobrancaBancaria Compra(string credito, string final, string descricao, long centavos) =>
            new("item", credito, "ref-" + credito, null, final, null, descricao, new(2026, 12, 10), centavos, Natureza.Compra, Mes, null, null, null, null);
    }

    private sealed class LogDeTeste : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Linhas { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Linhas.Enqueue(formatter(state, exception) + exception);
        public void Dispose() { }
    }
}
