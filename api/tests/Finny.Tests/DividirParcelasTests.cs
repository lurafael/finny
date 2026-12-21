using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>Os casos levam o número do critério no plano da Spec 06.</summary>
public sealed partial class AtribuirCompraApiTests
{
    [Theory(DisplayName = "PAR-06 aplica a proporção com a fração para a primeira pessoa e um centavo para cada")]
    [InlineData(6000, 10000, 10001, 6001)]
    [InlineData(6000, 10000, 10000, 6000)]
    [InlineData(1, 10000, 2, 1)]
    [InlineData(9999, 10000, 100, 99)]
    [InlineData(4_000_000_000_000_000_000, 8_000_000_000_000_000_000, 9_000_000_000_000_000_001, 4_500_000_000_000_000_001)]
    public void AplicarProporcao(long primeira, long referencia, long centavos, long esperada) =>
        Assert.Equal(esperada, DividirSerie.PrimeiraParte(primeira, referencia, centavos));

    [Fact(DisplayName = "PAR-07 as divisões gravadas juntas se reconhecem a partir de qualquer parcela")]
    public void ReconhecerProporcaoDeQualquerAncora()
    {
        long[] valores = [2, 3, 99, 10000, 10001, 32001];
        foreach (var referencia in valores)
            for (var primeira = 1L; primeira < referencia; primeira += Math.Max(1, referencia / 97))
            {
                var divisoes = valores.Select(valor => Dividida(DividirSerie.PrimeiraParte(primeira, referencia, valor), valor)).ToArray();
                foreach (var uma in divisoes)
                    foreach (var outra in divisoes) Assert.True(DividirSerie.MesmaDivisao(uma, outra), $"{uma} {outra}");
            }
        var metades = valores.Select(valor => Dividida(DividirSerie.Metade(valor), valor)).ToArray();
        Assert.All(metades, uma => Assert.All(metades, outra => Assert.True(DividirSerie.MesmaDivisao(uma, outra))));
        Assert.False(DividirSerie.MesmaDivisao(Dividida(6000, 10000), Dividida(6001, 10000)));
        Assert.False(DividirSerie.MesmaDivisao(Dividida(6000, 10000), Dividida(8000, 10000)));
        Assert.False(DividirSerie.MesmaDivisao(Dividida(5000, 10000), new(Ana, Você, 5000, 5000)));

        static Divisao Dividida(long primeira, long valor) => new(Você, Ana, primeira, valor - primeira);
    }

    [Fact(DisplayName = "PAR-06 PAR-11 PAR-12 divide, edita a proporção e desfaz em dois vencimentos, restaurando cada responsável")]
    public async Task DividirEditarEDesfazer()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        // A 3/4 está com Ana e a 4/4 nunca foi revisada, por isso está com Você.
        var antes = await Atribuir(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana);
        var ancora = Linha(antes, "Loja Teste 03/04");

        var (previa, operacao) = await EditarSerie(cliente, ancora, Dividir(Ana, Bia));
        Assert.Equal(["Ana 10.00 > Ana 5.00 + Bia 5.00", "Você 10.01 > Ana 5.01 + Bia 5.00"], Resumo(previa));
        var fatura = operacao.GetProperty("fatura");
        Assert.Equal([("Você", "0.00"), ("Ana", "5.00"), ("Bia", "5.00")], Totais(fatura));
        Assert.Equal(Decimal(antes.GetProperty("total")), Decimal(fatura.GetProperty("total")));

        (previa, operacao) = await EditarSerie(cliente, ancora, EditarPartes(Ana, Bia, 600, 1000));
        Assert.Equal(["Ana 5.00 + Bia 5.00 > Ana 6.00 + Bia 4.00", "Ana 5.01 + Bia 5.00 > Ana 6.01 + Bia 4.00"], Resumo(previa));
        Assert.Equal([("Você", "0.00"), ("Ana", "6.00"), ("Bia", "4.00")], Totais(operacao.GetProperty("fatura")));

        (previa, operacao) = await EditarSerie(cliente, ancora, new { acao = "desfazerDivisao" });
        Assert.Equal(["Ana 6.00 + Bia 4.00 > Ana 10.00", "Ana 6.01 + Bia 4.00 > Você 10.01"], Resumo(previa));
        Assert.Equal(2, operacao.GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal("Ana", Linha(operacao.GetProperty("fatura"), "Loja Teste 03/04").GetProperty("responsavel").GetString());
        Assert.Equal(0, await Contar("divisoes_lancamento"));
    }

    [Fact(DisplayName = "PAR-11 a divisão gravada aparece na fatura seguinte, que aceita editar a série pela outra parcela")]
    public async Task DividirProximaFatura()
    {
        await using var host = await HostComSerie([Parcela(3), Seguinte(), Seguinte() with
            { Referencia = "fevereiro", Parcela = 2, Mes = "2027-02", Centavos = 1002 }]);
        using var cliente = host.CreateClient();
        origem.Ciclos = [Ciclo(Dezembro), Ciclo(Janeiro), Ciclo("2027-02")];
        await Importar(cliente);
        await EditarSerie(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Dividir(Você, Ana));
        // Os números das parcelas não seguem os vencimentos aqui. O que importa é haver duas em aberto.
        origem.Ciclos = [Ciclo(Dezembro) with { Aberto = false }, Ciclo(Janeiro), Ciclo("2027-02")];
        await Importar(cliente);
        var janeiro = await Consultar(cliente);
        var ancora = Assert.Single(Linhas(janeiro));
        Assert.Equal(["Você 5.01", "Ana 5.00"], Partes(ancora));
        var (previa, _) = await EditarSerie(cliente, ancora, EditarPartes(Você, Ana, 1, 1001));
        Assert.Equal(["Você 5.01 + Ana 5.01 > Você 0.02 + Ana 10.00", "Você 5.01 + Ana 5.00 > Você 0.01 + Ana 10.00"], Resumo(previa));
        Assert.Equal(["3 fechada"], Excluidas(previa).Where(item => item.StartsWith('3')));
    }

    [Theory(DisplayName = "PAR-07 a divisão em série recusa ajustes incompatíveis sem gravar nada")]
    [InlineData("dividir", "atribuida", "já foi atribuída a Bia")]
    [InlineData("dividir", "outra-divisao", "está dividida")]
    [InlineData("editar", "inteira", "não está dividida")]
    [InlineData("editar", "outra-divisao", "tem uma divisão diferente")]
    [InlineData("editar", "outra-dupla", "tem uma divisão diferente")]
    [InlineData("desfazer", "outra-divisao", "tem uma divisão diferente")]
    public async Task RecusarDivisaoIncompativel(string acao, string seguinte, string motivo)
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        if (acao != "dividir") await Dividir(cliente, ancora, Você, Ana, 600);
        var id = Texto(Assert.Single(await Ids("Parcela = 4")));
        await Executar($"INSERT INTO atribuicoes_lancamento VALUES ('{Texto(ContaLocal)}', '{id}', {(seguinte == "atribuida" ? $"'{Texto(Bia)}'" : "NULL")}, 1)");
        if (seguinte.StartsWith("outra", StringComparison.Ordinal))
            await Executar($"INSERT INTO divisoes_lancamento VALUES ('{Texto(ContaLocal)}', '{id}', NULL, " +
                (seguinte == "outra-dupla" ? $"'{Texto(Bia)}', 601, 400)" : $"'{Texto(Ana)}', 801, 200)"));
        await ConferirMotivo(await cliente.PostAsJsonAsync(CaminhoDasParcelas(ancora) + "/previa", acao switch
        {
            "dividir" => Dividir(Você, Ana), "editar" => EditarPartes(Você, Ana, 500, 1000), _ => new { acao = "desfazerDivisao" },
        }), "A parcela 4/4 " + motivo);
        Assert.Equal(0, await Contar("operacoes_parcelas"));
    }

    [Fact(DisplayName = "PAR-07 a parcela inteira já está no resultado de desfazer e fica sem alteração")]
    public async Task ManterInteiraAoDesfazer()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        await Dividir(cliente, ancora, Você, Ana, 600);
        var (previa, operacao) = await EditarSerie(cliente, ancora, new { acao = "desfazerDivisao" });
        Assert.Equal([true, false], previa.GetProperty("parcelas").EnumerateArray().Select(item => item.GetProperty("altera").GetBoolean()));
        Assert.Equal(1, operacao.GetProperty("quantidadeAlterada").GetInt32());
    }

    [Fact(DisplayName = "PAR-06 uma parcela de R$ 0,01 recusa a divisão da série inteira")]
    public async Task RecusarCentavoUnico()
    {
        await using var host = await HostComSerie([Parcela(3), Seguinte() with { Centavos = 1 }]);
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        await ConferirMotivo(await cliente.PostAsJsonAsync(CaminhoDasParcelas(ancora) + "/previa", Dividir(Você, Ana)), "menos de R$ 0,02");
    }

    [Fact(DisplayName = "PAR a divisão em série valida os campos, as pessoas e a parcela que a ADM via")]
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
            (EditarPartes(Você, Ana, 1000, 1000), HttpStatusCode.BadRequest),
            (new { acao = "editarDivisao", primeiroResponsavelId = Você, segundoResponsavelId = Ana }, HttpStatusCode.BadRequest),
            (Dividir(Você, Bia), HttpStatusCode.NotFound),
            (Dividir(Ana, Você), HttpStatusCode.Conflict),
            (EditarPartes(Você, Ana, 600, 1000), HttpStatusCode.Conflict),
            (new { acao = "desfazerDivisao" }, HttpStatusCode.Conflict),
        })
        {
            using var resposta = await cliente.PostAsJsonAsync(CaminhoDasParcelas(ancora) + "/previa", edicao);
            Assert.True(status == resposta.StatusCode, $"{edicao}: {resposta.StatusCode}");
        }
        await Dividir(cliente, ancora, Você, Ana, 600);
        using var valorAntigo = await cliente.PostAsJsonAsync(CaminhoDasParcelas(ancora) + "/previa", EditarPartes(Você, Ana, 600, 1100));
        Assert.Equal(HttpStatusCode.Conflict, valorAntigo.StatusCode);
    }

    [Fact(DisplayName = "PAR-12 desfazer o lote restaura atribuições e divisões, avança as versões e pode ser repetido")]
    public async Task DesfazerLote()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        var ancora = Linha(await Atribuir(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana), "Loja Teste 03/04");
        var (_, divisao) = await EditarSerie(cliente, ancora, Dividir(Ana, Bia));
        var (_, edicao) = await EditarSerie(cliente, ancora, EditarPartes(Ana, Bia, 700, 1000));

        var desfeita = await Confirmada(await DesfazerOperacao(cliente, edicao));
        Assert.Equal(("desfeita", 2), (desfeita.GetProperty("estado").GetString(), desfeita.GetProperty("quantidadeAlterada").GetInt32()));
        Assert.Equal(["Ana 5.00", "Bia 5.00"], Partes(Linha(desfeita.GetProperty("fatura"), "Loja Teste 03/04")));
        Assert.Equal(desfeita.GetRawText(), (await Confirmada(await DesfazerOperacao(cliente, edicao))).GetRawText());

        // A divisão gravou versões mais antigas que as atuais, por isso não pode mais ser desfeita pelo aviso.
        await ConferirMotivo(await DesfazerOperacao(cliente, divisao), "mudou depois");
        Assert.Equal(2, await Contar("divisoes_lancamento"));
    }

    [Fact(DisplayName = "PAR-10 PAR-12 repetir uma confirmação já desfeita devolve o estado sem reaplicar, e o cadastro novo fica")]
    public async Task NaoReaplicarDesfeita()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, nome: "Bia");
        var id = Guid.NewGuid();
        var operacao = await Confirmada(await Confirmar(cliente, ancora, previa, nome: "Bia", operacao: id));
        await Confirmada(await DesfazerOperacao(cliente, operacao));
        var repetida = await Confirmada(await Confirmar(cliente, ancora, previa, nome: "Bia", operacao: id));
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
        var (_, operacao) = await EditarSerie(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Dividir(Você, Ana));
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
        var (_, operacao) = await EditarSerie(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Dividir(Você, Ana));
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
        var (_, operacao) = await EditarSerie(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Dividir(Você, Ana));
        await using var outro = Host(conta: Guid.NewGuid());
        using var alheio = outro.CreateClient();
        await Importar(alheio);
        using var resposta = await DesfazerOperacao(alheio, operacao);
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal(2, await Contar("divisoes_lancamento"));
    }

    private static object Dividir(Guid primeiro, Guid segundo) =>
        new { acao = "dividir", primeiroResponsavelId = primeiro, segundoResponsavelId = segundo };

    private static object EditarPartes(Guid primeiro, Guid segundo, long primeira, long valor) => new
    {
        acao = "editarDivisao", primeiroResponsavelId = primeiro, segundoResponsavelId = segundo,
        primeiraParteCentavos = primeira, valorDoLancamentoCentavos = valor,
    };

    private static async Task<(JsonElement Previa, JsonElement Operacao)> EditarSerie(HttpClient cliente, JsonElement ancora, object edicao)
    {
        var previa = await Confirmada(await cliente.PostAsJsonAsync(CaminhoDasParcelas(ancora) + "/previa", edicao));
        return (previa, await Confirmada(await cliente.PostAsJsonAsync(CaminhoDasParcelas(ancora), new
        {
            operacaoId = Guid.NewGuid(), edicao, mesmaCompra = true, retrato = previa.GetProperty("retrato").GetString(),
        })));
    }

    private static Task<HttpResponseMessage> DesfazerOperacao(HttpClient cliente, JsonElement operacao) => cliente.PostAsync(
        $"/api/faturas/aberta/operacoes-de-parcelas/{operacao.GetProperty("operacaoId").GetGuid()}/desfazer", null);

    private static string[] Resumo(JsonElement previa)
    {
        return [.. previa.GetProperty("parcelas").EnumerateArray().Select(item => Juntar(item, "atual") + " > " + Juntar(item, "proposto"))];

        static string Juntar(JsonElement parcela, string estado) => string.Join(" + ", parcela.GetProperty(estado).EnumerateArray()
            .Select(parte => $"{parte.GetProperty("nome").GetString()} {Decimal(parte.GetProperty("valor"))}"));
    }
}
