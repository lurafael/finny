using Finny.Domain;

namespace Finny.Application;

public sealed record OcorrenciaConciliavel(Guid Id, CobrancaBancaria Cobranca, IReadOnlyList<string> Referencias);
public sealed record DecisaoConciliacao(Guid Id, CobrancaBancaria Cobranca, bool IdentidadePendente);

public static class ConciliarCobrancas
{
    public static IReadOnlyList<DecisaoConciliacao> Resolver(
        IReadOnlyList<OcorrenciaConciliavel> persistidas, LeituraBancaria leitura, IReadOnlyList<CalculadaSalva> calculadas)
    {
        var novas = leitura.Cobrancas.DistinctBy(item => (item.Conexao, item.Referencia)).ToArray();
        var recebidas = novas.Select(item => (item.Conexao, item.Referencia)).ToHashSet();
        var porReferencia = persistidas.SelectMany(item => item.Referencias.Select(referencia =>
            new KeyValuePair<(string, string), Guid>((item.Cobranca.Conexao, referencia), item.Id)))
            .ToDictionary();

        var porInstituicao = persistidas
            .Where(item => !string.IsNullOrWhiteSpace(item.Cobranca.IdentificadorInstituicao))
            .GroupBy(item => ChaveInstituicao(item.Cobranca))
            .ToDictionary(grupo => grupo.Key, grupo => grupo.Select(item => item.Id).ToHashSet());

        var antigasPorAtributos = persistidas.ToLookup(item => Atributos(item.Cobranca));
        var novasPorAtributos = novas.ToLookup(Atributos);
        var origensCompletas = leitura.Cobertura.Where(item => item.Credito is not null && item.Completa)
            .Select(item => (item.Conexao, item.Credito)).ToHashSet();
        var decisoes = new List<DecisaoConciliacao>(novas.Length);
        foreach (var nova in novas.OrderByDescending(item => porReferencia.ContainsKey((item.Conexao, item.Referencia))))
        {
            var chaveInstituicao = ChaveInstituicao(nova);
            if (porReferencia.TryGetValue((nova.Conexao, nova.Referencia), out var exata))
            {
                decisoes.Add(new(exata, nova, false));
                RegistrarInstituicao(nova, exata, porInstituicao);
                continue;
            }

            if (porInstituicao.TryGetValue(chaveInstituicao, out var daInstituicao))
            {
                decisoes.Add(daInstituicao.Count == 1
                    ? new(daInstituicao.Single(), nova, false)
                    : new(Guid.NewGuid(), nova, true));
                continue;
            }

            var atributos = Atributos(nova);
            var antigas = antigasPorAtributos[atributos].Where(antiga =>
                Compativeis(nova, antiga.Cobranca) && !antiga.Referencias.Any(referencia =>
                    recebidas.Contains((antiga.Cobranca.Conexao, referencia)))).ToArray();
            if (antigas.Length == 0)
            {
                var id = Guid.NewGuid();
                decisoes.Add(new(id, nova, false));
                RegistrarInstituicao(nova, id, porInstituicao);
                continue;
            }

            var candidata = antigas[0];
            var concorrentes = novasPorAtributos[atributos].Count(item =>
                !porReferencia.ContainsKey((item.Conexao, item.Referencia)) && Compativeis(item, candidata.Cobranca));
            var unica = antigas.Length == 1 && concorrentes == 1 && nova.Final is not null &&
                nova.Final == candidata.Cobranca.Final && string.IsNullOrWhiteSpace(nova.IdentificadorInstituicao) &&
                origensCompletas.Contains((nova.Conexao, nova.Credito));
            decisoes.Add(unica ? new(candidata.Id, nova, false) : new(Guid.NewGuid(), nova, true));
        }
        return AssumirCalculadas(decisoes, persistidas, calculadas);
    }

    /// <summary>
    /// A parcela que o banco envia pela primeira vez fica com a linha da calculada da mesma compra e número, mesmo que ela não
    /// conte mais. Se a compra não puder ser identificada, a cobrança entra em uma linha própria.
    /// </summary>
    private static List<DecisaoConciliacao> AssumirCalculadas(List<DecisaoConciliacao> decisoes,
        IReadOnlyList<OcorrenciaConciliavel> persistidas, IReadOnlyList<CalculadaSalva> calculadas)
    {
        if (calculadas.Count == 0) return decisoes;
        var salvas = persistidas.Select(item => item.Id).ToHashSet();
        var recebidas = decisoes.Select(item => item.Id).ToHashSet();
        var compras = new ComprasParceladas(persistidas.Where(item => !recebidas.Contains(item.Id)).Select(item => (item.Id, item.Cobranca))
            .Concat(decisoes.Where(item => !item.IdentidadePendente).Select(item => (item.Id, item.Cobranca))));
        return [.. decisoes.Select(decisao => !salvas.Contains(decisao.Id) && compras.De(decisao.Id) is { } compra &&
            CalculadaSalva.Encontrar(calculadas, compra, decisao.Cobranca.Parcela) is { } calculada
                ? decisao with { Id = calculada.Id } : decisao)];
    }

    private static void RegistrarInstituicao(CobrancaBancaria cobranca, Guid id,
        Dictionary<(string, string, string?), HashSet<Guid>> registros)
    {
        if (string.IsNullOrWhiteSpace(cobranca.IdentificadorInstituicao)) return;
        var chave = ChaveInstituicao(cobranca);
        if (!registros.TryGetValue(chave, out var ocorrencias)) registros[chave] = ocorrencias = [];
        ocorrencias.Add(id);
    }

    private static (string, string, string?) ChaveInstituicao(CobrancaBancaria item) =>
        (item.Conexao, item.Credito, item.IdentificadorInstituicao);

    private static (string, string, DateOnly, long, string) Atributos(CobrancaBancaria item) =>
        (item.Conexao, item.Credito, item.Data, item.Centavos,
            TextoBancario.Normalizar(item.DescricaoOrigem ?? item.Descricao));

    private static bool Compativeis(CobrancaBancaria nova, CobrancaBancaria antiga) =>
        (nova.Final is null || antiga.Final is null || antiga.Final == nova.Final) &&
        (nova.IdentificadorInstituicao is null || antiga.IdentificadorInstituicao is null ||
            antiga.IdentificadorInstituicao == nova.IdentificadorInstituicao) &&
        (nova.Parcela is null || antiga.Parcela is null || antiga.Parcela == nova.Parcela) &&
        (nova.TotalParcelas is null || antiga.TotalParcelas is null || antiga.TotalParcelas == nova.TotalParcelas);
}
