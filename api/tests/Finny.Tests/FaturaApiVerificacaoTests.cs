using System.Net;
using System.Text;
using System.Text.Json;
using Finny.Domain;
using Finny.Infrastructure;

namespace Finny.Tests;

public sealed partial class FaturaApiTests
{
    [Fact(DisplayName = "FAT-10 reconhece um identificador da instituição informado primeiro no ID novo")]
    public async Task ConciliarSemDependerDaOrdemDaPagina()
    {
        var dados = LeituraComCartoes();
        var compra = dados.Cobrancas[0];
        var origem = new OrigemVariavel(dados with { Cobrancas = [compra] });
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var anterior = await AtualizarEConsultar(cliente);
        var id = IdDoLancamento(anterior, compra.Descricao);

        var conhecida = compra with { IdentificadorInstituicao = "banco-1" };
        var nova = conhecida with { Referencia = "nova-referencia", Descricao = "Loja confirmada" };
        origem.Leitura = dados with { Cobrancas = [nova, conhecida] };
        using var atual = await AtualizarEConsultar(cliente);
        Assert.Equal(id, IdDoLancamento(atual, nova.Descricao));
        Assert.Equal("60.00", atual.RootElement.GetProperty("total").GetProperty("decimal").GetString());
    }

    [Fact(DisplayName = "FAT-03 e 08 a compra salva fica no mês dela se a origem informa uma fatura desconhecida, e a nova fica pendente")]
    public async Task VencimentoOficialAindaDesconhecido()
    {
        var dados = LeituraComCartoes();
        var compra = dados.Cobrancas[0];
        var origem = new OrigemVariavel(dados with { Cobrancas = [compra] });
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var anterior = await AtualizarEConsultar(cliente);
        Assert.Equal("60.00", anterior.RootElement.GetProperty("total").GetProperty("decimal").GetString());

        origem.Leitura = dados with { Cobrancas = [compra with { FaturaOficial = "fatura-desconhecida", Mes = null },
            compra with { Referencia = "nova", Descricao = "Compra nova", FaturaOficial = "fatura-desconhecida", Mes = null }] };
        using var atual = await AtualizarEConsultar(cliente);
        Assert.Equal("60.00", atual.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        Assert.DoesNotContain("Compra nova", atual.RootElement.GetRawText());
        Assert.Contains(atual.RootElement.GetProperty("cobertura").EnumerateArray(), item =>
            item.GetProperty("motivo").GetString()?.Contains("confirmação do vencimento") == true);
        Assert.Equal(1, await ContarPendencias("vencimento"));
    }

    [Fact(DisplayName = "FAT-19 faturas históricas repetidas não escondem uma falha total no recorte aberto")]
    public async Task HistoricoNaoAtualizaORecorteAberto()
    {
        var dados = LeituraComCartoes();
        var fechada = dados.Ciclos[0] with { Mes = "2026-11", Aberto = false };
        var origem = new OrigemVariavel(dados with { Ciclos = [.. dados.Ciclos, fechada] });
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var anterior = await AtualizarEConsultar(cliente);

        origem.Leitura = new([fechada], [], [dados.Cobertura[0] with { Completa = false, Motivo = "Página não respondeu." }]);
        using var atual = await AtualizarEConsultar(cliente);
        Assert.Equal("falhaComDados", atual.RootElement.GetProperty("situacao").GetString());
        Assert.Equal(anterior.RootElement.GetProperty("total").GetRawText(), atual.RootElement.GetProperty("total").GetRawText());
        Assert.Equal(anterior.RootElement.GetProperty("ultimaLeituraUtil").GetString(),
            atual.RootElement.GetProperty("ultimaLeituraUtil").GetString());
    }

    [Fact(DisplayName = "FAT-14 lê a compra válida ao lado de itens nulos ou inválidos na página")]
    public async Task RecuperarItensValidosNaMesmaPagina()
    {
        var pagina = new PaginaComItensInvalidos();
        using var http = new HttpClient(pagina) { BaseAddress = new Uri("https://pluggy.invalid") };
        var configuracao = new ConfiguracaoPluggy("ficticio", "ficticio", ["item"]);
        var origem = new PluggyOrigem(http, configuracao, new(configuracao, TimeProvider.System), TimeProvider.System);
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var inicial = await AtualizarEConsultar(cliente);
        Assert.Equal(("5.00", "completa"), (Total(inicial), Situacao(inicial)));
        // Na leitura incompleta, a compra conserva o mês salvo e recebe o valor novo.
        (pagina.Valor, pagina.Invalidos) = ("6.5", """null,{"amount":"inválido"},""");
        using var atual = await AtualizarEConsultar(cliente);
        Assert.Equal("parcial", atual.RootElement.GetProperty("situacao").GetString());
        Assert.Equal("6.50", atual.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Contains("Compra confirmada", atual.RootElement.GetRawText());
    }

    private sealed class PaginaComItensInvalidos : HttpMessageHandler
    {
        public string Valor { get; set; } = "5";
        public string Invalidos { get; set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancelamento)
        {
            var corpo = request.RequestUri?.AbsolutePath switch
            {
                "/auth" => """{"apiKey":"fake"}""",
                "/accounts" => """{"totalPages":1,"results":[{"id":"credito","subtype":"CREDIT_CARD","number":"2345","currencyCode":"BRL"}]}""",
                "/bills" => """{"totalPages":1,"results":[]}""",
                "/v2/transactions" => $$$"""
                    {"results":[{{{Invalidos}}}{"id":"tx","description":"Compra confirmada",
                       "date":"2026-12-20","amount":{{{Valor}}},"currencyCode":"BRL","status":"PENDING","type":"DEBIT",
                       "creditCardMetadata":{"cardNumber":"2345","billForecastDate":"2026-12"}}]}
                    """,
                _ => throw new InvalidOperationException(),
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
            });
        }
    }
}
