using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Domain;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Finny.Tests;

public sealed partial class FaturaApiTests
{
    private const string Parcelados = "parcelados-e-recorrentes";
    private const string ComprasDoMes = "compras-do-mes";
    private const string EstornosEEncargos = "estornos-e-encargos";

    [Theory(DisplayName = "BUS-02 encontra pela descrição sem distinguir caixa, acentos e espaços nas pontas")]
    [InlineData("  farmacia  ", new[] { "Farmácia Popular", "Compra na Farmácia" })]
    [InlineData("farmacía", new[] { "Farmácia Popular", "Compra na Farmácia" })]
    [InlineData("Padaria", new[] { "Padaria Central" })]
    [InlineData("padoca", new string[0])]
    public async Task EncontrarPelaDescricao(string busca, string[] descricoes)
    {
        using var fatura = await Pesquisar(LeituraParaBusca(), busca);
        Assert.Equal(descricoes, Descricoes(fatura));
    }

    [Theory(DisplayName = "BUS-07 encontra pelo início do valor em reais, com ou sem sinal no crédito")]
    [InlineData("64", new[] { "Padaria Central", "Estorno da loja" })]
    [InlineData("64,5", new[] { "Padaria Central", "Estorno da loja" })]
    [InlineData("64.5", new[] { "Padaria Central", "Estorno da loja" })]
    [InlineData("R$ 64,50", new[] { "Padaria Central", "Estorno da loja" })]
    [InlineData("r$64,50", new[] { "Padaria Central", "Estorno da loja" })]
    [InlineData("-64,50", new[] { "Estorno da loja" })]
    [InlineData("-R$ 64,50", new[] { "Estorno da loja" })]
    [InlineData("4,50", new string[0])]
    [InlineData("1.793", new[] { "Notebook 04/10" })]
    [InlineData("1793,97", new[] { "Notebook 04/10" })]
    [InlineData("R$", new string[0])]
    public async Task EncontrarPeloValor(string busca, string[] descricoes)
    {
        using var fatura = await Pesquisar(LeituraParaBusca(), busca);
        Assert.Equal(descricoes, Descricoes(fatura));
    }

    [Theory(DisplayName = "BUS-10 a categoria restringe a lista e se combina com a busca")]
    [InlineData("", Parcelados, new[] { "Notebook 04/10" })]
    [InlineData("", ComprasDoMes, new[] { "Padaria Central", "Farmácia Popular", "Compra na Farmácia" })]
    [InlineData("", EstornosEEncargos, new[] { "Estorno da loja", "Juros" })]
    [InlineData("64,50", ComprasDoMes, new[] { "Padaria Central" })]
    [InlineData("farmacia", "todos", new[] { "Farmácia Popular", "Compra na Farmácia" })]
    [InlineData("farmacia", Parcelados, new string[0])]
    public async Task RestringirPorCategoria(string busca, string categoria, string[] descricoes)
    {
        using var fatura = await Pesquisar(LeituraParaBusca(), busca, categoria);
        Assert.Equal(descricoes, Descricoes(fatura));
    }

    [Fact(DisplayName = "BUS-04 BUS-11 o filtro mantém os valores integrais e separa o que está visível")]
    public async Task PreservarValoresIntegrais()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraParaBusca()));
        using var cliente = host.CreateClient();
        using var integral = await AtualizarEConsultar(cliente);
        using var filtrada = await Consultar(cliente, "?busca=farmacia");
        using var vazia = await Consultar(cliente, "?busca=padoca");
        foreach (var campo in new[] { "total", "categorias", "totaisPorResponsavel", "situacao", "coberturaExibicao" })
        {
            Assert.Equal(Campo(integral, campo), Campo(filtrada, campo));
            Assert.Equal(Campo(integral, campo), Campo(vazia, campo));
        }

        var revisao = filtrada.RootElement.GetProperty("revisao");
        Assert.Equal((6, 2, "30.00"), Contagem(revisao));
        Assert.Equal((6, 6, "1834.97"), Contagem(integral.RootElement.GetProperty("revisao")));
        Assert.Equal((6, 0, "0.00"), Contagem(vazia.RootElement.GetProperty("revisao")));
        Assert.Equal([1, 3, 2], ContagensPorCategoria(filtrada));

        // O segundo cartão tem só uma das farmácias.
        var cartoes = filtrada.RootElement.GetProperty("cartoes").EnumerateArray().ToArray();
        Assert.Equal([(5, 1, "10.00"), (1, 1, "20.00")], cartoes.Select(Contagem));
        Assert.Equal(["1814.97", "20.00"], cartoes.Select(cartao => Decimal(cartao.GetProperty("subtotal"))));
        Assert.Empty(vazia.RootElement.GetProperty("cartoes").EnumerateArray());

        static string Campo(JsonDocument fatura, string nome) => fatura.RootElement.GetProperty(nome).GetRawText();
    }

    [Fact(DisplayName = "BUS-11 o crédito dentro do grupo aparece em Estornos e encargos com o grupo aberto")]
    public async Task EncontrarCreditoAgrupado()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraComCreditoAgrupado()));
        using var cliente = host.CreateClient();
        using var integral = await AtualizarEConsultar(cliente);
        Assert.Equal((1, 1, "0.00"), Contagem(integral.RootElement.GetProperty("revisao")));
        Assert.Equal([1, 0, 1], ContagensPorCategoria(integral));
        Assert.False(Aberto(integral));

        using var creditos = await Consultar(cliente, $"?busca=64,50&categoria={EstornosEEncargos}");
        Assert.True(Aberto(creditos));
        Assert.Equal(2, CompraAgrupada(creditos).GetProperty("itens").GetArrayLength());
        Assert.Equal("-64.50", Contagem(creditos.RootElement.GetProperty("revisao")).Subtotal);

        using var parcelas = await Consultar(cliente, $"?categoria={Parcelados}");
        Assert.Equal((1, 1, "64.50"), Contagem(parcelas.RootElement.GetProperty("revisao")));

        using var peloNome = await Consultar(cliente, "?busca=loja teste");
        Assert.False(Aberto(peloNome));
        Assert.Equal((1, 1, "0.00"), Contagem(peloNome.RootElement.GetProperty("revisao")));

        using var peloDetalhe = await Consultar(cliente, "?busca=est pcj");
        Assert.True(Aberto(peloDetalhe));
        Assert.Equal("-64.50", Contagem(peloDetalhe.RootElement.GetProperty("revisao")).Subtotal);
    }

    [Fact(DisplayName = "BUS-11 a sugestão fica fora da busca por valor e do subtotal")]
    public async Task IgnorarSugestaoNoSubtotal()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraComEstornos(2, 3, 4)));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        using var creditos = await Consultar(cliente, $"?busca=10,00&categoria={EstornosEEncargos}");
        Assert.Equal((1, 1, "-30.00"), Contagem(creditos.RootElement.GetProperty("revisao")));
        Assert.Single(Marcadas(creditos, "sugestao"));

        using var sugerida = await Consultar(cliente, "?busca=estorno loja");
        Assert.Equal((1, 1, "0.00"), Contagem(sugerida.RootElement.GetProperty("revisao")));

        // Depois de confirmada, a escrita devolve a fatura integral e o crédito passa a contar.
        using var resposta = await cliente.PostAsync(CaminhoDaSugestao(antes), null);
        using var confirmada = await Consultar(cliente, $"?busca=10,00&categoria={EstornosEEncargos}");
        Assert.Equal((1, 1, "-40.00"), Contagem(confirmada.RootElement.GetProperty("revisao")));
    }

    [Fact(DisplayName = "BUS-11 o crédito em conferência é encontrado, mas não entra no subtotal nem nas categorias")]
    public async Task IgnorarConferenciaNoSubtotal()
    {
        var origem = new OrigemVariavel(LeituraComEstornos(2, 3, 4));
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        using var confirmado = await cliente.PostAsync(CaminhoDaSugestao(antes), null);
        origem.Leitura = LeituraComEstornos(1, 1, 2, 3, 4);
        using var integral = await AtualizarEConsultar(cliente);
        Assert.Equal(Total(integral), Contagem(integral.RootElement.GetProperty("revisao")).Subtotal);

        using var pelaDescricao = await Consultar(cliente, "?busca=estorno loja");
        Assert.Single(Marcadas(pelaDescricao, "emConferencia"));
        Assert.Equal("0.00", Contagem(pelaDescricao.RootElement.GetProperty("revisao")).Subtotal);
        using var creditos = await Consultar(cliente, $"?categoria={EstornosEEncargos}");
        Assert.Empty(Marcadas(creditos, "emConferencia"));
        Assert.Equal("-50.00", Contagem(creditos.RootElement.GetProperty("revisao")).Subtotal);
    }

    [Fact(DisplayName = "BUS-03 pesquisa só o vencimento em aberto da conta, sem acionar a origem nem gravar")]
    public async Task IsolarConsulta()
    {
        await using (var outra = Host(OutraConta, "Padaria Central"))
        {
            using var outroCliente = outra.CreateClient();
            using var importada = await AtualizarEConsultar(outroCliente);
        }
        var leitura = LeituraParaBusca();
        var padaria = leitura.Cobrancas[0];
        await using (var host = Host(ContaLocal, origem: new OrigemVariavel(leitura with
        {
            Ciclos = [.. leitura.Ciclos, leitura.Ciclos[0] with { Mes = "2027-01" }],
            Cobrancas = [.. leitura.Cobrancas, padaria with { Referencia = "janeiro", Mes = "2027-01" }],
        })))
        {
            using var cliente = host.CreateClient();
            using var importada = await AtualizarEConsultar(cliente);
        }

        await using var semOrigem = Host(ContaLocal, origem: new OrigemInterrompida());
        using var navegador = semOrigem.CreateClient();
        var antes = await DadosGravados();
        using var fatura = await Consultar(navegador, "?busca=padaria");
        Assert.Equal((6, 1, "64.50"), Contagem(fatura.RootElement.GetProperty("revisao")));
        Assert.Equal(antes, await DadosGravados());
    }

    [Fact(DisplayName = "BUS-03 sem sessão a consulta com parâmetros responde 401")]
    public async Task ExigirSessaoNaBusca()
    {
        await using var host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Finny:Banco", banco);
            builder.UseSetting("Finny:Chaves", banco + "-chaves");
        });
        using var cliente = host.CreateClient();
        using var resposta = await cliente.GetAsync("/api/faturas/aberta?busca=padaria&categoria=invalida");
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact(DisplayName = "BUS-12 recusa categoria inválida e trata a busca em branco como ausência de busca")]
    public async Task ValidarParametros()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraParaBusca()));
        using var cliente = host.CreateClient();
        using var integral = await AtualizarEConsultar(cliente);
        using var recusada = await cliente.GetAsync("/api/faturas/aberta?categoria=recorrentes");
        Assert.Equal(HttpStatusCode.BadRequest, recusada.StatusCode);
        using var problema = (await recusada.Content.ReadFromJsonAsync<JsonDocument>())!;
        Assert.Single(problema.RootElement.GetProperty("errors").GetProperty("categoria").EnumerateArray());

        foreach (var query in new[] { "?busca=", "?busca=%20%20", "?categoria=", "?busca=%20&categoria=todos" })
        {
            using var fatura = await Consultar(cliente, query);
            Assert.Equal(integral.RootElement.GetRawText(), fatura.RootElement.GetRawText());
        }
    }

    [Fact(DisplayName = "BUS-13 consulta os valores confirmados enquanto outra conexão mantém uma gravação aberta")]
    public async Task ConsultarDuranteGravacao()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraParaBusca()));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var gravacao = conexao.BeginTransaction();
        await using var comando = conexao.CreateCommand();
        comando.Transaction = gravacao;
        comando.CommandText = "UPDATE lancamentos SET Centavos = 1";
        Assert.True(await comando.ExecuteNonQueryAsync() > 0);

        // Com a reserva de escrita, a consulta esperaria os 30 segundos do SQLite e falharia.
        var consultas = await Task.WhenAll(Consultar(cliente, "?busca=padaria"), Consultar(cliente, "?busca=padaria"))
            .WaitAsync(TimeSpan.FromSeconds(10));
        Assert.All(consultas, fatura =>
        {
            Assert.Equal(Total(antes), Total(fatura));
            Assert.Equal((6, 1, "64.50"), Contagem(fatura.RootElement.GetProperty("revisao")));
            fatura.Dispose();
        });
    }

    [Fact(DisplayName = "BUS-13 uma gravação confirmada no meio da leitura não mistura valores antigos e novos")]
    public async Task LerUmaSoVersao()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraParaBusca()));
        string? total;
        using (var cliente = host.CreateClient())
        {
            using var antes = await AtualizarEConsultar(cliente);
            total = Total(antes);
        }

        var gravacao = new GravacaoDuranteLeitura($"Data Source={banco}");
        await using var interrompido = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.ConfigureDbContext<BancoFinny>(opcoes => opcoes.AddInterceptors(gravacao))));
        using var navegador = interrompido.CreateClient();
        using var durante = await Consultar(navegador, "?busca=padaria");
        Assert.True(gravacao.Confirmada);
        Assert.Equal(total, Total(durante));
        using var depois = await Consultar(navegador);
        Assert.Equal("0.06", Total(depois));
    }

    /// <summary>Muda todos os lançamentos, em outra conexão, depois que a consulta leu os ciclos.</summary>
    private sealed class GravacaoDuranteLeitura(string banco) : DbCommandInterceptor
    {
        public bool Confirmada { get; private set; }

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand comando, CommandExecutedEventData evento,
            DbDataReader resultado, CancellationToken cancelamento = default)
        {
            if (Confirmada || !comando.CommandText.Contains("ciclos_cartao", StringComparison.Ordinal)) return resultado;
            await using var conexao = new SqliteConnection(banco);
            await conexao.OpenAsync(cancelamento);
            await using var gravacao = conexao.CreateCommand();
            gravacao.CommandText = "UPDATE lancamentos SET Centavos = 1";
            Confirmada = await gravacao.ExecuteNonQueryAsync(cancelamento) > 0;
            return resultado;
        }
    }

    private async Task<JsonDocument> Pesquisar(LeituraBancaria leitura, string busca, string categoria = "")
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(leitura));
        using var cliente = host.CreateClient();
        using var importada = await AtualizarEConsultar(cliente);
        return await Consultar(cliente, $"?busca={Uri.EscapeDataString(busca)}&categoria={categoria}");
    }

    /// <summary>Seis lançamentos em dois cartões, um deles com a mesma magnitude de um crédito.</summary>
    private static LeituraBancaria LeituraParaBusca()
    {
        var padaria = new CobrancaBancaria("item", "c1", "padaria", null, "2345", null, "Padaria Central",
            new(2026, 12, 18), 6450, Natureza.Compra, Dezembro, null, null, null, null);
        return new(
            [new("item", "c1", "Banco Exemplo", "2345", null, Dezembro, null), new("item", "c1", "Banco Exemplo", "5555", null, Dezembro, null)],
            [
                padaria,
                padaria with { Referencia = "farmacia", Descricao = "Farmácia Popular", Data = new(2026, 12, 17), Centavos = 1000 },
                padaria with { Referencia = "notebook", Descricao = "Notebook 04/10", Data = new(2026, 12, 16), Centavos = 179397, Parcela = 4, TotalParcelas = 10 },
                padaria with { Referencia = "estorno", Descricao = "Estorno da loja", Data = new(2026, 12, 15), Centavos = -6450, Natureza = Natureza.Estorno },
                padaria with { Referencia = "juros", Descricao = "Juros", Data = new(2026, 12, 14), Centavos = 1100, Natureza = Natureza.Encargo },
                padaria with { Referencia = "adicional", Descricao = "Compra na Farmácia", Data = new(2026, 11, 20), Centavos = 2000, Final = "5555" },
            ],
            [new("item", "c1", "Banco Exemplo", true, null)]);
    }

    private static LeituraBancaria LeituraComCreditoAgrupado()
    {
        var leitura = LeituraComEstornos(3);
        return leitura with
        {
            Cobrancas = [.. leitura.Cobrancas.Where(item => item.Parcela == 3)
                .Select(item => item with { Centavos = item.Centavos < 0 ? -6450 : 6450 })],
        };
    }

    private static string?[] Descricoes(JsonDocument fatura) => [.. fatura.RootElement.GetProperty("cartoes").EnumerateArray()
        .SelectMany(cartao => cartao.GetProperty("lancamentos").EnumerateArray())
        .Select(item => item.GetProperty("descricao").GetString())];

    private static (int Total, int Visivel, string? Subtotal) Contagem(JsonElement origem) =>
        (origem.GetProperty("quantidadeTotal").GetInt32(), origem.GetProperty("quantidadeVisivel").GetInt32(),
            Decimal(origem.GetProperty("subtotalVisivel")));

    private static int[] ContagensPorCategoria(JsonDocument fatura) => [.. fatura.RootElement.GetProperty("revisao")
        .GetProperty("categorias").EnumerateArray().Select(item => item.GetProperty("quantidade").GetInt32())];

    private static bool Aberto(JsonDocument fatura) => CompraAgrupada(fatura).GetProperty("abertoPelaBusca").GetBoolean();

    /// <summary>Os lançamentos e a última tentativa gravados, para comparar antes e depois.</summary>
    private async Task<string> DadosGravados()
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = """
            SELECT (SELECT group_concat(Id || Centavos || COALESCE(Mes, '')) FROM lancamentos) ||
                (SELECT group_concat(Id || COALESCE(UltimaTentativa, '')) FROM contas_finny)
            """;
        return (string)(await comando.ExecuteScalarAsync())!;
    }
}
