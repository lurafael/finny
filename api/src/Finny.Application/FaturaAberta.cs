using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Finny.Domain;

namespace Finny.Application;

public interface IOrigemCobrancas
{
    Task<LeituraBancaria> LerAsync(CancellationToken cancelamento);
}

public interface ILeiturasFatura
{
    Task<LeituraPersistida?> ConsultarAsync(ContaId conta, CancellationToken cancelamento);
    Task GravarAsync(ContaId conta, LeituraBancaria leitura, DateTimeOffset instante, CancellationToken cancelamento);
    Task<bool> ConfirmarEstornoAsync(ContaId conta, Guid sugestao, CancellationToken cancelamento);
    Task<ResultadoDaAtribuicao> ResponderVencimentoAsync(
        ContaId conta, Guid compra, EscolhaDoVencimento escolha, CancellationToken cancelamento);
    Task<bool> DesfazerEstornoAsync(ContaId conta, Guid ajuste, CancellationToken cancelamento);
    Task<ResultadoDaAtribuicao> AtribuirAsync(
        ContaId conta, Guid lancamento, EscolhaDeResponsavel escolha, CancellationToken cancelamento);
    Task<GravacaoDaDivisao> DividirAsync(
        ContaId conta, Guid lancamento, EscolhaDeDivisao escolha, CancellationToken cancelamento);
    Task<GravacaoDaDivisao> DesfazerDivisaoAsync(
        ContaId conta, Guid lancamento, DesfazimentoDaDivisao pedido, CancellationToken cancelamento);
    Task<RespostaDeParcelas<GravacaoDeParcelas>> EditarParcelasAsync(ContaId conta, Guid ancora,
        PedidoDeParcelas pedido, bool atualizacaoEmAndamento, CancellationToken cancelamento);
    Task<RespostaDeParcelas<GravacaoDeParcelas>> DesfazerParcelasAsync(
        ContaId conta, Guid operacao, bool atualizacaoEmAndamento, CancellationToken cancelamento);
    Task<GravacaoDoGasto> CadastrarGastoAsync(ContaId conta, CadastroDeGasto gasto, CancellationToken cancelamento);
    /// <summary>Grava uma vez os meses dos gastos recorrentes que chegaram desde a última consulta.</summary>
    Task GravarRepeticoesAsync(ContaId conta, CancellationToken cancelamento);
    /// <summary>Volta o gasto e os próximos ao que eram antes da edição que gravou esta versão.</summary>
    Task<ResultadoDaAtribuicao> DesfazerAlcanceAsync(ContaId conta, Guid gasto, int versao, CancellationToken cancelamento);
    /// <summary>Tira o gasto da lista sem apagar o registro. Com os próximos, também encerra a repetição.</summary>
    Task<ResultadoDaAtribuicao> RemoverGastoAsync(ContaId conta, Guid gasto, string? alcance, CancellationToken cancelamento);
    /// <summary>Devolve o gasto e, se a remoção encerrou a repetição, os próximos. Falso quando a conta não tem o gasto.</summary>
    Task<bool> RestaurarGastoAsync(ContaId conta, Guid gasto, CancellationToken cancelamento);
    Task<GravacaoDoTipo> ClassificarAsync(ContaId conta, Guid lancamento, EscolhaDeTipo escolha, CancellationToken cancelamento);
}

public sealed record Ocorrencia(Guid Id, CobrancaBancaria Cobranca, string? MotivoPendente = null,
    bool Manual = false, bool Sugestao = false)
{
    /// <summary>O tipo guardado para a ocorrência. <see cref="ClassificarCompra"/> decide quando ele vale.</summary>
    public ClassificacaoDaCompra Classificacao { get; init; } = ClassificacaoDaCompra.Inicial;
    /// <summary>O que a pessoa respondeu quando o banco não informou o vencimento.</summary>
    public RespostaDoVencimento? Resposta { get; init; }
    /// <summary>Um gasto de <see cref="PixEOutros"/>. Ele também é manual, mas não é um ajuste de estorno.</summary>
    public bool ForaDoCartao { get; init; }
    /// <summary>A recorrência que gerou o gasto deste mês.</summary>
    public Guid? RecorrenciaId { get; init; }
    /// <summary>Uma parcela de <see cref="ParcelasCalculadas"/>, que o banco ainda não enviou. A tela não a distingue.</summary>
    public bool Calculada { get; init; }
    public bool OcultaDoTotal { get; init; }
    public long CentavosNoTotal => OcultaDoTotal ? 0 : Cobranca.Centavos;
}
public sealed record LeituraPersistida(
    DateTimeOffset? UltimaLeituraUtil, IReadOnlyList<CicloBancario> Ciclos,
    IReadOnlyList<Ocorrencia> Cobrancas, IReadOnlyList<CoberturaBancaria> Cobertura,
    bool HouveDadosNaTentativa, DateTimeOffset? UltimaTentativa,
    IReadOnlyList<Responsavel> Responsaveis, IReadOnlyDictionary<Guid, Atribuicao> Atribuicoes,
    IReadOnlyDictionary<Guid, Divisao> Divisoes, IReadOnlyDictionary<ChaveDoCartao, VinculoDoCartao> Vinculos)
{
    /// <summary>O dia da consulta em São Paulo. O mês dele define os gastos de <see cref="PixEOutros"/>.</summary>
    public DateOnly Hoje { get; init; }
    public IReadOnlyDictionary<Guid, Recorrencia> Recorrencias { get; init; } = new Dictionary<Guid, Recorrencia>();
}

public sealed record ValorExibido([property: JsonPropertyName("decimal")] string Decimal, string Formatado);
/// <summary><c>DependeDeResposta</c> indica que só faltam as respostas de <see cref="FaturaAberta.SemVencimento"/>.</summary>
public sealed record CoberturaExibida(string Origem, string Situacao, string? Motivo, bool DependeDeResposta = false);
public sealed record CategoriaExibida(string Nome, ValorExibido Valor);
/// <summary>
/// <c>Valor</c> é o total das faturas e fica nulo quando elas estão indisponíveis. <c>PixEOutros</c> fica nulo quando a
/// pessoa não tem gasto fora do cartão no mês.
/// </summary>
public sealed record TotalDoResponsavel(
    Responsavel Responsavel, IReadOnlyList<CategoriaExibida> Categorias, ValorExibido? Valor, ValorExibido? PixEOutros = null);
public sealed record ParteExibida(Guid ResponsavelId, string Nome, ValorExibido Valor);
/// <summary>As duas partes ordenadas e a categoria de Totais em que elas entram.</summary>
public sealed record DivisaoExibida(IReadOnlyList<ParteExibida> Partes, int Versao, string Categoria);
/// <summary>Só em compras parceladas. O banco pode não informar o número ou o total.</summary>
public sealed record Parcelamento(int? Numero, int? Total);
/// <summary>
/// Uma compra editável traz <c>Atribuicao</c> quando está inteira ou <c>Divisao</c> quando está dividida.
/// <c>Dia</c> é a data em destaque na lista. Nas parcelas, é a data da compra, que o banco pode não informar.
/// <c>VersaoTipo</c> só vem na compra que aceita trocar o tipo.
/// <c>Repeticao</c> é <c>mes</c> ou <c>ano</c> no gasto que se repete. Editar ou remover exige o alcance.
/// </summary>
public sealed record LancamentoExibido(Guid Id, string Descricao, string Data, string Tipo, ValorExibido Valor,
    bool Manual = false, bool Sugestao = false, bool EmConferencia = false, bool Pendente = false,
    IReadOnlyList<LancamentoExibido>? Itens = null, string? Responsavel = null, Atribuicao? Atribuicao = null,
    bool AbertoPelaBusca = false, DivisaoExibida? Divisao = null, Parcelamento? Parcelamento = null,
    DateOnly? Dia = null, int? VersaoTipo = null, bool VencimentoConfirmado = false, string? Repeticao = null, EstadoNaSelecao? Selecao = null, bool OcultaDoTotal = false);
/// <summary><c>Dono</c> é o responsável vinculado e fica nulo quando não há vínculo.</summary>
public sealed record CartaoExibido(
    string Id, string Nome, string Banco, string? Final, string? Dono, string? Bandeira, ValorExibido? Subtotal, string Situacao,
    string? VencimentoExibicao, IReadOnlyList<LancamentoExibido> Lancamentos,
    IReadOnlyList<ParteDoCartao> Partes, bool SemResponsavel = true,
    int QuantidadeTotal = 0, int QuantidadeVisivel = 0, ValorExibido? SubtotalVisivel = null);
/// <summary>Quantas linhas da fatura integral têm ocorrências da categoria. Um grupo pode contar em mais de uma.</summary>
public sealed record ContagemDaCategoria(string Chave, string Nome, int Quantidade);
/// <summary>
/// O que a lista mostra. As quantidades somam os cartões e Pix e outros. <c>QuantidadeTotal</c> e <c>Categorias</c> ignoram a
/// busca, a categoria e a origem. <c>SubtotalVisivel</c> é só da fatura, e o de Pix e outros vem em <c>PixEOutrosExibido</c>.
/// </summary>
public sealed record RevisaoExibida(
    int QuantidadeTotal, int QuantidadeVisivel, IReadOnlyList<ContagemDaCategoria> Categorias, ValorExibido SubtotalVisivel,
    ForaDoTotal? Ocultos = null);

public sealed record ForaDoTotal(int Quantidade, ValorExibido Valor);
/// <summary>Um cartão da visão ativa, oferecido no filtro mesmo quando está fora da seleção.</summary>
public sealed record CartaoDaVisao(string Id, string Nome, bool Selecionado);
/// <summary>
/// A fatura dos cartões selecionados na Geral ou em uma aba. <c>Abas</c> traz quem tem cartão neste vencimento, e
/// <c>AbaAtiva</c> fica nula na Geral. <c>TotalDaVisao</c> e <c>SituacaoDaVisao</c> consideram todos os <c>CartoesDaVisao</c>.
/// <c>ResumoPessoal</c> e <c>OutrosCartoes</c> só vêm na aba de uma pessoa.
/// </summary>
public sealed record FaturaAberta(
    string Situacao, string? Vencimento, string? VencimentoExibicao, DateTimeOffset? UltimaLeituraUtil,
    string? UltimaLeituraExibicao, IReadOnlyList<CoberturaExibida> Cobertura,
    ValorExibido? Total, IReadOnlyList<CartaoExibido> Cartoes,
    string? CoberturaExibicao = null, string? UltimaTentativaExibicao = null,
    IReadOnlyList<CategoriaExibida>? Categorias = null,
    IReadOnlyList<Responsavel>? Responsaveis = null, IReadOnlyList<TotalDoResponsavel>? TotaisPorResponsavel = null,
    RevisaoExibida? Revisao = null, IReadOnlyList<Responsavel>? Abas = null, Guid? AbaAtiva = null,
    IReadOnlyList<CartaoDaVisao>? CartoesDaVisao = null, ValorExibido? TotalDaVisao = null, string? SituacaoDaVisao = null,
    ResumoPessoal? ResumoPessoal = null, IReadOnlyList<BancoDaLista>? Bancos = null,
    IReadOnlyList<CompraSemVencimento>? SemVencimento = null, PixEOutrosExibido? PixEOutros = null,
    OutrosCartoesExibido? OutrosCartoes = null);

/// <summary>A visão pedida. Sem responsável, é a Geral. Sem cartões, vale a visão inteira.</summary>
public sealed record RecorteDaFatura(Guid? Responsavel = null, IReadOnlyCollection<string>? Cartoes = null)
{
    public static readonly RecorteDaFatura Geral = new();
}
public enum ResultadoDoRecorte { Encontrado, AbaIndisponivel, SelecaoInvalida }
/// <summary>A fatura só vem quando o recorte foi encontrado.</summary>
public sealed record ConsultaDoRecorte(ResultadoDoRecorte Resultado, FaturaAberta? Fatura = null);

public sealed class ConsultarFaturas(ILeiturasFatura leituras)
{
    private static readonly CultureInfo Portugues = Exibicao.Portugues;

    /// <summary>A fatura integral, com a lista completa.</summary>
    public async Task<FaturaAberta> ExecutarAsync(ContaId conta, CancellationToken cancelamento) =>
        (await ExecutarAsync(conta, RecorteDaFatura.Geral, CriteriosDaRevisao.Nenhum, cancelamento)).Fatura!;

    /// <summary>
    /// O recorte escolhe os cartões do resumo, de Totais e da lista. Os critérios escolhem só o que a lista mostra.
    /// </summary>
    public async Task<ConsultaDoRecorte> ExecutarAsync(
        ContaId conta, RecorteDaFatura recorte, CriteriosDaRevisao criterios, CancellationToken cancelamento)
    {
        var leitura = await leituras.ConsultarAsync(conta, cancelamento);
        if (leitura is not null && PixEOutros.RepeticoesQueFaltam(leitura).Any())
        {
            await leituras.GravarRepeticoesAsync(conta, cancelamento);
            leitura = await leituras.ConsultarAsync(conta, cancelamento);
        }
        return Projetar(leitura, recorte, criterios);
    }

    public static ConsultaDoRecorte Projetar(LeituraPersistida? leitura, RecorteDaFatura recorte, CriteriosDaRevisao criterios)
    {
        if (recorte.Responsavel is { } responsavel && (leitura is null || !Abas(leitura).Any(aba => aba.Id == responsavel)))
            return new(ResultadoDoRecorte.AbaIndisponivel);

        var daVisao = leitura is null ? [] : CiclosAbertos(leitura)
            .Where(ciclo => recorte.Responsavel is null || DonoDoCartao(leitura, ciclo) == recorte.Responsavel).ToArray();
        var selecionados = recorte.Cartoes is null ? daVisao
            : [.. daVisao.Where(ciclo => recorte.Cartoes.Contains(ChaveDoCartao.De(ciclo).Id))];
        if (recorte.Cartoes is not null && (selecionados.Length == 0 || selecionados.Length != recorte.Cartoes.Distinct().Count()))
            return new(ResultadoDoRecorte.SelecaoInvalida);

        return new(ResultadoDoRecorte.Encontrado, leitura is null
            ? new("primeiraLeitura", null, null, null, null, [], null, [])
            : Projetar(leitura, recorte.Responsavel, daVisao, selecionados, criterios));
    }

    private static FaturaAberta Projetar(LeituraPersistida leitura, Guid? aba, CicloBancario[] daVisao, CicloBancario[] ciclos,
        CriteriosDaRevisao criterios)
    {
        var mes = MesAberto(leitura);
        var fatura = LancamentosDoRecorte(leitura).ToArray();
        // A distribuição parte da fatura inteira, para uma compra ter as mesmas partes em qualquer recorte.
        var distribuicao = new DistribuicaoPorResponsavel(leitura, fatura);
        var itens = fatura.ToLookup(item => ChaveDoCartao.De(item.Cobranca));
        var recortada = ciclos.Length < daVisao.Length;
        var visao = Resumir(daVisao, aba is null ? CoberturaDaFatura.Integral(leitura, mes, daVisao, itens)
            : CoberturaDaFatura.DosCartoes(leitura, mes, daVisao, itens), itens);
        var (cobertura, total, situacao) = recortada
            ? Resumir(ciclos, CoberturaDaFatura.DosCartoes(leitura, mes, ciclos, itens), itens) : visao;
        var chaves = ciclos.Select(ChaveDoCartao.De).ToHashSet();
        var recorte = fatura.Where(item => chaves.Contains(ChaveDoCartao.De(item.Cobranca))).ToArray();

        var responsaveis = Ordenar(leitura.Responsaveis.Append(Responsavel.Voce));
        var cartoes = ListaPorBanco.OrdenarCartoes(ciclos.Select(ciclo =>
        {
            var chave = ChaveDoCartao.De(ciclo);
            var estado = cobertura.Cartoes[chave];
            var emConferencia = leitura.Cobrancas.Where(item => item.Manual && item.MotivoPendente is not null &&
                item.Cobranca.Mes == mes && ChaveDoCartao.De(item.Cobranca) == chave);
            return (ciclo, PrepararCartao(ciclo, itens[chave], emConferencia, distribuicao,
                estado.ValorConhecido ? Dinheiro(itens[chave].Sum(item => (decimal)item.CentavosNoTotal)) : null,
                estado.Situacao, responsaveis.FirstOrDefault(responsavel => responsavel.Id == DonoDoCartao(leitura, ciclo))?.Nome));
        }), responsaveis, ciclo => DonoDoCartao(leitura, ciclo));

        var exibicao = mes is null ? null : DateOnly.ParseExact(mes + "-01", "yyyy-MM-dd")
            .ToString("MMMM 'de' yyyy", Portugues);
        var instante = cobertura.UltimaLeituraUtil;
        var gastos = PixEOutros.Linhas(leitura, aba, distribuicao);
        var pixEOutros = PixEOutros.Projetar(leitura, aba, gastos, criterios, distribuicao);
        var partes = aba is { } dono ? OutrosCartoes.Linhas(leitura, dono, itens, distribuicao) : [];
        var outrosCartoes = aba is { } daAba ? OutrosCartoes.Projetar(leitura, daAba, itens, partes, gastos, criterios, distribuicao) : null;
        var totais = total is null ? [] : TotalizarPorResponsavel(recorte, distribuicao);
        var (revisao, visiveis, bancos) = RevisaoDaFatura.Projetar(cartoes, [.. gastos, .. partes], criterios, Dinheiro);
        return new(situacao, mes,
            exibicao is null ? null : Portugues.TextInfo.ToTitleCase(exibicao).Replace(" De ", " de "),
            instante, ExibirInstante(instante), cobertura.Origens, total, visiveis,
            ExibirCobertura(situacao, recorte.Length, [.. cartoes.Select(cartao => cartao.Exibido)], recortada), ExibirInstante(leitura.UltimaTentativa),
            TotalizarCategorias(totais), responsaveis, ExibirTotais(totais, total is not null, PixEOutros.DoMes(leitura).SelectMany(distribuicao.PartesNoTotal)), revisao, Abas(leitura), aba,
            [.. daVisao.Select(ciclo => new CartaoDaVisao(ChaveDoCartao.De(ciclo).Id, NomeDoCartao(ciclo), chaves.Contains(ChaveDoCartao.De(ciclo))))],
            visao.Total, visao.Situacao,
            aba is { } pessoa ? ResumoPessoal.Projetar(responsaveis.First(item => item.Id == pessoa), recorte, distribuicao, situacao == "completa",
                total is not null, recortada ? 0 : OutrosCartoes.SomarComPix(partes, gastos, pessoa, distribuicao)) : null, bancos,
            ComprasSemVencimento.Exibir(leitura, mes, cartao => recortada ? chaves.Contains(cartao)
                : aba is null || leitura.Vinculos.GetValueOrDefault(cartao)?.ResponsavelId == aba), pixEOutros, outrosCartoes);
    }

    /// <summary>O valor de um conjunto de cartões e o que a cobertura permite afirmar sobre ele.</summary>
    private static (CoberturaDaFatura Cobertura, ValorExibido? Total, string Situacao) Resumir(
        CicloBancario[] ciclos, CoberturaDaFatura cobertura, ILookup<ChaveDoCartao, Ocorrencia> itens)
    {
        var temValor = cobertura.Cartoes.Values.Any(cartao => cartao.ValorConhecido);
        var centavos = ciclos.SelectMany(ciclo => itens[ChaveDoCartao.De(ciclo)]).Sum(item => (decimal)item.CentavosNoTotal);
        return (cobertura, temValor ? Dinheiro(centavos) : null, cobertura.Situar(temValor));
    }

    /// <summary>Os responsáveis com pelo menos um cartão vinculado no vencimento aberto.</summary>
    private static Responsavel[] Abas(LeituraPersistida leitura)
    {
        var donos = CiclosAbertos(leitura).Select(ciclo => DonoDoCartao(leitura, ciclo)).ToHashSet();
        return Ordenar(leitura.Responsaveis.Append(Responsavel.Voce).Where(responsavel => donos.Contains(responsavel.Id)));
    }

    internal static Guid? DonoDoCartao(LeituraPersistida leitura, CicloBancario ciclo) =>
        leitura.Vinculos.GetValueOrDefault(ChaveDoCartao.De(ciclo))?.ResponsavelId;

    /// <summary>Os cartões do vencimento aberto, na ordem do filtro e de Configurações.</summary>
    public static CicloBancario[] CiclosAbertos(LeituraPersistida leitura)
    {
        var mes = MesAberto(leitura);
        return OrdenarCiclos(leitura.Ciclos.Where(ciclo => ciclo.Aberto && ciclo.Mes == mes));
    }

    public static CicloBancario[] OrdenarCiclos(IEnumerable<CicloBancario> ciclos) =>
        [.. ciclos.OrderBy(ciclo => ciclo.Banco, StringComparer.Create(Portugues, ignoreCase: true))
            .ThenBy(ciclo => ciclo.Final, StringComparer.Ordinal)];

    public static string NomeDoCartao(CicloBancario ciclo) =>
        ciclo.Banco + (ciclo.Final is null ? " · Sem final" : " · Final " + ciclo.Final);

    public static string? MesAberto(LeituraPersistida leitura) =>
        leitura.Ciclos.Where(ciclo => ciclo.Aberto).Select(ciclo => ciclo.Mes).Order(StringComparer.Ordinal).FirstOrDefault();

    /// <summary>As ocorrências contabilizadas nos cartões da fatura em aberto.</summary>
    public static IEnumerable<Ocorrencia> LancamentosDoRecorte(LeituraPersistida leitura)
    {
        var mes = MesAberto(leitura);
        var cartoes = leitura.Ciclos.Where(ciclo => ciclo.Aberto && ciclo.Mes == mes)
            .Select(ciclo => (ciclo.Conexao, ciclo.Credito, ciclo.Final)).ToHashSet();
        return leitura.Cobrancas.Where(item => item.MotivoPendente is null && item.Cobranca.Mes == mes &&
            item.Cobranca.FaturaOficial is null && item.Cobranca.Natureza != Natureza.Pagamento &&
            cartoes.Contains((item.Cobranca.Conexao, item.Cobranca.Credito, item.Cobranca.Final)));
    }

    /// <summary>Os créditos que a fatura em aberto mostra para confirmar. Eles ainda não são cobranças gravadas.</summary>
    public static IEnumerable<Ocorrencia> SugestoesDoRecorte(LeituraPersistida leitura) =>
        ComprasComSugestao(leitura).SelectMany(bloco => bloco.Itens).Where(item => item.Sugestao);

    /// <summary>As compras agrupadas que têm um crédito para confirmar.</summary>
    public static IEnumerable<EstornosParcelados.Bloco> ComprasComSugestao(LeituraPersistida leitura) =>
        LancamentosDoRecorte(leitura)
            .GroupBy(item => (item.Cobranca.Conexao, item.Cobranca.Credito, item.Cobranca.Final))
            .SelectMany(cartao => EstornosParcelados.Organizar(OrdenarLancamentos(cartao))).Where(bloco => bloco.Pendente);

    public static Ocorrencia[] OrdenarLancamentos(IEnumerable<Ocorrencia> cobrancas) =>
        cobrancas.OrderByDescending(item => item.Cobranca.Data).ThenBy(item => item.Id).ToArray();

    private static CartaoDaRevisao PrepararCartao(
        CicloBancario ciclo, IEnumerable<Ocorrencia> cobrancas, IEnumerable<Ocorrencia> emConferencia,
        DistribuicaoPorResponsavel distribuicao, ValorExibido? subtotal, string situacao, string? dono)
    {
        var blocos = EstornosParcelados.Organizar(OrdenarLancamentos(cobrancas))
            .Concat(emConferencia.Select(item => new EstornosParcelados.Bloco([item])));
        var linhas = ListaPorBanco.OrdenarLinhas(blocos.Select(bloco => PrepararLinha(bloco, distribuicao)));
        return new(new(ChaveDoCartao.De(ciclo).Id, NomeDoCartao(ciclo), ciclo.Banco, ciclo.Final, dono, ciclo.Bandeira,
            subtotal, situacao,
            ciclo.Vencimento?.ToString("dd/MM/yyyy", Portugues), [.. linhas.Select(linha => linha.Exibida)], [], dono is null), linhas);
    }

    internal static LinhaDaRevisao PrepararLinha(EstornosParcelados.Bloco bloco, DistribuicaoPorResponsavel distribuicao)
    {
        var dia = ListaPorBanco.DiaDaLinha(bloco);
        var exibida = bloco.Agrupado ? ExibirCompra(bloco, distribuicao) : ExibirLancamento(bloco.Itens[0], distribuicao);
        return new(exibida with { Dia = dia ?? bloco.Itens[0].Cobranca.DataCompra }, bloco.Itens, dia);
    }

    private static LancamentoExibido ExibirCompra(EstornosParcelados.Bloco bloco, DistribuicaoPorResponsavel distribuicao)
    {
        var compra = bloco.Itens[0];
        var contabilizados = bloco.Contabilizados.ToArray();
        var estornos = contabilizados.Count(item => item.Cobranca.Natureza == Natureza.Estorno);
        var parcelas = contabilizados.Length - estornos;
        var responsaveis = contabilizados.Select(distribuicao.Nomes).Distinct().ToArray();
        var oculta = contabilizados.All(item => item.OcultaDoTotal);
        var loja = Regex.Replace(compra.Cobranca.Descricao, @"\s+\d+/\d+$", "");
        return ExibirLancamento(compra, distribuicao) with
        {
            Descricao = loja,
            Tipo = (parcelas == 1 ? "1 parcela" : $"{parcelas} parcelas") + " · " +
                (estornos == 1 ? "1 estorno" : $"{estornos} estornos"),
            Valor = Dinheiro(contabilizados.Sum(item => (decimal)(oculta ? item.Cobranca.Centavos : item.CentavosNoTotal))),
            Pendente = bloco.Pendente,
            Itens = bloco.Itens.Select(item => ExibirLancamento(item, distribuicao)).ToArray(),
            Responsavel = responsaveis.Length == 1 ? responsaveis[0] : "Vários responsáveis",
            Atribuicao = null,
            Divisao = null,
            Parcelamento = null,
            VersaoTipo = null,
            Selecao = null,
            OcultaDoTotal = oculta,
        };
    }

    internal static LancamentoExibido ExibirLancamento(Ocorrencia item, DistribuicaoPorResponsavel distribuicao)
    {
        var cobranca = item.Cobranca;
        var editavel = AtribuirCompra.Aceita(item);
        var dividida = editavel && distribuicao.EstaDividida(item);
        var tipoParcelado = cobranca.Natureza == Natureza.Estorno ? "Estorno" : "Parcela";
        return new(item.Id, cobranca.Descricao,
            cobranca.TotalParcelas > 1 && cobranca.DataCompra is { } compra
                ? compra.ToString("'Compra' dd/MM/yyyy", Portugues)
                : cobranca.Data.ToString("dd/MM/yyyy", Portugues),
            cobranca is { Parcela: int parcela, TotalParcelas: int total }
                ? $"{tipoParcelado} {parcela}/{total}"
                : ClassificarCompra.EhRecorrente(item) ? "Recorrente"
                : cobranca.Natureza is Natureza.Compra ? "Compra do mês" : cobranca.Natureza.ToString(),
            Dinheiro(cobranca.Centavos), item.Manual, item.Sugestao,
            EmConferencia: item.Manual && item.MotivoPendente is not null,
            Responsavel: item.Sugestao ? null : distribuicao.Nomes(item),
            Atribuicao: editavel && !dividida ? distribuicao.Atribuicao(item) : null,
            Divisao: dividida ? new([.. distribuicao.Partes(item).Select(parte =>
                    new ParteExibida(parte.Responsavel.Id, parte.Responsavel.Nome, Dinheiro(parte.Centavos)))],
                distribuicao.Atribuicao(item).Versao, CategoriaDaFatura.De(item).Nome) : null,
            Parcelamento: editavel && EParcelada(cobranca) ? new(cobranca.Parcela, cobranca.TotalParcelas) : null,
            VersaoTipo: ClassificarCompra.Aceita(item) ? item.Classificacao.Versao : null,
            VencimentoConfirmado: item.Resposta is { DaFatura: true }, Selecao: SelecionarLancamentos.Exibir(item, distribuicao.Atribuicao(item).Versao),
            OcultaDoTotal: item.OcultaDoTotal);
    }

    /// <summary>Uma parcela sem o total também conta. O banco pode informar compras avulsas como 1/1.</summary>
    internal static bool EParcelada(CobrancaBancaria cobranca) =>
        cobranca.TotalParcelas > 1 || cobranca is { TotalParcelas: null, Parcela: not null };

    /// <summary>Centavos de um responsável, com uma posição para cada categoria exibida.</summary>
    private sealed record Parte(Responsavel Responsavel, IReadOnlyList<(string Categoria, decimal Centavos)> Categorias);

    private static Parte[] TotalizarPorResponsavel(Ocorrencia[] recorte, DistribuicaoPorResponsavel distribuicao)
    {
        var partes = recorte.SelectMany(distribuicao.PartesNoTotal,
            (item, parte) => (Categoria: CategoriaDaFatura.De(item).Nome, parte.Responsavel, parte.Centavos)).ToArray();
        var valores = partes.ToLookup(parte => (parte.Responsavel, parte.Categoria), parte => (decimal)parte.Centavos);
        var responsaveis = Ordenar(partes.Select(parte => parte.Responsavel).Append(Responsavel.Voce).Distinct());
        // A coluna continua visível quando os valores das pessoas se cancelam no total.
        var exibidas = CategoriaDaFatura.Todas.Select(categoria => categoria.Nome).Where(categoria =>
            responsaveis.Any(responsavel => valores[(responsavel, categoria)].Sum() != 0)).ToArray();
        return [.. responsaveis.Select(responsavel => new Parte(responsavel,
            [.. exibidas.Select(categoria => (categoria, valores[(responsavel, categoria)].Sum()))]))];
    }

    /// <summary>
    /// Uma linha para cada pessoa com compra nos cartões ou gasto em Pix e outros. Quem só tem gasto fica com zero nas faturas.
    /// Sem as faturas, a tabela só existe quando há gasto.
    /// </summary>
    private static TotalDoResponsavel[] ExibirTotais(Parte[] faturas, bool temFatura, IEnumerable<ParteDoResponsavel> gastos)
    {
        var foraDoCartao = gastos.ToLookup(parte => parte.Responsavel, parte => (decimal)parte.Centavos);
        if (!temFatura && foraDoCartao.Count == 0) return [];
        var categorias = faturas.FirstOrDefault()?.Categorias.Select(item => (item.Categoria, 0m)).ToArray() ?? [];
        var daFatura = faturas.ToDictionary(parte => parte.Responsavel, parte => parte.Categorias);
        return [.. Ordenar(daFatura.Keys.Concat(foraDoCartao.Select(item => item.Key)).Append(Responsavel.Voce).Distinct()).Select(responsavel =>
        {
            var valores = daFatura.GetValueOrDefault(responsavel, categorias);
            return new TotalDoResponsavel(responsavel, [.. valores.Select(item => new CategoriaExibida(item.Categoria, Dinheiro(item.Centavos)))],
                temFatura ? Dinheiro(valores.Sum(item => item.Centavos)) : null,
                foraDoCartao.Contains(responsavel) ? Dinheiro(foraDoCartao[responsavel].Sum()) : null);
        })];
    }

    private static CategoriaExibida[] TotalizarCategorias(Parte[] partes) =>
        [.. partes.SelectMany(parte => parte.Categorias).GroupBy(item => item.Categoria)
            .Select(categoria => new CategoriaExibida(categoria.Key, Dinheiro(categoria.Sum(item => item.Centavos))))];

    public static Responsavel[] Ordenar(IEnumerable<Responsavel> responsaveis) =>
        [.. responsaveis.OrderBy(item => item != Responsavel.Voce)
            .ThenBy(item => item.Nome, StringComparer.Create(Portugues, ignoreCase: true)).ThenBy(item => item.Id)];

    private static string ExibirCobertura(string situacao, int lancamentos, List<CartaoExibido> cartoes, bool recortada)
    {
        if (situacao == "indisponivel") return "Nenhum lançamento recebido do banco";
        var quantidade = lancamentos == 1 ? "1 lançamento" : $"{lancamentos} lançamentos";
        var totalCartoes = cartoes.Count == 1 ? "1 cartão" : $"{cartoes.Count} cartões";
        return situacao == "parcial"
            ? $"{quantidade} · recebidos {cartoes.Count(cartao => cartao.Subtotal is not null)} de {totalCartoes}"
            : recortada ? $"{quantidade} em {totalCartoes}"
            : $"{quantidade} em {cartoes.Count(cartao => cartao.Lancamentos.Count > 0)} de {totalCartoes}";
    }

    private static string? ExibirInstante(DateTimeOffset? instante) =>
        instante?.ToOffset(Exibicao.HorarioDeSaoPaulo).ToString("dd/MM/yyyy 'às' HH:mm", Portugues);

    private static ValorExibido Dinheiro(decimal centavos) => Exibicao.Dinheiro(centavos);
}

public sealed class ImportarCobrancas(
    IOrigemCobrancas origem, ILeiturasFatura leituras, ConsultarFaturas consultar, TimeProvider relogio)
{
    public async Task<FaturaAberta> ExecutarAsync(ContaId conta, CancellationToken cancelamento)
    {
        var leitura = await origem.LerAsync(cancelamento);
        await leituras.GravarAsync(conta, leitura, relogio.GetUtcNow(), cancelamento);
        return await consultar.ExecutarAsync(conta, cancelamento);
    }
}
