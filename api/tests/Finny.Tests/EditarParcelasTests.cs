using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Domain;
using Finny.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Finny.Tests;

/// <summary>Os casos levam o número do critério no plano da Spec 06.</summary>
public sealed partial class AtribuirCompraApiTests
{
    private const string Janeiro = "2027-01";

    [Fact(DisplayName = "PAR-04 PAR-05 PAR-11 atribui parcelas de dois vencimentos e mostra a seguinte quando a fatura dela abre")]
    public async Task AtribuirDoisVencimentos()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var antes = await Consultar(cliente);
        var ancora = Linha(antes, "Loja Teste 03/04");
        Assert.Equal(3, ancora.GetProperty("parcelamento").GetProperty("numero").GetInt32());

        var previa = await Prever(cliente, ancora, Ana);
        Assert.Equal(("Banco Exemplo •• 2345", "Loja Teste", "08/10/2026", 2), (previa.GetProperty("cartao").GetString(),
            previa.GetProperty("loja").GetString(), previa.GetProperty("dataCompra").GetString(),
            previa.GetProperty("quantidadeAAlterar").GetInt32()));
        Assert.Equal(["3 Dezembro de 2026 10.00 Você Ana", "4 Janeiro de 2027 10.01 Você Ana"],
            previa.GetProperty("parcelas").EnumerateArray().Select(item => string.Join(' ', item.GetProperty("numero"),
                item.GetProperty("vencimento"), Decimal(item.GetProperty("valor")), Pessoas(item, "atual"), Pessoas(item, "proposto"))));
        Assert.Equal(["1 ausente", "2 ausente"], Excluidas(previa));
        Assert.Equal(0, await Contar("atribuicoes_lancamento"));

        var operacao = await Confirmada(await Confirmar(cliente, ancora, previa, Ana));
        Assert.Equal(("confirmada", 2), (operacao.GetProperty("estado").GetString(), operacao.GetProperty("quantidadeAlterada").GetInt32()));
        var depois = operacao.GetProperty("fatura");
        Assert.Equal([("Você", "0.00"), ("Ana", "10.00")], Totais(depois));
        Assert.Equal(Decimal(antes.GetProperty("total")), Decimal(depois.GetProperty("total")));

        origem.Ciclos = [Ciclo(Dezembro) with { Aberto = false }, Ciclo(Janeiro)];
        await Importar(cliente);
        var janeiro = await Consultar(cliente);
        Assert.Equal("Ana", Linha(janeiro, "Loja Teste 04/04").GetProperty("responsavel").GetString());
        Assert.Equal(("Ana", "10.01"), Totais(janeiro)[1]);
    }

    [Fact(DisplayName = "PAR-03 PAR-04 duas compras iguais com números distintos aparecem juntas e só gravam com a confirmação da lista")]
    public async Task ExigirConfirmacaoDaLista()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, Ana);
        using var recusada = await Confirmar(cliente, ancora, previa, Ana, mesmaCompra: false);
        Assert.Equal(HttpStatusCode.BadRequest, recusada.StatusCode);
        Assert.Equal(0, await Contar("operacoes_parcelas"));
    }

    [Theory(DisplayName = "PAR-03 série sem identidade segura recusa a prévia, e a edição individual continua")]
    [InlineData("sem-cartao", "Faltam dados")]
    [InlineData("sem-data", "Faltam dados")]
    [InlineData("sem-numero", "Faltam dados")]
    [InlineData("numero-invalido", "Faltam dados")]
    [InlineData("sem-total", "Faltam dados")]
    [InlineData("repetida", "mesmo número")]
    [InlineData("repetida-fechada", "mesmo número")]
    public async Task RecusarSerieAmbigua(string caso, string motivo)
    {
        var parcela = Parcela(3);
        CobrancaBancaria[] cobrancas = caso switch
        {
            "sem-cartao" => [parcela with { Final = null }],
            "sem-data" => [parcela with { DataCompra = null }],
            "sem-numero" => [parcela with { Parcela = null }],
            "numero-invalido" => [parcela with { Parcela = 5 }],
            "sem-total" => [parcela with { TotalParcelas = null }],
            "repetida" => [parcela, parcela with { Referencia = "outra", Mes = Janeiro }],
            _ => [parcela, parcela with { Referencia = "outra", Mes = "2026-11", FaturaOficial = "novembro" }],
        };
        await using var host = await HostComSerie([.. cobrancas, Seguinte()]);
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        Assert.Equal(JsonValueKind.Object, ancora.GetProperty("parcelamento").ValueKind);
        await ConferirMotivo(await PedirPrevia(cliente, ancora, Ana), motivo);
        await Atribuir(cliente, ancora, Ana);
        Assert.Equal(1, await Contar("atribuicoes_lancamento"));
    }

    [Fact(DisplayName = "PAR-02 compra avulsa, inclusive 1/1, não é parcelada")]
    public async Task DistinguirAvulsa()
    {
        origem.Cobrancas = [Compra("a", "Mercado", 1000), Compra("b", "Farmácia", 1000) with { Parcela = 1, TotalParcelas = 1 }];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        Assert.All(Linhas(await Consultar(cliente)),
            item => Assert.Equal(JsonValueKind.Null, item.GetProperty("parcelamento").ValueKind));
    }

    [Fact(DisplayName = "PAR-04 parcelas fechadas, pendentes e ausentes ficam fora da lista e não mudam")]
    public async Task ExcluirNaoEditaveis()
    {
        await using var host = await HostComSerie([
            Parcela(1) with { Mes = "2026-11", FaturaOficial = "novembro" }, Parcela(2) with { Mes = null }, Parcela(3), Seguinte()]);
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, Ana);
        Assert.Equal(["1 fechada", "2 pendente"], Excluidas(previa));
        await Confirmada(await Confirmar(cliente, ancora, previa, Ana));
        Assert.Equal(2, await Contar("atribuicoes_lancamento"));
    }

    [Theory(DisplayName = "PAR-04 sem evidência atual de ciclo aberto, a prévia é recusada com o motivo")]
    [InlineData("parcial", "incompleta")]
    [InlineData("conflitante", "aberta e fechada")]
    [InlineData("so-ancora", "Só a parcela 3/4")]
    [InlineData("seguinte-sem-ciclo", "Só a parcela 3/4")]
    public async Task RecusarSemEvidencia(string caso, string motivo)
    {
        await using var host = await HostComSerie(caso switch
        {
            "conflitante" => [Parcela(3), Seguinte() with { FaturaOficial = "janeiro" }],
            "so-ancora" => [Parcela(3)],
            "seguinte-sem-ciclo" => [Parcela(3), Seguinte() with { Mes = "2027-02" }],
            _ => [Parcela(3), Seguinte()],
        });
        using var cliente = host.CreateClient();
        if (caso == "parcial")
        {
            origem.Completa = false;
            await Importar(cliente);
        }
        await ConferirMotivo(await PedirPrevia(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana), motivo);
    }

    [Fact(DisplayName = "PAR-04 uma atualização em curso bloqueia a edição, mas não a repetição de um pedido confirmado")]
    public async Task BloquearDuranteAtualizacao()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, Ana);
        var operacao = Guid.NewGuid();
        await Confirmada(await Confirmar(cliente, ancora, previa, Ana, operacao));

        var espera = new TaskCompletionSource();
        origem.Espera = espera.Task;
        var atualizacao = Importar(cliente);
        try
        {
            var atualizacoes = host.Services.GetRequiredService<Finny.Application.AtualizacoesEmAndamento>();
            Assert.True(SpinWait.SpinUntil(() => atualizacoes.EmAndamento(new(ContaLocal)), TimeSpan.FromSeconds(10)));
            await ConferirMotivo(await PedirPrevia(cliente, ancora, Você), "sendo atualizados");
            await ConferirMotivo(await Confirmar(cliente, ancora, previa, Ana), "sendo atualizados");
            await Confirmada(await Confirmar(cliente, ancora, previa, Ana, operacao));
        }
        finally
        {
            espera.SetResult();
            await atualizacao;
        }
    }

    [Fact(DisplayName = "PAR-05 o nome novo cria um cadastro só, junto com as parcelas")]
    public async Task CadastrarNaSerie()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, nome: " Bia ");
        Assert.Equal(1, await Contar("responsaveis"));
        var operacao = Guid.NewGuid();
        for (var tentativa = 0; tentativa < 2; tentativa++)
            await Confirmada(await Confirmar(cliente, ancora, previa, nome: " Bia ", operacao: operacao));
        Assert.Equal(["Você", "Ana", "Bia"], Nomes(await Consultar(cliente)));
        Assert.Equal(2, await Contar("atribuicoes_lancamento"));
    }

    [Fact(DisplayName = "PAR-05 PAR-09 a falha na segunda parcela desfaz a primeira, o cadastro e a operação")]
    public async Task ReverterGravacaoIncompleta()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var antes = await Consultar(cliente);
        var ancora = Linha(antes, "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, nome: "Bia");
        await Executar("""
            CREATE TRIGGER falha BEFORE INSERT ON atribuicoes_lancamento
            WHEN (SELECT COUNT(*) FROM atribuicoes_lancamento) = 1 BEGIN SELECT RAISE(ABORT, 'falha'); END
            """);
        using var resposta = await Confirmar(cliente, ancora, previa, nome: "Bia");
        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal(antes.GetRawText(), (await Consultar(cliente)).GetRawText());
        Assert.Equal(0, await Contar("atribuicoes_lancamento"));
        Assert.Equal(0, await Contar("operacoes_parcelas"));
    }

    [Fact(DisplayName = "PAR-07 PAR-08 a parcela que já está no resultado fica como está, e o lote sem alteração não grava")]
    public async Task ManterResultadoAtual()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var fatura = await Atribuir(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana);
        var ancora = Linha(fatura, "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, Ana);
        Assert.Equal([false, true], previa.GetProperty("parcelas").EnumerateArray().Select(item => item.GetProperty("altera").GetBoolean()));
        var operacao = await Confirmada(await Confirmar(cliente, ancora, previa, Ana));
        Assert.Equal(1, operacao.GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal(1, Versao(Linha(operacao.GetProperty("fatura"), "Loja Teste 03/04")));

        previa = await Prever(cliente, ancora, Ana);
        Assert.Equal(0, previa.GetProperty("quantidadeAAlterar").GetInt32());
        await ConferirMotivo(await Confirmar(cliente, ancora, previa, Ana), "já têm o resultado");
        Assert.Equal(1, await Contar("operacoes_parcelas"));

        // As duas estão com Ana, a origem da âncora, por isso podem seguir juntas para Você.
        previa = await Prever(cliente, ancora, Você);
        await Confirmada(await Confirmar(cliente, ancora, previa, Você));
        Assert.Equal([("Você", "10.00")], Totais(await Consultar(cliente)));
    }

    [Theory(DisplayName = "PAR-07 um ajuste incompatível recusa a série e identifica a parcela")]
    [InlineData(false, "A parcela 4/4 já foi atribuída a Bia")]
    [InlineData(true, "A parcela 4/4 está dividida")]
    public async Task RecusarIncompativel(bool dividida, string motivo)
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        var seguinte = Texto(Assert.Single(await Ids("Parcela = 4")));
        await Executar($"INSERT INTO atribuicoes_lancamento VALUES ('{Texto(ContaLocal)}', '{seguinte}', {(dividida ? "NULL" : $"'{Texto(Bia)}'")}, 1)");
        if (dividida)
            await Executar($"INSERT INTO divisoes_lancamento VALUES ('{Texto(ContaLocal)}', '{seguinte}', NULL, '{Texto(Bia)}', 501, 500)");
        await ConferirMotivo(await PedirPrevia(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana), motivo);
        Assert.Equal(1, await Contar("atribuicoes_lancamento"));
    }

    [Theory(DisplayName = "PAR-09 o que mudou entre a prévia e a confirmação responde 409 sem gravar")]
    [InlineData("versao")]
    [InlineData("valor")]
    [InlineData("ciclo")]
    [InlineData("nova-parcela")]
    [InlineData("fechou")]
    public async Task RecusarRetratoVencido(string caso)
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, Ana);
        if (caso == "versao") await Atribuir(cliente, ancora, Ana);
        else
        {
            origem.Cobrancas = caso switch
            {
                "valor" => [Parcela(3), Seguinte() with { Centavos = 1002 }],
                "ciclo" => [Parcela(3), Seguinte() with { Mes = Dezembro }],
                "nova-parcela" => [Parcela(2), Parcela(3), Seguinte()],
                _ => origem.Cobrancas,
            };
            if (caso == "fechou") origem.Ciclos = [Ciclo(Dezembro), Ciclo(Janeiro) with { Aberto = false }];
            await Importar(cliente);
        }
        var gravadas = await Contar("atribuicoes_lancamento");
        using var resposta = await Confirmar(cliente, ancora, previa, Ana);
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal(gravadas, await Contar("atribuicoes_lancamento"));
        Assert.Equal(0, await Contar("operacoes_parcelas"));
    }

    [Fact(DisplayName = "PAR-10 repetir o pedido, mesmo em paralelo, reconhece a confirmação sem gravar de novo")]
    public async Task ReconhecerRepeticao()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, Ana);
        var operacao = Guid.NewGuid();
        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Confirmar(cliente, ancora, previa, Ana, operacao)));
        foreach (var resposta in respostas)
            Assert.Equal(2, (await Confirmada(resposta)).GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal(1, Versao(Linha(await Consultar(cliente), "Loja Teste 03/04")));
        Assert.Equal(1, await Contar("operacoes_parcelas"));

        await ConferirMotivo(await Confirmar(cliente, ancora, previa, Bia, operacao), "já foi usado");
        Assert.Equal("Ana", Linha(await Consultar(cliente), "Loja Teste 03/04").GetProperty("responsavel").GetString());
    }

    [Fact(DisplayName = "PAR-10 PAR-13 outra conta não alcança a parcela nem a operação")]
    public async Task IsolarContas()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var previa = await Prever(cliente, ancora, Ana);
        var operacao = Guid.NewGuid();
        await Confirmada(await Confirmar(cliente, ancora, previa, Ana, operacao));

        var outraConta = Guid.NewGuid();
        await using var outro = Host(conta: outraConta);
        using var alheio = outro.CreateClient();
        await Importar(alheio);
        await Cadastrar(Ana, "Ana", outraConta);
        using var semPrevia = await PedirPrevia(alheio, ancora, Ana);
        using var semGravacao = await Confirmar(alheio, ancora, previa, Ana, operacao);
        Assert.Equal([HttpStatusCode.NotFound, HttpStatusCode.NotFound], new[] { semPrevia.StatusCode, semGravacao.StatusCode });
        Assert.Equal(2, await Contar("atribuicoes_lancamento"));
    }

    [Fact(DisplayName = "PAR-13 as rotas de parcelas exigem sessão")]
    public async Task ExigirSessaoNasParcelas()
    {
        await using var host = Host(_ => { });
        using var cliente = host.CreateClient();
        foreach (var rota in new[] { $"lancamentos/{Guid.NewGuid()}/parcelas/previa", $"lancamentos/{Guid.NewGuid()}/parcelas", $"operacoes-de-parcelas/{Guid.NewGuid()}/desfazer" })
        {
            using var resposta = await cliente.PostAsJsonAsync($"/api/faturas/aberta/{rota}", new { });
            Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        }
    }

    [Fact(DisplayName = "PAR a base da Spec 05 recebe as tabelas de operações e conserva as revisões")]
    public async Task MigrarBaseDaSpec05()
    {
        string antes;
        await using (var host = await HostComSerie())
        {
            using var cliente = host.CreateClient();
            antes = (await Atribuir(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana)).GetRawText();
        }
        await Executar("""
            DROP TABLE operacoes_parcelas_alvos;
            DROP TABLE operacoes_parcelas;
            DELETE FROM __EFMigrationsHistory WHERE MigrationId = '202612210011_OperacoesDeParcelas';
            """);
        await using var atualizado = Host();
        using var navegador = atualizado.CreateClient();
        Assert.Equal(antes, (await Consultar(navegador)).GetRawText());
        await using var escopo = atualizado.Services.CreateAsyncScope();
        Assert.Empty(await escopo.ServiceProvider.GetRequiredService<BancoFinny>().Database.GetPendingMigrationsAsync());
        Assert.Equal(0, await Contar("operacoes_parcelas"));
    }

    /// <summary>A parcela 4/4 já importada na fatura de janeiro, com um centavo a mais.</summary>
    private static CobrancaBancaria Seguinte() => Parcela(4) with { Mes = Janeiro, Centavos = 1001, Data = new(2027, 1, 1) };

    private static CicloBancario Ciclo(string mes) => new("item", "c1", "Banco Exemplo", "2345", null, mes, null);

    /// <summary>Dezembro e janeiro abertos, Ana cadastrada e, por padrão, uma parcela em cada vencimento.</summary>
    private async Task<Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>> HostComSerie(CobrancaBancaria[]? cobrancas = null)
    {
        origem.Cobrancas = cobrancas ?? [Parcela(3), Seguinte()];
        origem.Ciclos = [Ciclo(Dezembro), Ciclo(Janeiro)];
        if (origem.Cobrancas.Any(item => item.Final is null)) origem.Ciclos = [.. origem.Ciclos, Ciclo(Dezembro) with { Final = null }];
        var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        return host;
    }

    private static string CaminhoDasParcelas(JsonElement linha) =>
        $"/api/faturas/aberta/lancamentos/{linha.GetProperty("id").GetGuid()}/parcelas";

    private static object Edicao(Guid? responsavel, string? nome) => new { acao = "atribuir", responsavelId = responsavel, nome };

    private static Task<HttpResponseMessage> PedirPrevia(HttpClient cliente, JsonElement linha, Guid? responsavel = null, string? nome = null) =>
        cliente.PostAsJsonAsync(CaminhoDasParcelas(linha) + "/previa", Edicao(responsavel, nome));

    private static async Task<JsonElement> Prever(HttpClient cliente, JsonElement linha, Guid? responsavel = null, string? nome = null) =>
        await Confirmada(await PedirPrevia(cliente, linha, responsavel, nome));

    private static Task<HttpResponseMessage> Confirmar(HttpClient cliente, JsonElement linha, JsonElement previa,
        Guid? responsavel = null, Guid? operacao = null, string? nome = null, bool mesmaCompra = true) =>
        cliente.PostAsJsonAsync(CaminhoDasParcelas(linha), new
        {
            operacaoId = operacao ?? Guid.NewGuid(), edicao = Edicao(responsavel, nome), mesmaCompra,
            retrato = previa.GetProperty("retrato").GetString(),
        });

    private static async Task<JsonElement> Confirmada(HttpResponseMessage resposta)
    {
        using (resposta)
        {
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            return await resposta.Content.ReadFromJsonAsync<JsonElement>();
        }
    }

    private static async Task ConferirMotivo(HttpResponseMessage resposta, string motivo)
    {
        using (resposta)
        {
            Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
            Assert.Contains(motivo, (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        }
    }

    private static string Pessoas(JsonElement parcela, string estado) => string.Join(" e ",
        parcela.GetProperty(estado).EnumerateArray().Select(parte => parte.GetProperty("nome").GetString()));

    private static string[] Excluidas(JsonElement previa) => [.. previa.GetProperty("excluidas").EnumerateArray()
        .Select(item => $"{item.GetProperty("numero")} {item.GetProperty("situacao").GetString()}")];
}
