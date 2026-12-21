using System.Net;
using System.Text;
using Finny.Domain;
using Finny.Infrastructure;

namespace Finny.Tests;

public sealed class PluggyOrigemTests
{
    [Fact(DisplayName = "FAT-02 liga compras pela fatura oficial ou pelo mês previsto em páginas diferentes")]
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
        Assert.Equal("2026-11", fechada.Mes);
        Assert.Equal("2345", fechada.Final);
        var aberta = Assert.Single(leitura.Cobrancas, item => item.Referencia == "tx-aberta");
        Assert.Equal("2026-12", aberta.Mes);
        Assert.Equal("5555", aberta.Final);
        Assert.Equal(6450, aberta.Centavos);
        var estorno = Assert.Single(leitura.Cobrancas, item => item.Referencia == "tx-estorno");
        Assert.Equal(Natureza.Estorno, estorno.Natureza);
        Assert.Equal(-1050, estorno.Centavos);
        Assert.Contains(leitura.Ciclos, item => item.Aberto && item.Mes == "2026-12");
        Assert.Contains(leitura.Ciclos, item => !item.Aberto && item.Mes == "2026-11");
    }

    private sealed class OrigemHttpFicticia : HttpMessageHandler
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
                    {"totalPages":1,"results":[{"id":"fatura-antiga","dueDate":"2026-11-21"}]}
                    """,
                "/v2/transactions?accountId=credito" => """
                    {"next":"?after=pagina2","results":[{"id":"tx-fechada","description":"Compra antiga","date":"2026-10-28",
                    "amount":100,"currencyCode":"BRL","status":"POSTED","type":"DEBIT",
                    "creditCardMetadata":{"cardNumber":"0000 2345","billId":"fatura-antiga","billForecastDate":"2026-12"}}]}
                    """,
                "/v2/transactions?after=pagina2" => """
                    {"next":null,"results":[{"id":"tx-aberta","description":"Compra de novembro","date":"2026-11-30",
                    "amount":64.50,"currencyCode":"BRL","status":"PENDING","type":"DEBIT",
                    "creditCardMetadata":{"cardNumber":"5555","billForecastDate":"2026-12"}},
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
