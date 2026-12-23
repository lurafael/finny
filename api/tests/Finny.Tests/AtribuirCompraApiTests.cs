using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Finny.Tests;

public sealed partial class AtribuirCompraApiTests : IDisposable
{
    private const string Dezembro = "2026-12";
    private static readonly Guid ContaLocal = Guid.Parse("8adfc530-38ad-408a-bd09-a936722277d2");
    private static readonly Guid Você = Guid.Empty;
    private static readonly Guid Ana = Guid.Parse("a0000000-38ad-408a-bd09-a936722277d2");
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-atribuir-{Guid.NewGuid():N}.db");
    private readonly OrigemDeTeste origem = new();

    [Fact(DisplayName = "ATR-01 transfere R$ 100,00 de Você para outra pessoa na linha e em Totais")]
    public async Task TransferirValor()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var antes = await Consultar(cliente);
        Assert.Equal([("Você", "150.00")], Totais(antes));

        var depois = await Atribuir(cliente, Linha(antes, "Mercado"), Ana);
        Assert.Equal("Ana", Linha(depois, "Mercado").GetProperty("responsavel").GetString());
        Assert.Equal("Você", Linha(depois, "Farmácia").GetProperty("responsavel").GetString());
        Assert.Equal([("Você", "50.00"), ("Ana", "100.00")], Totais(depois));
        Assert.Equal(depois.GetRawText(), (await Consultar(cliente)).GetRawText());
    }

    [Fact(DisplayName = "ATR-02 mantém a ocorrência no mesmo cartão e o total da fatura")]
    public async Task PreservarFatura()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var antes = await Consultar(cliente);
        var depois = await Atribuir(cliente, Linha(antes, "Mercado"), Ana);
        Assert.Equal("150.00", Decimal(depois.GetProperty("total")));
        Assert.Equal(Cartoes(antes), Cartoes(depois));
        Assert.Equal(2, await Contar("lancamentos"));

        static (string?, string?, string)[] Cartoes(JsonElement fatura) => [.. fatura.GetProperty("cartoes").EnumerateArray()
            .Select(cartao => (cartao.GetProperty("id").GetString(), Decimal(cartao.GetProperty("subtotal")),
                string.Join(',', cartao.GetProperty("lancamentos").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()))))];
    }

    [Fact(DisplayName = "ATR-08 compras gravadas antes da migração começam em Você")]
    public async Task MigrarBancoAnterior()
    {
        await using (var host = Host())
        {
            using var cliente = host.CreateClient();
            await Importar(cliente);
        }
        await Executar("""
            DROP TABLE atribuicoes_lancamento;
            DROP TABLE responsaveis;
            DELETE FROM __EFMigrationsHistory WHERE MigrationId IN ('202612210009_AtribuicaoDeCompras', '202612220020_OcultacaoDeLancamentos', '202612230021_AtribuicaoDeEstornos');
            """);

        await using var atualizado = Host();
        using var navegador = atualizado.CreateClient();
        var fatura = await Consultar(navegador);
        Assert.Equal([("Você", "150.00")], Totais(fatura));
        Assert.All(Linhas(fatura), item =>
        {
            Assert.Equal("Você", item.GetProperty("responsavel").GetString());
            Assert.Equal(Você, item.GetProperty("atribuicao").GetProperty("responsavelId").GetGuid());
            Assert.Equal(0, item.GetProperty("atribuicao").GetProperty("versao").GetInt32());
        });
        await using var escopo = atualizado.Services.CreateAsyncScope();
        Assert.Empty(await escopo.ServiceProvider.GetRequiredService<BancoFinny>().Database.GetPendingMigrationsAsync());
    }

    [Fact(DisplayName = "ATR-19 distribui cada categoria por responsável e fecha com o total em todas as colunas")]
    public async Task DistribuirPorCategoria()
    {
        origem.Cobrancas =
        [
            Compra("mercado", "Mercado", 10000), Compra("farmacia", "Farmácia", 5000),
            Compra("curso", "Curso 02/10", 3000) with { Parcela = 2, TotalParcelas = 10 },
            Compra("juros", "Juros", 700) with { Natureza = Natureza.Encargo },
            Compra("avulso", "Estorno avulso", -1200) with { Natureza = Natureza.Estorno },
        ];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var fatura = await Atribuir(cliente, Linha(await Consultar(cliente), "Mercado"), Ana);
        fatura = await Atribuir(cliente, Linha(fatura, "Curso 02/10"), Ana);

        Assert.Equal(["Parcelados e recorrentes 0.00", "Compras do mês 50.00", "Estornos e encargos -5.00"], Celulas(0));
        Assert.Equal(["Parcelados e recorrentes 30.00", "Compras do mês 100.00", "Estornos e encargos 0.00"], Celulas(1));
        Assert.Equal([("Você", "45.00"), ("Ana", "130.00")], Totais(fatura));
        Assert.Equal(["Parcelados e recorrentes 30.00", "Compras do mês 150.00", "Estornos e encargos -5.00"],
            Categorias(fatura));
        Assert.Equal("175.00", Decimal(fatura.GetProperty("total")));

        string[] Celulas(int indice) => Categorias(fatura.GetProperty("totaisPorResponsavel")[indice]);
        static string[] Categorias(JsonElement dono) => [.. dono.GetProperty("categorias").EnumerateArray()
            .Select(item => $"{item.GetProperty("nome").GetString()} {Decimal(item.GetProperty("valor"))}")];
    }

    [Fact(DisplayName = "ATR-19 sem valor conhecido não apresenta distribuição")]
    public async Task OmitirDistribuicaoIndisponivel()
    {
        origem.Cobrancas = [];
        origem.Completa = false;
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var fatura = await Consultar(cliente);
        Assert.Equal(JsonValueKind.Null, fatura.GetProperty("total").ValueKind);
        Assert.Empty(Totais(fatura));
    }

    private static CobrancaBancaria Compra(string referencia, string descricao, long centavos) => new(
        "item", "c1", referencia, null, "2345", null, descricao, new(2026, 12, 10), centavos, Natureza.Compra,
        Dezembro, null, null, null, null);

    private static async Task Importar(HttpClient cliente)
    {
        using var resposta = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static Task<JsonElement> Consultar(HttpClient cliente) =>
        cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta");

    private static string Caminho(Guid lancamento) => $"/api/faturas/aberta/lancamentos/{lancamento}/atribuicao";
    private static string Caminho(JsonElement linha) => Caminho(linha.GetProperty("id").GetGuid());
    private static int Versao(JsonElement linha) => linha.GetProperty("atribuicao").GetProperty("versao").GetInt32();

    private static async Task<JsonElement> Atribuir(HttpClient cliente, JsonElement linha, Guid responsavel)
    {
        using var resposta = await cliente.PostAsJsonAsync(Caminho(linha), new { versao = Versao(linha), responsavelId = responsavel });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await resposta.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static IEnumerable<JsonElement> Linhas(JsonElement fatura) => fatura.GetProperty("cartoes").EnumerateArray()
        .SelectMany(cartao => cartao.GetProperty("lancamentos").EnumerateArray())
        .SelectMany<JsonElement, JsonElement>(item => item.GetProperty("itens") is { ValueKind: JsonValueKind.Array } itens
            ? itens.EnumerateArray() : [item]);

    private static JsonElement Linha(JsonElement fatura, string descricao) =>
        Assert.Single(Linhas(fatura), item => item.GetProperty("descricao").GetString() == descricao);

    private static (string?, string?)[] Totais(JsonElement fatura) => [.. fatura.GetProperty("totaisPorResponsavel").EnumerateArray()
        .Select(item => (item.GetProperty("responsavel").GetProperty("nome").GetString(), Decimal(item.GetProperty("valor"))))];

    private static string? Decimal(JsonElement valor) => valor.GetProperty("decimal").GetString();

    private Task Cadastrar(Guid id, string nome, Guid? conta = null) => Executar(
        $"INSERT INTO responsaveis VALUES ('{Texto(conta ?? ContaLocal)}', '{Texto(id)}', '{nome}', '{nome.ToUpperInvariant()}')");

    // O provedor do SQLite grava os identificadores em maiúsculas.
    private static string Texto(Guid id) => id.ToString().ToUpperInvariant();

    private async Task Executar(string sql)
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        await comando.ExecuteNonQueryAsync();
    }

    private async Task<long> Contar(string tabela)
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = $"SELECT COUNT(*) FROM {tabela}";
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    private WebApplicationFactory<Program> Host(Action<IServiceCollection>? configurar = null, Guid? conta = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Finny:Banco", banco);
            builder.UseSetting("Finny:Conta", (conta ?? ContaLocal).ToString());
            builder.UseSetting("Finny:Chaves", banco + "-chaves");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IOrigemCobrancas>();
                services.AddSingleton<IOrigemCobrancas>(new OrigemComPrevisao(origem));
                (configurar ?? SessaoDeTeste.EntrarComoAdm)(services);
            });
        });

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var arquivo in new[] { banco, banco + "-wal", banco + "-shm" }) File.Delete(arquivo);
        if (Directory.Exists(banco + "-chaves")) Directory.Delete(banco + "-chaves", recursive: true);
    }

    /// <summary>Uma fatura aberta com R$ 150,00 em compras, que cada cenário pode trocar.</summary>
    private sealed class OrigemDeTeste : IOrigemCobrancas
    {
        public CobrancaBancaria[] Cobrancas { get; set; } =
            [Compra("mercado", "Mercado", 10000), Compra("farmacia", "Farmácia", 5000)];
        public CicloBancario[] Ciclos { get; set; } = [new("item", "c1", "Banco Exemplo", "2345", null, Dezembro, null)];
        public bool Completa { get; set; } = true;

        /// <summary>Segura a leitura para simular uma atualização em andamento.</summary>
        public Task Espera { get; set; } = Task.CompletedTask;

        public async Task<LeituraBancaria> LerAsync(CancellationToken cancelamento)
        {
            await Espera;
            return new(Ciclos, Cobrancas,
                [new("item", "c1", "Banco Exemplo", Completa, Completa ? null : "Sem resposta.")]);
        }
    }
}
