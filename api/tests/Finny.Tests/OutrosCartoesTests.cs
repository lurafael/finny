using System.Globalization;
using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>A aba da Mãe na Spec 07.5. Ela tem o Itaú, Você tem o Nubank, Gabi tem o Inter e o C6 não tem responsável.</summary>
public sealed class OutrosCartoesTests
{
    private const string Mes = "2027-01";
    private static readonly DateTimeOffset Agora = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);
    private static readonly Responsavel Gabi = new(Guid.Parse("a0000000-0000-0000-0000-000000000001"), "Gabi");
    private static readonly Responsavel Mãe = new(Guid.Parse("a0000000-0000-0000-0000-000000000002"), "Mãe");
    private static readonly Responsavel Você = Responsavel.Voce;
    private readonly List<Ocorrencia> cobrancas = [];
    private readonly Dictionary<Guid, Atribuicao> atribuicoes = [];
    private readonly Dictionary<Guid, Divisao> divisoes = [];
    private readonly HashSet<string> falharam = [];
    private readonly Dictionary<string, Responsavel?> donos = new() { ["itau"] = Mãe, ["nubank"] = Você, ["inter"] = Gabi, ["c6"] = null };

    [Fact(DisplayName = "1 a coluna soma as partes em outros cartões e a parte em Pix e outros")]
    public void SomarComPix()
    {
        Dividir(Comprar("Mercado do Bairro", 12000), 6000);
        Dividir(Comprar("Farmácia Popular", 9970, "inter"), 4985);
        Assert.Equal(("109.85", "109.85"), Totais());
        Pix("Presente", 5000, Mãe);
        Pix("Só da Gabi", 7000, Gabi);
        Assert.Equal(("109.85", "159.85"), Totais());
        Assert.Equal("50.00", Consultar().PixEOutros!.Total.Decimal);
    }

    [Fact(DisplayName = "1 sem nada nos dois e com a leitura completa, o total é R$ 0,00")]
    public void MostrarZero()
    {
        Comprar("Só de Você", 3000);
        Assert.Equal(("0.00", "0.00"), Totais());
        Assert.Empty(Outros().Lancamentos);
    }

    [Fact(DisplayName = "2 7 entram os cartões de outras pessoas e os sem responsável, e nunca os da própria pessoa")]
    public void EscolherCartoes()
    {
        Atribuir(Comprar("No C6", 1000, "c6"), Mãe);
        Atribuir(Comprar("No Inter", 2000, "inter"), Mãe);
        Atribuir(Comprar("No próprio Itaú", 4000, "itau"), Mãe);
        var fatura = Consultar();
        Assert.Equal(["No Inter", "No C6"], Nomes(fatura));
        Assert.Equal(("30.00", "40.00"), (fatura.OutrosCartoes!.Total!.Decimal, fatura.Total!.Decimal));
        Assert.Equal(["40.00"], fatura.Bancos!.Select(banco => banco.Total!.Decimal));
        Assert.Equal("40.00", fatura.ResumoPessoal!.Gastos.Single(item => item.Nome == "Compras do mês").Valor!.Decimal);
    }

    [Fact(DisplayName = "3 5 a dividida mostra só a parte com o valor da compra, a inteira omite esse valor, e a de outra pessoa não aparece")]
    public void MostrarPartes()
    {
        Dividir(Comprar("Mercado do Bairro", 12000, dia: 12), 6000);
        Atribuir(Comprar("Farmácia Popular", 4870, dia: 14), Mãe);
        Atribuir(Comprar("Compra da Gabi", 3000, "inter"), Gabi);
        Assert.Equal([("Farmácia Popular", "48.70", null, "Mãe", "Nubank · Final 5530"), ("Mercado do Bairro", "60.00", "120.00", "Você e Mãe", "Nubank · Final 5530")],
            Outros().Lancamentos.Select(item => (item.Descricao, item.Valor.Decimal, item.ValorDaCompra?.Decimal, item.Responsavel, item.Cartao)));
        Assert.Equal((new DateOnly(2026, 12, 12), "Compra do mês"), (Outros().Lancamentos[1].Dia, Outros().Lancamentos[1].Tipo));
    }

    [Fact(DisplayName = "3 no mesmo dia, a maior parte vem primeiro, mesmo quando a compra inteira é menor")]
    public void OrdenarPelaParte()
    {
        Dividir(Comprar("Compra maior, parte menor", 50000), 1000);
        Atribuir(Comprar("Compra menor, parte maior", 2000), Mãe);
        Assert.Equal(["Compra menor, parte maior", "Compra maior, parte menor"], Nomes(Consultar()));
    }

    [Fact(DisplayName = "3 o estorno de R$ 20,00 de uma compra dividida ao meio tira R$ 10,00, em uma linha só com o valor líquido")]
    public void DescontarEstorno()
    {
        var compra = Dividir(Comprar("Loja 1/2", 2000, parcelas: 2), 1000);
        Estornar(compra);
        Dividir(Comprar("Mercado", 12000), 6000);
        var linhas = Outros().Lancamentos;
        Assert.Equal(2, linhas.Count);
        Assert.Equal(("0.00", (string?)null, "1 parcela · 1 estorno"), (linhas[1].Valor.Decimal, linhas[1].ValorDaCompra?.Decimal, linhas[1].Tipo));
        Assert.Equal("60.00", Outros().Total!.Decimal);
    }

    [Fact(DisplayName = "6 sem valor conhecido e com um cartão sem leitura, o total fica indisponível, e com algum valor soma o conhecido")]
    public void NaoAfirmarZero()
    {
        falharam.Add("nubank");
        Assert.Equal((null, null), Totais());
        Pix("Presente", 5000, Mãe);
        Assert.Equal((null, "50.00"), Totais());
        Atribuir(Comprar("No Inter", 2000, "inter"), Mãe);
        Assert.Equal(("20.00", "70.00"), Totais());
        // A falha no cartão da própria pessoa não muda o que se sabe dos outros.
        cobrancas.Clear();
        falharam.Clear();
        falharam.Add("itau");
        Assert.Equal(("0.00", "0.00"), Totais());
    }

    [Fact(DisplayName = "6 um Pix oculto não faz a coluna afirmar R$ 0,00 com um cartão sem leitura")]
    public void NaoAfirmarZeroComPixOculto()
    {
        falharam.Add("nubank");
        Pix("Presente", 5000, Mãe);
        Ocultar(cobrancas[^1]);
        Assert.Equal((null, null), Totais());
        falharam.Clear();
        Assert.Equal(("0.00", "0.00"), Totais());
    }

    [Fact(DisplayName = "8 a parte nos próprios cartões mais a parte em outros é igual à linha da pessoa em Totais da Geral")]
    public void ConferirComGeral()
    {
        Dividir(Comprar("Dividida", 12001), 6001);
        Atribuir(Comprar("Inteira", 4870, "inter"), Mãe);
        Atribuir(Comprar("Da Gabi no Nubank", 2500), Gabi);
        Estornar(Dividir(Comprar("Loja 1/2", 3333, parcelas: 2), 1111));
        Atribuir(Comprar("IOF", 587, "c6", natureza: Natureza.Encargo), Mãe);
        Atribuir(Comprar("Crédito", -999, "inter", natureza: Natureza.Estorno), Mãe);
        Atribuir(Ocultar(Comprar("Oculta", 80000)), Mãe);
        Atribuir(Comprar("No próprio cartão", 7007, "itau"), Mãe);
        Dividir(Comprar("Dividida no próprio", 5000, "itau"), 1500);
        Pix("Presente", 5000, Mãe);
        foreach (var pessoa in new[] { Mãe, Gabi, Você })
        {
            var aba = Consultar(pessoa);
            Assert.Equal(NasFaturas(Geral(), pessoa), NasFaturas(aba, pessoa) + Reais(aba.OutrosCartoes!.Total));
        }
        Assert.Equal("104.59", Outros().Total!.Decimal);
    }

    [Fact(DisplayName = "9 a Geral não recebe outros cartões e mantém os valores")]
    public void ManterGeral()
    {
        Dividir(Comprar("Mercado", 12000), 6000);
        var geral = Geral();
        Assert.Null(geral.OutrosCartoes);
        Assert.Equal(("120.00", 1), (geral.Total!.Decimal, geral.Revisao!.QuantidadeTotal));
    }

    [Fact(DisplayName = "10 o filtro de cartões da aba mantém o valor e as linhas de outros cartões")]
    public void IgnorarFiltroDeCartoes()
    {
        donos["c6"] = Mãe;
        Dividir(Comprar("Mercado", 12000), 6000);
        Comprar("No Itaú", 1000, "itau");
        Comprar("No C6", 2000, "c6");
        var fatura = Consultar(Mãe, cartoes: ["item/c6/9012"]);
        Assert.Equal(("20.00", "60.00"), (fatura.Total!.Decimal, fatura.OutrosCartoes!.Total!.Decimal));
        Assert.Equal(["Mercado"], Nomes(fatura));
    }

    [Fact(DisplayName = "19 o total da aba soma a fatura dos cartões da pessoa, a parte em outros cartões e o Pix, e a divisão fecha com ele")]
    public void SomarAoTotalDaAba()
    {
        Dividir(Comprar("No Itaú", 10000, "itau"), 4000);
        Dividir(Comprar("Mercado", 12000), 6000);
        Pix("Presente", 5000, Mãe);
        Pix("Só da Gabi", 7000, Gabi);
        var fatura = Consultar();
        Assert.Equal(("100.00", "210.00"), (fatura.Total!.Decimal, fatura.ResumoPessoal!.Total!.Decimal));
        Assert.Equal([("Mãe", "150.00"), ("Você", "60.00")], fatura.ResumoPessoal.Distribuicao.Select(item => (item.Nome, item.Valor.Decimal)));
        Assert.Equal("210.00", Consultar(criterios: new("nada", null)).ResumoPessoal!.Total!.Decimal);
    }

    [Fact(DisplayName = "19 com só alguns cartões marcados, o total fica apenas com eles")]
    public void SomarSoOsMarcados()
    {
        donos["c6"] = Mãe;
        Dividir(Comprar("Mercado", 12000), 6000);
        Comprar("No Itaú", 1000, "itau");
        Comprar("No C6", 2000, "c6");
        Assert.Equal("90.00", Consultar().ResumoPessoal!.Total!.Decimal);
        Assert.Equal("20.00", Consultar(Mãe, cartoes: ["item/c6/9012"]).ResumoPessoal!.Total!.Decimal);
    }

    [Theory(DisplayName = "14 a busca encontra o nome, a parte e o valor da compra, e o total não muda")]
    [InlineData("60", "Mercado do Bairro", "60.00")]
    [InlineData("120", "Mercado do Bairro", "60.00")]
    [InlineData("farm", "Farmácia Popular", "48.70")]
    [InlineData("48,70", "Farmácia Popular", "48.70")]
    [InlineData("33", "", "0.00")]
    public void Buscar(string busca, string encontrada, string visivel)
    {
        Dividir(Comprar("Mercado do Bairro", 12000), 6000);
        Atribuir(Comprar("Farmácia Popular", 4870), Mãe);
        Atribuir(Comprar("Sapataria", 3300, "inter"), Gabi);
        var fatura = Consultar(criterios: new(busca, null));
        Assert.Equal(encontrada, string.Join(", ", Nomes(fatura)));
        var outros = fatura.OutrosCartoes!;
        Assert.Equal(("108.70", visivel, visivel), (outros.Total!.Decimal, outros.TotalVisivel.Decimal, outros.TotalVisivelComPix.Decimal));
        Assert.Equal((2, encontrada == "" ? 0 : 1), (fatura.Revisao!.QuantidadeTotal, fatura.Revisao.QuantidadeVisivel));
        Assert.Equal("0.00", fatura.Revisao.SubtotalVisivel.Decimal);
    }

    [Fact(DisplayName = "14 a categoria filtra e conta as linhas, e a compra com estorno entra nas duas categorias dela")]
    public void Classificar()
    {
        Dividir(Comprar("Mercado", 12000), 6000);
        Estornar(Dividir(Comprar("Loja 1/2", 2000, parcelas: 2), 1000));
        Atribuir(Comprar("IOF", 587, "c6", natureza: Natureza.Encargo), Mãe);
        Comprar("No Itaú", 1000, "itau");
        Assert.Equal([1, 2, 2], Consultar().Revisao!.Categorias.Select(item => item.Quantidade));
        Assert.Equal(["Mercado"], Nomes(Consultar(criterios: new(null, CategoriaDaFatura.ComprasDoMes))));
        Assert.Equal(["Loja"], Nomes(Consultar(criterios: new(null, CategoriaDaFatura.Parcelados))));
        var estornos = Consultar(criterios: new(null, CategoriaDaFatura.EstornosEEncargos));
        Assert.Equal(["IOF", "Loja"], Nomes(estornos).Order());
        Assert.Equal("5.87", estornos.OutrosCartoes!.TotalVisivel.Decimal);
    }

    [Fact(DisplayName = "15 a origem separa o que é dos cartões da pessoa, e o subtotal da fatura não mistura os dois")]
    public void EscolherOrigem()
    {
        Dividir(Comprar("Mercado", 12000), 6000);
        Comprar("No Itaú", 1000, "itau");
        Pix("Presente", 5000, Mãe);
        var foraDaFatura = Consultar(criterios: new(null, null, OrigemDaLista.PixEOutros));
        Assert.Equal(["Mercado"], Nomes(foraDaFatura));
        Assert.Equal((0, "110.00", "0.00"), (foraDaFatura.Cartoes.Count,
            foraDaFatura.OutrosCartoes!.TotalVisivelComPix.Decimal, foraDaFatura.Revisao!.SubtotalVisivel.Decimal));
        var cartoes = Consultar(criterios: new(null, null, OrigemDaLista.Cartoes));
        Assert.Empty(Nomes(cartoes));
        Assert.Equal((1, "0.00", "10.00"), (cartoes.Cartoes.Count,
            cartoes.OutrosCartoes!.TotalVisivelComPix.Decimal, cartoes.Revisao!.SubtotalVisivel.Decimal));
        Assert.Equal((3, 1, 1), (cartoes.Revisao.QuantidadeTotal, cartoes.Revisao.QuantidadeVisivel, cartoes.OutrosCartoes.QuantidadeTotal));
    }

    [Fact(DisplayName = "16 a compra oculta do total fica fora do valor, das linhas e das contagens, inclusive em Ocultos")]
    public void OmitirOculta()
    {
        Atribuir(Ocultar(Comprar("Oculta", 9000)), Mãe);
        Dividir(Comprar("À vista", 12000), 6000);
        Assert.Equal(["À vista"], Nomes(Consultar()));
        Assert.Equal(("60.00", "60.00"), Totais());
        var revisao = Consultar().Revisao!;
        Assert.Equal((1, null, false), (revisao.QuantidadeTotal, revisao.Ocultos, revisao.Categorias.Any(item => item.Chave == "ocultos")));
        Assert.Empty(Nomes(Consultar(criterios: new(null, CategoriaDaFatura.Ocultos))));
    }

    [Fact(DisplayName = "17 mudar a atribuição ou o vínculo do cartão muda a consulta seguinte")]
    public void AcompanharMudancas()
    {
        var compra = Atribuir(Comprar("Mercado", 12000), Mãe);
        Assert.Equal(["Mercado"], Nomes(Consultar()));
        donos["nubank"] = Mãe;
        var fatura = Consultar();
        Assert.Empty(Nomes(fatura));
        Assert.Equal(["Nubank"], fatura.Bancos!.Select(banco => banco.Nome));
        donos["nubank"] = Você;
        Atribuir(compra, Gabi);
        Assert.Empty(Nomes(Consultar()));
    }

    private Ocorrencia Comprar(string descricao, long centavos, string cartao = "nubank", int? parcelas = null, int dia = 10,
        Natureza natureza = Natureza.Compra)
    {
        var id = Guid.NewGuid();
        var item = new Ocorrencia(id, new("item", cartao, id.ToString(), null, Final(cartao), null, descricao, new(2026, 12, dia), centavos,
            natureza, Mes, null, parcelas is null ? null : 1, parcelas, null, parcelas is null ? null : new DateOnly(2026, 12, dia)));
        cobrancas.Add(item);
        return item;
    }

    private void Estornar(Ocorrencia parcela) => cobrancas.Add(new(Guid.NewGuid(),
        parcela.Cobranca with { Referencia = "credito-" + parcela.Id, Centavos = -parcela.Cobranca.Centavos, Natureza = Natureza.Estorno }));

    private Ocorrencia Ocultar(Ocorrencia item)
    {
        var oculta = item with { OcultaDoTotal = true };
        cobrancas[cobrancas.IndexOf(item)] = oculta;
        return oculta;
    }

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

    private void Pix(string descricao, long centavos, Responsavel pessoa)
    {
        var id = Guid.NewGuid();
        cobrancas.Add(new(id, new("manual", "manual", id.ToString(), null, null, null, descricao, new(2026, 12, 20), centavos,
            Natureza.Compra, null, null, null, null, null, null), Manual: true) { ForaDoCartao = true });
        atribuicoes[id] = new(pessoa.Id, 1);
    }

    private static string Final(string cartao) => cartao switch { "itau" => "1234", "nubank" => "5530", "inter" => "3456", _ => "9012" };

    private FaturaAberta Consultar(Responsavel? pessoa = null, CriteriosDaRevisao? criterios = null, string[]? cartoes = null) =>
        ConsultarFaturas.Projetar(Ler(), new((pessoa ?? Mãe).Id, cartoes), criterios ?? CriteriosDaRevisao.Nenhum).Fatura!;

    private FaturaAberta Geral() => ConsultarFaturas.Projetar(Ler(), RecorteDaFatura.Geral, CriteriosDaRevisao.Nenhum).Fatura!;

    private static decimal Reais(ValorExibido? valor) => valor is null ? 0 : decimal.Parse(valor.Decimal, CultureInfo.InvariantCulture);
    private static decimal NasFaturas(FaturaAberta fatura, Responsavel pessoa) =>
        Reais(fatura.TotaisPorResponsavel!.SingleOrDefault(item => item.Responsavel == pessoa)?.Valor);

    private OutrosCartoesExibido Outros() => Consultar().OutrosCartoes!;
    private (string?, string?) Totais() => (Outros().Total?.Decimal, Outros().TotalComPix?.Decimal);
    private static string[] Nomes(FaturaAberta fatura) => [.. fatura.OutrosCartoes!.Lancamentos.Select(item => item.Descricao)];

    private LeituraPersistida Ler()
    {
        var ciclos = new[] { ("itau", "Itaú"), ("nubank", "Nubank"), ("inter", "Inter"), ("c6", "C6") }.Select(cartao => new CicloBancario(
            "item", cartao.Item1, cartao.Item2, Final(cartao.Item1), null, Mes, null)
            { UltimaLeituraUtil = falharam.Contains(cartao.Item1) ? null : Agora, UltimaLeituraConfirmada = falharam.Contains(cartao.Item1) ? null : Agora }).ToArray();
        return new(Agora, ciclos, cobrancas, [.. ciclos.Select(ciclo => new CoberturaBancaria("item", ciclo.Credito, ciclo.Banco, !falharam.Contains(ciclo.Credito), null))],
            true, Agora, [Gabi, Mãe], atribuicoes, divisoes,
            ciclos.Where(ciclo => donos[ciclo.Credito] is not null).ToDictionary(ChaveDoCartao.De, ciclo => new VinculoDoCartao(donos[ciclo.Credito]!.Id, 1)))
            { Hoje = new(2026, 12, 23) };
    }
}
