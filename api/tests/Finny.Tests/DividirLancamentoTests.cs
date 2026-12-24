using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Domain;
using Microsoft.Data.Sqlite;

namespace Finny.Tests;

/// <summary>Os casos levam o número do critério no plano da Spec 05.</summary>
public sealed partial class AtribuirCompraApiTests
{
    private static readonly Guid Bia = Guid.Parse("b0000000-38ad-408a-bd09-a936722277d2");

    [Fact(DisplayName = "DIV-02 R$ 100,01 vira R$ 50,01 e R$ 50,00 em Totais e persiste sem mudar a fatura")]
    public async Task DividirAoMeio()
    {
        origem.Cobrancas = [Compra("mercado", "Mercado", 10001), Compra("farmacia", "Farmácia", 5000)];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var antes = await Consultar(cliente);
        var (versao, depois) = await Dividir(cliente, Linha(antes, "Mercado"), Você, Ana, 5001);

        Assert.Equal(1, versao);
        Assert.Equal([("Você", "100.01"), ("Ana", "50.00")], Totais(depois));
        var linha = Linha(depois, "Mercado");
        Assert.Equal(["Você 50.01", "Ana 50.00"], Partes(linha));
        Assert.Equal("Você e Ana", linha.GetProperty("responsavel").GetString());
        Assert.Equal("Compras do mês", linha.GetProperty("divisao").GetProperty("categoria").GetString());
        Assert.False(TemAcao(linha));
        Assert.Equal("100.01", Decimal(linha.GetProperty("valor")));
        Assert.Equal(Decimal(antes.GetProperty("total")), Decimal(depois.GetProperty("total")));
        Assert.Equal(antes.GetProperty("revisao").GetRawText(), depois.GetProperty("revisao").GetRawText());
        Assert.Equal(depois.GetRawText(), (await Consultar(cliente)).GetRawText());
    }

    [Fact(DisplayName = "DIV-04 desfazer devolve o valor a quem antecedia a primeira divisão, mesmo após editar")]
    public async Task DesfazerRestauraResponsavel()
    {
        var mercado = await PrepararAtribuida();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        var (_, fatura) = await Dividir(cliente, mercado, Ana, Bia, 5000);
        (_, fatura) = await Dividir(cliente, Linha(fatura, "Mercado"), Você, Bia, 6000);
        Assert.Equal([("Você", "110.00"), ("Bia", "40.00")], Totais(fatura));

        var (versao, desfeita) = await Confirmar(await Desfazer(cliente, Linha(fatura, "Mercado")));
        Assert.Equal(4, versao);
        Assert.Equal([("Você", "50.00"), ("Ana", "100.00")], Totais(desfeita));
        Assert.Equal(4, Versao(Linha(desfeita, "Mercado")));
        Assert.Equal(JsonValueKind.Null, Linha(desfeita, "Mercado").GetProperty("divisao").ValueKind);
        Assert.Equal(0, await Contar("divisoes_lancamento"));
    }

    [Theory(DisplayName = "DIV-07 partes inválidas respondem 400 sem gravar")]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(10000, false)]
    [InlineData(10001, false)]
    [InlineData(5000, true)]
    public async Task RecusarPartes(long primeira, bool repetir)
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var linha = Linha(await Consultar(cliente), "Mercado");
        using var resposta = await PedirDivisao(cliente, linha, Você, repetir ? Você : Ana, primeira);
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var erros = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        var motivo = Assert.Single(erros.EnumerateObject()).Value[0].GetString();
        Assert.Equal(repetir ? "Escolha duas pessoas diferentes." : "Informe um valor entre R$ 0,01 e R$ 99,99.", motivo);
        Assert.Equal(0, await Contar("atribuicoes_lancamento"));
    }

    [Theory(DisplayName = "DIV-07 os limites de R$ 0,01 e do valor menos um centavo são aceitos")]
    [InlineData(1, "99.99")]
    [InlineData(9999, "0.01")]
    public async Task AceitarLimites(long primeira, string segunda)
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var (_, fatura) = await Dividir(cliente, Linha(await Consultar(cliente), "Mercado"), Você, Ana, primeira);
        Assert.Equal(("Ana", segunda), Totais(fatura)[1]);
    }

    [Fact(DisplayName = "DIV-09 versão, valor ou estado diferente responde 409, e a compra dividida recusa a atribuição")]
    public async Task RecusarConflitos()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var inteira = Linha(await Consultar(cliente), "Mercado");
        using var semDivisao = await Desfazer(cliente, inteira);
        Assert.Equal(HttpStatusCode.Conflict, semDivisao.StatusCode);
        using var outroValor = await PedirDivisao(cliente, inteira, Você, Ana, 5000, valor: 9000);
        Assert.Equal(HttpStatusCode.Conflict, outroValor.StatusCode);

        var (_, dividida) = await Dividir(cliente, inteira, Você, Ana, 5000);
        using var abaAntiga = await PedirDivisao(cliente, inteira, Você, Ana, 6000);
        using var desfazerAntigo = await Desfazer(cliente, inteira);
        using var atribuicao = await cliente.PostAsJsonAsync(Caminho(inteira), new { versao = 1, responsavelId = Ana });
        using var mesmaPessoa = await cliente.PostAsJsonAsync(Caminho(inteira), new { versao = 1, responsavelId = Você });
        Assert.All([abaAntiga, desfazerAntigo, atribuicao, mesmaPessoa],
            resposta => Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode));
        Assert.Equal(dividida.GetRawText(), (await Consultar(cliente)).GetRawText());
    }

    [Fact(DisplayName = "DIV-09 dividir e atribuir ao mesmo tempo grava só uma edição")]
    public async Task DisputarComAtribuicao()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var linha = Linha(await Consultar(cliente), "Mercado");
        var respostas = await Task.WhenAll(
            PedirDivisao(cliente, linha, Você, Ana, 5000), PedirDivisao(cliente, linha, Você, Ana, 6000),
            cliente.PostAsJsonAsync(Caminho(linha), new { versao = 0, responsavelId = Ana }));
        Assert.Single(respostas, item => item.StatusCode == HttpStatusCode.OK);
        Assert.Equal(2, respostas.Count(item => item.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact(DisplayName = "DIV-01 lançamentos inelegíveis recusam a divisão com 409")]
    public async Task RecusarDivisaoInelegivel()
    {
        origem.Cobrancas =
        [
            Compra("juros", "Juros", 700) with { Natureza = Natureza.Encargo },
            Compra("pendente", "Sem vencimento", 2000) with { Mes = null },
            Compra("janeiro", "Fatura seguinte", 2000) with { Mes = "2027-01" },
            Parcela(3), Parcela(4), Credito(2), Credito(3), Credito(4),
        ];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var sugestao = Assert.Single(Linhas(await Consultar(cliente)), item => item.GetProperty("sugestao").GetBoolean());
        (Guid Id, long Valor)[] inelegiveis =
        [
            (Assert.Single(await Ids("Referencia = 'juros'")), 700), (Assert.Single(await Ids("Referencia = 'pendente'")), 2000),
            (Assert.Single(await Ids("Referencia = 'janeiro'")), 2000), (sugestao.GetProperty("id").GetGuid(), 1000),
        ];
        foreach (var (id, valor) in inelegiveis)
        {
            using var resposta = await cliente.PostAsJsonAsync(CaminhoDaDivisao(id), new
            {
                versao = 0, valorDoLancamentoCentavos = valor,
                primeiroResponsavelId = Você, segundoResponsavelId = Ana, primeiraParteCentavos = 500,
            });
            Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        }
        Assert.Equal(0, await Contar("divisoes_lancamento"));
    }

    [Fact(DisplayName = "DIV-10 lançamento ou responsável de fora da conta responde 404 sem mudar dados")]
    public async Task IsolarDivisao()
    {
        var outraConta = Guid.Parse("9adfc530-38ad-408a-bd09-a936722277d2");
        JsonElement compraAlheia;
        await using (var outro = Host(conta: outraConta))
        {
            using var clienteAlheio = outro.CreateClient();
            await Importar(clienteAlheio);
            await Cadastrar(Bia, "Bia", outraConta);
            compraAlheia = Linha(await Consultar(clienteAlheio), "Mercado");
        }
        await PrepararAtribuida();
        await using var host = Host();
        using var cliente = host.CreateClient();
        var mercado = Linha(await Consultar(cliente), "Mercado");
        using var compra = await PedirDivisao(cliente, compraAlheia, Você, Ana, 5000);
        using var primeiro = await PedirDivisao(cliente, mercado, Bia, Ana, 5000);
        using var segundo = await PedirDivisao(cliente, mercado, Ana, Bia, 5000);
        using var desfazer = await Desfazer(cliente, compraAlheia);
        Assert.All([compra, primeiro, segundo, desfazer], item => Assert.Equal(HttpStatusCode.NotFound, item.StatusCode));
        Assert.Equal(0, await Contar("divisoes_lancamento"));
        await ConferirQueContinuaComAna();
    }

    [Theory(DisplayName = "DIV-10 as rotas da divisão exigem origem, sessão e token")]
    [InlineData("divisao")]
    [InlineData("divisao/desfazer")]
    public async Task ProtegerDivisao(string rota)
    {
        var mercado = await PrepararAtribuida();
        var caminho = $"/api/faturas/aberta/lancamentos/{mercado.GetProperty("id").GetGuid()}/{rota}";
        await using var fechado = Host(_ => { });
        using var visitante = Seguro(fechado);
        await using var aberto = Host(SessaoDeTeste.EntrarComTokenReal);
        using var adm = Seguro(aberto);
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(visitante, await Token(visitante)));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(adm, await Token(adm), "https://outro.exemplo"));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(adm, null));
        await ConferirQueContinuaComAna();

        async Task<HttpStatusCode> Status(HttpClient cliente, string? token, string? remetente = null)
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Post, caminho)
            {
                Content = JsonContent.Create(new
                {
                    versao = 1, valorDoLancamentoCentavos = 10000,
                    primeiroResponsavelId = Ana, segundoResponsavelId = Você, primeiraParteCentavos = 5000,
                }),
            };
            if (token is not null) pedido.Headers.Add("X-Finny-Antifalsificacao", token);
            if (remetente is not null) pedido.Headers.Add("Origin", remetente);
            using var resposta = await cliente.SendAsync(pedido);
            return resposta.StatusCode;
        }
    }

    [Theory(DisplayName = "DIV-11 a falha antes do commit mantém a edição anterior inteira")]
    [InlineData("INSERT", "Farmácia")]
    [InlineData("UPDATE", "Mercado")]
    [InlineData("DELETE", "Mercado")]
    public async Task PreservarNaFalha(string operacao, string compra)
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var (_, antes) = await Dividir(cliente, Linha(await Consultar(cliente), "Mercado"), Você, Ana, 5000);
        await Executar($"CREATE TRIGGER falha BEFORE {operacao} ON divisoes_lancamento BEGIN SELECT RAISE(ABORT, 'falha'); END");
        var linha = Linha(antes, compra);
        using var resposta = operacao == "DELETE"
            ? await Desfazer(cliente, linha) : await PedirDivisao(cliente, linha, Você, Ana, 1000);
        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal(antes.GetRawText(), (await Consultar(cliente)).GetRawText());
    }

    [Fact(DisplayName = "DIV-12 com a busca ativa, a compra dividida conta uma vez e Totais segue integral")]
    public async Task BuscarDividida()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        await Dividir(cliente, Linha(await Consultar(cliente), "Mercado"), Você, Ana, 6000);
        var porValor = await cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta?busca=100,00");
        Assert.Equal("100.00", Decimal(porValor.GetProperty("revisao").GetProperty("subtotalVisivel")));
        Assert.Equal([("Você", "110.00"), ("Ana", "40.00")], Totais(porValor));
        Assert.Empty(Linhas(await cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta?busca=60,00")));
    }

    [Fact(DisplayName = "DIV-13 o estorno da parcela dividida devolve a cada pessoa a sua parte, manual ou do banco")]
    public async Task EstornoSegueDivisao()
    {
        origem.Cobrancas = [Parcela(1), Parcela(2), Credito(2), Credito(3), Credito(4)];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var (_, fatura) = await Dividir(cliente, Linha(await Consultar(cliente), "Loja Teste 01/04"), Ana, Você, 333);
        Assert.Equal([("Você", "-13.33"), ("Ana", "3.33")], Totais(fatura));
        Assert.Equal("Vários responsáveis", Grupo(fatura).GetProperty("responsavel").GetString());
        Assert.Equal(JsonValueKind.Null, Grupo(fatura).GetProperty("divisao").ValueKind);

        var sugestao = Assert.Single(Linhas(fatura), item => item.GetProperty("sugestao").GetBoolean());
        using var confirmacao = await cliente.PostAsync(
            $"/api/faturas/aberta/estornos-sugeridos/{sugestao.GetProperty("id").GetGuid()}", null);
        fatura = await confirmacao.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal([("Você", "-20.00"), ("Ana", "0.00")], Totais(fatura));

        origem.Cobrancas = [.. origem.Cobrancas, Credito(1)];
        await Importar(cliente);
        fatura = await Consultar(cliente);
        Assert.Equal("Ana e Você", Linha(fatura, "Est PCJ Loja Teste -01/04").GetProperty("responsavel").GetString());
        Assert.Equal([("Você", "-20.00"), ("Ana", "0.00")], Totais(fatura));
    }

    [Theory(DisplayName = "DIV-13 o crédito é rateado pelas partes, com empate para a primeira e saldo para a segunda")]
    [InlineData(6000, 4000, -1001, -601, -400)]
    [InlineData(6000, 4000, -10000, -6000, -4000)]
    [InlineData(5000, 5000, -1, -1, 0)]
    [InlineData(5000, 5000, -1001, -501, -500)]
    [InlineData(1, 2, -1, 0, -1)]
    public void RatearCredito(long primeira, long segunda, long credito, long daPrimeira, long daSegunda) =>
        Assert.Equal((daPrimeira, daSegunda), new Divisao(Você, Ana, primeira, segunda).Ratear(credito));

    [Fact(DisplayName = "DIV-14 reimportar a mesma compra pelo mesmo valor preserva as partes e a versão, também com a fatura fechada")]
    public async Task PreservarDivisaoNaReimportacao()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var (_, antes) = await Dividir(cliente, Linha(await Consultar(cliente), "Mercado"), Você, Ana, 6000);
        origem.Cobrancas = [origem.Cobrancas[0] with { Referencia = "mercado-confirmado" }, origem.Cobrancas[1]];
        await Importar(cliente);
        Assert.Equal(Linha(antes, "Mercado").GetRawText(), Linha(await Consultar(cliente), "Mercado").GetRawText());

        origem.Ciclos = [origem.Ciclos[0] with { Aberto = false }, origem.Ciclos[0] with { Mes = "2027-01" }];
        await Importar(cliente);
        Assert.Equal(1, await Contar("divisoes_lancamento"));
        var dezembro = await cliente.GetFromJsonAsync<JsonElement>($"/api/faturas/aberta?mes={Dezembro}");
        Assert.Equal(Linha(antes, "Mercado").GetRawText(), Linha(dezembro, "Mercado").GetRawText());
    }

    [Fact(DisplayName = "DIV a base da Spec 04 migra com as atribuições intactas")]
    public async Task MigrarBaseDaSpec04()
    {
        await PrepararAtribuida();
        await Executar("""
            DROP TABLE divisoes_lancamento;
            DELETE FROM __EFMigrationsHistory WHERE MigrationId = '202612210010_DivisaoDeLancamentos';
            """);
        await ConferirQueContinuaComAna();
        Assert.Equal(0, await Contar("divisoes_lancamento"));
    }

    [Theory(DisplayName = "DIV o banco recusa partes repetidas, inclusive Você com Você, e centavos inválidos")]
    [InlineData("NULL, NULL, 5000, 5000")]
    [InlineData("NULL, 'A0000000-38AD-408A-BD09-A936722277D2', 0, 10000")]
    [InlineData("NULL, 'A0000000-38AD-408A-BD09-A936722277D2', 1.5, 9998")]
    public async Task ProtegerTabela(string partes)
    {
        var id = Texto((await PrepararAtribuida()).GetProperty("id").GetGuid());
        var recusa = await Assert.ThrowsAsync<SqliteException>(() =>
            Executar($"INSERT INTO divisoes_lancamento VALUES ('{Texto(ContaLocal)}', '{id}', {partes})"));
        Assert.Contains("CHECK", recusa.Message);
    }

    private static string CaminhoDaDivisao(Guid lancamento) => $"/api/faturas/aberta/lancamentos/{lancamento}/divisao";

    private static int VersaoDaCompra(JsonElement linha) =>
        TemAcao(linha) ? Versao(linha) : linha.GetProperty("divisao").GetProperty("versao").GetInt32();

    private static long Centavos(JsonElement linha) =>
        long.Parse(Decimal(linha.GetProperty("valor"))!.Replace(".", ""), CultureInfo.InvariantCulture);

    private static string[] Partes(JsonElement linha) => [.. linha.GetProperty("divisao").GetProperty("partes").EnumerateArray()
        .Select(parte => $"{parte.GetProperty("nome").GetString()} {Decimal(parte.GetProperty("valor"))}")];

    private static Task<HttpResponseMessage> PedirDivisao(
        HttpClient cliente, JsonElement linha, Guid primeiro, Guid segundo, long primeiraParte, long? valor = null) =>
        cliente.PostAsJsonAsync(CaminhoDaDivisao(linha.GetProperty("id").GetGuid()), new
        {
            versao = VersaoDaCompra(linha), valorDoLancamentoCentavos = valor ?? Centavos(linha),
            primeiroResponsavelId = primeiro, segundoResponsavelId = segundo, primeiraParteCentavos = primeiraParte,
        });

    private static Task<HttpResponseMessage> Desfazer(HttpClient cliente, JsonElement linha) => cliente.PostAsJsonAsync(
        CaminhoDaDivisao(linha.GetProperty("id").GetGuid()) + "/desfazer",
        new { versao = VersaoDaCompra(linha), valorDoLancamentoCentavos = Centavos(linha) });

    private static async Task<(int Versao, JsonElement Fatura)> Dividir(
        HttpClient cliente, JsonElement linha, Guid primeiro, Guid segundo, long primeiraParte) =>
        await Confirmar(await PedirDivisao(cliente, linha, primeiro, segundo, primeiraParte));

    private static async Task<(int Versao, JsonElement Fatura)> Confirmar(HttpResponseMessage resposta)
    {
        using (resposta)
        {
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            var corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
            return (corpo.GetProperty("versaoConfirmada").GetInt32(), corpo.GetProperty("fatura"));
        }
    }
}
