using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;

namespace Finny.Tests;

public sealed partial class AtribuirCompraApiTests
{
    private const string RotaDoLote = "/api/faturas/aberta/lancamentos/lote";

    [Fact(DisplayName = "07.4 S1 atribui o lote inteiro, repete o comando e desfaz toda a edição")]
    public async Task AtribuirLoteEDesfazer()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var antes = await Consultar(cliente);
        var previa = await Preparar(cliente, antes, new(null, null, null, null, null));
        var comando = new ConfirmacaoDoLote(Guid.NewGuid(), previa.NesteMes.Referencia, false);
        var gravada = await Gravar(cliente, comando);
        Assert.Equal(2, gravada.QuantidadeAlterada);
        Assert.Equal(gravada.Fatura.Total, (await Gravar(cliente, comando)).Fatura.Total);
        Assert.All(gravada.Fatura.Cartoes.SelectMany(item => item.Lancamentos), item =>
        {
            Assert.Equal("Ana", item.Responsavel);
            Assert.Equal(1, item.Atribuicao?.Versao);
        });
        using var resposta = await cliente.PostAsync($"{RotaDoLote}/{comando.OperacaoId}/desfazer", null);
        resposta.EnsureSuccessStatusCode();
        Assert.Equal([("Você", "150.00")], Totais(await Consultar(cliente)));
    }

    [Fact(DisplayName = "07.4 S1 conflito em um lançamento ou seleção fora da busca impede o lote inteiro")]
    public async Task LoteRecusaVersaoOuFiltro()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var antes = await Consultar(cliente);
        using var foraDaBusca = await cliente.PostAsJsonAsync(RotaDoLote + "/previa",
            Pedido(antes, new(null, null, "mercado", null, null)));
        Assert.Equal(HttpStatusCode.Conflict, foraDaBusca.StatusCode);
        var previa = await Preparar(cliente, antes, new(null, null, null, null, null));
        await Atribuir(cliente, Linha(antes, "Mercado"), Ana);
        using var conflito = await cliente.PostAsJsonAsync(RotaDoLote,
            new ConfirmacaoDoLote(Guid.NewGuid(), previa.NesteMes.Referencia, false));
        Assert.Equal(HttpStatusCode.Conflict, conflito.StatusCode);
        Assert.Equal("Você", Linha(await Consultar(cliente), "Farmácia").GetProperty("responsavel").GetString());
    }

    private static PedidoDePrevia Pedido(JsonElement fatura, FiltrosDoLote filtros) => new(
        [.. Linhas(fatura).Select(item => new ItemSelecionado(item.GetProperty("id").GetGuid(),
            item.GetProperty("selecao").Deserialize<EstadoNaSelecao>(JsonSerializerOptions.Web)!))],
        "atribuir", filtros, Nome: "Ana");

    private static async Task<PreviaDoLote> Preparar(HttpClient cliente, JsonElement fatura, FiltrosDoLote filtros)
    {
        using var resposta = await cliente.PostAsJsonAsync(RotaDoLote + "/previa", Pedido(fatura, filtros));
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<PreviaDoLote>())!;
    }

    private static async Task<OperacaoDeParcelas> Gravar(HttpClient cliente, ConfirmacaoDoLote comando)
    {
        using var resposta = await cliente.PostAsJsonAsync(RotaDoLote, comando);
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<OperacaoDeParcelas>())!;
    }
}
