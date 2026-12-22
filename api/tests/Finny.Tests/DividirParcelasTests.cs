using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>Os casos levam o número do critério no plano da Spec 06.</summary>
public sealed partial class AtribuirCompraApiTests
{
    [Fact(DisplayName = "PAR-06 PAR-11 PAR-12 divide ao meio em dois vencimentos e desfaz, devolvendo cada parcela a quem a tinha")]
    public async Task DividirEDesfazerTodas()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        // A 3/4 está com Ana e a 4/4 nunca foi revisada, por isso está com Você.
        var antes = await Atribuir(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana);

        var fatura = await FaturaDepois(cliente, antes, Dividir(Ana, Bia));
        Assert.Equal([("Você", "0.00"), ("Ana", "5.00"), ("Bia", "5.00")], Totais(fatura));
        Assert.Equal(Decimal(antes.GetProperty("total")), Decimal(fatura.GetProperty("total")));
        Assert.Equal((Você, new Divisao(Ana, Bia, 501, 500)), await EstadoDaSeguinte());

        // Um pedido só: o Finny sabe que as duas foram divididas juntas.
        var desfeita = await Confirmada(await Desfazer(cliente, Linha(fatura, "Loja Teste 03/04")));
        Assert.Equal(2, desfeita.GetProperty("quantidade").GetInt32());
        fatura = desfeita.GetProperty("fatura");
        Assert.Equal("Ana", Linha(fatura, "Loja Teste 03/04").GetProperty("responsavel").GetString());
        Assert.Equal((Você, null), await EstadoDaSeguinte());
        Assert.Equal(0, await Contar("divisoes_lancamento"));
    }

    [Theory(DisplayName = "PAR-07 dividir e desfazer valem também para a parcela com outro ajuste")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DividirSobreAjusteExistente(bool dividida)
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        await AjustarSeguinte(dividida);
        var dono = (await EstadoDaSeguinte()).Responsavel;
        var fatura = await FaturaDepois(cliente, await Consultar(cliente), Dividir(Você, Ana));
        Assert.Equal((dono, new Divisao(Você, Ana, 501, 500)), await EstadoDaSeguinte());
        await Confirmada(await Desfazer(cliente, Linha(fatura, "Loja Teste 03/04")));
        Assert.Equal((dono, null), await EstadoDaSeguinte());
    }

    [Theory(DisplayName = "PAR-12 Desfazer divisão deixa como está a parcela que não veio da mesma operação ou mudou depois")]
    [InlineData("individuais")]
    [InlineData("estaEditada")]
    [InlineData("outraEditada")]
    [InlineData("outraFechou")]
    public async Task DesfazerSoADivisaoFeita(string caso)
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        var fatura = await Consultar(cliente);
        if (caso == "individuais") await AjustarSeguinte(dividida: true);
        else fatura = await FaturaDepois(cliente, fatura, Dividir(Você, Ana));
        if (caso is "individuais" or "estaEditada")
            (_, fatura) = await Dividir(cliente, Linha(fatura, "Loja Teste 03/04"), Você, Ana, 600);
        if (caso == "outraEditada")
            await Executar($"UPDATE atribuicoes_lancamento SET Versao = 2 WHERE LancamentoId = '{Texto(Assert.Single(await Ids("Parcela = 4")))}'");
        if (caso == "outraFechou")
        {
            origem.Ciclos = [Ciclo(Dezembro), Ciclo(Janeiro) with { Aberto = false }];
            await Importar(cliente);
        }
        var seguinte = await EstadoDaSeguinte();

        var desfeita = await Confirmada(await Desfazer(cliente, Linha(fatura, "Loja Teste 03/04")));
        Assert.Equal(1, desfeita.GetProperty("quantidade").GetInt32());
        Assert.Equal("Você", Linha(desfeita.GetProperty("fatura"), "Loja Teste 03/04").GetProperty("responsavel").GetString());
        Assert.NotNull(seguinte.Divisao);
        Assert.Equal(seguinte, await EstadoDaSeguinte());
    }

    [Fact(DisplayName = "PAR-12 a falha no meio de Desfazer divisão mantém todas divididas")]
    public async Task ReverterDivisaoIncompleta()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var fatura = await FaturaDepois(cliente, await Consultar(cliente), Dividir(Você, Ana));
        await Executar("""
            CREATE TRIGGER falha BEFORE DELETE ON divisoes_lancamento
            WHEN (SELECT COUNT(*) FROM divisoes_lancamento) = 1 BEGIN SELECT RAISE(ABORT, 'falha'); END
            """);
        using var resposta = await Desfazer(cliente, Linha(fatura, "Loja Teste 03/04"));
        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal(2, await Contar("divisoes_lancamento"));
    }

    [Fact(DisplayName = "PAR-06 uma parcela de R$ 0,01 recusa a divisão da série inteira")]
    public async Task RecusarCentavoUnico()
    {
        await using var host = await HostComSerie([Parcela(3), Seguinte() with { Centavos = 1 }]);
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        await ConferirMotivo(await EditarTodas(cliente, ancora, Dividir(Você, Ana)), "menos de R$ 0,02");
    }

    [Fact(DisplayName = "PAR a divisão de todas valida os campos, as pessoas e a parcela que a ADM via")]
    public async Task ValidarDivisaoDaSerie()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        foreach (var (edicao, status) in new (object, HttpStatusCode)[]
        {
            (new { acao = "outra" }, HttpStatusCode.BadRequest),
            (new { acao = "dividir", primeiroResponsavelId = Você }, HttpStatusCode.BadRequest),
            (Dividir(Ana, Ana), HttpStatusCode.BadRequest),
            (Dividir(Você, Bia), HttpStatusCode.NotFound),
            (Dividir(Ana, Você), HttpStatusCode.Conflict),
            (new { acao = "desfazerDivisao" }, HttpStatusCode.BadRequest),
        })
        {
            using var resposta = await EditarTodas(cliente, ancora, edicao);
            Assert.True(status == resposta.StatusCode, $"{edicao}: {resposta.StatusCode}");
        }
        Assert.Equal(0, await Contar("operacoes_parcelas"));
    }

    [Fact(DisplayName = "PAR-12 desfazer o lote restaura as atribuições, avança as versões e pode ser repetido")]
    public async Task DesfazerLote()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        var atribuicao = await Confirmada(await EditarTodas(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana));
        var edicao = await Confirmada(await EditarTodas(cliente,
            Linha(atribuicao.GetProperty("fatura"), "Loja Teste 03/04"), Dividir(Ana, Bia)));

        var desfeita = await Confirmada(await DesfazerOperacao(cliente, edicao));
        Assert.Equal(("desfeita", 2), (desfeita.GetProperty("estado").GetString(), desfeita.GetProperty("quantidadeAlterada").GetInt32()));
        Assert.Equal("Ana", Linha(desfeita.GetProperty("fatura"), "Loja Teste 03/04").GetProperty("responsavel").GetString());
        Assert.Equal((Ana, null), await EstadoDaSeguinte());
        Assert.Equal(desfeita.GetRawText(), (await Confirmada(await DesfazerOperacao(cliente, edicao))).GetRawText());

        // A atribuição gravou versões mais antigas que as atuais, por isso não pode mais ser desfeita pelo aviso.
        await ConferirMotivo(await DesfazerOperacao(cliente, atribuicao), "mudou depois");
        Assert.Equal((Ana, null), await EstadoDaSeguinte());
    }

    [Fact(DisplayName = "PAR-10 PAR-12 repetir uma confirmação já desfeita devolve o estado sem reaplicar, e o cadastro novo fica")]
    public async Task NaoReaplicarDesfeita()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var id = Guid.NewGuid();
        var operacao = await Confirmada(await EditarTodas(cliente, ancora, nome: "Bia", operacao: id));
        await Confirmada(await DesfazerOperacao(cliente, operacao));
        var repetida = await Confirmada(await EditarTodas(cliente, ancora, nome: "Bia", operacao: id));
        Assert.Equal("desfeita", repetida.GetProperty("estado").GetString());
        Assert.Equal([("Você", "10.00")], Totais(repetida.GetProperty("fatura")));
        Assert.Equal(["Você", "Ana", "Bia"], Nomes(repetida.GetProperty("fatura")));
    }

    [Theory(DisplayName = "PAR-12 uma parcela alterada ou fechada impede desfazer qualquer uma")]
    [InlineData("revisada")]
    [InlineData("fechou")]
    [InlineData("valor")]
    [InlineData("parcial")]
    public async Task RecusarDesfazerLote(string caso)
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var operacao = await Confirmada(await EditarTodas(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Dividir(Você, Ana)));
        if (caso == "revisada") await Desfazer(cliente, Linha(operacao.GetProperty("fatura"), "Loja Teste 03/04"));
        else
        {
            if (caso == "fechou") origem.Ciclos = [Ciclo(Dezembro) with { Aberto = false }, Ciclo(Janeiro)];
            if (caso == "valor") origem.Cobrancas = [Parcela(3), Seguinte() with { Centavos = 1002 }];
            origem.Completa = caso != "parcial";
            await Importar(cliente);
        }
        var divisoes = await Contar("divisoes_lancamento");
        using var resposta = await DesfazerOperacao(cliente, operacao);
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal(divisoes, await Contar("divisoes_lancamento"));
    }

    [Fact(DisplayName = "PAR-12 a falha no meio do desfazimento mantém o lote inteiro")]
    public async Task ReverterDesfazimentoIncompleto()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var operacao = await Confirmada(await EditarTodas(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Dividir(Você, Ana)));
        await Executar("""
            CREATE TRIGGER falha BEFORE DELETE ON divisoes_lancamento
            WHEN (SELECT COUNT(*) FROM divisoes_lancamento) = 1 BEGIN SELECT RAISE(ABORT, 'falha'); END
            """);
        using var resposta = await DesfazerOperacao(cliente, operacao);
        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal(operacao.GetProperty("fatura").GetRawText(), (await Consultar(cliente)).GetRawText());
        await Executar("DROP TRIGGER falha");
        Assert.Equal("desfeita", (await Confirmada(await DesfazerOperacao(cliente, operacao))).GetProperty("estado").GetString());
    }

    [Fact(DisplayName = "PAR-13 outra conta não desfaz a operação")]
    public async Task IsolarDesfazimento()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var operacao = await Confirmada(await EditarTodas(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Dividir(Você, Ana)));
        await using var outro = Host(conta: Guid.NewGuid());
        using var alheio = outro.CreateClient();
        await Importar(alheio);
        using var resposta = await DesfazerOperacao(alheio, operacao);
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal(2, await Contar("divisoes_lancamento"));
    }

    private static object Dividir(Guid primeiro, Guid segundo) =>
        new { acao = "dividir", primeiroResponsavelId = primeiro, segundoResponsavelId = segundo };

    private static async Task<JsonElement> FaturaDepois(HttpClient cliente, JsonElement fatura, object edicao) =>
        (await Confirmada(await EditarTodas(cliente, Linha(fatura, "Loja Teste 03/04"), edicao))).GetProperty("fatura");

    private static Task<HttpResponseMessage> DesfazerOperacao(HttpClient cliente, JsonElement operacao) => cliente.PostAsync(
        $"/api/faturas/aberta/operacoes-de-parcelas/{operacao.GetProperty("operacaoId").GetGuid()}/desfazer", null);
}
