using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Finny.Application;
using Finny.Domain;

namespace Finny.Infrastructure;

public sealed record ConfiguracaoPluggy(string? ClientId, string? ClientSecret, IReadOnlyList<string> Conexoes)
{
    public bool Disponivel => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret)
        && Conexoes.Count > 0;
}

public sealed class SessaoPluggy(ConfiguracaoPluggy configuracao, TimeProvider relogio)
{
    private readonly SemaphoreSlim acesso = new(1, 1);
    private string? chave;
    private DateTimeOffset expira;

    internal async Task<string> ObterAsync(HttpClient http, CancellationToken cancelamento)
    {
        await acesso.WaitAsync(cancelamento);
        try
        {
            if (chave is not null && relogio.GetUtcNow() < expira) return chave;

            using var autorizar = new HttpRequestMessage(HttpMethod.Post, "/auth")
            {
                Content = JsonContent.Create(new { configuracao.ClientId, configuracao.ClientSecret },
                    options: JsonSerializerOptions.Web),
            };
            using var resposta = await http.SendAsync(autorizar, cancelamento);
            resposta.EnsureSuccessStatusCode();
            var dados = await resposta.Content.ReadFromJsonAsync<RespostaChave>(cancelamento);
            if (string.IsNullOrWhiteSpace(dados?.ApiKey)) throw new InvalidDataException();
            chave = dados.ApiKey;
            expira = relogio.GetUtcNow().AddHours(1);
            return chave;
        }
        finally
        {
            acesso.Release();
        }
    }

    private sealed record RespostaChave(string? ApiKey);
}

public sealed class PluggyOrigem(
    HttpClient http, ConfiguracaoPluggy configuracao, SessaoPluggy sessao, TimeProvider relogio) : IOrigemCobrancas
{
    private const int LimitePaginas = 100;

    public async Task<LeituraBancaria> LerAsync(CancellationToken cancelamento)
    {
        if (!configuracao.Disponivel)
            return new([], [], [new("local", null, "Pluggy", false, "Configuração da Pluggy incompleta.")]);

        string chave;
        try
        {
            chave = await sessao.ObterAsync(http, cancelamento);
        }
        catch (Exception erro) when (FalhaDaOrigem(erro, cancelamento))
        {
            return new([], [], [new("local", null, "Pluggy", false, Motivo(erro))]);
        }

        var ciclos = new List<CicloBancario>();
        var cobrancas = new List<CobrancaBancaria>();
        var cobertura = new List<CoberturaBancaria>();
        for (var indice = 0; indice < configuracao.Conexoes.Count; indice++)
        {
            var conexao = configuracao.Conexoes[indice];
            var nomeConexao = $"Conexão {indice + 1}";
            var contas = await ListarAsync<ContaPluggy>("/accounts", "itemId", conexao, chave, false, cancelamento);
            if (contas.Motivo is not null)
                cobertura.Add(new(conexao, null, nomeConexao, false, contas.Motivo));

            var nomeBanco = contas.Itens.FirstOrDefault(conta => conta.Type == "BANK")?.Name;
            foreach (var conta in contas.Itens.Where(item => item.Subtype == "CREDIT_CARD").DistinctBy(item => item.Id))
            {
                if (string.IsNullOrWhiteSpace(conta.Id))
                {
                    cobertura.Add(new(conexao, null, nomeConexao, false, "Conta de crédito sem referência."));
                    continue;
                }
                var nome = nomeBanco ?? conta.MarketingName ?? conta.Name ?? nomeConexao;
                var leitura = await LerContaAsync(conexao, conta, nome, chave, cancelamento);
                ciclos.AddRange(leitura.Ciclos);
                cobrancas.AddRange(leitura.Cobrancas);
                cobertura.AddRange(leitura.Cobertura);
            }
            if (contas.Motivo is null && !contas.Itens.Any(item => item.Subtype == "CREDIT_CARD"))
                cobertura.Add(new(conexao, null, nomeConexao, false, "Nenhuma conta de cartão foi recebida."));
        }
        return new(ciclos, cobrancas, cobertura);
    }

    private async Task<LeituraBancaria> LerContaAsync(
        string conexao, ContaPluggy conta, string nome, string chave, CancellationToken cancelamento)
    {
        var credito = conta.Id!;
        var faturas = await ListarAsync<FaturaPluggy>("/bills", "accountId", credito, chave, false, cancelamento);
        var transacoes = await ListarAsync<TransacaoPluggy>("/v2/transactions", "accountId", credito, chave, true, cancelamento);
        var oficiais = new Dictionary<string, DateOnly>(StringComparer.Ordinal);
        var motivo = faturas.Motivo ?? transacoes.Motivo;
        foreach (var fatura in faturas.Itens)
        {
            if (string.IsNullOrWhiteSpace(fatura.Id) || DataCivil(fatura.DueDate) is not { } data)
            {
                motivo ??= "A origem devolveu uma fatura sem referência ou vencimento.";
                continue;
            }
            oficiais.TryAdd(fatura.Id, data);
        }

        var fechados = oficiais.Values.Select(Mes).ToHashSet(StringComparer.Ordinal);
        var cartoes = new Dictionary<string, string?>(StringComparer.Ordinal);
        cartoes[Final(conta.Number) ?? ""] = Bandeira(conta.CreditData?.Brand);
        foreach (var adicional in conta.CreditData?.AdditionalCards ?? [])
        {
            if (adicional is null)
            {
                motivo ??= "A origem retornou um cartão adicional inválido.";
                continue;
            }
            if (Final(adicional.Number) is { } final) cartoes[final] = Bandeira(adicional.Brand);
        }

        var cobrancas = new List<CobrancaBancaria>();
        foreach (var transacao in transacoes.Itens)
        {
            if (Normalizar(conexao, conta, transacao, oficiais, fechados, faturas.Motivo is null) is not { } cobranca)
            {
                motivo ??= "A origem devolveu um lançamento inválido.";
                continue;
            }
            cobrancas.Add(cobranca);
            if (cobranca.FaturaOficial is null && cobranca.Mes is not null)
                cartoes.TryAdd(cobranca.Final ?? "", cobranca.Bandeira);
        }

        var periodos = cobrancas.Where(cobranca => cobranca.FaturaOficial is null && cobranca.Mes is not null)
            .Select(cobranca => cobranca.Mes!).ToHashSet(StringComparer.Ordinal);
        var vencimento = DataCivil(conta.CreditData?.BalanceDueDate);
        var fechamento = DataCivil(conta.CreditData?.BalanceCloseDate);
        var hoje = DateOnly.FromDateTime(relogio.GetUtcNow().ToOffset(TimeSpan.FromHours(-3)).DateTime);
        if (faturas.Motivo is null && vencimento is { } dia && fechamento is { } fecha &&
            fecha >= hoje && fecha <= dia && !fechados.Contains(Mes(dia)))
            periodos.Add(Mes(dia));

        var ciclos = new List<CicloBancario>();
        foreach (var oficial in oficiais.Values.DistinctBy(Mes))
            ciclos.Add(new(conexao, credito, nome, null, null, Mes(oficial), oficial, Aberto: false));
        foreach (var periodo in periodos)
        {
            foreach (var (final, bandeira) in cartoes)
                ciclos.Add(new(conexao, credito, nome, final == "" ? null : final, bandeira, periodo,
                    vencimento is { } d && Mes(d) == periodo ? d : null));
        }
        return new(ciclos, cobrancas, [new(conexao, credito, nome, motivo is null, motivo)]);
    }

    private async Task<ResultadoPaginas<T>> ListarAsync<T>(
        string caminho, string campo, string valor, string chave, bool cursor, CancellationToken cancelamento)
    {
        var itens = new List<T>();
        var query = $"?{campo}={Uri.EscapeDataString(valor)}";
        var visitados = new HashSet<string>(StringComparer.Ordinal);
        string? motivo = null;
        try
        {
            for (var pagina = 1; pagina <= LimitePaginas; pagina++)
            {
                using var pedido = new HttpRequestMessage(HttpMethod.Get,
                    caminho + query + (cursor ? "" : $"&page={pagina}"));
                pedido.Headers.Add("X-API-KEY", chave);
                using var resposta = await http.SendAsync(pedido, cancelamento);
                resposta.EnsureSuccessStatusCode();
                var dados = await resposta.Content.ReadFromJsonAsync<Pagina<JsonElement>>(cancelamento);
                if (dados?.Results is null) throw new InvalidDataException();
                foreach (var bruto in dados.Results)
                {
                    try
                    {
                        if (bruto.ValueKind != JsonValueKind.Object || bruto.Deserialize<T>(JsonSerializerOptions.Web) is not { } item)
                        {
                            motivo ??= "A origem retornou um registro inválido.";
                            continue;
                        }
                        itens.Add(item);
                    }
                    catch (JsonException)
                    {
                        motivo ??= "A origem retornou um registro inválido.";
                    }
                }
                if (!cursor)
                {
                    if (dados.TotalPages is null or < 0) throw new InvalidDataException();
                    if (pagina >= dados.TotalPages) return new(itens, motivo);
                    continue;
                }
                if (string.IsNullOrEmpty(dados.Next)) return new(itens, motivo);
                if (!dados.Next.StartsWith('?') || !visitados.Add(dados.Next)) throw new InvalidDataException();
                query = dados.Next;
            }
            return new(itens, "Limite de páginas atingido.");
        }
        catch (Exception erro) when (FalhaDaOrigem(erro, cancelamento))
        {
            return new(itens, Motivo(erro));
        }
    }

    private static CobrancaBancaria? Normalizar(
        string conexao, ContaPluggy conta, TransacaoPluggy tx, Dictionary<string, DateOnly> oficiais,
        HashSet<string> fechados, bool listaFaturasCompleta)
    {
        var moeda = tx.CurrencyCode == "BRL" ? tx.Amount
            : conta.CurrencyCode == "BRL" ? tx.AmountInAccountCurrency : null;
        if (string.IsNullOrWhiteSpace(tx.Id) || DataCivil(tx.Date) is not { } data ||
            moeda is not decimal valor || Math.Abs(valor) > long.MaxValue / 100m)
            return null;

        var meta = tx.CreditCardMetadata;
        var oficial = meta?.BillId;
        string? mes = null;
        if (!string.IsNullOrWhiteSpace(oficial))
        {
            if (oficiais.TryGetValue(oficial, out var vencimento)) mes = Mes(vencimento);
        }
        else if (listaFaturasCompleta && tx.Status == "PENDING" && Periodo(meta?.BillForecastDate) is { } previsto &&
            !fechados.Contains(previsto))
            mes = previsto;

        var descricao = string.IsNullOrWhiteSpace(tx.Description) ? "Lançamento do cartão" : tx.Description;
        var centavos = (long)Math.Round(valor * 100m, MidpointRounding.AwayFromZero);
        var normalizada = TextoBancario.Normalizar(tx.DescriptionRaw ?? descricao);
        var natureza = Classificar(tx, normalizada, centavos);
        if (natureza is Natureza.Estorno or Natureza.Pagamento) centavos = -Math.Abs(centavos);
        else centavos = Math.Abs(centavos);

        var final = Final(meta?.CardNumber);
        var bandeira = final is not null && final == Final(conta.Number) ? Bandeira(conta.CreditData?.Brand) : null;
        return new(conexao, conta.Id!, tx.Id, tx.ProviderId, final, bandeira, descricao, data, centavos, natureza,
            mes, oficial, meta?.InstallmentNumber, meta?.TotalInstallments, tx.DescriptionRaw,
            DataCivil(meta?.PurchaseDate));
    }

    private static Natureza Classificar(TransacaoPluggy tx, string descricao, long centavos)
    {
        if (centavos < 0 && (tx.OperationType == "PAGAMENTO_FATURA" || tx.Category == "Credit card payment" ||
            Regex.IsMatch(descricao, @"^PAGAMENTO ON[ -]?LINE$") ||
            Regex.IsMatch(descricao, @"^(PAGAMENTO (DE |DA )?FATURA|PAGAMENTO RECEBIDO|PAGAMENTO EM |PAGAMENTO COM SALDO|DEB(ITO)?\.? AUTOM.{0,12}\bFATURA)")))
            return Natureza.Pagamento;
        if (tx.OperationType is "ESTORNO" or "CASHBACK" || tx.Type == "CREDIT" || centavos < 0)
            return Natureza.Estorno;
        if (tx.OperationType is "TARIFA" || tx.CreditCardMetadata?.FeeType is not null ||
            Regex.IsMatch(descricao, @"\b(IOF|JUROS|ENCARGOS|ANUIDADE)\b"))
            return Natureza.Encargo;
        return Natureza.Compra;
    }

    private static bool FalhaDaOrigem(Exception erro, CancellationToken cancelamento) =>
        erro is HttpRequestException or JsonException or InvalidDataException ||
        (erro is OperationCanceledException && !cancelamento.IsCancellationRequested);

    private static string Motivo(Exception erro) => erro switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => "Limite da Pluggy atingido.",
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized } => "Acesso à origem indisponível.",
        OperationCanceledException => "A Pluggy não respondeu no prazo.",
        JsonException or InvalidDataException => "A Pluggy devolveu dados incompletos ou inválidos.",
        _ => "Não deu para ler os dados da Pluggy.",
    };

    private static string? Final(string? numero)
    {
        var digitos = string.Concat((numero ?? "").Where(char.IsAsciiDigit));
        return digitos.Length < 4 ? null : digitos[^4..];
    }

    private static string? Bandeira(string? valor) => valor is null or "" or "OTHER" ? null : valor;
    private static string Mes(DateOnly data) => data.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    private static DateOnly? DataCivil(string? valor) =>
        valor is { Length: >= 10 } && DateOnly.TryParseExact(valor[..10], "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var data) ? data : null;
    private static string? Periodo(string? valor) =>
        valor?.Length == 7 && DataCivil(valor + "-01") is not null ? valor : null;

    private sealed record ResultadoPaginas<T>(IReadOnlyList<T> Itens, string? Motivo);
    private sealed record Pagina<T>(T[]? Results, int? TotalPages, string? Next);
    private sealed record ContaPluggy(string? Id, string? Type, string? Subtype, string? Name,
        string? MarketingName, string? Number, string? CurrencyCode, DadosCredito? CreditData);
    private sealed record DadosCredito(string? Brand, string? BalanceDueDate, string? BalanceCloseDate, CartaoAdicional[]? AdditionalCards);
    private sealed record CartaoAdicional(string? Number, string? Brand);
    private sealed record FaturaPluggy(string? Id, string? DueDate);
    private sealed record TransacaoPluggy(string? Id, string? ProviderId, string? Description, string? DescriptionRaw,
        string? Date, decimal? Amount, decimal? AmountInAccountCurrency, string? CurrencyCode,
        string? Type, string? Status, string? Category, string? OperationType, MetadadosCartao? CreditCardMetadata);
    private sealed record MetadadosCartao(string? BillId, string? BillForecastDate, string? CardNumber,
        string? FeeType, int? InstallmentNumber, int? TotalInstallments, string? PurchaseDate);
}
