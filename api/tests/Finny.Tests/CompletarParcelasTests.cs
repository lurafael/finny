using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Npgsql;

namespace Finny.Tests;

/// <summary>
/// O banco enviou a Loja Aurora 9/12, de R$ 50,00, na fatura de dezembro, que venceu em 07/12. As parcelas seguintes só chegam
/// quando cada fatura fecha.
/// </summary>
public sealed partial class FaturaApiTests
{
    private const string Meses = "SELECT string_agg((parcela || '=' || mes)::text, ' ') FROM (SELECT * FROM lancamentos WHERE desfecho IS NULL ORDER BY parcela, mes)";
    private const string Aurora = "Loja Aurora 10/12";

    [Fact(DisplayName = "FC-08 e FC-12 a compra continua em janeiro sem se distinguir das outras, e repetir a leitura não cria nada")]
    public async Task CompletarCompra()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(9, fatura: "dezembro")] };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        Assert.Equal(("50.00", Janeiro, "completa"), (Total(fatura), fatura.RootElement.GetProperty("vencimento").GetString(), Situacao(fatura)));
        Assert.Empty(Perguntas(fatura));
        Assert.Equal(["7101", "7102"], fatura.RootElement.GetProperty("cartoes").EnumerateArray().Select(item => item.GetProperty("final").GetString()!).Order());
        Assert.DoesNotContain("calculad", fatura.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
        using var busca = await Consultar(cliente, "?busca=aurora");
        Assert.Equal(1, busca.RootElement.GetProperty("revisao").GetProperty("quantidadeVisivel").GetInt32());

        using var repetida = await AtualizarEConsultar(cliente);
        Assert.Equal(IdDoLancamento(fatura, Aurora), IdDoLancamento(repetida, Aurora));
        Assert.Equal("9=2026-12 10=2027-01 11=2027-02 12=2027-03", await Escalar(Meses));
    }

    [Fact(DisplayName = "FC-08 Todas as parcelas alcança as dez de uma compra que acabou de chegar")]
    public async Task EditarCalculadas()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(1, previsto: Janeiro, total: 10)] };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        var id = IdDoLancamento(fatura, "Loja Aurora 01/10");
        using var edicao = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{id}/parcelas",
            new { operacaoId = Guid.NewGuid(), versao = 0, edicao = new { acao = "atribuir", nome = "Gabi" } });
        Assert.Equal(HttpStatusCode.OK, edicao.StatusCode);
        Assert.Equal("10", await Escalar("SELECT COUNT(*) FROM atribuicoes_lancamento WHERE responsavel_id IS NOT NULL"));
    }

    [Theory(DisplayName = "FC-11 e FC-13 a parcela do banco assume a linha, mesmo fora da conta, com responsável, divisão e tipo")]
    [InlineData("NULL")]
    [InlineData("'descartada'")]
    [InlineData("'suspensa'")]
    public async Task ReceberDoBanco(string desfecho)
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(9, fatura: "dezembro")], Falha = "/bills" };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        // Na leitura incompleta nada é criado, e a 9/12 recebe a revisão antes das seguintes existirem.
        using var parcial = await AtualizarEConsultar(cliente);
        Assert.Equal("1", await Escalar("SELECT COUNT(*) FROM lancamentos"));
        using var gabi = await cliente.PostAsJsonAsync("/api/responsaveis", new { nome = "Gabi" });
        Assert.Equal(HttpStatusCode.OK, gabi.StatusCode);
        await Escalar("INSERT INTO atribuicoes_lancamento (conta_id, lancamento_id, responsavel_id, versao, oculta_do_total, propria) SELECT l.conta_id, l.id, r.id, 3, FALSE, FALSE FROM lancamentos l, responsaveis r");
        await Escalar("INSERT INTO divisoes_lancamento SELECT conta_id, lancamento_id, responsavel_id, NULL, 3000, 2000 FROM atribuicoes_lancamento");
        await Escalar("INSERT INTO tipos_lancamento SELECT conta_id, lancamento_id, 'recorrente', 1 FROM atribuicoes_lancamento");

        pluggy.Falha = null;
        using var antes = await AtualizarEConsultar(cliente);
        var id = IdDoLancamento(antes, Aurora);
        Assert.Equal("4", await Escalar(Edicoes("3000", "2000")));

        await Escalar($"UPDATE lancamentos SET desfecho = {desfecho} WHERE parcela = 10");
        pluggy.Transacoes = [Parcela(9, fatura: "dezembro"), Parcela(10, previsto: Janeiro, valor: "50.01", hora: "09:10:11")];
        using var depois = await AtualizarEConsultar(cliente);
        Assert.Equal(("50.01", id), (Total(depois), IdDoLancamento(depois, Aurora)));
        Assert.Equal("9=2026-12 10=2027-01 11=2027-02 12=2027-03", await Escalar(Meses));
        Assert.Equal("1", await Escalar(Edicoes("3001", "2000") + " AND l.Referencia = 'aurora-10' AND NOT l.calculada"));

        static string Edicoes(string primeira, string segunda) => $"""
            SELECT COUNT(*) FROM lancamentos l JOIN atribuicoes_lancamento a ON a.lancamento_id = l.id AND a.responsavel_id IS NOT NULL
            JOIN divisoes_lancamento d ON d.lancamento_id = l.id AND d.primeira_parte_centavos = {primeira} AND d.segunda_parte_centavos = {segunda}
            JOIN tipos_lancamento t ON t.lancamento_id = l.id AND t.tipo = 'recorrente' WHERE 1 = 1
            """;
    }

    [Fact(DisplayName = "FC-11 o banco antecipa a 11/12 e a 12/12, e elas saem dos meses seguintes sem deixar um vencimento vazio")]
    public async Task AnteciparParcelas()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(9, fatura: "dezembro")] };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        Assert.Equal("2027-01 2027-02 2027-03", await Escalar(Abertos));
        pluggy.Transacoes = [Parcela(9, fatura: "dezembro"), Parcela(11, previsto: Janeiro), Parcela(12, previsto: Janeiro)];
        using var depois = await AtualizarEConsultar(cliente);
        Assert.Equal("150.00", Total(depois));
        Assert.Equal("9=2026-12 10=2027-01 11=2027-01 12=2027-01", await Escalar(Meses));
        Assert.Equal(Janeiro, await Escalar(Abertos));
    }

    [Fact(DisplayName = "FC-09 o estorno que chega depois tira as calculadas da conta, e elas voltam se ele sair")]
    public async Task SuspenderCompraEstornada()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(9, fatura: "dezembro"), Everest10, Posto()] };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        Assert.Equal("150.00", Total(antes));
        var estorno = Parcela(9, fatura: "dezembro").Replace("aurora-9", "estorno").Replace("DEBIT", "CREDIT").Replace("Loja Aurora", "EST PCJ LOJA AURORA");
        pluggy.Transacoes = [.. pluggy.Transacoes, estorno];
        using var suspensa = await AtualizarEConsultar(cliente);
        Assert.Equal("100.00", Total(suspensa));
        await Escalar("DELETE FROM lancamentos WHERE referencia = 'estorno'");
        pluggy.Transacoes = pluggy.Transacoes[..^1];
        using var devolta = await AtualizarEConsultar(cliente);
        Assert.Equal(IdDoLancamento(antes, Aurora), IdDoLancamento(devolta, Aurora));
    }

    [Fact(DisplayName = "FC-10 uma segunda compra igual no mesmo dia conserva as calculadas da primeira, e cada parcela do banco acha a sua")]
    public async Task SepararComprasIguais()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(9, fatura: "dezembro", hora: "15:30:55")] };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var primeira = IdDoLancamento(antes, Aurora);
        var outra = Parcela(9, fatura: "dezembro", hora: "15:34:28", id: "outra");
        pluggy.Transacoes = [.. pluggy.Transacoes, outra.Replace("\"amount\":50", "\"amount\":20")];
        using var duas = await AtualizarEConsultar(cliente);
        Assert.Equal("70.00", Total(duas));

        pluggy.Transacoes = [.. pluggy.Transacoes, Parcela(10, previsto: Janeiro, valor: "51", hora: "15:30:55")];
        using var recebida = await AtualizarEConsultar(cliente);
        Assert.Equal("71.00", Total(recebida));
        Assert.Equal(primeira.ToString().ToUpperInvariant(), await Escalar("SELECT upper(id::text) FROM lancamentos WHERE referencia = 'aurora-10'"));
    }

    [Fact(DisplayName = "FC-12 duas atualizações ao mesmo tempo gravam uma calculada por número, e o banco de dados recusa a segunda")]
    public async Task GravarUmaPorNumero()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(9, fatura: "dezembro")] };
        await using var host = HostEm(pluggy);
        await using var outro = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var segundo = outro.CreateClient();
        await Task.WhenAll(AtualizarEConsultar(cliente), AtualizarEConsultar(segundo));
        Assert.Equal("9=2026-12 10=2027-01 11=2027-02 12=2027-03", await Escalar(Meses));
        var erro = await Assert.ThrowsAsync<PostgresException>(() => Escalar("UPDATE lancamentos SET parcela = 11 WHERE parcela = 10"));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, erro.SqlState);
    }

    [Theory(DisplayName = "FC-14 a leitura incompleta conserva as calculadas e não cria nem encerra nenhuma")]
    [InlineData("/bills")]
    [InlineData("/v2/transactions")]
    public async Task ConservarCalculadas(string falha)
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(9, fatura: "dezembro")] };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        pluggy.Falha = falha;
        // A 10/12 chega do banco e outra compra aparece pela primeira vez.
        pluggy.Transacoes = [Parcela(10, valor: "50.01"), Parcela(3, previsto: Janeiro, id: "nova").Replace("Aurora", "Boreal")];
        using var parcial = await AtualizarEConsultar(cliente);
        Assert.Equal(("50.01", IdDoLancamento(antes, Aurora)), (Total(parcial), IdDoLancamento(parcial, Aurora)));
        Assert.Equal("5", await Escalar("SELECT COUNT(*) FROM lancamentos"));
        Assert.Equal("2", await Escalar("SELECT COUNT(*) FROM lancamentos WHERE calculada AND desfecho IS NULL"));
    }

    [Fact(DisplayName = "FC-15 passados 10 dias do vencimento, janeiro só com calculadas dá lugar a fevereiro")]
    public async Task DeixarFaturaVencida()
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(9, fatura: "dezembro")] };
        var relogio = new RelogioFixo { Dia = new(2026, 12, 22) };
        await using var host = HostEm(pluggy, relogio);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        Assert.Equal((Janeiro, "50.00"), await Aberta());
        relogio.Dia = new(2027, 1, 17);
        Assert.Equal((Janeiro, "50.00"), await Aberta());
        relogio.Dia = new(2027, 1, 18);
        Assert.Equal(("2027-02", "50.00"), await Aberta());
        // Uma atualização que ainda não traz a fatura não prende a Geral de novo.
        using var atualizada = await AtualizarEConsultar(cliente);
        Assert.Equal(("2027-02", "50.00"), await Aberta());

        // Com uma compra do banco, janeiro continua aberto, sem a calculada vencida.
        pluggy.Transacoes = [Parcela(9, fatura: "dezembro"), Everest10, Posto()];
        using var comCompra = await AtualizarEConsultar(cliente);
        Assert.Equal((Janeiro, "100.00"), await Aberta());

        async Task<(string?, string?)> Aberta()
        {
            using var fatura = await Consultar(cliente);
            return (fatura.RootElement.GetProperty("vencimento").GetString(), Total(fatura));
        }
    }

    [Theory(DisplayName = "FC-15 as calculadas de uma conexão que saiu da configuração não contam e voltam com ela")]
    [InlineData("nova")]
    [InlineData(null)]
    public async Task IgnorarConexaoRemovida(string? novaConexao)
    {
        var pluggy = new PluggyFicticia { Transacoes = [Parcela(9, fatura: "dezembro")] };
        await using (var host = HostEm(pluggy, conexao: "item"))
        {
            using var cliente = host.CreateClient();
            using var fatura = await AtualizarEConsultar(cliente);
            Assert.Equal("50.00", Total(fatura));
        }
        await using (var trocada = HostEm(pluggy, conexao: novaConexao).WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton(new ConfiguracaoPluggy("ficticio", "ficticio",
                novaConexao is null ? [] : [novaConexao])))))
        {
            using var cliente = trocada.CreateClient();
            using var antes = await Consultar(cliente);
            Assert.Null(antes.RootElement.GetProperty("vencimento").GetString());
            if (novaConexao is not null)
            {
                // A conexão nova traz a mesma compra. Só as calculadas dela contam.
                using var fatura = await AtualizarEConsultar(cliente);
                Assert.Equal("50.00", Total(fatura));
            }
        }
        await using var devolta = HostEm(pluggy, conexao: "item");
        using var navegador = devolta.CreateClient();
        using var final = await Consultar(navegador);
        Assert.Equal("50.00", Total(final));
    }

    private const string Abertos = "SELECT string_agg((mes)::text, ' ') FROM (SELECT DISTINCT mes FROM ciclos_cartao WHERE aberto ORDER BY mes)";

    private WebApplicationFactory<Program> HostEm(PluggyFicticia pluggy, RelogioFixo? relogio = null, string? conexao = null) =>
        Host(ContaLocal, origem: Origem(pluggy, conexao ?? "item")).WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(relogio ?? new RelogioFixo { Dia = new(2026, 12, 22) });
            services.AddSingleton(new ConfiguracaoPluggy("ficticio", "ficticio", [conexao ?? "item"]));
        }));

    private static string Parcela(int numero, string? fatura = null, string? previsto = null, string valor = "50", int total = 12,
        string hora = "15:30:55", string? id = null) => $$$"""
        {"id":"{{{id ?? $"aurora-{numero}"}}}","description":"Loja Aurora {{{numero:D2}}}/{{{total}}}","date":"2026-04-02","amount":{{{valor}}},"currencyCode":"BRL","type":"DEBIT",
         "creditCardMetadata":{"cardNumber":"7101","billId":{{{JsonSerializer.Serialize(fatura)}}},"billForecastDate":{{{JsonSerializer.Serialize(previsto)}}},
         "installmentNumber":{{{numero}}},"totalInstallments":{{{total}}},"purchaseDate":"2026-04-01T{{{hora}}}.000Z"}}
        """;

    private sealed class RelogioFixo : TimeProvider
    {
        public DateOnly Dia { get; set; }
        public override DateTimeOffset GetUtcNow() => new(Dia.ToDateTime(new(15, 0)), TimeSpan.Zero);
    }
}
