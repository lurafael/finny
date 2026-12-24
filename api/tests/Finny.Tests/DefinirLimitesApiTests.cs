using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Finny.Tests;

/// <summary>A gravação dos limites em Configurações. O Itaú tem R$ 100,00, e Gabi está cadastrada e começa sem cartão.</summary>
public sealed class DefinirLimitesApiTests : IDisposable
{
    private const string Catalogo = "/api/configuracoes/cartoes";
    private static readonly Guid Conta = Guid.Parse("8adfc530-38ad-408a-bd09-a936722277d2");
    private static readonly Guid Você = Guid.Empty;
    private static readonly Guid Gabi = Guid.Parse("a0000000-38ad-408a-bd09-a936722277d2");
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-limites-{Guid.NewGuid():N}.db");

    [Fact(DisplayName = "33 34 os limites gravados aparecem na coluna e na aba, também após reiniciar, e o branco tira o limite")]
    public async Task GravarELer()
    {
        await using (var host = Host())
        {
            using var cliente = await Preparar(host);
            await Vincular(cliente, Gabi);
            Assert.Equal("sem/sem v0", await Coluna(cliente, "Gabi"));
            Assert.Equal((HttpStatusCode.OK, "1600.00/200.00 v1"), await Limitar(cliente, Gabi, 160000, 20000, 0));
        }
        await using var reiniciado = Host();
        using var navegador = reiniciado.CreateClient();
        Assert.Equal("1600.00/200.00 v1", await Coluna(navegador, "Gabi"));
        Assert.Equal("dentro 50 100.00", await UsoDasCompras(navegador, Gabi));
        Assert.Equal((HttpStatusCode.OK, "1600.00/sem v2"), await Limitar(navegador, Gabi, 160000, null, 1));
        Assert.Null(await UsoDasCompras(navegador, Gabi));
        Assert.Equal((HttpStatusCode.OK, "sem/sem v3"), await Limitar(navegador, Gabi, null, null, 2));
    }

    [Fact(DisplayName = "33 Você também tem limite, e quem não tem cartão vinculado não tem aba nem limite")]
    public async Task ExigirCartao()
    {
        await using var host = Host();
        using var cliente = await Preparar(host);
        Assert.Null(await Coluna(cliente, "Você"));
        Assert.Equal(HttpStatusCode.Conflict, (await Limitar(cliente, Você, 1000, null, 0)).Status);
        await Vincular(cliente, Você);
        Assert.Equal((HttpStatusCode.OK, "sem/500.00 v1"), await Limitar(cliente, Você, null, 50000, 0));
        Assert.Equal("dentro 20 400.00", await UsoDasCompras(cliente, Você));
        Assert.Null(await Coluna(cliente, "Gabi"));
        Assert.Equal(HttpStatusCode.Conflict, (await Limitar(cliente, Gabi, 1000, null, 0)).Status);

        await Vincular(cliente, Gabi, versao: 1);
        Assert.Null(await Coluna(cliente, "Você"));
        using (var aba = await cliente.GetAsync($"/api/faturas/aberta?responsavelId={Você}")) Assert.Equal(HttpStatusCode.NotFound, aba.StatusCode);
        await Vincular(cliente, Você, versao: 2);
        Assert.Equal("sem/500.00 v1", await Coluna(cliente, "Você"));
    }

    [Theory(DisplayName = "34 zero, negativo e acima de R$ 999.999,99 são recusados no campo, sem gravar")]
    [InlineData(0)]
    [InlineData(-1000)]
    [InlineData(100_000_000)]
    public async Task RecusarValor(long centavos)
    {
        await using var host = Host();
        using var cliente = await Preparar(host);
        await Vincular(cliente, Gabi);
        using var recusa = await Enviar(cliente, Gabi, new { parceladosCentavos = centavos, comprasDoMesCentavos = 1000, versaoEsperada = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, recusa.StatusCode);
        Assert.Equal(["parceladosCentavos"], (await recusa.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").EnumerateObject().Select(campo => campo.Name));
        Assert.Equal("sem/sem v0", await Coluna(cliente, "Gabi"));
        Assert.Equal((HttpStatusCode.OK, "999999.99/0.01 v1"), await Limitar(cliente, Gabi, 99_999_999, 1, 0));
    }

    [Fact(DisplayName = "34 o corpo sem um dos campos responde 400 e o responsável desconhecido, 404")]
    public async Task RecusarPedido()
    {
        await using var host = Host();
        using var cliente = await Preparar(host);
        await Vincular(cliente, Gabi);
        using var incompleto = await Enviar(cliente, Gabi, new { parceladosCentavos = 1000, versaoEsperada = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, incompleto.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Limitar(cliente, Guid.NewGuid(), 1000, null, 0)).Status);
    }

    [Fact(DisplayName = "35 a versão antiga é recusada, e repetir o mesmo pedido devolve o que já foi gravado")]
    public async Task ConferirVersao()
    {
        await using var host = Host();
        using var cliente = await Preparar(host);
        await Vincular(cliente, Gabi);
        await Limitar(cliente, Gabi, 1000, null, 0);
        Assert.Equal((HttpStatusCode.OK, "10.00/sem v1"), await Limitar(cliente, Gabi, 1000, null, 0));
        Assert.Equal(HttpStatusCode.Conflict, (await Limitar(cliente, Gabi, 2000, null, 0)).Status);
        Assert.Equal("10.00/sem v1", await Coluna(cliente, "Gabi"));

        var disputa = await Task.WhenAll(new[] { 3000, 4000 }.Select(centavos => Limitar(cliente, Gabi, centavos, null, 1)));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], disputa.Select(item => item.Status).Order());
    }

    [Fact(DisplayName = "35 sem sessão a gravação responde 401 e, sem token, 400")]
    public async Task ProtegerEscrita()
    {
        await using (var aberto = Host())
        {
            using var cliente = await Preparar(aberto);
            await Vincular(cliente, Gabi);
        }
        await using var fechado = Host(_ => { });
        using var visitante = Seguro(fechado);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Limitar(visitante, Gabi, 1000, null, 0, await Token(visitante))).Status);
        await using var protegido = Host(SessaoDeTeste.EntrarComTokenReal);
        using var adm = Seguro(protegido);
        Assert.Equal(HttpStatusCode.BadRequest, (await Limitar(adm, Gabi, 1000, null, 0)).Status);
        Assert.Equal("sem/sem v0", await Coluna(adm, "Gabi"));
        Assert.Equal(HttpStatusCode.OK, (await Limitar(adm, Gabi, 1000, null, 0, await Token(adm))).Status);
    }

    private static async Task<(HttpStatusCode Status, string? Limites)> Limitar(
        HttpClient cliente, Guid pessoa, long? parcelados, long? compras, int versao, string? token = null)
    {
        using var resposta = await Enviar(cliente, pessoa,
            new { parceladosCentavos = parcelados, comprasDoMesCentavos = compras, versaoEsperada = versao }, token);
        return (resposta.StatusCode, resposta.IsSuccessStatusCode ? Exibir(await resposta.Content.ReadFromJsonAsync<JsonElement>()) : null);
    }

    private static async Task<HttpResponseMessage> Enviar(HttpClient cliente, Guid pessoa, object corpo, string? token = null)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/configuracoes/responsaveis/{pessoa}/limites") { Content = JsonContent.Create(corpo) };
        if (token is not null) pedido.Headers.Add("X-Finny-Antifalsificacao", token);
        return await cliente.SendAsync(pedido);
    }

    /// <summary>Os limites da coluna em Configurações. Nulo quando ela não oferece limites.</summary>
    private static async Task<string?> Coluna(HttpClient cliente, string nome)
    {
        var limites = (await cliente.GetFromJsonAsync<JsonElement>(Catalogo)).GetProperty("responsaveis").EnumerateArray()
            .Single(coluna => coluna.GetProperty("responsavel").GetProperty("nome").GetString() == nome).GetProperty("limites");
        return limites.ValueKind == JsonValueKind.Null ? null : Exibir(limites);
    }

    private static string Exibir(JsonElement limites)
    {
        string Valor(string campo) => limites.GetProperty(campo) is { ValueKind: JsonValueKind.Object } valor ? valor.GetProperty("decimal").GetString()! : "sem";
        return $"{Valor("parcelados")}/{Valor("comprasDoMes")} v{limites.GetProperty("versao")}";
    }

    private static async Task<string?> UsoDasCompras(HttpClient cliente, Guid pessoa)
    {
        var uso = (await cliente.GetFromJsonAsync<JsonElement>($"/api/faturas/aberta?responsavelId={pessoa}"))
            .GetProperty("resumoPessoal").GetProperty("gastos")[1].GetProperty("limite");
        return uso.ValueKind == JsonValueKind.Null ? null
            : $"{uso.GetProperty("situacao")} {uso.GetProperty("porcentagem")} {uso.GetProperty("diferenca").GetProperty("decimal")}";
    }

    /// <summary>Move o cartão e, com ele, a compra de R$ 100,00.</summary>
    private static async Task Vincular(HttpClient cliente, Guid dono, int versao = 0)
    {
        using var vinculo = await cliente.PostAsJsonAsync(Catalogo + "/vinculo", new { cartaoId = "item/itau/1234", responsavelId = dono, versaoEsperada = versao });
        Assert.Equal(HttpStatusCode.OK, vinculo.StatusCode);
        var compra = (await cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta")).GetProperty("cartoes")[0].GetProperty("lancamentos")[0];
        using var atribuicao = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{compra.GetProperty("id")}/atribuicao",
            new { responsavelId = dono, versao = compra.GetProperty("atribuicao").GetProperty("versao").GetInt32() });
        Assert.Equal(HttpStatusCode.OK, atribuicao.StatusCode);
    }

    private async Task<HttpClient> Preparar(WebApplicationFactory<Program> host)
    {
        var cliente = host.CreateClient();
        using var leitura = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, leitura.StatusCode);
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = $"INSERT INTO responsaveis VALUES ('{Conta.ToString().ToUpperInvariant()}', '{Gabi.ToString().ToUpperInvariant()}', 'Gabi', 'GABI')";
        await comando.ExecuteNonQueryAsync();
        return cliente;
    }

    private static HttpClient Seguro(WebApplicationFactory<Program> host) => host.CreateClient(new() { BaseAddress = new("https://localhost") });

    private static async Task<string?> Token(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<JsonElement>("/api/auth/sessao")).GetProperty("antifalsificacao").GetString();

    private WebApplicationFactory<Program> Host(Action<IServiceCollection>? configurar = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Finny:Banco", banco);
            builder.UseSetting("Finny:Conta", Conta.ToString());
            builder.UseSetting("Finny:Chaves", banco + "-chaves");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IOrigemCobrancas>();
                services.AddSingleton<IOrigemCobrancas>(new OrigemComPrevisao(new OrigemDeTeste()));
                (configurar ?? SessaoDeTeste.EntrarComoAdm)(services);
            });
        });

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var arquivo in new[] { banco, banco + "-wal", banco + "-shm" }) File.Delete(arquivo);
        if (Directory.Exists(banco + "-chaves")) Directory.Delete(banco + "-chaves", recursive: true);
    }

    private sealed class OrigemDeTeste : IOrigemCobrancas
    {
        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) => Task.FromResult(new LeituraBancaria(
            [new("item", "itau", "Itaú", "1234", null, "2026-12", null)],
            [new("item", "itau", "compra", null, "1234", null, "Mercado", new(2026, 12, 10), 10000, Natureza.Compra, "2026-12", null, null, null, null, null)],
            [new("item", "itau", "Itaú", true, null)]));
    }
}
