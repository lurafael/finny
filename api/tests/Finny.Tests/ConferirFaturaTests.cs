using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Finny.Tests;

/// <summary>
/// A Loja Aurora 9/12 está na fatura de dezembro, e as seguintes são calculadas em R$ 50,00. A compra no Posto, de R$ 100,00,
/// é da fatura de janeiro, que fecha com o total escrito em cada teste.
/// </summary>
public sealed partial class FaturaApiTests
{
    private const string Situacoes = """
        SELECT string_agg((parcela || '=' || CASE WHEN NOT calculada THEN 'banco' ELSE coalesce(desfecho, fatura_oficial, 'aberta') END)::text, ' ')
        FROM (SELECT * FROM lancamentos WHERE parcela IS NOT NULL ORDER BY parcela)
        """;
    private static readonly string[] ComJaneiroAberto = [Parcela(9, fatura: "dezembro"), Posto()];
    private static readonly string[] ComJaneiroFechado = [Parcela(9, fatura: "dezembro"), Posto(fatura: "janeiro")];

    [Fact(DisplayName = "FC-16 o total do banco confirma a calculada que a Pluggy omitiu, e a do banco ainda assume a linha")]
    public async Task ConfirmarPeloTotal()
    {
        var pluggy = new PluggyFicticia { Transacoes = ComJaneiroAberto };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var id = IdDoLancamento(antes, Aurora);

        (pluggy.Faturas, pluggy.Transacoes) = (Faturas + Fechada("janeiro", "2027-01", 150), ComJaneiroFechado);
        for (var leitura = 0; leitura < 2; leitura++)
        {
            using var fechada = await AtualizarEConsultar(cliente);
            Assert.Equal(("2027-02", "50.00"), (fechada.RootElement.GetProperty("vencimento").GetString(), Total(fechada)));
            Assert.Equal("9=banco 10=janeiro 11=aberta 12=aberta", await Escalar(Situacoes));
        }

        pluggy.Transacoes = [.. ComJaneiroFechado, Parcela(10, fatura: "janeiro")];
        using var enviada = await AtualizarEConsultar(cliente);
        Assert.Equal("9=banco 10=banco 11=aberta 12=aberta", await Escalar(Situacoes));
        Assert.Equal(id.ToString().ToUpperInvariant(), await Escalar("SELECT upper(id::text) FROM lancamentos WHERE parcela = 10 AND fatura_oficial = 'janeiro'"));
    }

    [Fact(DisplayName = "FC-16 a compra que o banco deixou de cobrar sai dos meses seguintes e volta com as edições se ele enviar outra parcela")]
    public async Task DescartarPeloTotal()
    {
        var pluggy = new PluggyFicticia { Transacoes = ComJaneiroAberto };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        using var gabi = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{IdDoLancamento(antes, Aurora)}/parcelas",
            new { operacaoId = Guid.NewGuid(), versao = 0, edicao = new { acao = "atribuir", nome = "Gabi" } });
        Assert.Equal(HttpStatusCode.OK, gabi.StatusCode);

        (pluggy.Faturas, pluggy.Transacoes) = (Faturas + Fechada("janeiro", "2027-01", 100), ComJaneiroFechado);
        for (var leitura = 0; leitura < 2; leitura++)
        {
            using var fechada = await AtualizarEConsultar(cliente);
            Assert.DoesNotContain("Aurora", fechada.RootElement.GetRawText());
            Assert.Equal("9=banco 10=descartada 11=descartada 12=descartada", await Escalar(Situacoes));
            // Fevereiro e março só tinham as calculadas.
            Assert.Null(await NuloSeVazio(Abertos));
        }

        pluggy.Transacoes = [.. ComJaneiroFechado, Parcela(11, previsto: "2027-02")];
        using var retomada = await AtualizarEConsultar(cliente);
        Assert.Equal(("2027-02", "50.00"), (retomada.RootElement.GetProperty("vencimento").GetString(), Total(retomada)));
        Assert.Equal("9=banco 10=descartada 11=banco 12=aberta", await Escalar(Situacoes));
        Assert.Equal("2", await Escalar("""
            SELECT COUNT(*) FROM lancamentos l JOIN atribuicoes_lancamento a ON a.lancamento_id = l.id
            WHERE a.responsavel_id IS NOT NULL AND l.parcela > 10
            """));

        async Task<string?> NuloSeVazio(string sql) => await Escalar(sql) is { Length: > 0 } valor ? valor : null;
    }

    [Theory(DisplayName = "FC-16 a leitura incompleta não confere a fatura, e a próxima leitura completa confere")]
    [InlineData("/v2/transactions")]
    [InlineData("/accounts")]
    public async Task NaoConferirIncompleta(string caminho)
    {
        var pluggy = new PluggyFicticia { Transacoes = ComJaneiroAberto };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        (pluggy.Faturas, pluggy.Transacoes, pluggy.Falha) = (Faturas + Fechada("janeiro", "2027-01", 100), ComJaneiroFechado, caminho);
        using var parcial = await AtualizarEConsultar(cliente);
        Assert.Equal("9=banco 10=aberta 11=aberta 12=aberta", await Escalar(Situacoes));
        pluggy.Falha = null;
        using var completa = await AtualizarEConsultar(cliente);
        Assert.Equal("9=banco 10=descartada 11=descartada 12=descartada", await Escalar(Situacoes));
    }

    [Fact(DisplayName = "FC-01 e FC-16 um billId desconhecido adia a conferência até o banco enviar a fatura")]
    public async Task AguardarFaturaDesconhecida()
    {
        var pluggy = new PluggyFicticia { Transacoes = ComJaneiroAberto };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);

        pluggy.Faturas += Fechada("janeiro", "2027-01", 100);
        pluggy.Transacoes = [.. ComJaneiroFechado, Posto(fatura: "fevereiro", id: "outra")];
        using var parcial = await AtualizarEConsultar(cliente);
        Assert.Equal("9=banco 10=aberta 11=aberta 12=aberta", await Escalar(Situacoes));

        pluggy.Faturas += Fechada("fevereiro", "2027-02", 100);
        using var completa = await AtualizarEConsultar(cliente);
        Assert.Equal("9=banco 10=descartada 11=descartada 12=descartada", await Escalar(Situacoes));
    }

    [Fact(DisplayName = "FC-17 duas faturas sem confirmação encerram a compra, e o log só leva o vencimento e a diferença")]
    public async Task EncerrarCompraSemConfirmacao()
    {
        var pluggy = new PluggyFicticia { Transacoes = ComJaneiroAberto };
        var registros = new RegistrosDeTeste();
        await using var host = HostEm(pluggy).WithWebHostBuilder(builder => builder.ConfigureLogging(logs => logs.AddProvider(registros)));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);

        (pluggy.Faturas, pluggy.Transacoes) = (Faturas + Fechada("janeiro", "2027-01", 103), ComJaneiroFechado);
        using var janeiro = await AtualizarEConsultar(cliente);
        // A calculada de janeiro continua salva, fora da fatura em aberto.
        Assert.Equal(("2027-02", "50.00"), (janeiro.RootElement.GetProperty("vencimento").GetString(), Total(janeiro)));
        Assert.Equal("9=banco 10=aberta 11=aberta 12=aberta", await Escalar(Situacoes));
        var registro = Assert.Single(registros.Da("Finny.Infrastructure.LeiturasFatura"));
        Assert.Contains("2027-01-07", registro);
        Assert.Contains(" 300 centavos", registro);
        Assert.All(["Aurora", "item", "santander", "7101", ContaLocal.Valor.ToString()], dado => Assert.DoesNotContain(dado, registro, StringComparison.OrdinalIgnoreCase));

        pluggy.Faturas += Fechada("fevereiro", "2027-02", 7);
        for (var leitura = 0; leitura < 2; leitura++)
        {
            using var fevereiro = await AtualizarEConsultar(cliente);
            // Sem nenhuma fatura aberta, a tela mostra a última que fechou, com a calculada que ainda vale.
            Assert.Equal(("2027-02", "50.00"), (fevereiro.RootElement.GetProperty("vencimento").GetString(), Total(fevereiro)));
            Assert.Equal("9=banco 10=aberta 11=aberta 12=descartada", await Escalar(Situacoes));
        }
    }

    [Fact(DisplayName = "FC-18 o crédito lançado até o vencimento anterior pode ficar fora da soma")]
    public async Task ConferirSemCreditoAnterior()
    {
        var credito = Posto("2026-12-07", fatura: "janeiro", id: "credito").Replace("\"DEBIT\"", "\"CREDIT\"").Replace("\"amount\":100", "\"amount\":-20");
        var pluggy = new PluggyFicticia { Transacoes = ComJaneiroAberto };
        await using var host = HostEm(pluggy);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        (pluggy.Faturas, pluggy.Transacoes) = (Faturas + Fechada("janeiro", "2027-01", 150), [.. ComJaneiroFechado, credito]);
        using var fechada = await AtualizarEConsultar(cliente);
        Assert.Equal("9=banco 10=janeiro 11=aberta 12=aberta", await Escalar(Situacoes));
    }

    [Fact(DisplayName = "FC-15 e FC-16 a calculada confirmada pelo total continua na leitura depois do prazo, e a sem confirmação sai")]
    public void ManterConfirmadaDepoisDoPrazo()
    {
        var confirmada = Calculada("janeiro");
        var pendente = Calculada(null);
        var leitura = new LeituraPersistida(null, [], [confirmada, pendente], [], true, null, [],
            new Dictionary<Guid, Atribuicao>(), new Dictionary<Guid, Divisao>(), new Dictionary<ChaveDoCartao, VinculoDoCartao>()) { Hoje = new(2027, 3, 1) };
        var fatura = new FaturaFechada("item", "c1", "janeiro", new(2027, 1, 7), null, null);
        Assert.Equal([confirmada], ParcelasCalculadas.SemAsVencidas(leitura, new([fatura]), ["item"]).Cobrancas);

        static Ocorrencia Calculada(string? fatura) => new(Guid.NewGuid(), new("item", "c1", "calculada:1", null, "7101", null, "Loja Aurora 10/12",
            new(2026, 4, 2), 5000, Natureza.Compra, "2027-01", fatura, 10, 12, null, new(2026, 4, 1))) { Calculada = true };
    }

    private static string Fechada(string referencia, string mes, int total) =>
        $$""",{"id":"{{referencia}}","dueDate":"{{mes}}-07","billClosingDate":"{{(mes == "2027-01" ? "2026-12-30" : "2027-01-30")}}","totalAmount":{{total}}}""";

    /// <summary>Guarda as mensagens do log por categoria.</summary>
    private sealed class RegistrosDeTeste : ILoggerProvider
    {
        private readonly ConcurrentQueue<(string Categoria, string Mensagem)> mensagens = [];

        public string[] Da(string categoria) => [.. mensagens.Where(item => item.Categoria == categoria).Select(item => item.Mensagem)];
        public ILogger CreateLogger(string categoryName) => new Registro(categoryName, mensagens);
        public void Dispose() { }

        private sealed class Registro(string categoria, ConcurrentQueue<(string, string)> mensagens) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                mensagens.Enqueue((categoria, formatter(state, exception)));
        }
    }
}
