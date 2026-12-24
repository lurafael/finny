using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Finny.Tests;

/// <summary>A S2 da Spec 08, critérios 15 a 18, com a compra parcelada: 2/5 e 3/5 em faturas fechadas, 4/5 e 5/5 em abertas.</summary>
public sealed partial class AtribuirCompraApiTests
{
    private const string Novembro = "2026-11", Fevereiro = "2027-02";

    [Fact(DisplayName = "08 16 todas a partir da parcela fechada muda ela e as abertas, e a partir da aberta as fechadas ficam")]
    public async Task EditarTodasDaFechada()
    {
        await using var host = await HostComFechadas();
        using var cliente = host.CreateClient();
        var operacao = await Confirmada(await EditarTodas(cliente, await Parcela(cliente, 3), Ana));
        Assert.Equal(3, operacao.GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal(["Você", "Ana", "Ana", "Ana"], await Donos());
        await Confirmada(await DesfazerOperacao(cliente, operacao));
        Assert.Equal(["Você", "Você", "Você", "Você"], await Donos());

        Assert.Equal(2, (await Confirmada(await EditarTodas(cliente, await Parcela(cliente, 4), Ana))).GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal(["Você", "Você", "Ana", "Ana"], await Donos());
    }

    [Fact(DisplayName = "08 17 a edição de todas as parcelas pode ser desfeita depois que uma das faturas fecha")]
    public async Task DesfazerDepoisDeFechar()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var operacao = await Confirmada(await EditarTodas(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana));
        origem.Ciclos = [Ciclo(Dezembro) with { Aberto = false }, Ciclo(Janeiro)];
        await Importar(cliente);
        Assert.Equal(2, (await Confirmada(await DesfazerOperacao(cliente, operacao))).GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal(["Você", "Você"], await Donos());
    }

    [Theory(DisplayName = "08 15 17 no lote do mês fechado, só neste mês muda a selecionada, confirmar leva as abertas, e desfazer devolve")]
    [InlineData(false, "Você Ana Você Você")]
    [InlineData(true, "Você Ana Ana Ana")]
    public async Task AtribuirLoteNoMesFechado(bool completa, string esperado)
    {
        await using var host = await HostComFechadas();
        using var cliente = host.CreateClient();
        var linha = await Parcela(cliente, 3);
        var pedido = new PedidoDePrevia([new(linha.GetProperty("id").GetGuid(), linha.GetProperty("selecao").Deserialize<EstadoNaSelecao>(JsonSerializerOptions.Web)!)],
            PedidoDePrevia.Atribuir, new(null, null, null, null, null, Dezembro), Ana);
        using var preparada = await cliente.PostAsJsonAsync(RotaDoLote + "/previa", pedido);
        var previa = (await preparada.Content.ReadFromJsonAsync<PreviaDoLote>())!;
        var gravada = await Gravar(cliente, new(Guid.NewGuid(), (completa ? previa.Completa! : previa.NesteMes).Referencia, true));
        Assert.Equal(esperado.Split(' '), await Donos());
        using var desfeita = await cliente.PostAsync($"{RotaDoLote}/{gravada.OperacaoId}/desfazer?mes={Dezembro}", null);
        desfeita.EnsureSuccessStatusCode();
        Assert.Equal(["Você", "Você", "Você", "Você"], await Donos());
    }

    [Fact(DisplayName = "08 18 o estorno sugerido no mês fechado pode ser confirmado e desfeito")]
    public async Task ConfirmarEstornoNoMesFechado()
    {
        origem.Cobrancas = [Parcela(1), Parcela(2), Credito(2), Credito(3), Credito(4)];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        origem.Ciclos = [origem.Ciclos[0] with { Aberto = false }, origem.Ciclos[0] with { Mes = Janeiro }];
        await Importar(cliente);
        var rota = $"/api/faturas/aberta/estornos-sugeridos/{Sugestoes(await Mes(cliente, Dezembro)).Single()}?mes={Dezembro}";
        using var confirmada = await cliente.PostAsync(rota, null);
        Assert.Equal(HttpStatusCode.OK, confirmada.StatusCode);
        var fatura = await confirmada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(Dezembro, fatura.GetProperty("vencimento").GetString());
        Assert.Single(Linhas(fatura), item => item.GetProperty("manual").GetBoolean());
        using var desfeita = await cliente.DeleteAsync(rota);
        Assert.Single(Sugestoes(await desfeita.Content.ReadFromJsonAsync<JsonElement>()));

        static IEnumerable<Guid> Sugestoes(JsonElement fatura) =>
            Linhas(fatura).Where(item => item.GetProperty("sugestao").GetBoolean()).Select(item => item.GetProperty("id").GetGuid());
    }

    private async Task<Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>> HostComFechadas()
    {
        origem.Cobrancas = [.. new[] { Novembro, Dezembro, Janeiro, Fevereiro }.Select((mes, posicao) => Parcela(posicao + 2) with
            { Mes = mes, TotalParcelas = 5, Descricao = $"Loja Teste {posicao + 2:D2}/05", DescricaoOrigem = null })];
        origem.Ciclos = [Ciclo(Novembro), Ciclo(Dezembro), Ciclo(Janeiro), Ciclo(Fevereiro)];
        var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        origem.Ciclos = [Ciclo(Novembro) with { Aberto = false }, Ciclo(Dezembro) with { Aberto = false }, Ciclo(Janeiro), Ciclo(Fevereiro)];
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        return host;
    }

    private static Task<JsonElement> Mes(HttpClient cliente, string mes) => cliente.GetFromJsonAsync<JsonElement>($"/api/faturas/aberta?mes={mes}");

    private static async Task<JsonElement> Parcela(HttpClient cliente, int numero) =>
        Linha(await Mes(cliente, new[] { Novembro, Dezembro, Janeiro, Fevereiro }[numero - 2]), $"Loja Teste {numero:D2}/05");

    /// <summary>De quem é cada parcela, em ordem de número.</summary>
    private async Task<string[]> Donos()
    {
        await using var host = Host();
        await using var escopo = host.Services.CreateAsyncScope();
        var leitura = await escopo.ServiceProvider.GetRequiredService<ILeiturasFatura>().ConsultarAsync(new(ContaLocal), default);
        return [.. leitura!.Cobrancas.OrderBy(item => item.Cobranca.Parcela).Select(item =>
            leitura.Atribuicoes.GetValueOrDefault(item.Id, Atribuicao.Inicial).ResponsavelId == Ana ? "Ana" : "Você")];
    }
}
