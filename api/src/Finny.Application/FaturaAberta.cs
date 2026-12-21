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
    Task<bool> DesfazerEstornoAsync(ContaId conta, Guid ajuste, CancellationToken cancelamento);
    Task<ResultadoDaAtribuicao> AtribuirAsync(
        ContaId conta, Guid lancamento, EscolhaDeResponsavel escolha, CancellationToken cancelamento);
    Task<GravacaoDaDivisao> DividirAsync(
        ContaId conta, Guid lancamento, EscolhaDeDivisao escolha, CancellationToken cancelamento);
    Task<GravacaoDaDivisao> DesfazerDivisaoAsync(
        ContaId conta, Guid lancamento, DesfazimentoDaDivisao pedido, CancellationToken cancelamento);
    Task<RespostaDeParcelas<GravacaoDeParcelas>> EditarParcelasAsync(ContaId conta, Guid ancora,
        ConfirmacaoDeParcelas pedido, bool atualizacaoEmAndamento, CancellationToken cancelamento);
    Task<RespostaDeParcelas<GravacaoDeParcelas>> DesfazerParcelasAsync(
        ContaId conta, Guid operacao, bool atualizacaoEmAndamento, CancellationToken cancelamento);
}

public sealed record Ocorrencia(Guid Id, CobrancaBancaria Cobranca, string? MotivoPendente = null,
    bool Manual = false, bool Sugestao = false);
public sealed record LeituraPersistida(
    DateTimeOffset? UltimaLeituraUtil, IReadOnlyList<CicloBancario> Ciclos,
    IReadOnlyList<Ocorrencia> Cobrancas, IReadOnlyList<CoberturaBancaria> Cobertura,
    bool HouveDadosNaTentativa, DateTimeOffset? UltimaTentativa,
    IReadOnlyList<Responsavel> Responsaveis, IReadOnlyDictionary<Guid, Atribuicao> Atribuicoes,
    IReadOnlyDictionary<Guid, Divisao> Divisoes);

public sealed record ValorExibido([property: JsonPropertyName("decimal")] string Decimal, string Formatado);
public sealed record CoberturaExibida(string Origem, string Situacao, string? Motivo);
public sealed record CategoriaExibida(string Nome, ValorExibido Valor);
public sealed record TotalDoResponsavel(
    Responsavel Responsavel, IReadOnlyList<CategoriaExibida> Categorias, ValorExibido Valor);
public sealed record ParteExibida(Guid ResponsavelId, string Nome, ValorExibido Valor);
/// <summary>As duas partes ordenadas e a categoria de Totais em que elas entram.</summary>
public sealed record DivisaoExibida(IReadOnlyList<ParteExibida> Partes, int Versao, string Categoria);
/// <summary>Só em compras parceladas. O banco pode não informar o número ou o total.</summary>
public sealed record Parcelamento(int? Numero, int? Total);
/// <summary>Uma compra editável traz <c>Atribuicao</c> quando está inteira ou <c>Divisao</c> quando está dividida.</summary>
public sealed record LancamentoExibido(Guid Id, string Descricao, string Data, string Tipo, ValorExibido Valor,
    bool Manual = false, bool Sugestao = false, bool EmConferencia = false, bool Pendente = false,
    IReadOnlyList<LancamentoExibido>? Itens = null, string? Responsavel = null, Atribuicao? Atribuicao = null,
    bool AbertoPelaBusca = false, DivisaoExibida? Divisao = null, Parcelamento? Parcelamento = null);
public sealed record CartaoExibido(
    string Id, string Nome, string? Bandeira, ValorExibido? Subtotal, string Situacao,
    string? VencimentoExibicao, IReadOnlyList<LancamentoExibido> Lancamentos, bool SemResponsavel = true,
    int QuantidadeTotal = 0, int QuantidadeVisivel = 0, ValorExibido? SubtotalVisivel = null);
/// <summary>Quantas linhas da fatura integral têm ocorrências da categoria. Um grupo pode contar em mais de uma.</summary>
public sealed record ContagemDaCategoria(string Chave, string Nome, int Quantidade);
/// <summary>O que a lista mostra. <c>QuantidadeTotal</c> e <c>Categorias</c> são da fatura integral.</summary>
public sealed record RevisaoExibida(
    int QuantidadeTotal, int QuantidadeVisivel, IReadOnlyList<ContagemDaCategoria> Categorias, ValorExibido SubtotalVisivel);
public sealed record FaturaAberta(
    string Situacao, string? Vencimento, string? VencimentoExibicao, DateTimeOffset? UltimaLeituraUtil,
    string? UltimaLeituraExibicao, IReadOnlyList<CoberturaExibida> Cobertura,
    ValorExibido? Total, IReadOnlyList<CartaoExibido> Cartoes,
    string? CoberturaExibicao = null, string? UltimaTentativaExibicao = null,
    IReadOnlyList<CategoriaExibida>? Categorias = null,
    IReadOnlyList<Responsavel>? Responsaveis = null, IReadOnlyList<TotalDoResponsavel>? TotaisPorResponsavel = null,
    RevisaoExibida? Revisao = null);

public sealed class ConsultarFaturas(ILeiturasFatura leituras)
{
    internal static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>A fatura integral, com a lista completa.</summary>
    public Task<FaturaAberta> ExecutarAsync(ContaId conta, CancellationToken cancelamento) =>
        ExecutarAsync(conta, CriteriosDaRevisao.Nenhum, cancelamento);

    /// <summary>Os critérios escolhem o que a lista mostra. O total, os saldos e os subtotais continuam integrais.</summary>
    public async Task<FaturaAberta> ExecutarAsync(ContaId conta, CriteriosDaRevisao criterios, CancellationToken cancelamento)
    {
        var leitura = await leituras.ConsultarAsync(conta, cancelamento);
        if (leitura is null)
            return new("primeiraLeitura", null, null, null, null, [], null, []);

        var mes = MesAberto(leitura);
        var ciclos = leitura.Ciclos.Where(ciclo => ciclo.Aberto && ciclo.Mes == mes)
            .OrderBy(ciclo => ciclo.Instituicao, StringComparer.Create(Portugues, ignoreCase: true))
            .ThenBy(ciclo => ciclo.Final, StringComparer.Ordinal).ToArray();
        var recorte = LancamentosDoRecorte(leitura).ToArray();
        var distribuicao = new DistribuicaoPorResponsavel(leitura, recorte);
        var itens = recorte.ToLookup(item => (item.Cobranca.Conexao, item.Cobranca.Credito, item.Cobranca.Final));
        var pendentes = leitura.Cobrancas.Where(item => item.MotivoPendente is not null &&
            item.Cobranca.Natureza != Natureza.Pagamento && (item.Cobranca.Mes is null || item.Cobranca.Mes == mes))
            .ToLookup(item => (item.Cobranca.Conexao, item.Cobranca.Credito));
        var origens = leitura.Cobertura.ToLookup(origem => (origem.Conexao, origem.Credito));
        var cobertura = leitura.Cobertura.Select(origem => new CoberturaExibida(origem.Nome,
            origem.Completa ? "completa" : "indisponivel", origem.Motivo)).ToList();
        foreach (var grupo in pendentes)
        {
            var nome = origens[(grupo.Key.Conexao, grupo.Key.Credito)].FirstOrDefault()?.Nome ??
                ciclos.FirstOrDefault(ciclo => ciclo.Conexao == grupo.Key.Conexao && ciclo.Credito == grupo.Key.Credito)?.Instituicao ?? "Pluggy";
            foreach (var tipo in grupo.Select(item => item.MotivoPendente).Distinct())
                cobertura.Add(new(nome, "parcial", tipo == "identidade"
                    ? "Há cobranças aguardando conciliação." : "Há cobranças aguardando confirmação do vencimento."));
        }

        var cartoes = new List<CartaoDaRevisao>(ciclos.Length);
        var temValor = false;
        foreach (var ciclo in ciclos)
        {
            var linhas = itens[(ciclo.Conexao, ciclo.Credito, ciclo.Final)];
            var origensDoCartao = origens[(ciclo.Conexao, ciclo.Credito)];
            var temPendencia = pendentes[(ciclo.Conexao, ciclo.Credito)].Any();
            var problemas = temPendencia ||
                origens[(ciclo.Conexao, null)].Any(origem => !origem.Completa) ||
                !origensDoCartao.Any(origem => origem.Completa);
            if (!origensDoCartao.Any() && !cobertura.Any(origem => origem.Origem == ciclo.Instituicao && origem.Situacao != "completa"))
                cobertura.Add(new(ciclo.Instituicao, "indisponivel", "A origem não retornou os dados da conta de crédito."));
            var valorConhecido = linhas.Any() || (ciclo.DadosConfirmados && !temPendencia);
            var subtotal = linhas.Sum(item => (decimal)item.Cobranca.Centavos);
            temValor |= valorConhecido;
            var emConferencia = leitura.Cobrancas.Where(item => item.Manual && item.MotivoPendente is not null &&
                item.Cobranca.Mes == mes && item.Cobranca.Conexao == ciclo.Conexao &&
                item.Cobranca.Credito == ciclo.Credito && item.Cobranca.Final == ciclo.Final);
            cartoes.Add(PrepararCartao(ciclo, linhas, emConferencia, distribuicao, valorConhecido ? Dinheiro(subtotal) : null,
                problemas ? valorConhecido ? "parcial" : "indisponivel" : "completa"));
        }

        var total = temValor ? Dinheiro(recorte.Sum(item => (decimal)item.Cobranca.Centavos)) : null;
        var situacao = total is null ? "indisponivel"
            : !leitura.HouveDadosNaTentativa && leitura.UltimaLeituraUtil is not null ? "falhaComDados"
            : cobertura.Any(origem => origem.Situacao != "completa") ? "parcial" : "completa";
        var instante = leitura.UltimaLeituraUtil;
        var responsaveis = Ordenar(leitura.Responsaveis.Append(Responsavel.Voce));
        var totais = total is null ? [] : TotalizarPorResponsavel(recorte, distribuicao);
        var (revisao, visiveis) = RevisaoDaFatura.Projetar(cartoes, criterios, Dinheiro);
        return new(situacao, mes,
            mes is null ? null : ExibirMes(mes),
            instante, ExibirInstante(instante), cobertura.Distinct().ToArray(), total, visiveis,
            ExibirCobertura(situacao, recorte.Length, [.. cartoes.Select(cartao => cartao.Exibido)]), ExibirInstante(leitura.UltimaTentativa),
            TotalizarCategorias(totais), responsaveis, [.. totais.Select(ExibirTotal)], revisao);
    }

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
        LancamentosDoRecorte(leitura)
            .GroupBy(item => (item.Cobranca.Conexao, item.Cobranca.Credito, item.Cobranca.Final))
            .SelectMany(cartao => EstornosParcelados.Organizar(OrdenarLancamentos(cartao)))
            .SelectMany(bloco => bloco.Itens).Where(item => item.Sugestao);

    public static Ocorrencia[] OrdenarLancamentos(IEnumerable<Ocorrencia> cobrancas) =>
        cobrancas.OrderByDescending(item => item.Cobranca.Data).ThenBy(item => item.Id).ToArray();

    private static CartaoDaRevisao PrepararCartao(
        CicloBancario ciclo, IEnumerable<Ocorrencia> cobrancas, IEnumerable<Ocorrencia> emConferencia,
        DistribuicaoPorResponsavel distribuicao, ValorExibido? subtotal, string situacao)
    {
        var linhas = EstornosParcelados.Organizar(OrdenarLancamentos(cobrancas))
            .Select(bloco => new LinhaDaRevisao(bloco.Agrupado
                ? ExibirCompra(bloco, distribuicao) : ExibirLancamento(bloco.Itens[0], distribuicao), bloco.Itens))
            .Concat(emConferencia.Select(item => new LinhaDaRevisao(ExibirLancamento(item, distribuicao), [item]))).ToArray();
        return new(new($"{ciclo.Conexao}/{ciclo.Credito}/{ciclo.Final}", NomeDoCartao(ciclo), ciclo.Bandeira,
            subtotal, situacao,
            ciclo.Vencimento?.ToString("dd/MM/yyyy", Portugues), [.. linhas.Select(linha => linha.Exibida)]), linhas);
    }

    private static LancamentoExibido ExibirCompra(EstornosParcelados.Bloco bloco, DistribuicaoPorResponsavel distribuicao)
    {
        var compra = bloco.Itens[0];
        var contabilizados = bloco.Contabilizados.ToArray();
        var estornos = contabilizados.Count(item => item.Cobranca.Natureza == Natureza.Estorno);
        var parcelas = contabilizados.Length - estornos;
        var responsaveis = contabilizados.Select(distribuicao.Nomes).Distinct().ToArray();
        return ExibirLancamento(compra, distribuicao) with
        {
            Descricao = NomeDaLoja(compra.Cobranca),
            Tipo = (parcelas == 1 ? "1 parcela" : $"{parcelas} parcelas") + " · " +
                (estornos == 1 ? "1 estorno" : $"{estornos} estornos"),
            Valor = Dinheiro(contabilizados.Sum(item => (decimal)item.Cobranca.Centavos)),
            Pendente = bloco.Pendente,
            Itens = bloco.Itens.Select(item => ExibirLancamento(item, distribuicao)).ToArray(),
            Responsavel = responsaveis.Length == 1 ? responsaveis[0] : "Vários responsáveis",
            Atribuicao = null,
            Divisao = null,
            Parcelamento = null,
        };
    }

    private static LancamentoExibido ExibirLancamento(Ocorrencia item, DistribuicaoPorResponsavel distribuicao)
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
                : cobranca.Natureza is Natureza.Compra ? "Compra do mês" : cobranca.Natureza.ToString(),
            Dinheiro(cobranca.Centavos), item.Manual, item.Sugestao,
            EmConferencia: item.Manual && item.MotivoPendente is not null,
            Responsavel: item.Sugestao ? null : distribuicao.Nomes(item),
            Atribuicao: editavel && !dividida ? distribuicao.Atribuicao(item) : null,
            Divisao: dividida ? new([.. distribuicao.Partes(item).Select(parte =>
                    new ParteExibida(parte.Responsavel.Id, parte.Responsavel.Nome, Dinheiro(parte.Centavos)))],
                distribuicao.Atribuicao(item).Versao, CategoriaDaFatura.De(item).Nome) : null,
            Parcelamento: editavel && EParcelada(cobranca) ? new(cobranca.Parcela, cobranca.TotalParcelas) : null);
    }

    /// <summary>Uma parcela sem o total também conta. O banco pode informar compras avulsas como 1/1.</summary>
    private static bool EParcelada(CobrancaBancaria cobranca) =>
        cobranca.TotalParcelas > 1 || cobranca is { TotalParcelas: null, Parcela: not null };

    /// <summary>Centavos de um responsável, com uma posição para cada categoria exibida.</summary>
    private sealed record Parte(Responsavel Responsavel, IReadOnlyList<(string Categoria, decimal Centavos)> Categorias);

    private static Parte[] TotalizarPorResponsavel(Ocorrencia[] recorte, DistribuicaoPorResponsavel distribuicao)
    {
        var partes = recorte.SelectMany(distribuicao.Partes,
            (item, parte) => (Categoria: CategoriaDaFatura.De(item).Nome, parte.Responsavel, parte.Centavos)).ToArray();
        var valores = partes.ToLookup(parte => (parte.Responsavel, parte.Categoria), parte => (decimal)parte.Centavos);
        var responsaveis = Ordenar(partes.Select(parte => parte.Responsavel).Append(Responsavel.Voce).Distinct());
        // A coluna continua visível quando os valores das pessoas se cancelam no total.
        var exibidas = CategoriaDaFatura.Todas.Select(categoria => categoria.Nome).Where(categoria =>
            responsaveis.Any(responsavel => valores[(responsavel, categoria)].Sum() != 0)).ToArray();
        return [.. responsaveis.Select(responsavel => new Parte(responsavel,
            [.. exibidas.Select(categoria => (categoria, valores[(responsavel, categoria)].Sum()))]))];
    }

    private static TotalDoResponsavel ExibirTotal(Parte parte) => new(parte.Responsavel,
        [.. parte.Categorias.Select(item => new CategoriaExibida(item.Categoria, Dinheiro(item.Centavos)))],
        Dinheiro(parte.Categorias.Sum(item => item.Centavos)));

    private static CategoriaExibida[] TotalizarCategorias(Parte[] partes) =>
        [.. partes.SelectMany(parte => parte.Categorias).GroupBy(item => item.Categoria)
            .Select(categoria => new CategoriaExibida(categoria.Key, Dinheiro(categoria.Sum(item => item.Centavos))))];

    private static Responsavel[] Ordenar(IEnumerable<Responsavel> responsaveis) =>
        [.. responsaveis.OrderBy(item => item != Responsavel.Voce)
            .ThenBy(item => item.Nome, StringComparer.Create(Portugues, ignoreCase: true)).ThenBy(item => item.Id)];

    private static string ExibirCobertura(string situacao, int lancamentos, List<CartaoExibido> cartoes)
    {
        if (situacao == "indisponivel") return "Nenhum lançamento recebido do banco";
        var quantidade = lancamentos == 1 ? "1 lançamento" : $"{lancamentos} lançamentos";
        var totalCartoes = cartoes.Count == 1 ? "1 cartão" : $"{cartoes.Count} cartões";
        return situacao == "parcial"
            ? $"{quantidade} · recebidos {cartoes.Count(cartao => cartao.Subtotal is not null)} de {totalCartoes}"
            : $"{quantidade} em {cartoes.Count(cartao => cartao.Lancamentos.Count > 0)} de {totalCartoes}";
    }

    private static string? ExibirInstante(DateTimeOffset? instante) =>
        instante?.ToOffset(TimeSpan.FromHours(-3)).ToString("dd/MM/yyyy 'às' HH:mm", Portugues);

    internal static string NomeDoCartao(CicloBancario ciclo) =>
        ciclo.Final is null ? ciclo.Instituicao + " · Sem final" : ciclo.Instituicao + " •• " + ciclo.Final;

    /// <summary>A descrição como veio do banco, sem o número da parcela.</summary>
    internal static string NomeDaLoja(CobrancaBancaria cobranca) => Regex.Replace(cobranca.Descricao, @"\s+\d+/\d+$", "");

    internal static string ExibirMes(string mes) => Portugues.TextInfo.ToTitleCase(
        DateOnly.ParseExact(mes + "-01", "yyyy-MM-dd").ToString("MMMM 'de' yyyy", Portugues)).Replace(" De ", " de ");

    internal static ValorExibido Dinheiro(decimal centavos)
    {
        var valor = centavos / 100m;
        return new(valor.ToString("F2", CultureInfo.InvariantCulture),
            valor.ToString("C2", Portugues).Replace('\u00a0', ' '));
    }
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
