using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>
/// A S3 da Spec 08 na aba da Mãe, na tela de dezembro, que vence em janeiro. Ela tem o Itaú e o C6, e Você tem o Nubank.
/// </summary>
public sealed class UltimasParcelasTests
{
    private const string Dezembro = "2027-01", Janeiro = "2027-02", Fevereiro = "2027-03";
    private static readonly DateTimeOffset Agora = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);
    private static readonly Responsavel Mãe = new(Guid.Parse("a0000000-0000-0000-0000-000000000002"), "Mãe");
    private static readonly Responsavel Você = Responsavel.Voce;
    private static readonly Dictionary<string, (string Banco, string Final, Responsavel Dono)> Cartoes = new()
        { ["itau"] = ("Itaú", "1234", Mãe), ["c6"] = ("C6", "9012", Mãe), ["nubank"] = ("Nubank", "5530", Você) };
    private readonly List<Ocorrencia> cobrancas = [];
    private readonly Dictionary<Guid, Atribuicao> atribuicoes = [];
    private readonly Dictionary<Guid, Divisao> divisoes = [];
    private readonly HashSet<string> fechados = [];

    [Fact(DisplayName = "21 22 cada mês diz o que termina nele, da maior para a menor, e quanto a fatura seguinte alivia")]
    public void SepararPorMes()
    {
        Terminar("Fone 03/03", 5000);
        Terminar("Curso 3/3", 15000);
        Terminar("Mesa", 12000, mes: Janeiro);
        Assert.Equal(["dezembro > janeiro 200.00: Curso 150.00, Fone 50.00", "janeiro > fevereiro 120.00: Mesa 120.00"], Grupos());
    }

    [Fact(DisplayName = "21 só entra o mês que tem alguma, e sem nenhuma nos dois a linha não existe")]
    public void OmitirMesVazio()
    {
        Terminar("Ainda não termina", 9000, parcela: 2);
        Terminar("À vista como 1/1", 9000, parcela: 1, total: 1);
        Terminar("Longe", 9000, mes: Fevereiro);
        Assert.Null(Consultar().UltimasParcelas);
        Terminar("Mesa", 12000, mes: Janeiro);
        Assert.Equal(["janeiro > fevereiro 120.00: Mesa 120.00"], Grupos());
    }

    [Fact(DisplayName = "21 na tela de janeiro, os meses avançam juntos")]
    public void AcompanharMesDaTela()
    {
        Terminar("Curso", 15000);
        Terminar("Mesa", 12000, mes: Janeiro);
        Terminar("Tênis", 3000, mes: Fevereiro);
        Assert.Equal(["janeiro > fevereiro 120.00: Mesa 120.00", "fevereiro > março 30.00: Tênis 30.00"], Grupos(mes: Janeiro));
    }

    [Fact(DisplayName = "23 vale só a parte da pessoa, nos cartões dela e nos de outras pessoas")]
    public void ContarSoAParte()
    {
        Dividir(Terminar("Dividida", 10000), 5000);
        Dividir(Terminar("No Nubank", 8000, "nubank"), 3000);
        Terminar("Só de Você", 7000, dono: Você);
        Assert.Equal(["dezembro > janeiro 80.00: Dividida 50.00, No Nubank 30.00"], Grupos());
        Assert.Equal(["dezembro > janeiro 170.00: Só de Você 70.00, Dividida 50.00, No Nubank 50.00"], Grupos(Você));
    }

    [Fact(DisplayName = "23 o estorno da parcela é descontado na proporção da divisão, e a toda estornada fica fora")]
    public void DescontarEstorno()
    {
        Estornar(Terminar("Toda estornada", 9000));
        Estornar(Dividir(Terminar("Dividida e estornada", 6000), 3000));
        Assert.Null(Consultar().UltimasParcelas);
        Atribuir(Estornar(Terminar("Estorno parcial", 10000), 4000), Mãe);
        Assert.Equal(["dezembro > janeiro 60.00: Estorno parcial 60.00"], Grupos());
    }

    [Fact(DisplayName = "23 o estorno de outra parcela da mesma compra não muda a última")]
    public void IgnorarEstornoDeOutraParcela()
    {
        var ultima = Terminar("Curso", 9000);
        Estornar(ultima with { Cobranca = ultima.Cobranca with { Parcela = 2 } });
        Assert.Equal(["dezembro > janeiro 90.00: Curso 90.00"], Grupos());
    }

    [Fact(DisplayName = "23 com duas compras iguais, um estorno tira só uma, e sem estorno cada uma tem a linha dela")]
    public void SepararComprasIguais()
    {
        var primeira = Terminar("Curso", 9000);
        Terminar("Curso", 9000);
        Assert.Equal(["dezembro > janeiro 180.00: Curso 90.00, Curso 90.00"], Grupos());
        Atribuir(Estornar(primeira), Mãe);
        Assert.Equal(["dezembro > janeiro 90.00: Curso 90.00"], Grupos());
    }

    [Fact(DisplayName = "23 a parcela oculta fica fora, mesmo com o estorno dela à mostra")]
    public void OmitirOculta()
    {
        Terminar("Oculta", 9000, oculta: true);
        Estornar(Terminar("Oculta com estorno", 5000, oculta: true));
        Assert.Null(Consultar().UltimasParcelas);
    }

    [Fact(DisplayName = "24 a parcela calculada conta como a do banco, e nenhum total muda")]
    public void ContarCalculada()
    {
        Terminar("À vista", 1000, parcela: 1, total: 1);
        var antes = Consultar();
        Terminar("Calculada", 12000, mes: Janeiro, calculada: true);
        var depois = Consultar();
        Assert.Equal(["janeiro > fevereiro 120.00: Calculada 120.00"], Grupos());
        Assert.Equal((antes.Total, antes.ResumoPessoal!.Total), (depois.Total, depois.ResumoPessoal!.Total));
    }

    [Fact(DisplayName = "25 com só alguns cartões marcados, valem só eles nos dois meses, e a busca e a categoria não mudam a linha")]
    public void SeguirFiltroDeCartoes()
    {
        Terminar("No Itaú", 1000);
        Terminar("No C6", 2000, "c6");
        Terminar("No C6 em janeiro", 4000, "c6", Janeiro);
        Terminar("No Itaú em janeiro", 3000, mes: Janeiro);
        Dividir(Terminar("No Nubank", 8000, "nubank"), 4000);
        Assert.Equal(["dezembro > janeiro 20.00: No C6 20.00", "janeiro > fevereiro 40.00: No C6 em janeiro 40.00"], Grupos(cartoes: ["item/c6/9012"]));
        Assert.Equal(Grupos(), Grupos(cartoes: ["item/c6/9012", "item/itau/1234"]));
        Assert.Equal(Grupos(), Grupos(criterios: new("nada", CategoriaDaFatura.ComprasDoMes)));
    }

    [Fact(DisplayName = "26 a linha continua enquanto algum banco está aberto, some com todos fechados e não existe na Geral")]
    public void EsconderComTudoFechado()
    {
        Terminar("Curso", 9000);
        fechados.UnionWith(["itau", "c6"]);
        Assert.Equal(["dezembro > janeiro 90.00: Curso 90.00"], Grupos());
        Assert.Null(Projetar(RecorteDaFatura.Geral).UltimasParcelas);
        fechados.Add("nubank");
        Assert.Null(Consultar(mes: Dezembro).UltimasParcelas);
    }

    [Theory(DisplayName = "22 o nome aparece sem o número da parcela")]
    [InlineData("Curso online 03/03", "Curso online")]
    [InlineData("RAF03/03", "RAF")]
    [InlineData("Loja 24/7", "Loja")]
    [InlineData("Posto 33", "Posto 33")]
    [InlineData("3/3", "3/3")]
    public void TirarNumero(string descricao, string nome)
    {
        Terminar(descricao, 9000);
        Assert.Equal(nome, Consultar().UltimasParcelas!.Single().Compras.Single().Descricao);
    }

    /// <summary>Por padrão, a última parcela de uma compra em 3 vezes no Itaú, em dezembro, do dono do cartão.</summary>
    private Ocorrencia Terminar(string descricao, long centavos, string cartao = "itau", string mes = Dezembro,
        int parcela = 3, int total = 3, Responsavel? dono = null, bool oculta = false, bool calculada = false)
    {
        var id = Guid.NewGuid();
        var item = new Ocorrencia(id, new("item", cartao, id.ToString(), null, Cartoes[cartao].Final, null, descricao, new(2026, 12, 10), centavos,
            Natureza.Compra, mes, null, parcela, total, null, new DateOnly(2026, 10, 10))) { OcultaDoTotal = oculta, Calculada = calculada };
        cobrancas.Add(item);
        return Atribuir(item, dono ?? Cartoes[cartao].Dono);
    }

    private Ocorrencia Estornar(Ocorrencia parcela, long? centavos = null)
    {
        var estorno = new Ocorrencia(Guid.NewGuid(), parcela.Cobranca with
            { Referencia = "credito-" + parcela.Id, Centavos = -(centavos ?? parcela.Cobranca.Centavos), Natureza = Natureza.Estorno });
        cobrancas.Add(estorno);
        return estorno;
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

    private string[] Grupos(Responsavel? pessoa = null, string? mes = null, string[]? cartoes = null, CriteriosDaRevisao? criterios = null) =>
        [.. Consultar(pessoa, mes, cartoes, criterios).UltimasParcelas!.Select(grupo => $"{grupo.TerminamEm} > {grupo.Alivia} {grupo.Total.Decimal}: " +
            string.Join(", ", grupo.Compras.Select(compra => $"{compra.Descricao} {compra.Valor.Decimal}")))];

    private FaturaAberta Consultar(Responsavel? pessoa = null, string? mes = null, string[]? cartoes = null, CriteriosDaRevisao? criterios = null) =>
        Projetar(new((pessoa ?? Mãe).Id, cartoes, mes), criterios);

    private FaturaAberta Projetar(RecorteDaFatura recorte, CriteriosDaRevisao? criterios = null) =>
        ConsultarFaturas.Projetar(Ler(), recorte, criterios ?? CriteriosDaRevisao.Nenhum).Fatura!;

    private LeituraPersistida Ler()
    {
        CicloBancario[] ciclos = [.. new[] { Dezembro, Janeiro, Fevereiro }.SelectMany(mes => Cartoes.Select(cartao => new CicloBancario(
            "item", cartao.Key, cartao.Value.Banco, cartao.Value.Final, null, mes, null, Aberto: mes != Dezembro || !fechados.Contains(cartao.Key))
            { UltimaLeituraUtil = Agora, UltimaLeituraConfirmada = Agora }))];
        return new(Agora, ciclos, cobrancas, [.. Cartoes.Select(cartao => new CoberturaBancaria("item", cartao.Key, cartao.Value.Banco, true, null))],
            true, Agora, [Mãe], atribuicoes, divisoes,
            ciclos.DistinctBy(ChaveDoCartao.De).ToDictionary(ChaveDoCartao.De, ciclo => new VinculoDoCartao(Cartoes[ciclo.Credito].Dono.Id, 1)))
            { Hoje = new(2026, 12, 23) };
    }
}
