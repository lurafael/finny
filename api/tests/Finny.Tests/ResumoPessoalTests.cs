using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>A aba de Gabi, com dois cartões dela: Inter e Itaú.</summary>
public sealed class ResumoPessoalTests
{
    private const string Mes = "2026-12";
    private static readonly DateTimeOffset Agora = new(2026, 12, 21, 17, 2, 0, TimeSpan.Zero);
    private static readonly Responsavel Gabi = Pessoa(1, "Gabi");
    private static readonly Responsavel Adilson = Pessoa(2, "Adilson");
    private static readonly Responsavel Ana = Pessoa(3, "Ana");
    private static readonly Responsavel João = Pessoa(4, "João");
    private static readonly Responsavel Mãe = Pessoa(5, "Mãe");
    private readonly List<Ocorrencia> cobrancas = [];
    private readonly Dictionary<Guid, Atribuicao> atribuicoes = [];
    private readonly Dictionary<Guid, Divisao> divisoes = [];
    private bool itauFalhou;

    [Fact(DisplayName = "RESP-20 a pessoa da aba vem primeiro, e as demais por valor, com empate na ordem de Totais")]
    public async Task OrdenarPessoas()
    {
        Comprar(Gabi, 1000);
        Comprar(Mãe, 5000);
        Comprar(Ana, 5000);
        Comprar(Responsavel.Voce, 9000);
        var resumo = await Resumir();
        Assert.Equal([("Gabi", "10.00"), ("Você", "90.00"), ("Ana", "50.00"), ("Mãe", "50.00")], Pessoas(resumo.Distribuicao));
        Assert.Null(resumo.Restante);
    }

    [Fact(DisplayName = "RESP-20 sem saldo, a pessoa da aba não aparece na distribuição")]
    public async Task OmitirPessoaDaAbaSemSaldo()
    {
        Comprar(Mãe, 2000);
        Comprar(Ana, 3000);
        Assert.Equal([("Ana", "30.00"), ("Mãe", "20.00")], Pessoas((await Resumir()).Distribuicao));
    }

    [Fact(DisplayName = "RESP-21 uma pessoa só, ou outra com saldo zero, não mostra distribuição")]
    public async Task OmitirDistribuicao()
    {
        Assert.Empty((await Resumir()).Distribuicao);
        Comprar(Gabi, 3000);
        Assert.Empty((await Resumir()).Distribuicao);
        // A parcela da Mãe e o estorno dela se anulam.
        var parcela = Comprar(Mãe, 5000, parcelas: 2);
        cobrancas.Add(new(Guid.NewGuid(), parcela.Cobranca with { Referencia = "credito", Centavos = -5000, Natureza = Natureza.Estorno }));
        Assert.Empty((await Resumir()).Distribuicao);
        Comprar(Ana, 100);
        Assert.Equal(["Gabi", "Ana"], (await Resumir()).Distribuicao.Select(item => item.Nome));
    }

    [Fact(DisplayName = "RESP-22 com seis pessoas, três ficam à vista e Mais 3 soma R$ 133,70")]
    public async Task ReunirRestante()
    {
        Comprar(Gabi, 92847);
        Comprar(Adilson, 18000);
        Comprar(João, 6450);
        Comprar(Mãe, 4870);
        Comprar(Ana, 4500);
        Assert.Equal(("Mais 2", "93.70"), Restante(await Resumir()));
        Comprar(Responsavel.Voce, 4000);
        var resumo = await Resumir();
        Assert.Equal(["Gabi", "Adilson", "João"], resumo.Distribuicao.Select(item => item.Nome));
        Assert.Equal(("Mais 3", "133.70"), Restante(resumo));
        Assert.Equal([("Mãe", "48.70"), ("Ana", "45.00"), ("Você", "40.00")], Pessoas(resumo.Restante!.Pessoas));
    }

    [Fact(DisplayName = "RESP-23 a parcela de R$ 100,00 com R$ 40,00 de Gabi soma R$ 40,00 só com o cartão marcado")]
    public async Task SomarParteDaPessoa()
    {
        var parcela = Comprar(Responsavel.Voce, 10000, "itau", parcelas: 3);
        divisoes[parcela.Id] = new(Responsavel.Voce.Id, Gabi.Id, 6000, 4000);
        Comprar(Gabi, 3000);
        Assert.Equal([("Parcelados e recorrentes", "40.00"), ("Compras do mês", "30.00")], Gastos(await Resumir()));
        Assert.Equal([("Parcelados e recorrentes", "0.00"), ("Compras do mês", "30.00")], Gastos(await Resumir("inter")));
    }

    [Fact(DisplayName = "RESP-23 a busca e a categoria da lista preservam a faixa e a distribuição")]
    public async Task IgnorarFiltrosDaLista()
    {
        Comprar(Gabi, 3000);
        Comprar(Mãe, 2000, parcelas: 2);
        var fatura = await Consultar(new("nada parecido", CategoriaDaFatura.Parcelados));
        Assert.Empty(fatura.Cartoes);
        Assert.Equal([("Parcelados e recorrentes", "0.00"), ("Compras do mês", "30.00")], Gastos(fatura.ResumoPessoal!));
        Assert.Equal(["Gabi", "Mãe"], fatura.ResumoPessoal!.Distribuicao.Select(item => item.Nome));
    }

    [Fact(DisplayName = "RESP-23 com leitura parcial, a categoria sem lançamento da pessoa fica sem valor")]
    public async Task NaoAfirmarZeroParcial()
    {
        itauFalhou = true;
        Comprar(Gabi, 3000);
        Comprar(Mãe, 2000, parcelas: 2);
        var fatura = await Consultar(CriteriosDaRevisao.Nenhum);
        Assert.Equal("parcial", fatura.Situacao);
        Assert.Equal([("Parcelados e recorrentes", null), ("Compras do mês", "30.00")], Gastos(fatura.ResumoPessoal!));
        Assert.Equal([("Parcelados e recorrentes", null), ("Compras do mês", null)], Gastos(await Resumir("itau")));
        Assert.Equal([("Parcelados e recorrentes", "0.00"), ("Compras do mês", "30.00")], Gastos(await Resumir("inter")));
    }

    [Fact(DisplayName = "RESP-20 a Geral não recebe o resumo pessoal")]
    public async Task ManterGeral()
    {
        Comprar(Gabi, 3000);
        var geral = await new ConsultarFaturas(new Leituras(Ler())).ExecutarAsync(new(Guid.NewGuid()), default);
        Assert.Null(geral.ResumoPessoal);
        Assert.NotEmpty(geral.TotaisPorResponsavel!);
    }

    private static Responsavel Pessoa(int numero, string nome) => new(Guid.Parse($"a0000000-0000-0000-0000-00000000000{numero}"), nome);

    private Ocorrencia Comprar(Responsavel responsavel, long centavos, string cartao = "inter", int? parcelas = null)
    {
        var id = Guid.NewGuid();
        var item = new Ocorrencia(id, new("item", cartao, id.ToString(), null, Final(cartao), null, "Compra " + cobrancas.Count, new(2026, 12, 10), centavos,
            Natureza.Compra, Mes, null, parcelas is null ? null : 1, parcelas, null, parcelas is null ? null : new DateOnly(2026, 12, 10)));
        cobrancas.Add(item);
        atribuicoes[id] = new(responsavel.Id, 1);
        return item;
    }

    private static string Final(string cartao) => cartao == "inter" ? "3456" : "1234";

    private async Task<ResumoPessoal> Resumir(params string[] cartoes) =>
        (await Consultar(CriteriosDaRevisao.Nenhum, cartoes)).ResumoPessoal!;

    private async Task<FaturaAberta> Consultar(CriteriosDaRevisao criterios, params string[] cartoes) =>
        (await new ConsultarFaturas(new Leituras(Ler())).ExecutarAsync(new(Guid.NewGuid()),
            new(Gabi.Id, cartoes.Length == 0 ? null : [.. cartoes.Select(cartao => $"item/{cartao}/{Final(cartao)}")]), criterios, default)).Fatura!;

    private LeituraPersistida Ler()
    {
        CicloBancario[] ciclos = [Ciclo("inter", "Inter", true), Ciclo("itau", "Itaú", !itauFalhou)];
        return new(Agora, ciclos, cobrancas, [new("item", "inter", "Inter", true, null), new("item", "itau", "Itaú", !itauFalhou, null)],
            true, Agora, [Gabi, Adilson, Ana, João, Mãe], atribuicoes, divisoes,
            ciclos.ToDictionary(ChaveDoCartao.De, _ => new VinculoDoCartao(Gabi.Id, 1)));
    }

    private static CicloBancario Ciclo(string cartao, string banco, bool lido) => new("item", cartao, banco, Final(cartao), null, Mes, null)
        { UltimaLeituraUtil = lido ? Agora : null, UltimaLeituraConfirmada = lido ? Agora : null };

    private static (string, string)[] Pessoas(IEnumerable<ParteExibida> pessoas) => [.. pessoas.Select(item => (item.Nome, item.Valor.Decimal))];
    private static (string, string?)[] Gastos(ResumoPessoal resumo) => [.. resumo.Gastos.Select(item => (item.Nome, item.Valor?.Decimal))];
    private static (string, string) Restante(ResumoPessoal resumo) => ($"Mais {resumo.Restante!.Quantidade}", resumo.Restante.Valor.Decimal);

    private sealed class Leituras(LeituraPersistida leitura) : ILeiturasFatura
    {
        public Task<LeituraPersistida?> ConsultarAsync(ContaId conta, CancellationToken cancelamento) => Task.FromResult<LeituraPersistida?>(leitura);
        public Task GravarAsync(ContaId conta, LeituraBancaria nova, DateTimeOffset instante, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<ResultadoDaAtribuicao> ConfirmarEstornoAsync(QuemEdita quem, Guid sugestao, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<ResultadoDaAtribuicao> ResponderVencimentoAsync(QuemEdita quem, Guid compra, EscolhaDoVencimento escolha, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<ResultadoDaAtribuicao> DesfazerEstornoAsync(QuemEdita quem, Guid ajuste, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<GravacaoDaAtribuicao> AtribuirAsync(QuemEdita quem, Guid lancamento, EscolhaDeResponsavel escolha, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<GravacaoDaDivisao> DividirAsync(QuemEdita quem, Guid lancamento, EscolhaDeDivisao escolha, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<GravacaoDaDivisao> DesfazerDivisaoAsync(QuemEdita quem, Guid lancamento, DesfazimentoDaDivisao pedido, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<RespostaDeParcelas<GravacaoDeParcelas>> EditarParcelasAsync(QuemEdita quem, Guid ancora, PedidoDeParcelas pedido, bool atualizacaoEmAndamento, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<GravacaoDoGasto> CadastrarGastoAsync(QuemEdita quem, CadastroDeGasto gasto, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task GravarRepeticoesAsync(ContaId conta, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<ResultadoDaAtribuicao> DesfazerAlcanceAsync(QuemEdita quem, Guid gasto, int versao, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<ResultadoDaAtribuicao> RemoverGastoAsync(QuemEdita quem, Guid gasto, string? alcance, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<ResultadoDaAtribuicao> RestaurarGastoAsync(QuemEdita quem, Guid gasto, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<GravacaoDoTipo> ClassificarAsync(QuemEdita quem, Guid lancamento, EscolhaDeTipo escolha, CancellationToken cancelamento) => throw new NotSupportedException();
        public Task<RespostaDeParcelas<GravacaoDeParcelas>> DesfazerParcelasAsync(QuemEdita quem, Guid operacao, bool atualizacaoEmAndamento, CancellationToken cancelamento) => throw new NotSupportedException();
    }
}
