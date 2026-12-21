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
}

public sealed record Ocorrencia(Guid Id, CobrancaBancaria Cobranca, string? MotivoPendente = null,
    bool Manual = false, bool Sugestao = false);
public sealed record LeituraPersistida(
    DateTimeOffset? UltimaLeituraUtil, IReadOnlyList<CicloBancario> Ciclos,
    IReadOnlyList<Ocorrencia> Cobrancas, IReadOnlyList<CoberturaBancaria> Cobertura,
    bool HouveDadosNaTentativa, DateTimeOffset? UltimaTentativa);

public sealed record ValorExibido([property: JsonPropertyName("decimal")] string Decimal, string Formatado);
public sealed record CoberturaExibida(string Origem, string Situacao, string? Motivo);
public sealed record CategoriaExibida(string Nome, ValorExibido Valor);
public sealed record LancamentoExibido(Guid Id, string Descricao, string Data, string Tipo, ValorExibido Valor,
    bool Manual = false, bool Sugestao = false, bool EmConferencia = false, bool Pendente = false,
    IReadOnlyList<LancamentoExibido>? Itens = null);
public sealed record CartaoExibido(
    string Id, string Nome, string? Bandeira, ValorExibido? Subtotal, string Situacao,
    string? VencimentoExibicao, IReadOnlyList<LancamentoExibido> Lancamentos, bool SemResponsavel = true);
public sealed record FaturaAberta(
    string Situacao, string? Vencimento, string? VencimentoExibicao, DateTimeOffset? UltimaLeituraUtil,
    string? UltimaLeituraExibicao, IReadOnlyList<CoberturaExibida> Cobertura,
    ValorExibido? Total, IReadOnlyList<CartaoExibido> Cartoes,
    string? CoberturaExibicao = null, string? UltimaTentativaExibicao = null,
    IReadOnlyList<CategoriaExibida>? Categorias = null);

public sealed class ConsultarFaturas(ILeiturasFatura leituras)
{
    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    public async Task<FaturaAberta> ExecutarAsync(ContaId conta, CancellationToken cancelamento)
    {
        var leitura = await leituras.ConsultarAsync(conta, cancelamento);
        if (leitura is null)
            return new("primeiraLeitura", null, null, null, null, [], null, []);

        var mes = MesAberto(leitura);
        var ciclos = leitura.Ciclos.Where(ciclo => ciclo.Aberto && ciclo.Mes == mes)
            .OrderBy(ciclo => ciclo.Instituicao, StringComparer.Create(Portugues, ignoreCase: true))
            .ThenBy(ciclo => ciclo.Final, StringComparer.Ordinal).ToArray();
        var itens = LancamentosAbertos(leitura, mes)
            .ToLookup(item => (item.Cobranca.Conexao, item.Cobranca.Credito, item.Cobranca.Final));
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

        var cartoes = new List<CartaoExibido>(ciclos.Length);
        var temValor = false;
        var lancamentosDoRecorte = new List<Ocorrencia>();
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
            lancamentosDoRecorte.AddRange(linhas);
            temValor |= valorConhecido;
            var emConferencia = leitura.Cobrancas.Where(item => item.Manual && item.MotivoPendente is not null &&
                item.Cobranca.Mes == mes && item.Cobranca.Conexao == ciclo.Conexao &&
                item.Cobranca.Credito == ciclo.Credito && item.Cobranca.Final == ciclo.Final);
            cartoes.Add(PrepararCartao(ciclo, linhas, emConferencia, valorConhecido ? Dinheiro(subtotal) : null,
                problemas ? valorConhecido ? "parcial" : "indisponivel" : "completa"));
        }

        var total = temValor ? Dinheiro(lancamentosDoRecorte.Sum(item => (decimal)item.Cobranca.Centavos)) : null;
        var situacao = total is null ? "indisponivel"
            : !leitura.HouveDadosNaTentativa && leitura.UltimaLeituraUtil is not null ? "falhaComDados"
            : cobertura.Any(origem => origem.Situacao != "completa") ? "parcial" : "completa";
        var exibicao = mes is null ? null : DateOnly.ParseExact(mes + "-01", "yyyy-MM-dd")
            .ToString("MMMM 'de' yyyy", Portugues);
        var instante = leitura.UltimaLeituraUtil;
        return new(situacao, mes,
            exibicao is null ? null : Portugues.TextInfo.ToTitleCase(exibicao).Replace(" De ", " de "),
            instante, ExibirInstante(instante), cobertura.Distinct().ToArray(), total, cartoes,
            ExibirCobertura(situacao, lancamentosDoRecorte.Count, cartoes), ExibirInstante(leitura.UltimaTentativa),
            TotalizarCategorias(lancamentosDoRecorte));
    }

    public static string? MesAberto(LeituraPersistida leitura) =>
        leitura.Ciclos.Where(ciclo => ciclo.Aberto).Select(ciclo => ciclo.Mes).Order(StringComparer.Ordinal).FirstOrDefault();

    public static IEnumerable<Ocorrencia> LancamentosAbertos(LeituraPersistida leitura, string? mes) =>
        leitura.Cobrancas.Where(item => item.MotivoPendente is null && item.Cobranca.Mes == mes &&
            item.Cobranca.FaturaOficial is null && item.Cobranca.Natureza != Natureza.Pagamento);

    public static Ocorrencia[] OrdenarLancamentos(IEnumerable<Ocorrencia> cobrancas) =>
        cobrancas.OrderByDescending(item => item.Cobranca.Data).ThenBy(item => item.Id).ToArray();

    private static CartaoExibido PrepararCartao(
        CicloBancario ciclo, IEnumerable<Ocorrencia> cobrancas, IEnumerable<Ocorrencia> emConferencia,
        ValorExibido? subtotal, string situacao)
    {
        var linhas = EstornosParcelados.Organizar(OrdenarLancamentos(cobrancas))
            .Select(bloco => bloco.Agrupado ? ExibirCompra(bloco) : ExibirLancamento(bloco.Itens[0]))
            .Concat(emConferencia.Select(ExibirLancamento)).ToArray();
        var nome = ciclo.Final is null ? ciclo.Instituicao + " · Sem final" : ciclo.Instituicao + " •• " + ciclo.Final;
        return new($"{ciclo.Conexao}/{ciclo.Credito}/{ciclo.Final}", nome, ciclo.Bandeira,
            subtotal, situacao,
            ciclo.Vencimento?.ToString("dd/MM/yyyy", Portugues), linhas);
    }

    private static LancamentoExibido ExibirCompra(EstornosParcelados.Bloco bloco)
    {
        var compra = bloco.Itens[0];
        var contabilizados = bloco.Contabilizados.ToArray();
        var estornos = contabilizados.Count(item => item.Cobranca.Natureza == Natureza.Estorno);
        var parcelas = contabilizados.Length - estornos;
        var loja = Regex.Replace(compra.Cobranca.Descricao, @"\s+\d+/\d+$", "");
        return ExibirLancamento(compra) with
        {
            Descricao = loja,
            Tipo = (parcelas == 1 ? "1 parcela" : $"{parcelas} parcelas") + " · " +
                (estornos == 1 ? "1 estorno" : $"{estornos} estornos"),
            Valor = Dinheiro(contabilizados.Sum(item => (decimal)item.Cobranca.Centavos)),
            Pendente = bloco.Pendente,
            Itens = bloco.Itens.Select(ExibirLancamento).ToArray(),
        };
    }

    private static LancamentoExibido ExibirLancamento(Ocorrencia item)
    {
        var cobranca = item.Cobranca;
        var tipoParcelado = cobranca.Natureza == Natureza.Estorno ? "Estorno" : "Parcela";
        return new(item.Id, cobranca.Descricao,
            cobranca.TotalParcelas > 1 && cobranca.DataCompra is { } compra
                ? compra.ToString("'Compra' dd/MM/yyyy", Portugues)
                : cobranca.Data.ToString("dd/MM/yyyy", Portugues),
            cobranca is { Parcela: int parcela, TotalParcelas: int total }
                ? $"{tipoParcelado} {parcela}/{total}"
                : cobranca.Natureza is Natureza.Compra ? "Compra do mês" : cobranca.Natureza.ToString(),
            Dinheiro(cobranca.Centavos), item.Manual, item.Sugestao,
            EmConferencia: item.Manual && item.MotivoPendente is not null);
    }

    private static IReadOnlyList<CategoriaExibida> TotalizarCategorias(IEnumerable<Ocorrencia> lancamentos)
    {
        var grupos = lancamentos.ToLookup(item => item.Cobranca.Natureza is Natureza.Estorno or Natureza.Encargo
            ? 2 : item.Cobranca.TotalParcelas > 1 ? 0 : 1);
        string[] nomes = ["Parcelados e recorrentes", "Compras do mês", "Estornos e encargos"];
        return nomes.Select((nome, indice) => new CategoriaExibida(nome,
                Dinheiro(grupos[indice].Sum(item => (decimal)item.Cobranca.Centavos))))
            .Where(categoria => categoria.Valor.Decimal != "0.00").ToArray();
    }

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

    private static ValorExibido Dinheiro(decimal centavos)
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
