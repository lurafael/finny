using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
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

        var operacao = await Confirmada(await EditarTodas(cliente, ancora, Ana));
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

    [Theory(DisplayName = "PAR-03 série sem identidade segura recusa todas, e a edição individual continua")]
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
        await ConferirMotivo(await EditarTodas(cliente, ancora, Ana), motivo);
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

    [Fact(DisplayName = "PAR-04 parcelas fechadas, pendentes e ausentes não mudam")]
    public async Task ExcluirNaoEditaveis()
    {
        await using var host = await HostComSerie([
            Parcela(1) with { Mes = "2026-11", FaturaOficial = "novembro" }, Parcela(2) with { Mes = null, FaturaOficial = "desconhecida" }, Parcela(3), Seguinte()]);
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        Assert.Equal(2, (await Confirmada(await EditarTodas(cliente, ancora, Ana))).GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal(2, await Contar("atribuicoes_lancamento"));
    }

    [Theory(DisplayName = "PAR-04 sem evidência atual de ciclo aberto, a edição é recusada com o motivo")]
    [InlineData("parcial", "incompleta")]
    [InlineData("conflitante", "aberta e fechada")]
    public async Task RecusarSemEvidencia(string caso, string motivo)
    {
        await using var host = await HostComSerie([Parcela(3), Seguinte()]);
        using var cliente = host.CreateClient();
        // Uma leitura nova fecha o ciclo junto com a fatura. O conflito só existe em dados salvos antes disso.
        if (caso == "conflitante") await Executar("UPDATE lancamentos SET FaturaOficial = 'janeiro' WHERE Parcela = 4");
        if (caso == "parcial")
        {
            origem.Completa = false;
            await Importar(cliente);
        }
        await ConferirMotivo(await EditarTodas(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana), motivo);
        Assert.Equal(0, await Contar("operacoes_parcelas"));
    }

    [Fact(DisplayName = "PAR-04 quando só uma parcela está aberta, todas vale para ela")]
    public async Task EditarUnicaAberta()
    {
        await using var host = await HostComSerie([Parcela(3), Seguinte() with { Mes = "2027-02" }]);
        using var cliente = host.CreateClient();
        var operacao = await Confirmada(await EditarTodas(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana));
        Assert.Equal(1, operacao.GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal(1, await Contar("atribuicoes_lancamento"));
    }

    [Fact(DisplayName = "PAR-04 uma atualização em curso bloqueia a edição, mas não a repetição de um pedido confirmado")]
    public async Task BloquearDuranteAtualizacao()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var operacao = Guid.NewGuid();
        var fatura = (await Confirmada(await EditarTodas(cliente, ancora, Ana, operacao))).GetProperty("fatura");

        var espera = new TaskCompletionSource();
        origem.Espera = espera.Task;
        var atualizacao = Importar(cliente);
        try
        {
            var atualizacoes = host.Services.GetRequiredService<AtualizacoesEmAndamento>();
            Assert.True(SpinWait.SpinUntil(() => atualizacoes.EmAndamento(new(ContaLocal)), TimeSpan.FromSeconds(10)));
            await ConferirMotivo(await EditarTodas(cliente, Linha(fatura, "Loja Teste 03/04"), Você), "sendo atualizados");
            await Confirmada(await EditarTodas(cliente, ancora, Ana, operacao));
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
        var operacao = Guid.NewGuid();
        for (var tentativa = 0; tentativa < 2; tentativa++)
            await Confirmada(await EditarTodas(cliente, ancora, nome: " Bia ", operacao: operacao));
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
        await Executar("""
            CREATE TRIGGER falha BEFORE INSERT ON atribuicoes_lancamento
            WHEN (SELECT COUNT(*) FROM atribuicoes_lancamento) = 1 BEGIN SELECT RAISE(ABORT, 'falha'); END
            """);
        using var resposta = await EditarTodas(cliente, ancora, nome: "Bia");
        Assert.Equal(HttpStatusCode.InternalServerError, resposta.StatusCode);
        Assert.Equal(antes.GetRawText(), (await Consultar(cliente)).GetRawText());
        Assert.Equal(0, await Contar("atribuicoes_lancamento"));
        Assert.Equal(0, await Contar("operacoes_parcelas"));
    }

    [Fact(DisplayName = "PAR-08 a parcela que já está no resultado fica como está, e a edição sem alteração não grava")]
    public async Task ManterResultadoAtual()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var fatura = await Atribuir(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana);
        var ancora = Linha(fatura, "Loja Teste 03/04");
        var operacao = await Confirmada(await EditarTodas(cliente, ancora, Ana));
        Assert.Equal(1, operacao.GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal(1, Versao(Linha(operacao.GetProperty("fatura"), "Loja Teste 03/04")));
        await ConferirMotivo(await EditarTodas(cliente, ancora, Ana), "já estão assim");
        Assert.Equal(1, await Contar("operacoes_parcelas"));
    }

    [Theory(DisplayName = "PAR-07 PAR-12 todas substitui o ajuste de outra parcela, e desfazer o devolve")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubstituirAjusteExistente(bool dividida)
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        await AjustarSeguinte(dividida);
        var antes = await EstadoDaSeguinte();
        var operacao = await Confirmada(await EditarTodas(cliente, Linha(await Consultar(cliente), "Loja Teste 03/04"), Ana));
        Assert.Equal(2, operacao.GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal((Ana, null), await EstadoDaSeguinte());
        await Confirmada(await DesfazerOperacao(cliente, operacao));
        Assert.Equal(antes, await EstadoDaSeguinte());
    }

    [Fact(DisplayName = "PAR-09 a parcela alterada em outra aba responde 409 sem gravar")]
    public async Task RecusarVersaoAntiga()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        await Atribuir(cliente, ancora, Ana);
        await ConferirMotivo(await EditarTodas(cliente, ancora, Você), "mudou");
        Assert.Equal(1, await Contar("atribuicoes_lancamento"));
        Assert.Equal(0, await Contar("operacoes_parcelas"));
    }

    [Fact(DisplayName = "PAR-10 repetir o pedido, mesmo em paralelo, reconhece a confirmação sem gravar de novo")]
    public async Task ReconhecerRepeticao()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        await Cadastrar(Bia, "Bia");
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var operacao = Guid.NewGuid();
        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => EditarTodas(cliente, ancora, Ana, operacao)));
        foreach (var resposta in respostas)
            Assert.Equal(2, (await Confirmada(resposta)).GetProperty("quantidadeAlterada").GetInt32());
        Assert.Equal(1, Versao(Linha(await Consultar(cliente), "Loja Teste 03/04")));
        Assert.Equal(1, await Contar("operacoes_parcelas"));

        await ConferirMotivo(await EditarTodas(cliente, ancora, Bia, operacao), "já foi usado");
        Assert.Equal("Ana", Linha(await Consultar(cliente), "Loja Teste 03/04").GetProperty("responsavel").GetString());
    }

    [Fact(DisplayName = "PAR-10 PAR-13 outra conta não alcança a parcela nem a operação")]
    public async Task IsolarContas()
    {
        await using var host = await HostComSerie();
        using var cliente = host.CreateClient();
        var ancora = Linha(await Consultar(cliente), "Loja Teste 03/04");
        var operacao = Guid.NewGuid();
        await Confirmada(await EditarTodas(cliente, ancora, Ana, operacao));

        var outraConta = Guid.NewGuid();
        await using var outro = Host(conta: outraConta);
        using var alheio = outro.CreateClient();
        await Importar(alheio);
        await Cadastrar(Ana, "Ana", outraConta);
        using var resposta = await EditarTodas(alheio, ancora, Ana, operacao);
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal(2, await Contar("atribuicoes_lancamento"));
    }

    [Fact(DisplayName = "PAR-13 as rotas de parcelas exigem sessão")]
    public async Task ExigirSessaoNasParcelas()
    {
        await using var host = Host(_ => { });
        using var cliente = host.CreateClient();
        foreach (var rota in new[] { $"lancamentos/{Guid.NewGuid()}/parcelas", $"operacoes-de-parcelas/{Guid.NewGuid()}/desfazer" })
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

    private static Task<HttpResponseMessage> EditarTodas(HttpClient cliente, JsonElement linha,
        Guid? responsavel = null, Guid? operacao = null, string? nome = null) =>
        EditarTodas(cliente, linha, new { acao = "atribuir", responsavelId = responsavel, nome }, operacao);

    private static Task<HttpResponseMessage> EditarTodas(HttpClient cliente, JsonElement linha, object edicao, Guid? operacao = null) =>
        cliente.PostAsJsonAsync(CaminhoDasParcelas(linha), new { operacaoId = operacao ?? Guid.NewGuid(), versao = VersaoExibida(linha), edicao });

    /// <summary>Uma parcela dividida traz a versão na divisão.</summary>
    private static int VersaoExibida(JsonElement linha) => (linha.GetProperty("divisao") is { ValueKind: JsonValueKind.Object } divisao
        ? divisao : linha.GetProperty("atribuicao")).GetProperty("versao").GetInt32();

    /// <summary>Deixa a parcela de janeiro com Bia ou dividida entre Você e Bia, como uma edição individual antiga.</summary>
    private async Task AjustarSeguinte(bool dividida)
    {
        var id = Texto(Assert.Single(await Ids("Parcela = 4")));
        await Executar($"INSERT INTO atribuicoes_lancamento (ContaId, LancamentoId, ResponsavelId, Versao) VALUES ('{Texto(ContaLocal)}', '{id}', {(dividida ? "NULL" : $"'{Texto(Bia)}'")}, 1)");
        if (dividida)
            await Executar($"INSERT INTO divisoes_lancamento VALUES ('{Texto(ContaLocal)}', '{id}', NULL, '{Texto(Bia)}', 801, 200)");
    }

    /// <summary>A parcela de janeiro ainda não aparece na Geral, por isso é lida pelo repositório.</summary>
    private async Task<(Guid Responsavel, Divisao? Divisao)> EstadoDaSeguinte()
    {
        await using var host = Host();
        await using var escopo = host.Services.CreateAsyncScope();
        var leitura = await escopo.ServiceProvider.GetRequiredService<ILeiturasFatura>().ConsultarAsync(new(ContaLocal), default);
        var id = leitura!.Cobrancas.Single(item => item.Cobranca.Parcela == 4).Id;
        return (leitura.Atribuicoes[id].ResponsavelId, leitura.Divisoes.GetValueOrDefault(id));
    }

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
}
