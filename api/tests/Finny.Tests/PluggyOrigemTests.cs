using System.Net;
using System.Text;
using System.Text.Json;
using Finny.Domain;
using Finny.Infrastructure;

namespace Finny.Tests;

public sealed class PluggyOrigemTests
{
    [Fact(DisplayName = "FAT-02 lê a fatura, a previsão e o dia do lançamento em páginas diferentes, sem decidir o mês")]
    public async Task LerVencimentoComCursor()
    {
        using var http = new HttpClient(new OrigemHttpFicticia())
        {
            BaseAddress = new Uri("https://pluggy.invalid"),
        };
        var configuracao = new ConfiguracaoPluggy("cliente-teste", "segredo-teste", ["item"]);
        var relogio = TimeProvider.System;
        var origem = new PluggyOrigem(http, configuracao, new(configuracao, relogio), relogio);
        var leitura = await origem.LerAsync(CancellationToken.None);

        Assert.True(Assert.Single(leitura.Cobertura).Completa);
        var fechada = Assert.Single(leitura.Cobrancas, item => item.Referencia == "tx-fechada");
        Assert.Equal(("fatura-antiga", "2026-12", new DateOnly(2026, 11, 1)), (fechada.FaturaOficial, fechada.MesPrevisto, fechada.Lancamento));
        Assert.Equal("2345", fechada.Final);
        var aberta = Assert.Single(leitura.Cobrancas, item => item.Referencia == "tx-aberta");
        Assert.Equal((null, "2026-12", new DateOnly(2026, 12, 1)), (aberta.FaturaOficial, aberta.MesPrevisto, aberta.Lancamento));
        Assert.Equal("5555", aberta.Final);
        Assert.Equal(6450, aberta.Centavos);
        var estorno = Assert.Single(leitura.Cobrancas, item => item.Referencia == "tx-estorno");
        Assert.Equal(Natureza.Estorno, estorno.Natureza);
        Assert.Equal(-1050, estorno.Centavos);
        Assert.All(leitura.Cobrancas, item => Assert.Null(item.Mes));
        Assert.DoesNotContain(leitura.Ciclos, item => item.Aberto);
        Assert.Equal(new FaturaFechada("item", "credito", "fatura-antiga", new(2026, 11, 21), new(2026, 11, 14), 123456),
            Assert.Single(leitura.Faturas));
        Assert.Equal("2345", Assert.Single(Assert.Single(leitura.Contas).Cartoes).Final);
        Assert.Contains(leitura.Ciclos, item => !item.Aberto && item.Mes == "2026-11");
    }

    [Theory(DisplayName = "FAT-06 distingue compras, pagamentos de fatura, estornos e encargos")]
    [InlineData("Compra de teste", "PAGAMENTO", null, 25, false, Natureza.Compra, 2500)]
    [InlineData("Compra parcelada de teste", "PAGAMENTO", null, 25, true, Natureza.Compra, 2500)]
    [InlineData("Pagamento de fatura", "PAGAMENTO_FATURA", "Credit card payment", 25, false, Natureza.Compra, 2500)]
    [InlineData("Pagamento de fatura", "PAGAMENTO", null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Pagamento on-line", "PAGAMENTO", null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Pagamento em canal de teste", null, null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Deb. autom. de fatura", "PAGAMENTO", null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Crédito de teste", null, "Credit card payment", -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Crédito de teste", "PAGAMENTO_FATURA", null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Estorno de teste", "PAGAMENTO", null, -25, false, Natureza.Estorno, -2500)]
    [InlineData("Pagamento on-line de teste", null, null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("PAGTO DEBITO AUTOMATICO", null, null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Pgto. débito em conta", null, null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Pagamento PIX", "PIX", null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Débito automático", null, null, -25, false, Natureza.Pagamento, -2500)]
    [InlineData("Pagamento*Loja de teste", null, null, -25, false, Natureza.Estorno, -2500)]
    [InlineData("PG *Pagtrust teste", null, null, -25, false, Natureza.Estorno, -2500)]
    [InlineData("Pagto conta de teste", null, null, 25, false, Natureza.Compra, 2500)]
    [InlineData("Estorno de teste", "ESTORNO", null, 25, false, Natureza.Estorno, -2500)]
    [InlineData("Juros de teste", "PAGAMENTO", null, 25, false, Natureza.Encargo, 2500)]
    public async Task ClassificarLancamento(
        string descricao, string? operacao, string? categoria, int valor, bool parcelada,
        Natureza natureza, long centavos)
    {
        var transacao = new
        {
            id = "tx-teste",
            description = "Lançamento fictício",
            descriptionRaw = descricao,
            date = "2026-12-01",
            amount = valor,
            currencyCode = "BRL",
            status = "PENDING",
            type = valor < 0 ? "CREDIT" : "DEBIT",
            operationType = operacao,
            category = categoria,
            creditCardMetadata = new
            {
                cardNumber = "5555",
                billForecastDate = "2026-12",
                installmentNumber = parcelada ? 2 : (int?)null,
                totalInstallments = parcelada ? 3 : (int?)null,
                purchaseDate = parcelada ? "2026-10-08" : null,
            },
        };
        var pagina = JsonSerializer.Serialize(new { results = new[] { transacao } });
        using var http = new HttpClient(new OrigemHttpFicticia(pagina))
        {
            BaseAddress = new Uri("https://pluggy.invalid"),
        };
        var configuracao = new ConfiguracaoPluggy("cliente-teste", "segredo-teste", ["item"]);
        var relogio = TimeProvider.System;
        var origem = new PluggyOrigem(http, configuracao, new(configuracao, relogio), relogio);

        var leitura = await origem.LerAsync(CancellationToken.None);

        var cobranca = Assert.Single(leitura.Cobrancas, item => item.Referencia == "tx-teste");
        Assert.Equal(natureza, cobranca.Natureza);
        Assert.Equal(centavos, cobranca.Centavos);
        Assert.Equal(transacao.creditCardMetadata.installmentNumber, cobranca.Parcela);
        Assert.Equal(transacao.creditCardMetadata.totalInstallments, cobranca.TotalParcelas);
        Assert.Equal(parcelada ? new DateOnly(2026, 10, 8) : (DateOnly?)null, cobranca.DataCompra);
    }

    private sealed class OrigemHttpFicticia(string? paginaFinal = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancelamento)
        {
            var corpo = request.RequestUri?.PathAndQuery switch
            {
                "/auth" => """{"apiKey":"chave-teste"}""",
                "/accounts?itemId=item&page=1" => """
                    {"totalPages":1,"results":[{"type":"BANK","name":"Banco Fictício"},
                    {"id":"credito","type":"CREDIT","subtype":"CREDIT_CARD","number":"XXXX2345","currencyCode":"BRL"}]}
                    """,
                "/bills?accountId=credito&page=1" => """
                    {"totalPages":1,"results":[{"id":"fatura-antiga","dueDate":"2026-11-21","billClosingDate":"2026-11-14T00:00:00","totalAmount":1234.56,"totalAmountCurrencyCode":"BRL"}]}
                    """,
                "/v2/transactions?accountId=credito" => """
                    {"next":"?after=pagina2","results":[{"id":"tx-fechada","description":"Compra antiga","date":"2026-10-28",
                    "amount":100,"currencyCode":"BRL","status":"POSTED","type":"DEBIT",
                    "billPostDate":"2026-11-01","creditCardMetadata":{"cardNumber":"0000 2345","billId":"fatura-antiga","billForecastDate":"2026-12"}}]}
                    """,
                "/v2/transactions?after=pagina2" => paginaFinal ?? """
                    {"next":null,"results":[{"id":"tx-aberta","description":"Compra de novembro","date":"2026-11-30",
                    "amount":64.50,"currencyCode":"BRL","status":"PENDING","type":"DEBIT",
                    "creditCardMetadata":{"cardNumber":"5555","billForecastDate":"2026-12","billPostDate":"2026-12-01"}},
                    {"id":"tx-estorno","description":"Estorno de teste","date":"2026-12-03","amount":-10.50,
                    "currencyCode":"BRL","status":"PENDING","type":"CREDIT","operationType":"ESTORNO",
                    "creditCardMetadata":{"cardNumber":"5555","billForecastDate":"2026-12"}}]}
                    """,
                _ => throw new InvalidOperationException("A origem fictícia recebeu um caminho inesperado."),
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(corpo, Encoding.UTF8, "application/json"),
            });
        }
    }
}
