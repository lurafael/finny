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

/// <summary>O Itaú é da Gabi, o Nubank é de Você e o Inter não tem responsável. O Mercado chegou antes de o Itaú ser da Gabi.</summary>
public sealed class ResponsavelNaChegadaTests : IDisposable
{
    private static readonly Guid Gabi = Guid.Parse("a0000000-38ad-408a-bd09-a936722277d2");
    private static readonly Guid Mãe = Guid.Parse("b0000000-38ad-408a-bd09-a936722277d2");
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-chegada-{Guid.NewGuid():N}.db");
    private readonly OrigemDeTeste origem = new();

    [Fact(DisplayName = "45 compra, encargo e estorno novos chegam com o dono do cartão, e o que já tinha chegado não muda")]
    public async Task ChegarComODono()
    {
        await using var host = Host();
        using var cliente = await Preparar(host);
        Assert.Equal("Você", await De(cliente, "Mercado"));

        origem.Cobrancas.AddRange([Cobranca("itau", "Padaria", 3000), Cobranca("itau", "IOF", 100, Natureza.Encargo),
            Cobranca("itau", "Estorno da loja", -500, Natureza.Estorno), Cobranca("nubank", "Posto", 2000), Cobranca("inter", "Livraria", 1000)]);
        await Importar(cliente);
        Assert.Equal(["Você", "Gabi", "Gabi", "Gabi", "Você", "Você"], await Todos(cliente, "Mercado", "Padaria", "IOF", "Estorno da loja", "Posto", "Livraria"));

        var gabi = (await Fatura(cliente)).GetProperty("totaisPorResponsavel").EnumerateArray()
            .Single(linha => linha.GetProperty("responsavel").GetProperty("nome").GetString() == "Gabi");
        Assert.Equal("26.00", gabi.GetProperty("valor").GetProperty("decimal").GetString());
    }

    [Fact(DisplayName = "46 a escolha da ADM continua depois de atualizar, e trocar o dono do cartão só vale para os próximos")]
    public async Task ConservarEscolha()
    {
        await using var host = Host();
        using var cliente = await Preparar(host);
        origem.Cobrancas.AddRange([Cobranca("itau", "Padaria", 3000), Cobranca("itau", "Farmácia", 4000)]);
        await Importar(cliente);
        var padaria = await Linha(cliente, "Padaria");
        Assert.Equal(0, padaria.GetProperty("atribuicao").GetProperty("versao").GetInt32());
        using (var escolha = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{padaria.GetProperty("id")}/atribuicao",
            new { responsavelId = Guid.Empty, versao = 0 })) Assert.Equal(HttpStatusCode.OK, escolha.StatusCode);

        await Vincular(cliente, Mãe, versao: 1);
        origem.Cobrancas.Add(Cobranca("itau", "Feira", 5000));
        await Importar(cliente);
        await Importar(cliente);
        Assert.Equal(["Você", "Gabi", "Mãe"], await Todos(cliente, "Padaria", "Farmácia", "Feira"));
    }

    [Fact(DisplayName = "45 a cobrança que espera a conciliação não trava a atualização quando se resolve")]
    public async Task ResolverConciliacao()
    {
        await using var host = Host();
        using var cliente = await Preparar(host);
        origem.Cobrancas.Add(Cobranca("itau", "Padaria", 3000));
        await Importar(cliente);
        // O banco troca a referência e manda duas iguais: o Finny não sabe qual é a Padaria de antes.
        var antiga = origem.Cobrancas[^1];
        origem.Cobrancas.RemoveAt(origem.Cobrancas.Count - 1);
        origem.Cobrancas.AddRange([antiga with { Referencia = "nova-1" }, antiga with { Referencia = "nova-2" }]);
        await Importar(cliente);
        Assert.Equal("2", await Escalar("SELECT COUNT(*) FROM lancamentos WHERE MotivoPendente = 'identidade'"));
        origem.Cobrancas.RemoveAt(origem.Cobrancas.Count - 1);
        await Importar(cliente);
        Assert.Equal("Gabi", await De(cliente, "Padaria"));
    }

    [Theory(DisplayName = "47 a parcela que o Finny completa segue a anterior e, sem escolha nela, o dono do cartão")]
    [InlineData(false, "Gabi")]
    [InlineData(true, "Mãe")]
    public async Task CompletarParcela(bool escolhida, string esperado)
    {
        await using var host = Host();
        using var cliente = await Preparar(host);
        // A leitura incompleta guarda a parcela sem criar as seguintes.
        await Vincular(cliente, null, versao: 1);
        origem.Completa = false;
        origem.Cobrancas.Add(Cobranca("itau", "Loja Aurora 1/3", 5000) with { Parcela = 1, TotalParcelas = 3, DataCompra = new(2026, 12, 10) });
        await Importar(cliente);
        if (escolhida)
            await Escalar($"INSERT INTO atribuicoes_lancamento (ContaId, LancamentoId, ResponsavelId, Versao) SELECT ContaId, Id, '{Mãe.ToString().ToUpperInvariant()}', 1 FROM lancamentos WHERE Parcela = 1");
        await Vincular(cliente, Gabi, versao: 2);
        origem.Completa = true;
        await Importar(cliente);
        Assert.Equal($"{esperado},{esperado}", await Escalar("""
            SELECT group_concat(r.Nome) FROM lancamentos l JOIN atribuicoes_lancamento a ON a.LancamentoId = l.Id
            JOIN responsaveis r ON r.Id = a.ResponsavelId WHERE l.Calculada = 1
            """));
    }

    [Theory(DisplayName = "45 o estorno que a ADM confirma fica com o dono do cartão, salvo quando ela escolheu outra pessoa para os outros")]
    [InlineData(false, "100.00", "-100.00")]
    [InlineData(true, "-50.00", "50.00")]
    public async Task ConfirmarEstorno(bool escolhido, string deVocê, string daGabi)
    {
        await using var host = Host();
        using var cliente = await Preparar(host);
        origem.Cobrancas.AddRange([Parcela(1, 5000), Parcela(1, -5000), Parcela(2, -5000)]);
        await Importar(cliente);
        if (escolhido) await Escalar($"UPDATE atribuicoes_lancamento SET ResponsavelId = NULL, Propria = 1 WHERE LancamentoId IN (SELECT Id FROM lancamentos WHERE Natureza = {(int)Natureza.Estorno})");

        var sugestao = (await Fatura(cliente)).GetProperty("cartoes").EnumerateArray()
            .SelectMany(cartao => cartao.GetProperty("lancamentos").EnumerateArray()).Where(linha => linha.GetProperty("itens").ValueKind == JsonValueKind.Array)
            .SelectMany(linha => linha.GetProperty("itens").EnumerateArray()).Single(item => item.GetProperty("sugestao").GetBoolean());
        using (var confirmado = await cliente.PostAsync($"/api/faturas/aberta/estornos-sugeridos/{sugestao.GetProperty("id").GetGuid()}", null))
            Assert.Equal(HttpStatusCode.OK, confirmado.StatusCode);

        var totais = (await Fatura(cliente)).GetProperty("totaisPorResponsavel").EnumerateArray().ToDictionary(
            linha => linha.GetProperty("responsavel").GetProperty("nome").GetString()!, linha => linha.GetProperty("valor").GetProperty("decimal").GetString());
        Assert.Equal((deVocê, daGabi), (totais["Você"], totais["Gabi"]));

        static CobrancaBancaria Parcela(int numero, long centavos) =>
            Cobranca("itau", $"Loja Aurora {numero}/3", centavos, centavos < 0 ? Natureza.Estorno : Natureza.Compra) with
            { Referencia = $"aurora {numero} {centavos}", Parcela = numero, TotalParcelas = 3, DataCompra = new(2026, 12, 10) };
    }

    private static CobrancaBancaria Cobranca(string credito, string nome, long centavos, Natureza natureza = Natureza.Compra) =>
        new("item", credito, nome, null, "1234", null, nome, new(2026, 12, 10), centavos, natureza, "2026-12", null, null, null, null, null);

    private static async Task<JsonElement> Fatura(HttpClient cliente) => await cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta");

    private static async Task<JsonElement> Linha(HttpClient cliente, string nome) => (await Fatura(cliente)).GetProperty("cartoes").EnumerateArray()
        .SelectMany(cartao => cartao.GetProperty("lancamentos").EnumerateArray()).Single(linha => linha.GetProperty("descricao").GetString() == nome);

    private static async Task<string> De(HttpClient cliente, string nome) => (await Linha(cliente, nome)).GetProperty("responsavel").GetString()!;

    private static async Task<string[]> Todos(HttpClient cliente, params string[] nomes)
    {
        var donos = new List<string>();
        foreach (var nome in nomes) donos.Add(await De(cliente, nome));
        return [.. donos];
    }

    private static async Task Importar(HttpClient cliente)
    {
        using var leitura = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, leitura.StatusCode);
    }

    private static async Task Vincular(HttpClient cliente, Guid? dono, int versao, string credito = "itau")
    {
        using var vinculo = await cliente.PostAsJsonAsync("/api/configuracoes/cartoes/vinculo",
            new { cartaoId = $"item/{credito}/1234", responsavelId = dono, versaoEsperada = versao });
        Assert.Equal(HttpStatusCode.OK, vinculo.StatusCode);
    }

    private async Task<HttpClient> Preparar(WebApplicationFactory<Program> host)
    {
        var cliente = host.CreateClient();
        await Importar(cliente);
        foreach (var (id, nome, chave) in new[] { (Gabi, "Gabi", "GABI"), (Mãe, "Mãe", "MÃE") })
            await Escalar($"INSERT INTO responsaveis SELECT Id, '{id.ToString().ToUpperInvariant()}', '{nome}', '{chave}' FROM contas_finny");
        await Vincular(cliente, Gabi, versao: 0);
        await Vincular(cliente, Guid.Empty, versao: 0, "nubank");
        return cliente;
    }

    private async Task<string?> Escalar(string sql)
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return (await comando.ExecuteScalarAsync())?.ToString();
    }

    private WebApplicationFactory<Program> Host() => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseSetting("Finny:Banco", banco);
        builder.UseSetting("Finny:Chaves", banco + "-chaves");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IOrigemCobrancas>();
            services.AddSingleton<IOrigemCobrancas>(new OrigemComPrevisao(origem));
            SessaoDeTeste.EntrarComoAdm(services);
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
        public List<CobrancaBancaria> Cobrancas { get; } = [Cobranca("itau", "Mercado", 10000)];
        public bool Completa { get; set; } = true;

        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento)
        {
            string[] creditos = ["itau", "nubank", "inter"];
            return Task.FromResult(new LeituraBancaria([.. creditos.Select(item => new CicloBancario("item", item, item, "1234", null, "2026-12", null))],
                [.. Cobrancas], [.. creditos.Select(item => new CoberturaBancaria("item", item, item, Completa, Completa ? null : "Sem resposta."))]));
        }
    }
}
