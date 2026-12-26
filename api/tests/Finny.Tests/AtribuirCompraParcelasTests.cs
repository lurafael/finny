using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Domain;

namespace Finny.Tests;

public sealed partial class AtribuirCompraApiTests
{
    [Fact(DisplayName = "ATR-14 altera só a ocorrência escolhida entre recorrências e parcelas da mesma compra")]
    public async Task AtribuirSoUmaOcorrencia()
    {
        origem.Cobrancas =
        [
            Compra("assinatura-1", "Assinatura 1", 3000), Compra("assinatura-2", "Assinatura 2", 3000),
            Parcela(3), Parcela(4),
        ];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var fatura = await Atribuir(cliente, Linha(await Consultar(cliente), "Assinatura 1"), Ana);
        fatura = await Atribuir(cliente, Linha(fatura, "Loja Teste 04/04"), Ana);
        Assert.Equal(["Ana", "Você", "Você", "Ana"],
            new[] { "Assinatura 1", "Assinatura 2", "Loja Teste 03/04", "Loja Teste 04/04" }
                .Select(descricao => Linha(fatura, descricao).GetProperty("responsavel").GetString()!));
        Assert.Equal([("Você", "40.00"), ("Ana", "40.00")], Totais(fatura));
    }

    [Fact(DisplayName = "ATR-15 lançamentos inelegíveis ficam sem ação e recusam a escrita direta com 409, ou 404 no mês que não abre")]
    public async Task RecusarInelegiveis()
    {
        origem.Cobrancas =
        [
            Compra("juros", "Juros", 700) with { Natureza = Natureza.Encargo },
            Compra("avulso", "Estorno avulso", -1200) with { Natureza = Natureza.Estorno },
            Compra("pagamento", "Pagamento", -9000) with { Natureza = Natureza.Pagamento },
            Compra("zero", "Compra de zero", 0),
            Compra("pendente", "Sem vencimento", 2000) with { Mes = null },
            Compra("oficial", "Fatura fechada", 2000) with { Mes = "2026-11", FaturaOficial = "fechada" },
            Compra("janeiro", "Fatura seguinte", 2000) with { Mes = "2027-01" },
            Compra("outro-cartao", "Cartão sem ciclo aberto", 2000) with { Final = "9999" },
            Parcela(3), Parcela(4), Credito(2), Credito(3), Credito(4),
        ];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var fatura = await Consultar(cliente);
        Assert.Equal(["Loja Teste 03/04", "Loja Teste 04/04"], Linhas(fatura).Where(TemAcao)
            .Select(item => item.GetProperty("descricao").GetString()!));
        var grupo = Grupo(fatura);
        Assert.False(TemAcao(grupo));

        var sugestao = Assert.Single(Linhas(fatura), item => item.GetProperty("sugestao").GetBoolean());
        var ids = (await Ids("Descricao NOT LIKE 'Loja Teste%'")).Append(sugestao.GetProperty("id").GetGuid()).ToArray();
        Assert.Equal(12, ids.Length);
        var foraDosMeses = Assert.Single(await Ids("Descricao = 'Fatura fechada'"));
        foreach (var id in ids) await ConferirRecusa(cliente, id, id == foraDosMeses ? HttpStatusCode.NotFound : HttpStatusCode.Conflict);

        using var confirmacao = await cliente.PostAsync(
            $"/api/faturas/aberta/estornos-sugeridos/{sugestao.GetProperty("id").GetGuid()}", null);
        Assert.Equal(HttpStatusCode.OK, confirmacao.StatusCode);
        await ConferirRecusa(cliente, sugestao.GetProperty("id").GetGuid());
        Assert.Equal(0, await Contar("atribuicoes_lancamento"));
    }

    [Fact(DisplayName = "08 13 depois que o ciclo fecha, a compra continua aceitando a atribuição")]
    public async Task AtribuirAposFechamento()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var mercado = Linha(await Consultar(cliente), "Mercado");
        origem.Ciclos = [origem.Ciclos[0] with { Aberto = false }, origem.Ciclos[0] with { Mes = "2027-01" }];
        await Importar(cliente);
        await Atribuir(cliente, mercado, Ana);
        var dezembro = await cliente.GetFromJsonAsync<JsonElement>($"/api/faturas/aberta?mes={Dezembro}");
        Assert.Equal("Ana", Linha(dezembro, "Mercado").GetProperty("responsavel").GetString());
    }

    [Fact(DisplayName = "ATR-16 o estorno segue o responsável da parcela, inclusive ao trocar o ajuste pelo crédito do banco")]
    public async Task EstornoSegueParcela()
    {
        origem.Cobrancas = [Parcela(1), Parcela(2), Credito(2), Credito(3), Credito(4)];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var fatura = await Atribuir(cliente, Linha(await Consultar(cliente), "Loja Teste 01/04"), Ana);
        // A sugestão ainda não conta, e os créditos 3 e 4 não têm parcela correspondente.
        Assert.Equal([("Você", "-20.00"), ("Ana", "10.00")], Totais(fatura));
        Assert.Equal("Vários responsáveis", Grupo(fatura).GetProperty("responsavel").GetString());
        var sugestao = Assert.Single(Linhas(fatura), item => item.GetProperty("sugestao").GetBoolean());
        Assert.Equal(JsonValueKind.Null, sugestao.GetProperty("responsavel").ValueKind);

        using var confirmacao = await cliente.PostAsync(
            $"/api/faturas/aberta/estornos-sugeridos/{sugestao.GetProperty("id").GetGuid()}", null);
        fatura = await confirmacao.Content.ReadFromJsonAsync<JsonElement>();
        var manual = Assert.Single(Linhas(fatura), item => item.GetProperty("manual").GetBoolean());
        Assert.Equal("Ana", manual.GetProperty("responsavel").GetString());
        Assert.Equal([("Você", "-20.00"), ("Ana", "0.00")], Totais(fatura));

        origem.Cobrancas = [.. origem.Cobrancas, Credito(1)];
        await Importar(cliente);
        fatura = await Consultar(cliente);
        Assert.DoesNotContain(Linhas(fatura), item => item.GetProperty("manual").GetBoolean());
        Assert.Equal("Ana", Linha(fatura, "Est PCJ Loja Teste -01/04").GetProperty("responsavel").GetString());
        Assert.Equal([("Você", "-20.00"), ("Ana", "0.00")], Totais(fatura));
    }

    [Fact(DisplayName = "ATR-16 mostra a coluna zerada no total quando compra e estorno de pessoas diferentes se cancelam")]
    public async Task ManterColunaQueSeCancela()
    {
        origem.Cobrancas =
        [
            Compra("a", "Compra A", 1000), Compra("b", "Estorno avulso", -1000) with { Natureza = Natureza.Estorno },
            Parcela(3), Credito(3),
        ];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var fatura = await Atribuir(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana);
        fatura = await Atribuir(cliente, Linha(fatura, "Compra A"), Ana);
        var coluna = fatura.GetProperty("categorias").EnumerateArray()
            .Single(item => item.GetProperty("nome").GetString() == "Compras do mês");
        Assert.Equal("0.00", Decimal(coluna.GetProperty("valor")));
        Assert.Equal([("Você", "-10.00"), ("Ana", "10.00")], Totais(fatura));
        Assert.Equal("Ana", Grupo(fatura).GetProperty("responsavel").GetString());
    }

    [Theory(DisplayName = "ATR-17 o estorno avulso ou com vínculo ambíguo fica em Você")]
    [InlineData("sem-parcela")]
    [InlineData("dois-creditos")]
    [InlineData("duas-compras")]
    [InlineData("avulso")]
    public async Task EstornoSemVinculoUnico(string caso)
    {
        origem.Cobrancas = [Parcela(3), .. caso switch
        {
            "sem-parcela" => [Credito(2)],
            "dois-creditos" => [Credito(3), Credito(3) with { Referencia = "outro-credito" }],
            "duas-compras" => new[] { Parcela(3) with { Referencia = "outra-compra", Descricao = "Loja  Teste 03/04", Data = new(2026, 12, 2) }, Credito(3) },
            _ => [Compra("avulso", "Estorno Loja Teste", -1000) with { Natureza = Natureza.Estorno }],
        }];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var fatura = await Atribuir(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana);
        Assert.All(Linhas(fatura).Where(item => Decimal(item.GetProperty("valor"))!.StartsWith('-')),
            item => Assert.Equal("Você", item.GetProperty("responsavel").GetString()));
        Assert.Equal(("Ana", "10.00"), Totais(fatura)[1]);
        Assert.Equal(caso switch { "dois-creditos" => "-20.00", "duas-compras" => "0.00", _ => "-10.00" }, Totais(fatura)[0].Item2);
    }

    /// <summary>Uma das quatro parcelas de R$ 10,00 da mesma compra.</summary>
    private static CobrancaBancaria Parcela(int numero) => Compra($"parcela-{numero}", $"Loja Teste 0{numero}/04", 1000) with
    {
        Parcela = numero, TotalParcelas = 4, DataCompra = new(2026, 10, 8), Data = new(2026, 12, 1),
    };

    private static CobrancaBancaria Credito(int numero) => Parcela(numero) with
    {
        Referencia = $"credito-{numero}", Descricao = $"Est PCJ Loja Teste -0{numero}/04", Centavos = -1000,
        Natureza = Natureza.Estorno, Data = new(2026, 12, 5),
    };

    private static bool TemAcao(JsonElement linha) => linha.GetProperty("atribuicao").ValueKind != JsonValueKind.Null;

    private static JsonElement Grupo(JsonElement fatura) => Assert.Single(
        fatura.GetProperty("cartoes").EnumerateArray().SelectMany(cartao => cartao.GetProperty("lancamentos").EnumerateArray()),
        item => item.GetProperty("itens").ValueKind == JsonValueKind.Array);

    private static async Task ConferirRecusa(HttpClient cliente, Guid lancamento, HttpStatusCode esperado = HttpStatusCode.Conflict)
    {
        using var resposta = await cliente.PostAsJsonAsync(Caminho(lancamento), new { versao = 0, responsavelId = Ana });
        Assert.Equal(esperado, resposta.StatusCode);
    }

    private async Task<Guid[]> Ids(string filtro)
    {
        await using var conexao = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = $"SELECT Id FROM lancamentos WHERE {filtro}";
        await using var leitor = await comando.ExecuteReaderAsync();
        var ids = new List<Guid>();
        while (await leitor.ReadAsync()) ids.Add(leitor.GetGuid(0));
        return [.. ids];
    }
}
