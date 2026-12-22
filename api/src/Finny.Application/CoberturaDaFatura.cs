using Finny.Domain;

namespace Finny.Application;

/// <summary>O que a leitura do banco permite afirmar sobre um cartão.</summary>
internal sealed record EstadoDoCartao(bool ValorConhecido, bool Completo)
{
    public string Situacao => Completo ? "completa" : ValorConhecido ? "parcial" : "indisponivel";
}

/// <summary>A cobertura de um conjunto de cartões, com a data da leitura que sustenta os valores dele.</summary>
internal sealed record CoberturaDaFatura(IReadOnlyList<CoberturaExibida> Origens,
    IReadOnlyDictionary<ChaveDoCartao, EstadoDoCartao> Cartoes, bool HouveDadosNaTentativa, DateTimeOffset? UltimaLeituraUtil)
{
    public string Situar(bool temValor) => !temValor ? "indisponivel"
        : !HouveDadosNaTentativa && UltimaLeituraUtil is not null ? "falhaComDados"
        : Origens.Any(origem => origem.Situacao != "completa") ? "parcial" : "completa";

    /// <summary>
    /// A cobertura da Geral considera todas as origens e a última leitura da conta. Uma pendência avisa pela origem inteira,
    /// mas só muda o estado dos cartões que ela afeta.
    /// </summary>
    public static CoberturaDaFatura Integral(LeituraPersistida leitura, string? mes, IReadOnlyList<CicloBancario> ciclos,
        ILookup<ChaveDoCartao, Ocorrencia> linhas)
    {
        var pendentes = CobrancasPendentes.DoVencimento(leitura.Cobrancas, mes).ToArray();
        var origens = leitura.Cobertura.ToLookup(origem => (origem.Conexao, origem.Credito));
        var exibidas = leitura.Cobertura.Select(Exibir).ToList();
        foreach (var grupo in pendentes.GroupBy(item => (item.Cobranca.Conexao, item.Cobranca.Credito)))
        {
            var nome = origens[(grupo.Key.Conexao, grupo.Key.Credito)].FirstOrDefault()?.Nome ??
                ciclos.FirstOrDefault(ciclo => ciclo.Conexao == grupo.Key.Conexao && ciclo.Credito == grupo.Key.Credito)?.Banco ?? "Pluggy";
            exibidas.AddRange(Explicar(leitura, mes, nome, grupo));
        }

        var cartoes = new Dictionary<ChaveDoCartao, EstadoDoCartao>();
        foreach (var ciclo in ciclos)
        {
            var chave = ChaveDoCartao.De(ciclo);
            var origensDoCartao = origens[(ciclo.Conexao, ciclo.Credito)];
            var temPendencia = pendentes.Any(item => CobrancasPendentes.Afeta(item, chave));
            if (!origensDoCartao.Any() && !exibidas.Any(origem => origem.Origem == ciclo.Banco && origem.Situacao != "completa"))
                exibidas.Add(SemRetorno(ciclo));
            cartoes[chave] = new(linhas[chave].Any() || (ciclo.DadosConfirmados && !temPendencia),
                !temPendencia && origens[(ciclo.Conexao, null)].All(origem => origem.Completa) &&
                origensDoCartao.Any(origem => origem.Completa));
        }
        return new([.. exibidas.Distinct()], cartoes, leitura.HouveDadosNaTentativa, leitura.UltimaLeituraUtil);
    }

    /// <summary>
    /// A cobertura de alguns cartões usa só o que afeta cada um. Um cartão que a última atualização não trouxe conserva
    /// os dados e a data dele, mesmo que outro cartão tenha acabado de ser lido.
    /// </summary>
    public static CoberturaDaFatura DosCartoes(LeituraPersistida leitura, string? mes, IReadOnlyList<CicloBancario> ciclos,
        ILookup<ChaveDoCartao, Ocorrencia> linhas)
    {
        var pendentes = CobrancasPendentes.DoVencimento(leitura.Cobrancas, mes).ToArray();
        var exibidas = new List<CoberturaExibida>();
        var cartoes = new Dictionary<ChaveDoCartao, EstadoDoCartao>();
        foreach (var ciclo in ciclos)
        {
            var chave = ChaveDoCartao.De(ciclo);
            var origens = leitura.Cobertura.Where(origem => origem.Conexao == ciclo.Conexao &&
                (origem.Credito == ciclo.Credito || (origem.Credito is null && !origem.Completa))).ToArray();
            var pendencias = pendentes.Where(item => CobrancasPendentes.Afeta(item, chave)).ToArray();
            var lidoAgora = MesmoInstante(ciclo.UltimaLeituraConfirmada, leitura.UltimaTentativa);
            var origemCompleta = origens.Any(origem => origem.Completa) && origens.All(origem => origem.Completa);

            exibidas.AddRange(origens.Select(Exibir));
            exibidas.AddRange(Explicar(leitura, mes, origens.FirstOrDefault()?.Nome ?? ciclo.Banco, pendencias));
            if (origens.Length == 0) exibidas.Add(SemRetorno(ciclo));
            else if (origemCompleta && !lidoAgora)
                exibidas.Add(new(ciclo.Banco, "parcial", ciclo.UltimaLeituraUtil is null
                    ? "Atualize os dados do banco para conferir este cartão." : "A última atualização não trouxe este cartão."));

            var vazioConfirmado = pendencias.Length == 0 && ciclo is { UltimaLeituraUtil: not null, UltimaLeituraConfirmada: not null };
            cartoes[chave] = new(linhas[chave].Any() || vazioConfirmado, origemCompleta && lidoAgora && pendencias.Length == 0);
        }

        // Sem data em um dos cartões, nenhuma data representa o valor inteiro.
        var datas = ciclos.Where(ciclo => cartoes[ChaveDoCartao.De(ciclo)].ValorConhecido).Select(ciclo => ciclo.UltimaLeituraUtil).ToArray();
        return new([.. exibidas.Distinct()], cartoes,
            ciclos.Any(ciclo => MesmoInstante(ciclo.UltimaLeituraUtil, leitura.UltimaTentativa)),
            datas.Contains(null) ? null : datas.Min());
    }

    private static CoberturaExibida Exibir(CoberturaBancaria origem) =>
        new(NomeDoBanco.De(origem.Nome), origem.Completa ? "completa" : "indisponivel", origem.Motivo);

    private static CoberturaExibida SemRetorno(CicloBancario ciclo) =>
        new(ciclo.Banco, "indisponivel", "A origem não retornou os dados da conta de crédito.");

    private static IEnumerable<CoberturaExibida> Explicar(
        LeituraPersistida leitura, string? mes, string origem, IEnumerable<Ocorrencia> pendentes) =>
        pendentes.GroupBy(item => item.MotivoPendente).Select(motivo => new CoberturaExibida(NomeDoBanco.De(origem), "parcial",
            motivo.Key == "identidade" ? "Há cobranças aguardando conciliação." : "Há cobranças aguardando confirmação do vencimento.",
            mes is not null && motivo.All(item => ComprasSemVencimento.AceitaResposta(leitura, item, mes))));

    /// <summary>Os instantes por cartão são gravados em milissegundos.</summary>
    private static bool MesmoInstante(DateTimeOffset? cartao, DateTimeOffset? tentativa) =>
        cartao is not null && cartao.Value.ToUnixTimeMilliseconds() == tentativa?.ToUnixTimeMilliseconds();
}

/// <summary>As cobranças que ainda não entraram na fatura, à espera do banco ou da conciliação.</summary>
public static class CobrancasPendentes
{
    /// <summary>As que podem pertencer ao vencimento. A pessoa pode ter respondido que uma delas é de outra fatura.</summary>
    public static IEnumerable<Ocorrencia> DoVencimento(IEnumerable<Ocorrencia> cobrancas, string? mes) =>
        cobrancas.Where(item => item.MotivoPendente is not null &&
            item.Cobranca.Natureza != Natureza.Pagamento && (item.Cobranca.Mes is null || item.Cobranca.Mes == mes) &&
            !(item.MotivoPendente == ComprasSemVencimento.Motivo && item.Resposta is { DaFatura: false } resposta && resposta.Mes == mes));

    /// <summary>Uma cobrança sem final pode ser de qualquer cartão da conta de crédito.</summary>
    public static bool Afeta(Ocorrencia pendente, ChaveDoCartao cartao) => pendente.Cobranca.Conexao == cartao.Conexao &&
        pendente.Cobranca.Credito == cartao.Credito && (string.IsNullOrEmpty(pendente.Cobranca.Final) || pendente.Cobranca.Final == cartao.Final);
}
