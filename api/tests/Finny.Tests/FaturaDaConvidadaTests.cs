using System.Text.Json;
using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>
/// Spec 09 · S2. A Gabi tem o Itaú, Você tem o Nubank e a Mãe tem o Inter. Os casos levam o número do critério.
/// </summary>
public sealed class FaturaDaConvidadaTests
{
    private const string Dezembro = "2027-01", Novembro = "2026-12";
    private static readonly DateTimeOffset Agora = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);
    private static readonly Responsavel Gabi = new(Guid.Parse("a0000000-0000-0000-0000-000000000001"), "Gabi");
    private static readonly Responsavel Mãe = new(Guid.Parse("a0000000-0000-0000-0000-000000000002"), "Mãe");
    private static readonly Responsavel Você = Responsavel.Voce;
    private static readonly Dictionary<string, (string Banco, string Final)> Cartoes = new()
        { ["itau"] = ("Itaú", "1234"), ["nubank"] = ("Nubank", "5530"), ["inter"] = ("Inter", "3456") };
    private readonly Dictionary<string, Responsavel> donos = new() { ["itau"] = Gabi, ["nubank"] = Você, ["inter"] = Mãe };
    private readonly List<Ocorrencia> cobrancas = [];
    private readonly Dictionary<Guid, Atribuicao> atribuicoes = [];
    private readonly Dictionary<Guid, Divisao> divisoes = [];
    private readonly HashSet<(string Cartao, string Mes)> semCiclo = [];

    [Fact(DisplayName = "9 sem aba no pedido, vem a da pessoa, sem a Geral nem as outras abas")]
    public void AbrirAPropriaAba()
    {
        Comprar("Padaria", 3000, "itau", Gabi);
        var fatura = Ver();
        Assert.Equal((Gabi.Id, "30.00"), (fatura.AbaAtiva, fatura.Total!.Decimal));
        Assert.Equal(["Gabi"], fatura.Abas!.Select(aba => aba.Nome));
    }

    [Fact(DisplayName = "9 17 com duas pessoas liberadas, vêm as duas abas e abre a primeira")]
    public void AbrirDuasAbas()
    {
        Comprar("Padaria", 3000, "itau", Gabi);
        var fatura = Ver(alcancados: [Você, Gabi]);
        Assert.Equal(["Lucas", "Gabi"], fatura.Abas!.Select(aba => aba.Nome));
        Assert.Equal(Você.Id, fatura.AbaAtiva);
        Assert.Equal("30.00", Ver(Gabi, [Você, Gabi]).Total!.Decimal);
        Assert.Equal(ResultadoDoRecorte.AbaIndisponivel, Consultar(new(Mãe.Id), [Você, Gabi]).Resultado);
    }

    [Fact(DisplayName = "10 17 os cartões da pessoa vêm inteiros, com Lucas e Gabi em todos os nomes")]
    public void MostrarAFaturaInteira()
    {
        Comprar("Padaria", 3000, "itau", Gabi);
        Comprar("Livraria", 2000, "itau", Você);
        Dividir(Comprar("Restaurante", 10000, "itau", Você), Você, 4000, Gabi);
        var fatura = Ver();
        var cartao = Assert.Single(fatura.Cartoes);
        Assert.Equal(("150.00", "Gabi"), (fatura.Total!.Decimal, cartao.Dono));
        Assert.Equal([("Livraria", "Lucas"), ("Padaria", "Gabi"), ("Restaurante", "Lucas e Gabi")],
            cartao.Lancamentos.Select(item => (item.Descricao, item.Responsavel!)).Order());
        Assert.Equal(["Lucas", "Gabi"], cartao.Lancamentos.Single(item => item.Divisao is not null).Divisao!.Partes.Select(parte => parte.Nome));
        Assert.Equal([("Gabi", "90.00"), ("Lucas", "60.00")],
            fatura.ResumoPessoal!.Distribuicao.Select(item => (item.Nome, item.Valor.Decimal)));
        Assert.DoesNotContain("\"Você", Texto(fatura));
    }

    [Fact(DisplayName = "11 no cartão de outra pessoa, vem só a parte dela com o valor da compra")]
    public void MostrarAParte()
    {
        Dividir(Comprar("Mercado", 12000, "nubank", Você), Você, 7000, Gabi);
        Comprar("Segredo de Lucas", 77700, "nubank", Você);
        var fatura = Ver();
        var parte = Assert.Single(fatura.OutrosCartoes!.Lancamentos);
        Assert.Equal(("Mercado", "50.00", "120.00", "Lucas e Gabi"),
            (parte.Descricao, parte.Valor.Decimal, parte.ValorDaCompra!.Decimal, parte.Responsavel));
        Assert.DoesNotContain("Segredo", Texto(fatura));
    }

    [Fact(DisplayName = "12 14 vêm os limites dela, e nada dos cartões, valores, limites, Pix e falhas de outras pessoas")]
    public void NaoEntregarOQueEDeOutros()
    {
        Comprar("Padaria", 3000, "itau", Gabi);
        Comprar("Segredo de Lucas", 77700, "nubank", Você);
        Comprar("Segredo da Mãe", 88800, "inter", Mãe);
        Pix("Pix secreto", 99900, Mãe);
        var fatura = Ver();
        var texto = Texto(fatura);
        Assert.All(new[] { "egredo", "secreto", "777", "888", "999", "Nubank", "Inter", "5530", "3456", "Falha do Inter", "54321" },
            segredo => Assert.DoesNotContain(segredo, texto));
        Assert.Equal("100.00", fatura.ResumoPessoal!.Gastos.Single(item => item.Nome == "Compras do mês").Limite!.Valor.Decimal);
        Assert.Null(fatura.PixEOutros);
        Assert.Null(fatura.TotaisPorResponsavel);

        // A prova de que os segredos existem na leitura: a ADM vê todos na Geral.
        var geral = Texto(ConsultarFaturas.Projetar(Ler(), RecorteDaFatura.Geral, CriteriosDaRevisao.Nenhum).Fatura!);
        Assert.All(new[] { "Segredo de Lucas", "Segredo da Mãe", "Pix secreto", "Falha do Inter" }, segredo => Assert.Contains(segredo, geral));

        Pix("Presente", 5000, Gabi);
        Assert.Equal(["Presente"], Ver().PixEOutros!.Lancamentos.Select(item => item.Descricao));
        Assert.DoesNotContain("999", Texto(Ver()));
    }

    [Fact(DisplayName = "14 a busca e a origem também ficam no alcance")]
    public void BuscarNoAlcance()
    {
        Comprar("Mercado da Gabi", 3000, "itau", Gabi);
        Comprar("Mercado de Lucas", 77700, "nubank", Você);
        var fatura = Consultar(new(), criterios: new("mercado", null)).Fatura!;
        Assert.Equal((1, 1), (fatura.Revisao!.QuantidadeTotal, fatura.Revisao.QuantidadeVisivel));
        Assert.Single(Consultar(new(), criterios: new(null, null, OrigemDaLista.DaPessoa)).Fatura!.Cartoes);
    }

    [Fact(DisplayName = "14 a aba ou o cartão de outra pessoa dá o mesmo resultado do que não existe")]
    public void RecusarOQueEDeOutros()
    {
        Comprar("Padaria", 3000, "itau", Gabi);
        foreach (var aba in new[] { Você.Id, Mãe.Id, Guid.NewGuid() })
            Assert.Equal(new(ResultadoDoRecorte.AbaIndisponivel), Consultar(new(aba)));
        foreach (string[] cartoes in new[] { ["item/nubank/5530"], ["item/itau/1234", "item/nubank/5530"], new[] { "nao/existe/0000" } })
            Assert.Equal(new(ResultadoDoRecorte.AbaIndisponivel), Consultar(new(Cartoes: cartoes)));
        Assert.Equal(ResultadoDoRecorte.Encontrado, Consultar(new(Cartoes: ["item/itau/1234"])).Resultado);
        semCiclo.Add(("itau", Novembro));
        Assert.Equal(new(ResultadoDoRecorte.AbaIndisponivel), Consultar(new(Cartoes: ["item/nubank/5530"], Mes: Novembro)));
    }

    [Fact(DisplayName = "13 no mês sem cartão dela, vêm o mês com as setas e a aba, sem valores")]
    public void AvisarMesSemCartao()
    {
        semCiclo.Add(("itau", Novembro));
        Comprar("Segredo de Lucas", 77700, "nubank", Você, Novembro);
        var fatura = Ver(mes: Novembro);
        Assert.Equal((FaturaDaConvidada.SemCartoesNoMes, "Novembro", "dezembro"), (fatura.Situacao, fatura.Mes!.Nome, fatura.Mes.Proximo!.Nome));
        Assert.Equal((Gabi.Id, "Gabi"), (fatura.AbaAtiva, Assert.Single(fatura.Abas!).Nome));
        Assert.Null(fatura.Total);
        Assert.Empty(fatura.Cartoes);
        Assert.DoesNotContain("777", Texto(fatura));
        Assert.Equal(ResultadoDoRecorte.MesIndisponivel, Consultar(new(Mes: "2020-01")).Resultado);
    }

    [Fact(DisplayName = "13 sem nenhum cartão, e antes da primeira leitura, a resposta é a mesma")]
    public void AvisarSemCartoes()
    {
        donos["itau"] = Você;
        Assert.Equal((FaturaDaConvidada.SemCartoesNoMes, "Dezembro"), (Ver().Situacao, Ver().Mes!.Nome));
        var antes = FaturaDaConvidada.Projetar(null, [Gabi], new(), CriteriosDaRevisao.Nenhum).Fatura!;
        Assert.Equal((FaturaDaConvidada.SemCartoesNoMes, null), (antes.Situacao, antes.Mes));
    }

    [Fact(DisplayName = "16 o acesso acompanha o vínculo do cartão, também nos meses anteriores")]
    public void AcompanharOVinculo()
    {
        Comprar("Em novembro", 1000, "nubank", Você, Novembro);
        Comprar("Em dezembro", 2000, "nubank", Você);
        Assert.DoesNotContain("Nubank", Texto(Ver(mes: Novembro)));
        donos["nubank"] = Gabi;
        donos["itau"] = Você;
        Assert.Equal(["Nubank"], Ver(mes: Novembro).Bancos!.Select(banco => banco.Nome));
        Assert.Equal("20.00", Ver().Total!.Decimal);
    }

    private FaturaAberta Ver(Responsavel? aba = null, Responsavel[]? alcancados = null, string? mes = null)
    {
        var consulta = Consultar(new(aba?.Id, Mes: mes), alcancados);
        Assert.Equal(ResultadoDoRecorte.Encontrado, consulta.Resultado);
        return consulta.Fatura!;
    }

    private ConsultaDoRecorte Consultar(RecorteDaFatura recorte, Responsavel[]? alcancados = null, CriteriosDaRevisao? criterios = null) =>
        FaturaDaConvidada.Projetar(Ler(), alcancados ?? [Gabi], recorte, criterios ?? CriteriosDaRevisao.Nenhum);

    /// <summary>A resposta inteira, como o navegador a recebe, com os acentos legíveis e sem os identificadores.</summary>
    private static string Texto(FaturaAberta fatura) => System.Text.RegularExpressions.Regex.Replace(JsonSerializer.Serialize(fatura,
        new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), "[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}", "id");

    private Ocorrencia Comprar(string descricao, long centavos, string cartao, Responsavel pessoa, string mes = Dezembro)
    {
        var id = Guid.NewGuid();
        var item = new Ocorrencia(id, new("item", cartao, id.ToString(), null, Cartoes[cartao].Final, null, descricao,
            mes == Dezembro ? new(2026, 12, 10) : new(2026, 11, 10), centavos, Natureza.Compra, mes, null, null, null, null));
        cobrancas.Add(item);
        atribuicoes[id] = new(pessoa.Id, 1);
        return item;
    }

    private void Dividir(Ocorrencia item, Responsavel primeira, long daPrimeira, Responsavel segunda) =>
        divisoes[item.Id] = new(primeira.Id, segunda.Id, daPrimeira, item.Cobranca.Centavos - daPrimeira);

    private void Pix(string descricao, long centavos, Responsavel pessoa)
    {
        var id = Guid.NewGuid();
        cobrancas.Add(new(id, new("manual", "manual", id.ToString(), null, null, null, descricao, new(2026, 12, 20), centavos,
            Natureza.Compra, null, null, null, null, null), Manual: true) { ForaDoCartao = true });
        atribuicoes[id] = new(pessoa.Id, 1);
    }

    /// <summary>Os três cartões em novembro e dezembro, com novembro fechado. A última leitura do Inter falhou.</summary>
    private LeituraPersistida Ler()
    {
        var ciclos = Cartoes.SelectMany(cartao => new[] { Novembro, Dezembro }.Where(mes => !semCiclo.Contains((cartao.Key, mes))).Select(mes =>
            new CicloBancario("item", cartao.Key, cartao.Value.Banco, cartao.Value.Final, null, mes, null, Aberto: mes == Dezembro)
                { UltimaLeituraUtil = Agora, UltimaLeituraConfirmada = Agora })).ToArray();
        return new(Agora, ciclos, cobrancas, [.. Cartoes.Select(cartao => new CoberturaBancaria("item", cartao.Key, cartao.Value.Banco,
                cartao.Key != "inter", cartao.Key == "inter" ? "Falha do Inter" : null))],
            true, Agora, [Gabi, Mãe], atribuicoes, divisoes,
            ciclos.DistinctBy(ChaveDoCartao.De).ToDictionary(ChaveDoCartao.De, ciclo => new VinculoDoCartao(donos[ciclo.Credito].Id, 1)))
            {
                Hoje = new(2026, 12, 23),
                Limites = new Dictionary<Guid, LimitesDoResponsavel> { [Gabi.Id] = new(null, 10000, 1), [Mãe.Id] = new(null, 5432100, 1) },
            };
    }
}
