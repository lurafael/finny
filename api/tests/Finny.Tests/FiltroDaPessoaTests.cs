using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>O filtro da pessoa na aba dela, critérios 38 a 42 da Spec 08. Você tem o Nubank e o C6, e Gabi tem o Inter.</summary>
public sealed class FiltroDaPessoaTests
{
    private const string Mes = "2027-01";
    private static readonly DateTimeOffset Agora = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);
    private static readonly Responsavel Gabi = new(Guid.Parse("a0000000-0000-0000-0000-000000000001"), "Gabi");
    private static readonly Responsavel Você = Responsavel.Voce;
    private readonly List<Ocorrencia> cobrancas = [];
    private readonly Dictionary<Guid, Atribuicao> atribuicoes = [];
    private readonly Dictionary<Guid, Divisao> divisoes = [];

    [Fact(DisplayName = "39 fica só o que tem parte da pessoa, e o cartão e o banco sem nada dela saem")]
    public void MostrarSoOQueEDaPessoa()
    {
        Comprar("Só de Você", 3000);
        Dividir(Comprar("Dividida", 12000), 6000);
        Atribuir(Comprar("Da Gabi no Nubank", 5000), Gabi);
        Atribuir(Comprar("Da Gabi no C6", 7000, "c6"), Gabi);
        Comprar("De Você no Inter", 2000, "inter");
        Atribuir(Comprar("Taxa da Gabi", 900, natureza: Natureza.Encargo), Gabi);
        Atribuir(Comprar("Crédito de Você", -400, natureza: Natureza.Estorno), Você);
        Pix("Pix de Você", 1500, Você);
        Pix("Pix da Gabi", 1700, Gabi);

        var fatura = Consultar(Você);
        Assert.Equal(["Dividida", "Só de Você", "Crédito de Você"], Nomes(fatura));
        Assert.Equal(["Nubank"], fatura.Bancos!.Select(banco => banco.Nome));
        Assert.Equal(["De Você no Inter"], fatura.OutrosCartoes!.Lancamentos.Select(item => item.Descricao));
        Assert.Equal(["Pix de Você"], fatura.PixEOutros!.Lancamentos.Select(item => item.Descricao));

        var daGabi = Consultar(Gabi);
        Assert.Empty(daGabi.Bancos!);
        Assert.Equal(["Da Gabi no C6", "Da Gabi no Nubank", "Dividida", "Taxa da Gabi"],
            daGabi.OutrosCartoes!.Lancamentos.Select(item => item.Descricao).Order(StringComparer.Ordinal));
    }

    [Fact(DisplayName = "39 o estorno sugerido não traz a compra de outra pessoa para a lista")]
    public void IgnorarEstornoSugerido()
    {
        var parcelas = Enumerable.Range(1, 3).Select(numero => Atribuir(Comprar("Loja Aurora", 4000, parcelas: 3, parcela: numero), Gabi)).ToArray();
        Estornar(parcelas[0]);
        Estornar(parcelas[1]);
        Assert.Contains(Assert.Single(Linhas(Consultar(Você, OrigemDaLista.Tudo))).Itens!, item => item.Sugestao);
        Assert.Empty(Consultar(Você).Bancos!);
        Assert.Equal(0, Consultar(Você).Revisao!.QuantidadeVisivel);
    }

    [Fact(DisplayName = "40 a compra ao meio de R$ 120,00 e outra de R$ 30,00 somam R$ 90,00, e o valor inteiro continua na resposta")]
    public void SomarSoAParte()
    {
        Dividir(Comprar("Dividida", 12000), 6000);
        Comprar("Inteira", 3000);
        var fatura = Consultar(Você);
        Assert.Equal([("Dividida", "120.00", "60.00"), ("Inteira", "30.00", "30.00")],
            Linhas(fatura).Select(item => (item.Descricao, item.Valor.Decimal, item.ParteDaPessoa?.Decimal)));
        var banco = Assert.Single(fatura.Bancos!);
        var cartao = Assert.Single(fatura.Cartoes);
        Assert.Equal(("90.00", "150.00"), (banco.TotalVisivel.Decimal, banco.Total!.Decimal));
        Assert.Equal(("90.00", "90.00"), (cartao.SubtotalVisivel!.Decimal, Assert.Single(cartao.Partes).TotalVisivel.Decimal));
        Assert.Equal("90.00", fatura.Revisao!.SubtotalVisivel.Decimal);
        Assert.All(Linhas(Consultar(Você, OrigemDaLista.Tudo)), item => Assert.Null(item.ParteDaPessoa));
    }

    [Fact(DisplayName = "40 o Pix dividido mostra a parte e guarda o valor inteiro")]
    public void MostrarParteDoPix()
    {
        Dividir(Pix("Presente", 5000, Você), 2000);
        var pix = Consultar(Você).PixEOutros!;
        var linha = Assert.Single(pix.Lancamentos);
        Assert.Equal(("50.00", "30.00", "30.00"), (linha.Valor.Decimal, linha.ParteDaPessoa!.Decimal, pix.TotalVisivel.Decimal));
    }

    [Fact(DisplayName = "40 a compra com estorno mostra a parte líquida, e o item sem parte da pessoa vem sem valor dela")]
    public void MostrarParteDaCompraAgrupada()
    {
        var parcela = Dividir(Comprar("Loja 1/2", 4000, parcelas: 2), 1000);
        Estornar(parcela);
        var outra = Comprar("Loja 2/2", 4000, parcelas: 2, parcela: 2);
        var linha = Assert.Single(Linhas(Consultar(Você)));
        Assert.Equal(("40.00", "40.00"), (linha.Valor.Decimal, linha.ParteDaPessoa!.Decimal));
        Assert.Contains(linha.Itens!, item => item.ParteDaPessoa?.Decimal == "30.00");
        Assert.Contains(linha.Itens!, item => item.ParteDaPessoa?.Decimal == "-30.00");

        Atribuir(outra, Gabi);
        linha = Assert.Single(Linhas(Consultar(Você)));
        Assert.Equal(("40.00", "0.00"), (linha.Valor.Decimal, linha.ParteDaPessoa!.Decimal));
        Assert.Null(linha.Itens!.Single(item => item.Id == outra.Id).ParteDaPessoa);
        Assert.Equal("0.00", Assert.Single(Consultar(Você).Bancos!).TotalVisivel.Decimal);
    }

    [Fact(DisplayName = "40 a compra oculta aparece com a parte da pessoa e não soma")]
    public void MostrarOcultaSemSomar()
    {
        Ocultar(Dividir(Comprar("Oculta", 12000), 6000));
        Atribuir(Ocultar(Comprar("Oculta da Gabi", 9000)), Gabi);
        Comprar("Inteira", 3000);
        var fatura = Consultar(Você);
        Assert.Equal([("Oculta", true, "60.00"), ("Inteira", false, "30.00")],
            Linhas(fatura).Select(item => (item.Descricao, item.OcultaDoTotal, item.ParteDaPessoa!.Decimal)));
        Assert.Equal("30.00", Assert.Single(fatura.Bancos!).TotalVisivel.Decimal);
        Assert.Equal((1, "60.00"), (fatura.Revisao!.Ocultos!.Quantidade, fatura.Revisao.Ocultos.Valor.Decimal));
    }

    [Theory(DisplayName = "41 a busca encontra a parte e o valor da compra inteira")]
    [InlineData("60", 1)]
    [InlineData("120", 1)]
    [InlineData("dividida", 1)]
    [InlineData("50", 0)]
    public void Buscar(string busca, int quantas)
    {
        Dividir(Comprar("Dividida", 12000), 6000);
        Atribuir(Comprar("Da Gabi", 5000), Gabi);
        Assert.Equal(quantas, Linhas(Consultar(Você, busca: busca)).Length);
    }

    [Fact(DisplayName = "41 vale junto com a categoria e os cartões, sem mudar o cartão preto, os totais e as contagens")]
    public void CombinarFiltros()
    {
        Dividir(Comprar("Dividida", 12000), 6000);
        Atribuir(Comprar("Da Gabi", 5000), Gabi);
        Comprar("Parcelada", 2000, "c6", parcelas: 3);
        var tudo = Consultar(Você, OrigemDaLista.Tudo);
        var filtrada = Consultar(Você);
        Assert.Equal((tudo.Total, tudo.TotalDaVisao, tudo.Revisao!.QuantidadeTotal), (filtrada.Total, filtrada.TotalDaVisao, filtrada.Revisao!.QuantidadeTotal));
        Assert.Equal(tudo.ResumoPessoal!.Total, filtrada.ResumoPessoal!.Total);
        Assert.Equal(tudo.Revisao.Categorias, filtrada.Revisao.Categorias);
        Assert.Equal(["Parcelada"], Nomes(Consultar(Você, categoria: CategoriaDaFatura.Parcelados)));
        Assert.Equal(["Parcelada"], Nomes(Consultar(Você, cartoes: ["item/c6/9012"])));
        Assert.Equal(0, Consultar(Você, categoria: CategoriaDaFatura.EstornosEEncargos).Revisao!.QuantidadeVisivel);
    }

    [Fact(DisplayName = "42 o lote aceita a compra dividida inteira e recusa a que não tem parte da pessoa")]
    public void PlanejarLote()
    {
        var dividida = Dividir(Comprar("Dividida", 12000), 6000);
        var daGabi = Atribuir(Comprar("Da Gabi", 5000), Gabi);
        var filtros = new FiltrosDoLote(Você.Id, null, null, null, OrigemDaLista.DaPessoa);
        var plano = SelecionarLancamentos.Planejar(new(new(Guid.Empty)), Ler(), Pedido(dividida, 0), completa: false, atualizando: false).Valor!;
        Assert.Equal(12000, Assert.Single(plano.Alvos).Centavos);
        Assert.Equal(ResultadoDaAtribuicao.Conflito, SelecionarLancamentos.Planejar(new(new(Guid.Empty)), Ler(), Pedido(daGabi, 1), completa: false, atualizando: false).Resultado);

        PedidoDePrevia Pedido(Ocorrencia item, int versao) =>
            new([new(item.Id, SelecionarLancamentos.Exibir(item, versao)!)], PedidoDePrevia.Atribuir, filtros, Gabi.Id);
    }

    [Fact(DisplayName = "43 a Geral recusa o filtro da pessoa, também no lote")]
    public void RecusarNaGeral()
    {
        Assert.Equal("origem", CriteriosDaRevisao.Recusar(null, OrigemDaLista.DaPessoa, null)?.Campo);
        Assert.Null(CriteriosDaRevisao.Recusar(null, OrigemDaLista.DaPessoa, Você.Id));
        Assert.Null(CriteriosDaRevisao.Recusar(null, OrigemDaLista.Cartoes, null));
    }

    private Ocorrencia Comprar(string descricao, long centavos, string cartao = "nubank", int? parcelas = null, int parcela = 1,
        Natureza natureza = Natureza.Compra)
    {
        var id = Guid.NewGuid();
        var item = new Ocorrencia(id, new("item", cartao, id.ToString(), null, Final(cartao), null, descricao, new(2026, 12, 10), centavos,
            natureza, Mes, null, parcelas is null ? null : parcela, parcelas, null, parcelas is null ? null : new DateOnly(2026, 12, 10)));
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

    /// <summary>Divide Você com Gabi. O valor informado é a parte da Gabi.</summary>
    private Ocorrencia Dividir(Ocorrencia item, long daGabi)
    {
        divisoes[item.Id] = new(Você.Id, Gabi.Id, item.Cobranca.Centavos - daGabi, daGabi);
        return item;
    }

    private Ocorrencia Pix(string descricao, long centavos, Responsavel pessoa)
    {
        var id = Guid.NewGuid();
        var item = new Ocorrencia(id, new("manual", "manual", id.ToString(), null, null, null, descricao, new(2026, 12, 20), centavos,
            Natureza.Compra, null, null, null, null, null, null), Manual: true) { ForaDoCartao = true };
        cobrancas.Add(item);
        return Atribuir(item, pessoa);
    }

    private static string Final(string cartao) => cartao switch { "nubank" => "5530", "inter" => "3456", _ => "9012" };
    private static LancamentoExibido[] Linhas(FaturaAberta fatura) => [.. fatura.Cartoes.SelectMany(cartao => cartao.Lancamentos)];
    private static string[] Nomes(FaturaAberta fatura) => [.. Linhas(fatura).Select(item => item.Descricao)];

    private FaturaAberta Consultar(Responsavel pessoa, string origem = OrigemDaLista.DaPessoa, string? busca = null,
        CategoriaDaFatura? categoria = null, string[]? cartoes = null) =>
        ConsultarFaturas.Projetar(Ler(), new(pessoa.Id, cartoes), new(busca, categoria, origem)).Fatura!;

    private LeituraPersistida Ler()
    {
        var ciclos = new[] { ("nubank", "Nubank", Você), ("c6", "C6", Você), ("inter", "Inter", Gabi) };
        var bancarios = ciclos.Select(cartao => new CicloBancario("item", cartao.Item1, cartao.Item2, Final(cartao.Item1), null, Mes, null)
            { UltimaLeituraUtil = Agora, UltimaLeituraConfirmada = Agora }).ToArray();
        return new(Agora, bancarios, cobrancas, [.. bancarios.Select(ciclo => new CoberturaBancaria("item", ciclo.Credito, ciclo.Banco, true, null))],
            true, Agora, [Gabi], atribuicoes, divisoes,
            bancarios.Zip(ciclos).ToDictionary(par => ChaveDoCartao.De(par.First), par => new VinculoDoCartao(par.Second.Item3.Id, 1)))
            { Hoje = new(2026, 12, 23) };
    }
}
