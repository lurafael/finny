using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>A S2 da Spec 08, critérios 13 a 15 e 18: as edições valem em qualquer mês que pode ser aberto.</summary>
public sealed partial class FaturaApiTests
{
    private const string Edicoes = "/api/faturas/aberta/lancamentos/";

    [Theory(DisplayName = "08 13 14 18 a compra aceita as mesmas ações no mês fechado e no seguinte, e a resposta traz o mês da tela")]
    [InlineData(FimDoAno)]
    [InlineData(AnoNovo)]
    public async Task EditarForaDoMesInicial(string mes)
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(mes == FimDoAno ? DezembroTodoFechado() : PresenteEmJaneiro()));
        using var cliente = host.CreateClient();
        using var inicial = await AtualizarEConsultar(cliente);
        Assert.NotEqual(mes, Vencimento(inicial));
        using var tela = await Consultar(cliente, $"?mes={mes}");
        var total = Total(tela);
        var presente = Edicoes + Linhas(tela)["Presente"].GetProperty("id").GetString();

        using var atribuida = await Editar(presente + "/atribuicao", new { versao = 0, nome = "Mãe" });
        Conferir(atribuida.RootElement, total, "Mãe");
        var mae = Linhas(atribuida)["Presente"].GetProperty("atribuicao").GetProperty("responsavelId").GetGuid();
        using var dividida = await Editar(presente + "/divisao", new { versao = 1, valorDoLancamentoCentavos = 5000,
            primeiroResponsavelId = Responsavel.Voce.Id, segundoResponsavelId = mae, primeiraParteCentavos = 2500 });
        Conferir(dividida.RootElement.GetProperty("fatura"), total, "Você e Mãe");
        using var desfeita = await Editar(presente + "/divisao/desfazer", new { versao = 2, valorDoLancamentoCentavos = 5000 });
        Conferir(desfeita.RootElement.GetProperty("fatura"), total, "Mãe");
        using var tipo = await cliente.PostAsJsonAsync(presente + "/tipo", new { tipo = "recorrente", versaoEsperada = 0 });
        Assert.Equal(HttpStatusCode.OK, tipo.StatusCode);

        // Os R$ 50,00 saem só do total deste mês e voltam.
        using var antes = await Consultar(cliente, $"?mes={mes}");
        Assert.Equal("Recorrente", Linhas(antes)["Presente"].GetProperty("tipo").GetString());
        var oculta = await AplicarLote(cliente, mes, "ocultar", Linhas(antes)["Presente"]);
        Assert.Equal((mes, decimal.Parse(total!, System.Globalization.CultureInfo.InvariantCulture) - 50), (oculta.Fatura.Vencimento,
            decimal.Parse(oculta.Fatura.Total!.Decimal, System.Globalization.CultureInfo.InvariantCulture)));
        using var depois = await Consultar(cliente);
        Assert.Equal(Total(inicial), Total(depois));
        using var ocultada = await Consultar(cliente, $"?mes={mes}");
        Assert.Equal(total, (await AplicarLote(cliente, mes, "mostrar", Linhas(ocultada)["Presente"])).Fatura.Total!.Decimal);

        using var atualizada = await Editar("/api/pluggy/atualizacoes", null);
        Conferir(atualizada.RootElement, total, "Mãe");

        async Task<JsonDocument> Editar(string rota, object? corpo)
        {
            using var resposta = await cliente.PostAsync($"{rota}?mes={mes}", corpo is null ? null : JsonContent.Create(corpo));
            Assert.True(resposta.IsSuccessStatusCode, rota + " " + resposta.StatusCode);
            return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        }

        void Conferir(JsonElement fatura, string? totalEsperado, string responsavel)
        {
            Assert.Equal((mes, totalEsperado), (fatura.GetProperty("vencimento").GetString(), fatura.GetProperty("total").GetProperty("decimal").GetString()));
            Assert.Equal(responsavel, fatura.GetProperty("cartoes").EnumerateArray().SelectMany(cartao => cartao.GetProperty("lancamentos").EnumerateArray())
                .Single(item => item.GetProperty("descricao").GetString() == "Presente").GetProperty("responsavel").GetString());
        }
    }

    [Fact(DisplayName = "08 15 o lote vale para o mês da tela: o item de outro mês responde 409, e o mês malformado, 400")]
    public async Task ConferirMesDoLote()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(DezembroTodoFechado()));
        using var cliente = host.CreateClient();
        using var inicial = await AtualizarEConsultar(cliente);
        using var dezembro = await Consultar(cliente, $"?mes={FimDoAno}");
        var presente = Linhas(dezembro)["Presente"];
        foreach (var (mes, esperado) in new[] { (null, HttpStatusCode.Conflict), (AnoNovo, HttpStatusCode.Conflict), ("2030-01", HttpStatusCode.Conflict),
            ("janeiro", HttpStatusCode.BadRequest), (FimDoAno, HttpStatusCode.OK) })
        {
            using var previa = await cliente.PostAsJsonAsync(Edicoes + "lote/previa", Pedir(mes, "ocultar", presente));
            Assert.Equal(esperado, previa.StatusCode);
        }
    }

    [Theory(DisplayName = "08 13 as rotas que devolvem a fatura recusam o mês malformado antes de gravar")]
    [InlineData("/api/pluggy/atualizacoes")]
    [InlineData(Edicoes + "{0}/atribuicao")]
    [InlineData(Edicoes + "{0}/divisao/desfazer")]
    [InlineData(Edicoes + "lote/{0}/desfazer")]
    [InlineData("/api/faturas/aberta/operacoes-de-parcelas/{0}/desfazer")]
    [InlineData("/api/faturas/aberta/estornos-sugeridos/{0}")]
    [InlineData("/api/pix-e-outros/{0}/remover")]
    [InlineData("/api/pix-e-outros/{0}/restaurar")]
    public async Task RecusarMesNasEdicoes(string rota)
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(Virada()));
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        var id = Linhas(fatura)["Presente"].GetProperty("id").GetString();
        using var resposta = await cliente.PostAsJsonAsync(string.Format(rota, id) + "?mes=2027-13", new { versao = 0, nome = "Mãe", valorDoLancamentoCentavos = 5000 });
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.True((await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("mes", out _));
        using var depois = await Consultar(cliente);
        Assert.Equal("Você", Linhas(depois)["Presente"].GetProperty("responsavel").GetString());
    }

    /// <summary>Os dois bancos fecharam dezembro, e o Itaú já tem a Padaria em janeiro, que passa a ser o mês inicial.</summary>
    private static LeituraBancaria DezembroTodoFechado()
    {
        var leitura = Virada(comFatura: true, comReferencia: true);
        return leitura with
        {
            Faturas = [.. leitura.Faturas, DezembroFechado with { Credito = "itau", Referencia = "itau-dez" }],
            Cobrancas = [.. leitura.Cobrancas.Select(item => item.Credito == "itau" ? item with { FaturaOficial = "itau-dez" } : item),
                Gasta("itau", "2345", "Padaria", 1200) with { Lancamento = new(2027, 1, 3) }],
        };
    }

    /// <summary>O Nubank fechou dezembro, e o Presente ficou para janeiro. O Itaú mantém dezembro como o mês inicial.</summary>
    private static LeituraBancaria PresenteEmJaneiro()
    {
        var leitura = Virada(comFatura: true, comReferencia: true);
        return leitura with { Cobrancas = [.. leitura.Cobrancas.Select(item =>
            item.Descricao == "Presente" ? item with { FaturaOficial = null, Lancamento = new(2026, 12, 30) } : item)] };
    }

    private static PedidoDePrevia Pedir(string? mes, string acao, JsonElement linha) => new(
        [new(linha.GetProperty("id").GetGuid(), linha.GetProperty("selecao").Deserialize<EstadoNaSelecao>(JsonSerializerOptions.Web)!)],
        acao, new(null, null, null, null, null, mes));

    private static async Task<OperacaoDeParcelas> AplicarLote(HttpClient cliente, string mes, string acao, JsonElement linha)
    {
        using var resposta = await cliente.PostAsJsonAsync(Edicoes + "lote/previa", Pedir(mes, acao, linha));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var previa = await resposta.Content.ReadFromJsonAsync<PreviaDoLote>();
        using var gravada = await cliente.PostAsJsonAsync($"{Edicoes}lote?mes={mes}", new ConfirmacaoDoLote(Guid.NewGuid(), previa!.NesteMes.Referencia, false));
        return (await gravada.Content.ReadFromJsonAsync<OperacaoDeParcelas>())!;
    }
}
