using System.Net;
using System.Text.Json;

namespace Finny.Tests;

/// <summary>A S2 da Spec 08, critérios 19 e 20: cada mês tem os gastos com data nele, e a repetição alcança os que já vieram.</summary>
public sealed partial class PixEOutrosTests
{
    private const string EmDezembro = "?mes=2027-01", EmJaneiro = "?mes=2027-02";

    [Fact(DisplayName = "08 19 20 o gasto fica na tela da própria data, mesmo depois da virada, e aceita edição nos dois meses")]
    public async Task SepararPorMes()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        relogio.Agora = Local(2027, 1, 5);
        var dezembro = Gasto("Conserto", 9000, "2026-12-28");
        var janeiro = Gasto("Feira", 2000, "2027-01-02");
        await Cadastrar(cliente, dezembro);
        // A fatura de dezembro ainda está aberta e é a inicial. A resposta traz o mês pedido.
        Assert.Equal(["Feira"], Nomes(await Enviar(cliente, Pix + EmJaneiro, janeiro)));
        foreach (var (consulta, nome, total, gasto) in new[] { ("", "Conserto", "90.00", dezembro), (EmDezembro, "Conserto", "90.00", dezembro), (EmJaneiro, "Feira", "20.00", janeiro) })
        {
            var tela = await Ler(cliente, consulta);
            Assert.Equal([nome], Nomes(tela));
            Assert.Equal(total, Decimal(tela.GetProperty("pixEOutros").GetProperty("total")));
            var rota = $"{Geral}/lancamentos/{gasto.id}/atribuicao{consulta}";
            Assert.Equal("Gabi", Texto(Gastos(await Enviar(cliente, rota, new { versao = Versao(Gastos(tela)[0]), responsavelId = Gabi }))[0], "responsavel"));
        }
        Assert.Empty(Nomes(await Enviar(cliente, $"{Pix}/{janeiro.id}/remover{EmJaneiro}", null)));
        Assert.Equal(["Feira"], Nomes(await Enviar(cliente, $"{Pix}/{janeiro.id}/restaurar{EmJaneiro}", null)));
    }

    [Fact(DisplayName = "08 13 o gasto de um mês que não abre responde 404")]
    public async Task RecusarMesQueNaoAbre()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var gasto = Gasto("Viagem", 9000, "2027-03-10");
        await Cadastrar(cliente, gasto);
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(cliente, $"{Geral}/lancamentos/{gasto.id}/atribuicao", new { versao = 1, responsavelId = Gabi }));
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(cliente, $"{Geral}/lancamentos/{gasto.id}/tipo", new { tipo = "recorrente", versaoEsperada = 1 }));
    }

    [Fact(DisplayName = "08 19 o recorrente do dia 10 aparece em dezembro e, quando janeiro chega, também em janeiro")]
    public async Task MostrarRecorrenteEmCadaMes()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-10"));
        Assert.Empty(Gastos(await Ler(cliente, EmJaneiro)));
        relogio.Agora = Local(2027, 1, 1);
        Assert.Equal(("10/12/2026", "10/01/2027"), (Data(await Ler(cliente, EmDezembro)), Data(await Ler(cliente, EmJaneiro))));

        static string? Data(JsonElement tela) => Texto(Assert.Single(Gastos(tela)), "data");
    }

    [Fact(DisplayName = "08 19 atribuir este e os próximos em dezembro muda janeiro já criado, e desfazer devolve os dois")]
    public async Task AtribuirComJaneiroCriado()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var dezembro = await ComJaneiroCriado(cliente);
        var janeiro = Gastos(await Ler(cliente, EmJaneiro))[0];
        await Enviar(cliente, Rota(janeiro, "atribuicao"), new { versao = 1, responsavelId = Mãe, alcance = "este" });

        await Enviar(cliente, Rota(dezembro, "atribuicao"), new { versao = 1, responsavelId = Gabi, alcance = "este-e-proximos" });
        Assert.Equal(("Gabi", "Gabi"), await Donos(cliente));
        await Enviar(cliente, DesfazerOAlcance(dezembro), new { versao = 2 });
        Assert.Equal(("Você", "Mãe"), await Donos(cliente));

        // Com dezembro e os próximos já com a pessoa, falta só janeiro.
        await Enviar(cliente, Rota(dezembro, "atribuicao"), new { versao = 3, responsavelId = Você, alcance = "este-e-proximos" });
        Assert.Equal(("Você", "Você"), await Donos(cliente));
    }

    [Fact(DisplayName = "08 19 janeiro editado depois impede desfazer este e os próximos, sem mudar nenhum")]
    public async Task RecusarDesfazerComJaneiroMudado()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var dezembro = await ComJaneiroCriado(cliente);
        await Enviar(cliente, Rota(dezembro, "atribuicao"), new { versao = 1, responsavelId = Gabi, alcance = "este-e-proximos" });
        await Enviar(cliente, Rota(Gastos(await Ler(cliente, EmJaneiro))[0], "atribuicao"), new { versao = 2, responsavelId = Mãe, alcance = "este" });
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, DesfazerOAlcance(dezembro), new { versao = 2 }));
        Assert.Equal(("Gabi", "Mãe"), await Donos(cliente));
    }

    [Theory(DisplayName = "08 19 dividir este e os próximos em dezembro divide janeiro, já criado ou criado depois, e desfazer volta os dois")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DividirComJaneiroCriado(bool criadoAntes)
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var dezembro = criadoAntes ? await ComJaneiroCriado(cliente) : Gastos(await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-10")))[0];
        await Enviar(cliente, Rota(dezembro, "divisao"), Metade(dezembro, "este-e-proximos"));
        relogio.Agora = Local(2027, 1, 5);
        Assert.Equal(("Você e Gabi", "Você e Gabi"), await Donos(cliente));
        Assert.True((await Enviar(cliente, Rota(dezembro, "divisao/desfazer"), Desfazer(2))).GetProperty("comProximos").GetBoolean());
        Assert.Equal(("Você", "Você"), await Donos(cliente));
    }

    [Fact(DisplayName = "08 19 trocar para Compra do mês em dezembro tira janeiro já criado, e desfazer o traz de volta como era")]
    public async Task PararComJaneiroCriado()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var dezembro = await ComJaneiroCriado(cliente);
        await Enviar(cliente, Rota(Gastos(await Ler(cliente, EmJaneiro))[0], "atribuicao"), new { versao = 1, responsavelId = Mãe, alcance = "este" });
        await Trocar(cliente, dezembro, "compra-do-mes", 1);
        Assert.Empty(Gastos(await Ler(cliente, EmJaneiro)));
        Assert.Equal("Compra do mês", Texto(Gastos(await Ler(cliente, EmDezembro))[0], "tipo"));
        await Trocar(cliente, dezembro, "recorrente", 2);
        Assert.Equal(("Você", "Mãe"), await Donos(cliente));

        // Com a repetição parada, o novo responsável vale também para janeiro quando ela volta.
        await Trocar(cliente, dezembro, "compra-do-mes", 3);
        await Enviar(cliente, Rota(dezembro, "atribuicao"), new { versao = 1, responsavelId = Gabi });
        await Trocar(cliente, dezembro, "recorrente", 4);
        Assert.Equal(("Gabi", "Gabi"), await Donos(cliente));
    }

    [Fact(DisplayName = "08 19 com a repetição parada em janeiro, trocar o tipo em dezembro e desfazer não repete janeiro")]
    public async Task NaoRepetirJaneiro()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var dezembro = await ComJaneiroCriado(cliente);
        await Trocar(cliente, Gastos(await Ler(cliente, EmJaneiro))[0], "compra-do-mes", 1);
        await Trocar(cliente, dezembro, "compra-do-mes", 1);
        await Trocar(cliente, dezembro, "recorrente", 2);
        Assert.Single(Gastos(await Ler(cliente, EmJaneiro)));
        Assert.Equal(1, await Contar("recorrencias"));
    }

    /// <summary>O aluguel do dia 10, visto em 05/01 com o de janeiro já criado. Devolve o de dezembro.</summary>
    private async Task<JsonElement> ComJaneiroCriado(HttpClient cliente)
    {
        var dezembro = Gastos(await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-10")))[0];
        relogio.Agora = Local(2027, 1, 5);
        Assert.Equal(("Você", "Você"), await Donos(cliente));
        return dezembro;
    }

    private static async Task<(string?, string?)> Donos(HttpClient cliente) => (
        Texto(Assert.Single(Gastos(await Ler(cliente, EmDezembro))), "responsavel"), Texto(Assert.Single(Gastos(await Ler(cliente, EmJaneiro))), "responsavel"));

    private static string DesfazerOAlcance(JsonElement gasto) => $"{Pix}/{gasto.GetProperty("id").GetGuid()}/alcance/desfazer";
}
