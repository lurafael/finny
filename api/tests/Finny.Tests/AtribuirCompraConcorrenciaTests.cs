using System.Net;
using System.Net.Http.Json;

namespace Finny.Tests;

public sealed partial class AtribuirCompraApiTests
{
    [Fact(DisplayName = "ATR-06 edições simultâneas com a mesma versão gravam só uma, e as outras recebem 409")]
    public async Task DisputarMesmaVersao()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var mercado = Linha(await Consultar(cliente), "Mercado");
        string[] nomes = ["Ana", "Bia", "Caio", "Davi"];
        var respostas = await Task.WhenAll(nomes.Select(nome =>
            cliente.PostAsJsonAsync(Caminho(mercado), new { versao = 0, nome })));
        var vencedora = Assert.Single(nomes.Zip(respostas), item => item.Second.StatusCode == HttpStatusCode.OK).First;
        Assert.Equal(3, respostas.Count(item => item.StatusCode == HttpStatusCode.Conflict));

        var fatura = await Consultar(cliente);
        Assert.Equal(vencedora, Linha(fatura, "Mercado").GetProperty("responsavel").GetString());
        Assert.Equal(1, Versao(Linha(fatura, "Mercado")));
        Assert.Equal(["Você", vencedora], Nomes(fatura));
    }

    [Fact(DisplayName = "ATR-06 uma aba antiga recebe 409 mesmo depois de a compra voltar para Você")]
    public async Task RecusarVersaoVencida()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var antiga = Linha(await Consultar(cliente), "Mercado");
        var atual = Linha(await Cadastrada(cliente, antiga, "Ana"), "Mercado");
        atual = Linha(await Atribuir(cliente, atual, Você), "Mercado");

        using var recusada = await cliente.PostAsJsonAsync(Caminho(antiga), new { versao = Versao(antiga), nome = "Bia" });
        Assert.Equal(HttpStatusCode.Conflict, recusada.StatusCode);
        var fatura = await Consultar(cliente);
        Assert.Equal(atual.GetRawText(), Linha(fatura, "Mercado").GetRawText());
        Assert.Equal(["Você", "Ana"], Nomes(fatura));
    }

    [Theory(DisplayName = "ATR-07 a falha da gravação desfaz o cadastro e mantém a última atribuição")]
    [InlineData("INSERT", "Farmácia", "Você")]
    [InlineData("UPDATE", "Mercado", "Ana")]
    public async Task DesfazerGravacaoIncompleta(string operacao, string compra, string responsavel)
    {
        await PrepararAtribuida();
        await using var host = Host();
        using var cliente = host.CreateClient();
        var antes = await Consultar(cliente);
        await Executar($"CREATE TRIGGER falha BEFORE {operacao} ON atribuicoes_lancamento BEGIN SELECT RAISE(ABORT, 'falha'); END");

        using var resposta = await cliente.PostAsJsonAsync(Caminho(Linha(antes, compra)),
            new { versao = Versao(Linha(antes, compra)), nome = "Bia" });
        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.DoesNotContain("Bia", await resposta.Content.ReadAsStringAsync());
        var depois = await Consultar(cliente);
        Assert.Equal(antes.GetRawText(), depois.GetRawText());
        Assert.Equal(responsavel, Linha(depois, compra).GetProperty("responsavel").GetString());
    }
}
