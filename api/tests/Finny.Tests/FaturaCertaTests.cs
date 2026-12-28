using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Finny.Infrastructure;
using Microsoft.Data.Sqlite;

namespace Finny.Tests;

/// <summary>
/// Um banco que erra a previsão e cuja última fatura vence em 07/12 e fecha em 30/11. A Everest 11/12 é de fevereiro de 2026,
/// a compra no Posto é de janeiro de 2027 e a Feira não traz o dia do lançamento.
/// </summary>
public sealed partial class FaturaApiTests
{
    private const string Faturas = """
        {"id":"janeiro-2026","dueDate":"2026-01-07","billClosingDate":"2025-12-30","totalAmount":45},
        {"id":"dezembro","dueDate":"2026-12-07","billClosingDate":"2026-11-30","totalAmount":500}
        """;
    private const string Everest10 = """
        {"id":"everest-10","description":"Loja Everest 10/12","date":"2025-12-10","amount":45,"currencyCode":"BRL","type":"DEBIT",
         "creditCardMetadata":{"cardNumber":"7101","billId":"janeiro-2026","billForecastDate":"2025-12",
         "installmentNumber":10,"totalInstallments":12,"purchaseDate":"2025-03-28"}}
        """;
    private const string Everest11 = """
        {"id":"everest-11","description":"Loja Everest 11/12","date":"2026-01-10","amount":45,"currencyCode":"BRL","type":"DEBIT",
         "creditCardMetadata":{"cardNumber":"7101","installmentNumber":11,"totalInstallments":12,"purchaseDate":"2025-03-28"}}
        """;
    private const string Feira = """
        {"id":"feira","description":"Feira","date":"2026-12-05","amount":30,"currencyCode":"BRL","type":"DEBIT","creditCardMetadata":{"cardNumber":"7101"}}
        """;

    [Fact(DisplayName = "FC-03, FC-04 e FC-06 a Everest sai do painel, a compra no Posto entra em janeiro e só a Feira pergunta")]
    public async Task PorCadaCompraNaFatura()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Everest10, Everest11, Posto(), Feira] };
        await using var host = Host(ContaLocal, origem: Origem(pluggy));
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        Assert.Equal(("100.00", Janeiro), (Total(fatura), fatura.RootElement.GetProperty("vencimento").GetString()));
        Assert.Equal("Feira", Assert.Single(Perguntas(fatura)).GetProperty("descricao").GetString());
        Assert.DoesNotContain("Everest", fatura.RootElement.GetRawText());
        Assert.Equal("2026-02", await Escalar("SELECT Mes FROM lancamentos WHERE Referencia = 'everest-11' AND FaturaOficial IS NULL AND MotivoPendente IS NULL"));
        Assert.Equal("2", await Escalar("SELECT COUNT(*) FROM faturas_fechadas WHERE TotalCentavos IN (4500, 50000) AND Fechamento IS NOT NULL"));
        // O cartão da conta sem compra também aparece em janeiro, e a fatura fechada não abre nenhum.
        Assert.Equal("7101,7102", await Escalar("SELECT group_concat(Final) FROM (SELECT Final FROM ciclos_cartao WHERE Mes = '2027-01' AND Aberto ORDER BY Final)"));
        Assert.Equal("0", await Escalar("SELECT COUNT(*) FROM ciclos_cartao WHERE Mes <> '2027-01'"));
    }

    [Fact(DisplayName = "FC-05 o banco informa outro mês, e a mesma linha muda com responsável, divisão e tipo")]
    public async Task MoverComAsEdicoes()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Everest10, Posto()] };
        await using var host = Host(ContaLocal, origem: Origem(pluggy));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var id = IdDoLancamento(antes, "Posto");
        using var atribuicao = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{id}/atribuicao", new { versao = 0, nome = "Gabi" });
        Assert.Equal(HttpStatusCode.OK, atribuicao.StatusCode);
        await Escalar("INSERT INTO divisoes_lancamento SELECT ContaId, LancamentoId, ResponsavelId, NULL, 6000, 4000 FROM atribuicoes_lancamento");
        await Escalar("INSERT INTO tipos_lancamento SELECT ContaId, LancamentoId, 'recorrente', 1 FROM atribuicoes_lancamento");

        // As faturas de janeiro e fevereiro fecham, e o banco diz que a compra é da segunda.
        pluggy.Faturas = Faturas + """
            ,{"id":"janeiro","dueDate":"2027-01-07","billClosingDate":"2026-12-30","totalAmount":0},
            {"id":"fevereiro","dueDate":"2027-02-07","billClosingDate":"2027-01-30","totalAmount":100}
            """;
        pluggy.Transacoes = [Everest10, Posto(fatura: "fevereiro")];
        using var depois = await AtualizarEConsultar(cliente);
        Assert.DoesNotContain("Posto", depois.RootElement.GetRawText());
        Assert.Equal($"{id}|2027-02|6000|recorrente".ToUpperInvariant(), (await Escalar("""
            SELECT l.Id || '|' || l.Mes || '|' || d.PrimeiraParteCentavos || '|' || t.Tipo FROM lancamentos l
            JOIN atribuicoes_lancamento a ON a.LancamentoId = l.Id AND a.ResponsavelId IS NOT NULL
            JOIN divisoes_lancamento d ON d.LancamentoId = l.Id JOIN tipos_lancamento t ON t.LancamentoId = l.Id
            """))?.ToUpperInvariant());
        Assert.Equal("2", await Escalar("SELECT COUNT(*) FROM lancamentos"));
    }

    [Theory(DisplayName = "FC-07 a leitura incompleta conserva os meses e as faturas salvas")]
    [InlineData("/bills")]
    [InlineData("/v2/transactions")]
    public async Task ConservarMesesNaLeituraIncompleta(string falha)
    {
        const string Meses = "SELECT group_concat(Referencia || '=' || coalesce(Mes, '')) FROM (SELECT * FROM lancamentos WHERE Referencia <> 'nova' ORDER BY Referencia)";
        var pluggy = new PluggyFicticia { Transacoes = [Everest10, Everest11, Posto(), Feira] };
        await using var host = Host(ContaLocal, origem: Origem(pluggy));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var meses = await Escalar(Meses);

        // Pelo dia novo, a compra no Posto iria para fevereiro, e a compra nova, para janeiro.
        pluggy.Falha = falha;
        pluggy.Transacoes = [Everest10, Everest11, Posto("2026-12-30"), Feira, Posto("2026-12-10", id: "nova")];
        using var parcial = await AtualizarEConsultar(cliente);
        Assert.Equal((meses, "100.00", "parcial"), (await Escalar(Meses), Total(parcial), Situacao(parcial)));
        Assert.Equal("2", await Escalar("SELECT COUNT(*) FROM faturas_fechadas"));

        pluggy.Falha = null;
        using var completa = await AtualizarEConsultar(cliente);
        Assert.Equal("2027-01 2027-02", await Escalar("SELECT group_concat(Mes, ' ') FROM (SELECT Mes FROM lancamentos WHERE Referencia IN ('nova', 'posto') ORDER BY Referencia)"));
    }

    [Fact(DisplayName = "FC-04 a compra que o banco deixou de enviar não passa para a fatura seguinte")]
    public async Task NaoCarregarCompraAusente()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Everest10, Posto()] };
        await using var host = Host(ContaLocal, origem: Origem(pluggy));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        pluggy.Faturas = Faturas + """,{"id":"janeiro","dueDate":"2027-01-07","billClosingDate":"2026-12-30","totalAmount":0}""";
        pluggy.Transacoes = [Everest10, Posto("2027-01-03", id: "outra").Replace("\"amount\":100", "\"amount\":80")];
        using var fevereiro = await AtualizarEConsultar(cliente);
        Assert.Equal(("80.00", "2027-02"), (Total(fevereiro), fevereiro.RootElement.GetProperty("vencimento").GetString()));
        Assert.Equal(Janeiro, await Escalar("SELECT Mes FROM lancamentos WHERE Referencia = 'posto'"));
        Assert.Equal("0", await Escalar("SELECT COUNT(*) FROM ciclos_cartao WHERE Mes = '2027-01' AND Aberto"));
    }

    [Fact(DisplayName = "a migração da fatura certa conserva um banco preenchido, e a primeira leitura completa corrige os meses")]
    public async Task MigrarParaFaturaCerta()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Everest10, Everest11, Posto(), Feira] };
        await using (var host = Host(ContaLocal, origem: Origem(pluggy)))
        {
            using var cliente = host.CreateClient();
            using var inicial = await AtualizarEConsultar(cliente);
        }
        // O banco como a versão anterior o deixava: sem os dados novos e com a Everest e a compra no Posto no painel.
        await Escalar("""
            DROP TABLE operacoes_lancamentos;
            ALTER TABLE atribuicoes_lancamento DROP COLUMN OcultaDoTotal;
            ALTER TABLE atribuicoes_lancamento DROP COLUMN Propria;
            ALTER TABLE recorrencias DROP COLUMN VersaoDosProximos;
            DROP INDEX IX_lancamentos_calculada;
            ALTER TABLE lancamentos DROP COLUMN Calculada;
            ALTER TABLE lancamentos DROP COLUMN CompraChave;
            ALTER TABLE lancamentos DROP COLUMN HoraCompra;
            DELETE FROM lancamentos WHERE Referencia LIKE 'calculada:%';
            DROP TABLE contas_que_entraram;
            DROP TABLE acessos_do_responsavel;
            DROP TABLE limites_do_responsavel;
            DROP TABLE faturas_fechadas;
            ALTER TABLE lancamentos DROP COLUMN Lancamento;
            ALTER TABLE lancamentos DROP COLUMN MesPrevisto;
            DELETE FROM __EFMigrationsHistory WHERE MigrationId >= '202612220017';
            UPDATE lancamentos SET Mes = NULL, MotivoPendente = 'vencimento' WHERE FaturaOficial IS NULL;
            """);
        const string Linhas = "SELECT group_concat(Id || Referencia || coalesce(Mes, '') || coalesce(MotivoPendente, '') || Centavos) FROM (SELECT * FROM lancamentos ORDER BY Id)";
        var antes = await Escalar(Linhas);

        await using var atualizado = Host(ContaLocal, origem: Origem(pluggy));
        using var navegador = atualizado.CreateClient();
        using var migrada = await Consultar(navegador);
        Assert.Equal(antes, await Escalar(Linhas));
        Assert.Equal(3, Perguntas(migrada).Length);

        // Uma primeira leitura sem as faturas não apaga o mês das compras que já têm uma.
        pluggy.Falha = "/bills";
        using var parcial = await AtualizarEConsultar(navegador);
        Assert.Equal(antes, await Escalar(Linhas));
        pluggy.Falha = null;
        using var corrigida = await AtualizarEConsultar(navegador);
        Assert.Equal("100.00", Total(corrigida));
        Assert.Equal("Feira", Assert.Single(Perguntas(corrigida)).GetProperty("descricao").GetString());
    }

    private static string Posto(string lancamento = "2026-12-03", string? fatura = null, string id = "posto") => $$$"""
        {"id":"{{{id}}}","description":"Posto","date":"2026-12-02","amount":100,"currencyCode":"BRL","type":"DEBIT","billPostDate":"{{{lancamento}}}",
         "creditCardMetadata":{"cardNumber":"7101","billForecastDate":"2027-03","billId":{{{(fatura is null ? "null" : $"\"{fatura}\"")}}}}}
        """;

    private static PluggyOrigem Origem(PluggyFicticia pluggy, string conexao = "item")
    {
        var configuracao = new ConfiguracaoPluggy("ficticio", "ficticio", [conexao]);
        return new(new(pluggy) { BaseAddress = new("https://pluggy.invalid") }, configuracao, new(configuracao, TimeProvider.System), TimeProvider.System);
    }

    /// <summary>Roda o comando no banco do teste e devolve o primeiro valor como texto.</summary>
    private async Task<string?> Escalar(string sql)
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return (await comando.ExecuteScalarAsync())?.ToString();
    }

    private sealed class PluggyFicticia : HttpMessageHandler
    {
        public string Faturas { get; set; } = FaturaApiTests.Faturas;
        public string[] Transacoes { get; set; } = [];
        /// <summary>O caminho que responde com a primeira página e falha na segunda.</summary>
        public string? Falha { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancelamento)
        {
            var caminho = request.RequestUri!.AbsolutePath;
            var incompleta = caminho == Falha;
            if (incompleta && request.RequestUri.Query.Contains("page=2")) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
            var corpo = caminho switch
            {
                "/auth" => """{"apiKey":"fake"}""",
                "/accounts" => $$$"""
                    {"totalPages":{{{(incompleta ? 2 : 1)}}},"results":[{"id":"santander","subtype":"CREDIT_CARD","name":"Santander","number":"7101","currencyCode":"BRL",
                     "creditData":{"additionalCards":[{"number":"7102"}]}}]}
                    """,
                "/bills" => $$"""{"totalPages":{{(incompleta ? 2 : 1)}},"results":[{{(incompleta ? "" : Faturas)}}]}""",
                _ => $$"""{"next":{{(incompleta ? "\"?page=2\"" : "null")}},"results":[{{string.Join(',', Transacoes)}}]}""",
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") });
        }
    }
}
