using System.Net;
using System.Text.Json;
using Finny.Domain;

namespace Finny.Tests;

public sealed partial class FaturaApiTests
{
    private const string Dezembro = "2026-12";

    [Fact(DisplayName = "EST-12 a compra agrupada mostra o resultado das linhas e fica pendente enquanto há sugestão")]
    public async Task TotalizarCompraAgrupada()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraComEstornos(2, 3, 4)));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var compra = CompraAgrupada(antes);
        Assert.Equal("Loja Teste", compra.GetProperty("descricao").GetString());
        Assert.Equal("2 parcelas · 3 estornos", compra.GetProperty("tipo").GetString());
        Assert.Equal("-10.00", Decimal(compra.GetProperty("valor")));
        Assert.True(compra.GetProperty("pendente").GetBoolean());

        using var resposta = await cliente.PostAsync(CaminhoDaSugestao(antes), null);
        using var depois = await Consultar(cliente);
        compra = CompraAgrupada(depois);
        Assert.Equal("2 parcelas · 4 estornos", compra.GetProperty("tipo").GetString());
        Assert.Equal("-20.00", Decimal(compra.GetProperty("valor")));
        Assert.False(compra.GetProperty("pendente").GetBoolean());
    }

    [Theory(DisplayName = "EST-02 não sugere com duas lacunas nem sem débito correspondente")]
    [InlineData(new[] { 3, 4 })]
    [InlineData(new[] { 1, 2 })]
    public async Task ExigirEvidenciaDaSugestao(int[] estornos)
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraComEstornos(estornos)));
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        Assert.Empty(Marcadas(fatura, "sugestao"));
    }

    [Fact(DisplayName = "EST-03 a sugestão fica fora do total e da contagem")]
    public async Task ManterSugestaoForaDoTotal()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraComEstornos(2, 3, 4)));
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        Assert.Single(Marcadas(fatura, "sugestao"));
        Assert.Equal("-10.00", Total(fatura));
        Assert.StartsWith("5 lançamentos", fatura.RootElement.GetProperty("coberturaExibicao").GetString());
    }

    [Fact(DisplayName = "EST-04 recusa sugestão inexistente sem gravar")]
    public async Task RecusarSugestaoInexistente()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraComEstornos(2, 3, 4)));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        using var resposta = await cliente.PostAsync($"/api/faturas/aberta/estornos-sugeridos/{Guid.NewGuid()}", null);
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Empty(await Desfechos());
    }

    [Fact(DisplayName = "EST-05 confirmações simultâneas criam um único ajuste")]
    public async Task ConfirmarAoMesmoTempo()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraComEstornos(2, 3, 4)));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var caminho = CaminhoDaSugestao(antes);
        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => cliente.PostAsync(caminho, null)));
        Assert.All(respostas, resposta => Assert.Equal(HttpStatusCode.OK, resposta.StatusCode));
        using var depois = await Consultar(cliente);
        Assert.Single(Marcadas(depois, "manual"));
        Assert.Equal("-20.00", Total(depois));
    }

    [Fact(DisplayName = "EST-06 desfazer devolve a sugestão e uma nova confirmação reativa o mesmo ajuste")]
    public async Task DesfazerEReativar()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraComEstornos(2, 3, 4)));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var caminho = CaminhoDaSugestao(antes);
        using var confirmado = await cliente.PostAsync(caminho, null);
        using var desfeito = await cliente.DeleteAsync(caminho);
        Assert.Equal(HttpStatusCode.OK, desfeito.StatusCode);
        using var semAjuste = await Consultar(cliente);
        Assert.Equal("-10.00", Total(semAjuste));
        Assert.Equal(caminho, CaminhoDaSugestao(semAjuste));
        Assert.Equal(["desfeito"], await Desfechos());

        using var reativado = await cliente.PostAsync(caminho, null);
        using var depois = await Consultar(cliente);
        Assert.Equal("-20.00", Total(depois));
        Assert.Equal([""], await Desfechos());
    }

    [Fact(DisplayName = "EST-07 o crédito do banco substitui o ajuste e o registro é preservado")]
    public async Task PreservarAjusteSubstituido()
    {
        var origem = new OrigemVariavel(LeituraComEstornos(2, 3, 4));
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var caminho = CaminhoDaSugestao(antes);
        using var confirmado = await cliente.PostAsync(caminho, null);
        origem.Leitura = LeituraComEstornos(1, 2, 3, 4);
        using var depois = await AtualizarEConsultar(cliente);
        Assert.Equal("-20.00", Total(depois));
        Assert.Empty(Marcadas(depois, "manual"));
        Assert.Equal(["substituido"], await Desfechos("CreditoSubstitutoId IS NOT NULL"));
        using var desfazer = await cliente.DeleteAsync(caminho);
        Assert.Equal(HttpStatusCode.Conflict, desfazer.StatusCode);
    }

    [Fact(DisplayName = "EST-08 dois créditos iguais deixam o ajuste visível, fora do total e com Desfazer")]
    public async Task MostrarAjusteEmConferencia()
    {
        var origem = new OrigemVariavel(LeituraComEstornos(2, 3, 4));
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var caminho = CaminhoDaSugestao(antes);
        using var confirmado = await cliente.PostAsync(caminho, null);
        origem.Leitura = LeituraComEstornos(1, 1, 2, 3, 4);
        using var ambigua = await AtualizarEConsultar(cliente);
        Assert.Single(Marcadas(ambigua, "emConferencia"));
        Assert.Equal("-30.00", Total(ambigua));

        using var desfeito = await cliente.DeleteAsync(caminho);
        using var depois = await AtualizarEConsultar(cliente);
        Assert.Empty(Marcadas(depois, "manual"));
        Assert.Equal("-30.00", Total(depois));
    }

    [Fact(DisplayName = "EST-09 falha de leitura mantém o ajuste no total")]
    public async Task ManterAjusteAposFalha()
    {
        var origem = new OrigemVariavel(LeituraComEstornos(2, 3, 4));
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        using var confirmado = await cliente.PostAsync(CaminhoDaSugestao(antes), null);
        origem.Leitura = OrigemIndisponivel();
        using var depois = await AtualizarEConsultar(cliente);
        Assert.Single(Marcadas(depois, "manual"));
        Assert.Equal("-20.00", Total(depois));
    }

    [Fact(DisplayName = "EST-10 o ajuste fica no vencimento em que foi confirmado")]
    public async Task IsolarVencimento()
    {
        var origem = new OrigemVariavel(LeituraComEstornos(2, 3, 4));
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        using var confirmado = await cliente.PostAsync(CaminhoDaSugestao(antes), null);
        var dezembro = LeituraComEstornos(2, 3, 4);
        var credito = LeituraComEstornos(1).Cobrancas[^1] with { Mes = "2027-01" };
        origem.Leitura = dezembro with
        {
            Ciclos = [dezembro.Ciclos[0] with { Aberto = false }, dezembro.Ciclos[0] with { Mes = "2027-01" }],
            Cobrancas = [.. dezembro.Cobrancas, credito],
        };
        using var janeiro = await AtualizarEConsultar(cliente);
        Assert.Equal("2027-01", janeiro.RootElement.GetProperty("vencimento").GetString());
        Assert.Equal("-10.00", Total(janeiro));
        Assert.Empty(Marcadas(janeiro, "manual"));
        Assert.Equal([""], await Desfechos());
    }

    private static LeituraBancaria LeituraComEstornos(params int[] parcelas)
    {
        var compra = new CobrancaBancaria("item", "c1", "compra-3", null, "2345", null, "Loja Teste 03/04",
            new(2026, 12, 1), 1000, Natureza.Compra, Dezembro, null, 3, 4, null, new DateOnly(2026, 10, 8));
        var creditos = parcelas.Select((numero, indice) => compra with
        {
            Referencia = parcelas.Take(indice).Contains(numero) ? $"estorno-{numero}-repetido" : $"estorno-{numero}",
            Descricao = $"Est PCJ Loja Teste -0{numero}/04", Parcela = numero,
            Data = new(2026, 12, 5), Natureza = Natureza.Estorno, Centavos = -1000,
        });
        return new([new("item", "c1", "Banco Exemplo", "2345", null, Dezembro, null)],
            [compra, compra with { Referencia = "compra-4", Descricao = "Loja Teste 04/04", Parcela = 4 }, .. creditos],
            [new("item", "c1", "Banco Exemplo", true, null)]);
    }

    private static JsonElement CompraAgrupada(JsonDocument fatura) =>
        Assert.Single(fatura.RootElement.GetProperty("cartoes")[0].GetProperty("lancamentos").EnumerateArray());

    private static JsonElement[] Marcadas(JsonDocument fatura, string marca) =>
        fatura.RootElement.GetProperty("cartoes").EnumerateArray().SelectMany(item => LinhasDoCartao(item))
            .Where(item => item.GetProperty(marca).GetBoolean()).ToArray();

    private static string CaminhoDaSugestao(JsonDocument fatura) =>
        $"/api/faturas/aberta/estornos-sugeridos/{Assert.Single(Marcadas(fatura, "sugestao")).GetProperty("id").GetGuid()}";

    private static string? Decimal(JsonElement valor) => valor.GetProperty("decimal").GetString();
    private static string? Total(JsonDocument fatura) => Decimal(fatura.RootElement.GetProperty("total"));

    private async Task<string[]> Desfechos(string filtro = "1 = 1")
    {
        await using var conexao = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = $"SELECT COALESCE(Desfecho, '') FROM lancamentos WHERE Manual = 1 AND {filtro}";
        await using var leitor = await comando.ExecuteReaderAsync();
        var desfechos = new List<string>();
        while (await leitor.ReadAsync()) desfechos.Add(leitor.GetString(0));
        return [.. desfechos];
    }
}
