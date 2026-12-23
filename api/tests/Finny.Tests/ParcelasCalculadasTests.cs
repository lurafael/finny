using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>Quais parcelas o Finny completa. A última fatura fechada é a de dezembro.</summary>
public sealed class ParcelasCalculadasTests
{
    private static readonly TimeOnly Tarde = new(15, 30, 55);
    private static readonly TimeOnly Depois = new(15, 34, 28);

    [Fact(DisplayName = "FC-08 a 9/12 de dezembro continua em janeiro, fevereiro e março, com o nome, o cartão, a data e o valor dela")]
    public void ContinuarCompra()
    {
        var plano = Planejar(Parcela(9, "2026-12") with { FaturaOficial = "dezembro", Lancamento = new(2026, 11, 20), MesPrevisto = "2026-11", IdentificadorInstituicao = "x" });
        Assert.Equal(["10 2027-01", "11 2027-02", "12 2027-03"], Resumo(plano));
        Assert.Equal(Parcela(10, "2027-01") with { Referencia = "" }, plano[0].Cobranca);
    }

    [Fact(DisplayName = "FC-08 a 1/10 em janeiro cria as nove seguintes, e a 5/10 que falta entra entre a 4/10 e a 6/10")]
    public void CompletarSerie()
    {
        Assert.Equal(Enumerable.Range(2, 9).Select(numero => $"{numero} 2027-{numero:D2}"), Resumo(Planejar(Parcela(1, "2027-01", total: 10))));
        Assert.Equal("5 2027-02", Resumo(Planejar(Parcela(4, "2027-01", total: 10), Parcela(6, "2027-03", total: 10)))[0]);
    }

    [Fact(DisplayName = "FC-08 a última parcela, os meses fechados e as parcelas anteriores à primeira conhecida não geram nada")]
    public void NaoCriarForaDaSequencia()
    {
        Assert.Empty(Planejar(Parcela(12, "2026-12")));
        Assert.Equal(["12 2027-01"], Resumo(Planejar(Parcela(9, "2026-10"))));
        Assert.Empty(Planejar(Parcela(9, null)));
        // A 10/12 já veio do banco, mesmo que ainda sem mês.
        Assert.Equal(["11 2027-02", "12 2027-03"], Resumo(Planejar(Parcela(9, "2026-12"), Parcela(10, null))));
    }

    [Theory(DisplayName = "FC-09 encargo, compra estornada em parcelas e número repetido não geram parcela")]
    [InlineData("encargo")]
    [InlineData("estorno")]
    [InlineData("repetida")]
    public void RecusarCompra(string caso)
    {
        var parcela = Parcela(1, "2026-12", total: 4);
        CobrancaBancaria[] cobrancas = caso switch
        {
            "encargo" => [parcela with { Natureza = Natureza.Encargo }],
            "estorno" => [parcela, Estorno(1), Parcela(2, "2027-01", total: 4)],
            _ => [parcela, parcela],
        };
        Assert.Empty(Planejar(cobrancas));
    }

    [Theory(DisplayName = "FC-10 o número grudado, o acento e as maiúsculas não separam a compra, e o número que é do nome continua")]
    [InlineData("LOJA*ANA RAF01/12", "Loja*Ana Raf02/12")]
    [InlineData("Café Sol -01/12", "CAFE SOL 02/12")]
    [InlineData("LOJA2401/12", "LOJA2402/12")]
    [InlineData("LOJA241/12", "LOJA242/12")]
    public void ReunirPeloNome(string primeira, string segunda)
    {
        var plano = Planejar(Parcela(1, "2026-12") with { Descricao = primeira }, Parcela(2, "2027-01") with { Descricao = segunda, HoraCompra = Tarde });
        Assert.Equal(Enumerable.Range(3, 10), plano.Select(item => item.Cobranca.Parcela!.Value));
        Assert.Equal(2, Planejar(Parcela(11, "2026-12") with { Descricao = "LOJA2411/12" }, Parcela(11, "2026-12") with { Descricao = "LOJA2511/12" }).Length);
    }

    [Theory(DisplayName = "FC-08 o nome da calculada leva o número dela, com o zero que o banco usa")]
    [InlineData("Loja 09/12", "Loja 10/12")]
    [InlineData("LOJA9/12", "LOJA10/12")]
    [InlineData("Loja 9", "Loja 9")]
    public void RenumerarNome(string anterior, string esperado) =>
        Assert.Equal(esperado, Planejar(Parcela(9, "2026-12") with { Descricao = anterior })[0].Cobranca.Descricao);

    [Fact(DisplayName = "FC-10 o horário separa duas compras iguais do mesmo dia, e o estorno de uma não alcança a outra")]
    public void SepararPeloHorario()
    {
        var uma = Parcela(1, "2026-12", total: 3) with { HoraCompra = Tarde };
        var outra = uma with { HoraCompra = Depois };
        Assert.Equal(["2 2027-01", "2 2027-01", "3 2027-02", "3 2027-02"], Resumo(Planejar(uma, outra)).Order());
        Assert.All(Planejar(uma, outra, Estorno(1, 3) with { HoraCompra = Tarde }), item => Assert.Equal(Depois, item.Compra.Horario));
        Assert.Empty(Planejar(uma, outra, Estorno(1, 3) with { HoraCompra = new(20, 0) }));
    }

    [Fact(DisplayName = "FC-10 horários que mudam entre as parcelas ou que faltam não separam as compras")]
    public void NaoSepararSemProva()
    {
        var uma = Parcela(1, "2026-12", total: 3) with { HoraCompra = Tarde };
        var outra = uma with { HoraCompra = Depois };
        // A 2/3 com um terceiro horário pode ser de qualquer uma das duas. Calcular somaria em dobro.
        Assert.Empty(Planejar(uma, outra, Parcela(2, "2027-01", total: 3) with { HoraCompra = new(9, 0) }));
        Assert.Empty(Planejar(uma, outra with { HoraCompra = null }));
        Assert.Empty(Planejar(uma, uma, outra));
    }

    [Theory(DisplayName = "FC-13 a divisão conserva a proporção, e as partes somam o valor novo")]
    [InlineData(6000, 4000, 10001, 6001, 4000)]
    [InlineData(6000, 4000, 9999, 5999, 4000)]
    [InlineData(1, 9999, 100, 1, 99)]
    [InlineData(9999, 1, 2, 1, 1)]
    public void ConservarProporcao(long primeira, long segunda, long valor, long novaPrimeira, long novaSegunda)
    {
        var partes = new Divisao(Guid.Empty, Guid.NewGuid(), primeira, segunda).ParaValor(valor)!;
        Assert.Equal((novaPrimeira, novaSegunda), (partes.PrimeiraParteCentavos, partes.SegundaParteCentavos));
    }

    private static ParcelaCalculada[] Planejar(params CobrancaBancaria[] cobrancas) => [.. ParcelasCalculadas.Planejar(
        new([new("item", "c1", "dezembro", new(2026, 12, 7), new(2026, 11, 30), null)]),
        [.. cobrancas.Select(item => new Ocorrencia(Guid.NewGuid(), item))])];

    private static string[] Resumo(ParcelaCalculada[] plano) => [.. plano.Select(item => $"{item.Cobranca.Parcela} {item.Cobranca.Mes}")];

    private static CobrancaBancaria Parcela(int numero, string? mes, int total = 12) => new("item", "c1", "tx", null, "2345", "VISA",
        $"Loja Aurora {numero:D2}/{total}", new(2026, 4, 2), 5000, Natureza.Compra, mes, null, numero, total, null, new(2026, 4, 1));

    private static CobrancaBancaria Estorno(int numero, int total = 4) => Parcela(numero, "2026-12", total) with
    {
        Natureza = Natureza.Estorno, Centavos = -5000, Descricao = $"EST PCJ LOJA AURORA -{numero:D2}/{total:D2}",
    };
}
