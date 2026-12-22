using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>Inter · Final 1462 tem R$ 64,50 em janeiro e uma parcela de R$ 30,00 sem vencimento. O Santander não tem fatura em aberto.</summary>
public sealed partial class FaturaApiTests
{
    private const string Janeiro = "2027-01";
    private const string SemVencimento = "/api/faturas/aberta/sem-vencimento/";

    [Fact(DisplayName = "VEN-01 a compra sem vencimento fica fora do total e aparece para confirmar")]
    public async Task PerguntarSobreCompraSemVencimento()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraSemVencimento()));
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        Assert.Equal(("64.50", "parcial"), (Total(fatura), Situacao(fatura)));
        var compra = Assert.Single(Perguntas(fatura));
        Assert.Equal("Inter · Final 1462", compra.GetProperty("cartao").GetString());
        Assert.Equal("Parcela 11/12", compra.GetProperty("parcela").GetString());
        Assert.Contains(fatura.RootElement.GetProperty("cobertura").EnumerateArray(), aviso => aviso.GetProperty("dependeDeResposta").GetBoolean());
    }

    [Fact(DisplayName = "VEN-02 confirmar soma uma vez, completa a fatura e desfazer volta atrás")]
    public async Task ConfirmarEDesfazer()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraSemVencimento()));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var id = IdDaPergunta(antes);
        Assert.Equal(HttpStatusCode.OK, await Responder(cliente, id, true));
        Assert.Equal(HttpStatusCode.OK, await Responder(cliente, id, true));
        // A importação repete a mesma compra, ainda sem vencimento.
        using var confirmada = await AtualizarEConsultar(cliente);
        Assert.Equal(("94.50", "completa"), (Total(confirmada), Situacao(confirmada)));
        Assert.Empty(Perguntas(confirmada));
        Assert.Equal(id, Assert.Single(Marcadas(confirmada, "vencimentoConfirmado")).GetProperty("id").GetGuid());

        // Confirmada, ela se comporta como qualquer compra da fatura.
        using var atribuicao = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{id}/atribuicao", new { versao = 0, nome = "Gabi" });
        Assert.Equal(HttpStatusCode.OK, atribuicao.StatusCode);
        Assert.Contains("Gabi", await atribuicao.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, await Responder(cliente, id, null));
        using var desfeita = await Consultar(cliente);
        Assert.Equal(("64.50", "parcial"), (Total(desfeita), Situacao(desfeita)));
        Assert.Equal(id, IdDaPergunta(desfeita));
    }

    [Fact(DisplayName = "VEN-03 a compra de outra fatura para de avisar neste vencimento e volta a perguntar no próximo")]
    public async Task RecusarSoNesteVencimento()
    {
        var origem = new OrigemVariavel(LeituraSemVencimento());
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        Assert.Equal(HttpStatusCode.OK, await Responder(cliente, IdDaPergunta(antes), false));
        using var recusada = await AtualizarEConsultar(cliente);
        Assert.Equal(("64.50", "completa"), (Total(recusada), Situacao(recusada)));
        Assert.True(Assert.Single(Perguntas(recusada)).GetProperty("outraFatura").GetBoolean());

        var leitura = LeituraSemVencimento();
        origem.Leitura = leitura with
        {
            Ciclos = [leitura.Ciclos[0] with { Aberto = false }, leitura.Ciclos[0] with { Mes = "2027-02" }],
        };
        using var fevereiro = await AtualizarEConsultar(cliente);
        Assert.False(Assert.Single(Perguntas(fevereiro)).GetProperty("outraFatura").GetBoolean());
        // Fevereiro ainda não tem outra compra, então não há total para mostrar.
        Assert.Equal("indisponivel", Situacao(fevereiro));
    }

    [Theory(DisplayName = "VEN-04 a fatura informada pelo banco vale mais que a resposta, sem duplicar a compra")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PreferirVencimentoDoBanco(bool daFatura)
    {
        // A última parcela não deixa nenhuma para o Finny completar em janeiro.
        var leitura = LeituraSemVencimento();
        leitura = leitura with { Cobrancas = [leitura.Cobrancas[0], leitura.Cobrancas[1] with { Parcela = 12, Descricao = "Loja Teste 12/12" }] };
        var origem = new OrigemVariavel(leitura);
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var id = IdDaPergunta(antes);
        Assert.Equal(HttpStatusCode.OK, await Responder(cliente, id, daFatura));
        origem.Leitura = leitura with { Cobrancas = [leitura.Cobrancas[0], leitura.Cobrancas[1] with { Mes = "2026-12", FaturaOficial = "dezembro" }] };
        using var depois = await AtualizarEConsultar(cliente);
        Assert.Equal(("64.50", "completa"), (Total(depois), Situacao(depois)));
        Assert.Empty(Perguntas(depois));
        Assert.Empty(Marcadas(depois, "vencimentoConfirmado"));
        Assert.Equal(HttpStatusCode.Conflict, await Responder(cliente, id, null));
    }

    [Theory(DisplayName = "FC-02 a previsão que chega depois não troca a resposta, e desfazer segue a previsão")]
    [InlineData(true, "2027-02", "94.50", "64.50")]
    [InlineData(false, Janeiro, "64.50", "94.50")]
    public async Task PreferirRespostaAPrevisao(bool daFatura, string previsto, string respondida, string desfeita)
    {
        var origem = new OrigemVariavel(LeituraSemVencimento());
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var id = IdDaPergunta(antes);
        Assert.Equal(HttpStatusCode.OK, await Responder(cliente, id, daFatura));
        var leitura = LeituraSemVencimento();
        origem.Leitura = leitura with { Cobrancas = [leitura.Cobrancas[0], leitura.Cobrancas[1] with { MesPrevisto = previsto }] };
        using var depois = await AtualizarEConsultar(cliente);
        Assert.Equal((respondida, "completa"), (Total(depois), Situacao(depois)));
        Assert.Equal(HttpStatusCode.OK, await Responder(cliente, id, null));
        using var final = await Consultar(cliente);
        Assert.Equal((desfeita, "completa"), (Total(final), Situacao(final)));
        Assert.Empty(Perguntas(final));
    }

    [Fact(DisplayName = "VEN-05 a confirmação abre na lista o cartão que não tinha fatura em aberto, e ele aceita responsável")]
    public async Task AbrirCartaoSemFatura()
    {
        var leitura = LeituraSemVencimento();
        var santander = leitura.Cobrancas[1] with { Credito = "santander", Final = "7101", Referencia = "avulsa", Parcela = null, TotalParcelas = null };
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(leitura with
        {
            Cobrancas = [leitura.Cobrancas[0], santander],
            Cobertura = [.. leitura.Cobertura, new("item", "santander", "Banco Santander", true, null)],
        }));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        Assert.Single(antes.RootElement.GetProperty("cartoes").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, await Responder(cliente, IdDaPergunta(antes), true));
        using var depois = await Consultar(cliente);
        Assert.Equal(("94.50", "completa"), (Total(depois), Situacao(depois)));
        var cartao = Assert.Single(depois.RootElement.GetProperty("cartoes").EnumerateArray(),
            item => item.GetProperty("nome").GetString() == "Santander · Final 7101");
        Assert.Equal("30.00", Decimal(cartao.GetProperty("subtotal")));

        using var vinculo = await cliente.PostAsJsonAsync("/api/configuracoes/cartoes/vinculo",
            new { cartaoId = cartao.GetProperty("id").GetString(), responsavelId = Guid.Empty, versaoEsperada = 0 });
        Assert.Equal(HttpStatusCode.OK, vinculo.StatusCode);
        using var aba = JsonDocument.Parse(await cliente.GetStringAsync($"/api/faturas/aberta?responsavelId={Guid.Empty}"));
        Assert.Equal(("30.00", "completa"), (Total(aba), Situacao(aba)));
    }

    [Fact(DisplayName = "VEN-06 recusa outro vencimento, compra desconhecida e compra que já tem vencimento")]
    public async Task RecusarRespostaInvalida()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(LeituraSemVencimento()));
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        Assert.Equal(HttpStatusCode.Conflict, await Responder(cliente, IdDaPergunta(antes), true, "2026-12"));
        Assert.Equal(HttpStatusCode.NotFound, await Responder(cliente, Guid.NewGuid(), true));
        var comVencimento = LinhasDoCartao(antes.RootElement.GetProperty("cartoes")[0]).First().GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, await Responder(cliente, comVencimento, false));
        using var depois = await Consultar(cliente);
        Assert.Equal("64.50", Total(depois));
    }

    [Theory(DisplayName = "VEN-07 estorno e compra sem cartão identificado continuam só no aviso")]
    [InlineData(Natureza.Estorno, "1462")]
    [InlineData(Natureza.Compra, null)]
    public async Task LimitarPerguntas(Natureza natureza, string? final)
    {
        var leitura = LeituraSemVencimento();
        var pendente = leitura.Cobrancas[1] with { Natureza = natureza, Final = final, Centavos = natureza == Natureza.Estorno ? -3000 : 3000 };
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(leitura with { Cobrancas = [leitura.Cobrancas[0], pendente] }));
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        Assert.Empty(Perguntas(fatura));
        Assert.Equal("parcial", Situacao(fatura));
        Assert.DoesNotContain(fatura.RootElement.GetProperty("cobertura").EnumerateArray(), aviso => aviso.GetProperty("dependeDeResposta").GetBoolean());
    }

    private static LeituraBancaria LeituraSemVencimento()
    {
        var livraria = new CobrancaBancaria("item", "inter", "livraria", null, "1462", null, "Livraria", new(2026, 12, 18), 6450,
            Natureza.Compra, Janeiro, null, null, null, null);
        return new([new("item", "inter", "BANCO INTER", "1462", null, Janeiro, null)],
            [livraria, livraria with { Referencia = "parcela-11", Descricao = "Loja Teste 11/12", Data = new(2026, 1, 28), Centavos = 3000,
                Mes = null, Parcela = 11, TotalParcelas = 12, DataCompra = new DateOnly(2026, 1, 28) }],
            [new("item", "inter", "BANCO INTER", true, null)]);
    }

    private static async Task<HttpStatusCode> Responder(HttpClient cliente, Guid id, bool? daFatura, string vencimento = Janeiro)
    {
        using var resposta = await cliente.PostAsJsonAsync(SemVencimento + id, new { vencimento, daFatura });
        return resposta.StatusCode;
    }

    private static JsonElement[] Perguntas(JsonDocument fatura) => [.. fatura.RootElement.GetProperty("semVencimento").EnumerateArray()];
    private static Guid IdDaPergunta(JsonDocument fatura) => Assert.Single(Perguntas(fatura)).GetProperty("id").GetGuid();
    private static string? Situacao(JsonDocument fatura) => fatura.RootElement.GetProperty("situacao").GetString();
}
