using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>A ordem que decide a fatura de cada cobrança. A última fatura fechada é a de dezembro, com fechamento em 30/11.</summary>
public sealed class MesDaFaturaTests
{
    private static readonly FaturaFechada Dezembro = Fatura("dezembro", new(2026, 12, 7), new(2026, 11, 30));
    private static readonly FaturaFechada JaneiroPassado = Fatura("janeiro-2026", new(2026, 1, 7), new(2025, 12, 30));

    [Fact(DisplayName = "FC-01 a fatura conhecida vale mais que a previsão e o mês salvo")]
    public void SeguirFaturaDoBanco() => Assert.Equal("2027-02", Decidir([Dezembro, Fatura("fevereiro", new(2027, 2, 7), null)],
        Compra() with { FaturaOficial = "fevereiro", MesPrevisto = "2027-03", Lancamento = new(2026, 12, 2) }, salvo: "2027-01"));

    [Fact(DisplayName = "FC-01 sem a fatura na lista, nenhuma outra regra decide")]
    public void EsperarFaturaDesconhecida() => Assert.Null(Decidir([Dezembro],
        Compra() with { FaturaOficial = "nova", MesPrevisto = "2027-01", Lancamento = new(2026, 12, 2) }));

    [Theory(DisplayName = "FC-02 a previsão só vale quando acerta tanto quanto erra")]
    [InlineData(80, 0, "2027-02")]
    [InlineData(0, 189, "2027-01")]
    [InlineData(1, 1, "2027-02")]
    [InlineData(1, 2, "2027-01")]
    [InlineData(0, 0, "2027-02")]
    public void ConferirPrevisao(int iguais, int diferentes, string esperado)
    {
        var passadas = Enumerable.Range(0, iguais + diferentes).Select(numero =>
            Compra() with { FaturaOficial = "dezembro", MesPrevisto = numero < iguais ? "2026-12" : "2026-11" });
        Assert.Equal(esperado, Decidir([Dezembro], [.. passadas, Compra() with { MesPrevisto = "2027-02", Lancamento = new(2026, 12, 2) }])[^1]);
    }

    [Fact(DisplayName = "FC-03 a Everest 11/12 segue a 10/12 até um mês já fechado, mesmo com data de lançamento")]
    public void SeguirSequenciaAteMesFechado() => Assert.Equal(["2026-02", "2026-01"], Decidir([JaneiroPassado, Dezembro],
        [Parcela(11) with { Lancamento = new(2026, 12, 2) }, Parcela(10) with { FaturaOficial = "janeiro-2026" }]));

    [Fact(DisplayName = "FC-03 a previsão de um mês fechado cede à sequência")]
    public void IgnorarPrevisaoFechada() => Assert.Equal(["2026-12", "2027-01"], Decidir([Dezembro],
        [Parcela(10) with { FaturaOficial = "dezembro" }, Parcela(11) with { MesPrevisto = "2026-12" }]));

    [Fact(DisplayName = "FC-03 soma a diferença a partir da maior parcela anterior")]
    public void SomarDiferenca() => Assert.Equal(["2026-01", "2026-12", "2027-03"], Decidir([JaneiroPassado, Dezembro],
        [Parcela(1) with { FaturaOficial = "janeiro-2026" }, Parcela(8) with { FaturaOficial = "dezembro" }, Parcela(11)]));

    [Fact(DisplayName = "FC-03 a resposta da pessoa sobre a parcela anterior guia a seguinte")]
    public void SeguirParcelaRespondida()
    {
        var respondida = new CobrancaADecidir(Guid.NewGuid(), null, new(Guid.NewGuid(), Parcela(10)) { Resposta = new("2027-01", true) }, true);
        var seguinte = new CobrancaADecidir(Guid.NewGuid(), null, new(Guid.NewGuid(), Parcela(11)), true);
        Assert.Equal("2027-02", MesDaFatura.Decidir(new([Dezembro]), [respondida, seguinte])[seguinte.Id]);
    }

    [Theory(DisplayName = "FC-03 outra compra, parcela posterior e número repetido não decidem")]
    [InlineData("outra")]
    [InlineData("posterior")]
    [InlineData("repetida")]
    public void NaoAdivinharSequencia(string caso)
    {
        var anterior = Parcela(10) with { FaturaOficial = "dezembro" };
        CobrancaBancaria[] anteriores = caso switch
        {
            "outra" => [anterior with { DataCompra = new(2026, 1, 29) }],
            "posterior" => [anterior with { Parcela = 12, Descricao = "Everest 12/12" }],
            _ => [anterior, anterior],
        };
        Assert.Null(Decidir([Dezembro], [.. anteriores, Parcela(11)])[^1]);
    }

    [Theory(DisplayName = "FC-04 o fechamento estimado escolhe a primeira fatura ainda aberta")]
    [InlineData("2026-11-29", "2027-01")]
    [InlineData("2026-11-30", "2027-01")]
    [InlineData("2026-12-03", "2027-01")]
    [InlineData("2026-12-29", "2027-01")]
    [InlineData("2026-12-30", "2027-02")]
    [InlineData("9999-12-31", null)]
    public void UsarFechamento(string lancamento, string? esperado) =>
        Assert.Equal(esperado, Decidir([Dezembro], Compra() with { Lancamento = DateOnly.Parse(lancamento) }));

    [Theory(DisplayName = "FC-04 o mês curto fecha no último dia, e o seguinte volta ao dia 31")]
    [InlineData("2027-02-27", "2027-03")]
    [InlineData("2027-02-28", "2027-04")]
    [InlineData("2027-03-30", "2027-04")]
    [InlineData("2027-03-31", "2027-05")]
    public void EstimarMesCurto(string lancamento, string esperado) => Assert.Equal(esperado,
        Decidir([Fatura("fevereiro", new(2027, 2, 10), new(2027, 1, 31))], Compra() with { Lancamento = DateOnly.Parse(lancamento) }));

    [Fact(DisplayName = "FC-04 sem o fechamento da última fatura, estima pelo anterior e pula o mês fechado")]
    public void PularMesFechado() => Assert.Equal("2027-02", Decidir([Dezembro, Fatura("janeiro", new(2027, 1, 7), null)],
        Compra() with { Lancamento = new(2026, 12, 2) }));

    [Fact(DisplayName = "FC-06 sem lançamento ou sem fechamento, a compra fica sem mês")]
    public void FicarSemMes()
    {
        Assert.Null(Decidir([Dezembro], Compra(), salvo: "2026-12"));
        Assert.Null(Decidir([Dezembro with { Fechamento = null }], Compra() with { Lancamento = new(2026, 12, 2) }));
    }

    [Theory(DisplayName = "FC-07 sem reavaliar, o mês salvo continua, salvo quando o banco informa a fatura")]
    [InlineData(null, "2027-03")]
    [InlineData("dezembro", "2026-12")]
    [InlineData("desconhecida", "2027-03")]
    public void ConservarMes(string? fatura, string esperado) => Assert.Equal(esperado, Decidir([Dezembro],
        Compra() with { FaturaOficial = fatura, MesPrevisto = "2027-01", Lancamento = new(2026, 12, 2) }, salvo: "2027-03", reavaliar: false));

    private static string? Decidir(FaturaFechada[] faturas, CobrancaBancaria cobranca, string? salvo = null, bool reavaliar = true)
    {
        var item = new CobrancaADecidir(Guid.NewGuid(), salvo, new(Guid.NewGuid(), cobranca), reavaliar);
        return MesDaFatura.Decidir(new(faturas), [item])[item.Id];
    }

    private static List<string?> Decidir(FaturaFechada[] faturas, CobrancaBancaria[] cobrancas)
    {
        CobrancaADecidir[] itens = [.. cobrancas.Select(item => new CobrancaADecidir(Guid.NewGuid(), null, new(Guid.NewGuid(), item), true))];
        var meses = MesDaFatura.Decidir(new(faturas), itens);
        return [.. itens.Select(item => meses[item.Id])];
    }

    private static FaturaFechada Fatura(string id, DateOnly vencimento, DateOnly? fechamento) => new("item", "c1", id, vencimento, fechamento, null);

    private static CobrancaBancaria Compra() => new("item", "c1", "tx", null, "2345", null, "Mercado", new(2026, 12, 1), 1000,
        Natureza.Compra, null, null, null, null, null);

    private static CobrancaBancaria Parcela(int numero) => Compra() with
    {
        Descricao = $"Everest {numero}/12", Parcela = numero, TotalParcelas = 12, DataCompra = new(2025, 3, 28),
    };
}
