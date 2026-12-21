using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Finny.Tests;

public sealed partial class AtribuirCompraApiTests
{
    [Fact(DisplayName = "ATR-09 uma conta sem cadastro oferece só Você, e cada cadastro entra na lista em ordem")]
    public async Task ListarResponsaveis()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var fatura = await Consultar(cliente);
        Assert.Equal(["Você"], Nomes(fatura));
        fatura = await Cadastrada(cliente, Linha(fatura, "Mercado"), "Zeca");
        fatura = await Cadastrada(cliente, Linha(fatura, "Farmácia"), "Érica");
        Assert.Equal(["Você", "Érica", "Zeca"], Nomes(fatura));
    }

    [Fact(DisplayName = "ATR-10 escolher Você devolve o valor, e repetir o responsável atual não cria versão")]
    public async Task VoltarParaVoce()
    {
        var mercado = await PrepararAtribuida();
        await using var host = Host();
        using var cliente = host.CreateClient();
        var repetida = Linha(await Atribuir(cliente, mercado, Ana), "Mercado");
        Assert.Equal(1, Versao(repetida));
        var devolvida = await Atribuir(cliente, repetida, Você);
        Assert.Equal("Você", Linha(devolvida, "Mercado").GetProperty("responsavel").GetString());
        Assert.Equal(2, Versao(Linha(devolvida, "Mercado")));
        Assert.Equal([("Você", "150.00")], Totais(devolvida));
        Assert.Equal(["Você", "Ana"], Nomes(devolvida));
    }

    [Fact(DisplayName = "ATR-11 um nome novo cadastra o responsável e atribui a compra na mesma gravação")]
    public async Task CadastrarEAtribuir()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var fatura = await Cadastrada(cliente, Linha(await Consultar(cliente), "Mercado"), "  Ana Lúcia ");
        Assert.Equal("Ana Lúcia", Linha(fatura, "Mercado").GetProperty("responsavel").GetString());
        Assert.Equal([("Você", "50.00"), ("Ana Lúcia", "100.00")], Totais(fatura));
        Assert.Equal(["Você", "Ana Lúcia"], Nomes(await Consultar(cliente)));
    }

    [Theory(DisplayName = "ATR-12 recusa nome inválido no campo e preserva os dados")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ana\u0007")]
    [InlineData("Ana\n")]
    [InlineData("Você")]
    [InlineData(" voCE\u0302 ")]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901")]
    public async Task RecusarNome(string nome)
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var mercado = Linha(await Consultar(cliente), "Mercado");
        using var resposta = await cliente.PostAsJsonAsync(Caminho(mercado), new { versao = 0, nome });
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEmpty(Assert.Single(problema.GetProperty("errors").GetProperty("nome").EnumerateArray()).GetString()!);
        Assert.Equal(0, await Contar("responsaveis"));
        Assert.Equal(0, await Contar("atribuicoes_lancamento"));
    }

    [Fact(DisplayName = "ATR-12 aceita 60 unidades depois de normalizar e aparar")]
    public async Task AceitarNomeNoLimite()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var nome = new string('a', 59) + "é";
        var decomposto = $"  {nome.Normalize(System.Text.NormalizationForm.FormD)}  ";
        var fatura = await Cadastrada(cliente, Linha(await Consultar(cliente), "Mercado"), decomposto);
        Assert.Equal(["Você", nome], Nomes(fatura));
    }

    [Theory(DisplayName = "ATR-12 exige exatamente um entre responsável e nome, com a versão")]
    [InlineData("""{ "versao": 0 }""")]
    [InlineData("""{ "versao": 0, "nome": "Ana", "responsavelId": "00000000-0000-0000-0000-000000000000" }""")]
    [InlineData("""{ "nome": "Ana" }""")]
    public async Task RecusarCorpoIncompleto(string corpo)
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var mercado = Linha(await Consultar(cliente), "Mercado");
        using var conteudo = new StringContent(corpo, System.Text.Encoding.UTF8, "application/json");
        using var resposta = await cliente.PostAsync(Caminho(mercado), conteudo);
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal(0, await Contar("responsaveis"));
    }

    [Fact(DisplayName = "ATR-13 reutiliza o responsável quando a grafia só muda em maiúsculas, espaços ou composição")]
    public async Task ReutilizarNomeEquivalente()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var fatura = await Cadastrada(cliente, Linha(await Consultar(cliente), "Mercado"), "José");
        fatura = await Cadastrada(cliente, Linha(fatura, "Farmácia"), " JOSE\u0301 ");
        Assert.Equal(["Você", "José"], Nomes(fatura));
        Assert.Equal([("Você", "0.00"), ("José", "150.00")], Totais(fatura));

        // O acento diferencia nomes.
        fatura = await Cadastrada(cliente, Linha(fatura, "Farmácia"), "Jose");
        Assert.Equal(["Você", "Jose", "José"], Nomes(fatura));
    }

    [Fact(DisplayName = "ATR-13 cadastros simultâneos do mesmo nome em compras diferentes criam um só responsável")]
    public async Task CadastrarAoMesmoTempo()
    {
        origem.Cobrancas = [.. Enumerable.Range(1, 6).Select(numero => Compra($"c{numero}", $"Compra {numero}", 1000))];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var fatura = await Consultar(cliente);
        await Task.WhenAll(Enumerable.Range(1, 6).Select(numero =>
            Cadastrada(cliente, Linha(fatura, $"Compra {numero}"), numero % 2 == 0 ? "ana" : "Ana")));
        Assert.Equal(1, await Contar("responsaveis"));
        Assert.Equal("60.00", Totais(await Consultar(cliente))[1].Item2);
    }

    private static string[] Nomes(JsonElement fatura) => [.. fatura.GetProperty("responsaveis").EnumerateArray()
        .Select(item => item.GetProperty("nome").GetString()!)];

    private static async Task<JsonElement> Cadastrada(HttpClient cliente, JsonElement linha, string nome)
    {
        using var resposta = await cliente.PostAsJsonAsync(Caminho(linha), new { versao = Versao(linha), nome });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await resposta.Content.ReadFromJsonAsync<JsonElement>();
    }
}
