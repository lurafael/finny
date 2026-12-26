using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>
/// A S4 da Spec 08 na aba da Mãe, na tela de dezembro, que vence em janeiro. Ela tem o Itaú e o C6, e Você tem o Nubank.
/// Cada uso aparece como situação, porcentagem, diferença e, quando há, a parte em outros cartões.
/// </summary>
public sealed class LimitesPorPessoaTests
{
    private const string Dezembro = "2027-01", Janeiro = "2027-02";
    private static readonly DateTimeOffset Agora = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);
    private static readonly Responsavel Mãe = new(Guid.Parse("a0000000-0000-0000-0000-000000000002"), "Mãe");
    private static readonly Responsavel Você = Responsavel.Voce;
    private static readonly Dictionary<string, (string Banco, string Final, Responsavel Dono)> Cartoes = new()
        { ["itau"] = ("Itaú", "1234", Mãe), ["c6"] = ("C6", "9012", Mãe), ["nubank"] = ("Nubank", "5530", Você) };
    private readonly List<Ocorrencia> cobrancas = [];
    private readonly Dictionary<Guid, Atribuicao> atribuicoes = [];
    private readonly Dictionary<Guid, Divisao> divisoes = [];
    private readonly Dictionary<Guid, LimitesDoResponsavel> limites = [];
    private readonly HashSet<string> fechados = [], semLeitura = [];

    [Fact(DisplayName = "28 o limite soma a parte em outros cartões na mesma categoria, e o valor da coluna não muda")]
    public void SomarOutrosCartoes()
    {
        Limitar(160000, 160000);
        Comprar(61980, parcelas: 3);
        Comprar(20000);
        Assert.Equal(["619.80 dentro 39% 980.20", "200.00 dentro 13% 1400.00"], Usos());
        Dividir(Comprar(10000, "nubank"), 6000);
        Assert.Equal(["619.80 dentro 39% 980.20", "200.00 dentro 16% 1340.00 inclui 60.00"], Usos());
        Comprar(5000, "nubank", parcelas: 2, dono: Mãe);
        Assert.Equal("619.80 dentro 42% 930.20 inclui 50.00", Usos()[0]);
    }

    [Fact(DisplayName = "28 o oculto, o encargo, Pix e outros e a parte de outra pessoa ficam fora do limite")]
    public void IgnorarOQueNaoConta()
    {
        Limitar(10000, 10000);
        Comprar(1000);
        Comprar(5000, oculta: true);
        Comprar(5000, "nubank", dono: Mãe, oculta: true);
        Comprar(5000, dono: Você);
        Atribuir(Incluir(Comprar(700).Cobranca with { Referencia = "iof", Natureza = Natureza.Encargo }), Mãe);
        Atribuir(Incluir(new("manual", "", "pix", null, null, null, "Pix", new(2026, 12, 10), 4000, Natureza.Compra,
            null, null, null, null, null), foraDoCartao: true), Mãe);
        Assert.Equal(["0.00 dentro 0% 100.00", "17.00 dentro 17% 83.00"], Usos());
        Assert.Equal("40.00", Consultar().PixEOutros!.Total.Decimal);
    }

    [Fact(DisplayName = "28 o estorno desconta da coluna e do limite, também na parte em outros cartões")]
    public void DescontarEstorno()
    {
        Limitar(10000, 10000);
        Estornar(Comprar(5000, parcelas: 2));
        Assert.Equal(["0.00 dentro 0% 100.00 compras 50.00 estornos -50.00", "0.00 dentro 0% 100.00"], Usos());
        Comprar(4000, "nubank", parcelas: 3, dono: Mãe);
        Estornar(Dividir(Comprar(8000, "nubank", parcelas: 2), 3000));
        Assert.Equal("0.00 dentro 40% 60.00 inclui 40.00 compras 50.00 estornos -50.00", Usos()[0]);
    }

    [Fact(DisplayName = "28 os estornos de uma compra contam todos, mesmo os das parcelas cobradas em outras faturas")]
    public void DescontarACompraInteira()
    {
        // Como a compra que o banco cancelou: a 3/4 e a 4/4 vêm nesta fatura, com o estorno das quatro.
        Limitar(160000, null);
        Comprar(167697 - 2 * 2230, parcelas: 2);
        foreach (var parcela in new[] { 3, 4 }) IncluirDaLoja("p" + parcela, parcela, 2230, Natureza.Compra);
        foreach (var parcela in new[] { 1, 2, 3, 4 }) IncluirDaLoja("e" + parcela, parcela, -2230, Natureza.Estorno);
        Assert.Equal("1587.77 quase 99% 12.23 compras 1676.97 estornos -89.20", Usos()[0]);

        void IncluirDaLoja(string referencia, int parcela, long centavos, Natureza natureza) => Atribuir(Incluir(new("item", "itau", referencia, null,
            Cartoes["itau"].Final, null, "Loja", new(2026, 12, 10), centavos, natureza, Dezembro, null, parcela, 4, null, new DateOnly(2026, 10, 19))), Mãe);
    }

    [Fact(DisplayName = "28 o estorno à vista desconta de Compras do mês, e o parcelado sem a compra na fatura, de Parcelados")]
    public void DescontarEstornoSemCompra()
    {
        Limitar(10000, 10000);
        var (vista, parcelada) = (Comprar(6000), Comprar(5000, parcelas: 2));
        Atribuir(Estornar(vista), Mãe);
        Atribuir(Incluir(vista.Cobranca with { Referencia = "avulso", Descricao = "Outra loja", Centavos = -2500, Natureza = Natureza.Estorno }), Mãe);
        Atribuir(Incluir(parcelada.Cobranca with { Referencia = "outra", Descricao = "Outra loja", Centavos = -1000, Natureza = Natureza.Estorno }), Mãe);
        Assert.Equal(["40.00 dentro 40% 60.00 compras 50.00 estornos -10.00", "-25.00 dentro 0% 125.00 compras 60.00 estornos -85.00"], Usos());
    }

    [Fact(DisplayName = "28 a compra oculta sai com o estorno dela, e as colunas com os encargos fecham com o total da pessoa em toda parte")]
    public void FecharComOTotal()
    {
        Limitar(10000, 10000);
        var oculta = Comprar(5000, parcelas: 2, oculta: true);
        Atribuir(Incluir(oculta.Cobranca with { Referencia = "estorno-oculto", Centavos = -5000, Natureza = Natureza.Estorno }, oculta: true), Mãe);
        Assert.Equal(["0.00 dentro 0% 100.00", "0.00 dentro 0% 100.00"], Usos());

        Estornar(Comprar(3000, parcelas: 3));
        Atribuir(Estornar(Comprar(2000)), Mãe);
        Dividir(Comprar(9000), 4000);
        Atribuir(Incluir(Comprar(700).Cobranca with { Referencia = "iof", Natureza = Natureza.Encargo }), Mãe);
        var geral = Projetar(RecorteDaFatura.Geral);
        Assert.Equal(["Compras do mês", "Encargos"], geral.Categorias!.Select(item => item.Nome));
        Assert.Equal(geral.Total!.Decimal, Somar(geral.Categorias!));
        Assert.All(geral.TotaisPorResponsavel!, linha => Assert.Equal(linha.Valor!.Decimal, Somar(linha.Categorias)));
        var daMãe = geral.TotaisPorResponsavel!.Single(linha => linha.Responsavel == Mãe);
        Assert.Equal("47.00", daMãe.Categorias[0].Valor.Decimal);
        Assert.Equal("47.00", Consultar().ResumoPessoal!.Gastos[1].Valor!.Decimal);

        static string Somar(IEnumerable<CategoriaExibida> categorias) => categorias
            .Sum(item => decimal.Parse(item.Valor.Decimal, System.Globalization.CultureInfo.InvariantCulture)).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
    }

    [Theory(DisplayName = "29 a etiqueta muda aos 90% arredondados e depois de passar do limite")]
    [InlineData(8900, "dentro 89% 11.00")]
    [InlineData(8949, "dentro 89% 10.51")]
    [InlineData(8950, "quase 90% 10.50")]
    [InlineData(9000, "quase 90% 10.00")]
    [InlineData(10000, "quase 100% 0.00")]
    [InlineData(10001, "estourou 100% 0.01")]
    [InlineData(12400, "estourou 124% 24.00")]
    public void Situar(long centavos, string uso)
    {
        Limitar(null, 10000);
        Comprar(centavos);
        Assert.EndsWith(" " + uso, Usos()[1]);
    }

    [Fact(DisplayName = "30 sem limite na categoria não há uso, e cada pessoa tem o próprio limite")]
    public void OmitirSemLimite()
    {
        Comprar(1000);
        Assert.Equal(["0.00", "10.00"], Usos());
        Limitar(null, 5000, Você);
        Assert.Equal(["0.00", "10.00"], Usos());
        Limitar(20000, null);
        Assert.Equal(["0.00 dentro 0% 200.00", "10.00"], Usos());
    }

    [Fact(DisplayName = "30 a coluna indisponível não tem uso, e a falta de um cartão de outra pessoa vale a soma conhecida")]
    public void RespeitarLeitura()
    {
        Limitar(10000, 10000);
        Comprar(1000);
        Comprar(2000, "nubank", dono: Mãe);
        semLeitura.Add("nubank");
        Assert.Equal(["0.00 dentro 0% 100.00", "10.00 dentro 30% 70.00 inclui 20.00"], Usos());
        semLeitura.Add("c6");
        Assert.Equal(["indisponível", "10.00 dentro 30% 70.00 inclui 20.00"], Usos());
    }

    [Fact(DisplayName = "31 o mesmo limite vale em cada mês, também com todas as faturas fechadas")]
    public void ValerEmTodosOsMeses()
    {
        Limitar(null, 50000);
        Comprar(30000);
        Comprar(10000, mes: Janeiro);
        fechados.UnionWith(["itau", "c6", "nubank"]);
        Assert.Equal(("300.00 dentro 60% 200.00", "100.00 dentro 20% 400.00"), (Usos(mes: Dezembro)[1], Usos(mes: Janeiro)[1]));
        Limitar(null, 60000);
        Assert.Equal("300.00 dentro 50% 300.00", Usos(mes: Dezembro)[1]);
    }

    [Fact(DisplayName = "32 com só alguns cartões marcados não há uso, e a busca e a categoria não mudam nada")]
    public void EsconderNoRecorte()
    {
        Limitar(10000, 10000);
        Comprar(1000);
        Comprar(2000, "c6");
        Assert.Equal(["0.00", "10.00"], Usos(cartoes: ["item/itau/1234"]));
        Assert.Equal(Usos(), Usos(cartoes: ["item/itau/1234", "item/c6/9012"]));
        Assert.Equal(Usos(), Usos(criterios: new("nada", CategoriaDaFatura.Parcelados)));
    }

    [Fact(DisplayName = "36 o limite não muda total, distribuição nem lançamentos, e a Geral continua igual")]
    public void NaoMudarTotais()
    {
        Dividir(Comprar(10000), 6000);
        Comprar(5000, "nubank", dono: Mãe);
        var (aba, geral) = (Consultar(), Projetar(RecorteDaFatura.Geral));
        Limitar(100, 100);
        var comLimite = Consultar();
        Assert.All(comLimite.ResumoPessoal!.Gastos.Skip(1), gasto => Assert.Equal("estourou", gasto.Limite!.Situacao));
        Assert.Equal(Json(aba), Json(comLimite with { ResumoPessoal = comLimite.ResumoPessoal with
            { Gastos = [.. comLimite.ResumoPessoal.Gastos.Select(gasto => gasto with { Limite = null })] } }));
        Assert.Equal(Json(geral), Json(Projetar(RecorteDaFatura.Geral)));
    }

    private static string Json(FaturaAberta fatura) => System.Text.Json.JsonSerializer.Serialize(fatura);

    private void Limitar(long? parcelados, long? compras, Responsavel? pessoa = null) => limites[(pessoa ?? Mãe).Id] = new(parcelados, compras, 1);

    /// <summary>Por padrão, uma compra à vista no Itaú, em dezembro, do dono do cartão.</summary>
    private Ocorrencia Comprar(long centavos, string cartao = "itau", string mes = Dezembro, int? parcelas = null, Responsavel? dono = null, bool oculta = false) =>
        Atribuir(Incluir(new("item", cartao, Guid.NewGuid().ToString(), null, Cartoes[cartao].Final, null, "Compra " + cobrancas.Count,
            new(2026, 12, 10), centavos, Natureza.Compra, mes, null, parcelas is null ? null : 1, parcelas, null,
            parcelas is null ? null : new DateOnly(2026, 12, 10)), oculta), dono ?? Cartoes[cartao].Dono);

    private Ocorrencia Incluir(CobrancaBancaria cobranca, bool oculta = false, bool foraDoCartao = false)
    {
        cobrancas.Add(new(Guid.NewGuid(), cobranca) { OcultaDoTotal = oculta, ForaDoCartao = foraDoCartao });
        return cobrancas[^1];
    }

    private Ocorrencia Estornar(Ocorrencia compra) => Incluir(compra.Cobranca with
        { Referencia = "credito-" + compra.Id, Centavos = -compra.Cobranca.Centavos, Natureza = Natureza.Estorno });

    private Ocorrencia Atribuir(Ocorrencia item, Responsavel pessoa)
    {
        atribuicoes[item.Id] = new(pessoa.Id, 1) { Propria = true };
        return item;
    }

    /// <summary>Divide com Você. O valor informado é a parte da Mãe.</summary>
    private Ocorrencia Dividir(Ocorrencia item, long daMãe)
    {
        divisoes[item.Id] = new(Você.Id, Mãe.Id, item.Cobranca.Centavos - daMãe, daMãe);
        return item;
    }

    private string[] Usos(string? mes = null, string[]? cartoes = null, CriteriosDaRevisao? criterios = null) =>
        [.. Consultar(mes, cartoes, criterios).ResumoPessoal!.Gastos.Select(gasto => (gasto.Valor?.Decimal ?? "indisponível") +
            (gasto.Limite is { } uso ? $" {uso.Situacao} {uso.Porcentagem}% {uso.Diferenca.Decimal}" : "") +
            (gasto.Limite?.OutrosCartoes is { } outros ? $" inclui {outros.Decimal}" : "") +
            (gasto.Limite?.Estornos is { } estornos ? $" compras {gasto.Limite.Compras.Decimal} estornos {estornos.Decimal}" : ""))];

    private FaturaAberta Consultar(string? mes = null, string[]? cartoes = null, CriteriosDaRevisao? criterios = null) =>
        Projetar(new(Mãe.Id, cartoes, mes), criterios);

    private FaturaAberta Projetar(RecorteDaFatura recorte, CriteriosDaRevisao? criterios = null) =>
        ConsultarFaturas.Projetar(Ler(), recorte, criterios ?? CriteriosDaRevisao.Nenhum).Fatura!;

    private LeituraPersistida Ler()
    {
        CicloBancario[] ciclos = [.. new[] { Dezembro, Janeiro }.SelectMany(mes => Cartoes.Select(cartao => new CicloBancario(
            "item", cartao.Key, cartao.Value.Banco, cartao.Value.Final, null, mes, null, Aberto: mes != Dezembro || !fechados.Contains(cartao.Key))
            {
                UltimaLeituraUtil = semLeitura.Contains(cartao.Key) ? null : Agora,
                UltimaLeituraConfirmada = semLeitura.Contains(cartao.Key) ? null : Agora,
            }))];
        return new(Agora, ciclos, cobrancas, [.. Cartoes.Select(cartao => new CoberturaBancaria("item", cartao.Key, cartao.Value.Banco, !semLeitura.Contains(cartao.Key), null))],
            true, Agora, [Mãe], atribuicoes, divisoes,
            ciclos.DistinctBy(ChaveDoCartao.De).ToDictionary(ChaveDoCartao.De, ciclo => new VinculoDoCartao(Cartoes[ciclo.Credito].Dono.Id, 1)))
            { Hoje = new(2026, 12, 23), Limites = limites };
    }
}
