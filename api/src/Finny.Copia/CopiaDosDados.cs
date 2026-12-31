using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Finny.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Finny.Copia;

/// <summary>A cópia não foi feita, e o banco novo ficou como estava.</summary>
internal sealed class CopiaRecusada(string motivo) : Exception(motivo);

internal sealed record ResultadoDaCopia(IReadOnlyDictionary<string, int> LinhasPorTabela, int MesesConferidos);

/// <summary>
/// Leva os dados do SQLite para um Postgres vazio. Tudo acontece em uma transação, que só é confirmada depois de os dois bancos
/// darem as mesmas linhas, com o mesmo conteúdo, e os mesmos totais.
/// </summary>
internal static class CopiaDosDados
{
    /// <summary>Tabelas que o SQLite não tinha. As chaves antigas só abrem no computador em que nasceram.</summary>
    private static readonly HashSet<string> SoNoNovo = ["chaves_de_protecao", "tentativas_de_login"];

    private const string SemVencimento = "sem vencimento";

    public static async Task<ResultadoDaCopia> ExecutarAsync(string arquivo, BancoFinny novo, CancellationToken cancelamento)
    {
        await using var antigo = await BancoAntigo.AbrirAsync(arquivo, cancelamento);
        await ArredondarInstantesAsync(antigo, cancelamento);
        await novo.Database.MigrateAsync(cancelamento);
        await using var transacao = await novo.EntrarNaFilaAsync("copia", cancelamento);

        var linhas = new Dictionary<string, string[]>();
        foreach (var tabela in Tabelas(novo))
        {
            if (await LerAsync(novo, tabela.Classe, cancelamento) is { Length: > 0 })
                throw new CopiaRecusada($"O banco novo já tem dados em {tabela.Nome}. A cópia só começa em um banco vazio.");
            var antigas = await LerAsync(antigo, tabela.Classe, cancelamento);
            novo.AddRange(antigas);
            linhas[tabela.Nome] = Conteudo(antigas);
        }
        await novo.SaveChangesAsync(cancelamento);
        novo.ChangeTracker.Clear();

        foreach (var tabela in Tabelas(novo))
        {
            var copiadas = Conteudo(await LerAsync(novo, tabela.Classe, cancelamento));
            if (copiadas.Length != linhas[tabela.Nome].Length)
                throw new CopiaRecusada($"{tabela.Nome} tinha {linhas[tabela.Nome].Length} linhas e ficou com {copiadas.Length}.");
            if (!copiadas.SequenceEqual(linhas[tabela.Nome]))
                throw new CopiaRecusada($"Uma linha de {tabela.Nome} ficou diferente no banco novo.");
        }
        var meses = await ConferirTotaisAsync(antigo, novo, cancelamento);
        await transacao.CommitAsync(cancelamento);
        return new(linhas.ToDictionary(item => item.Key, item => item.Value.Length), meses);
    }

    /// <summary>
    /// Monta a fatura de cada mês com os dois bancos, pelas regras da própria tela. A comparação inclui o total do mês, o de cada
    /// pessoa, o subtotal de cada cartão e cada lançamento.
    /// </summary>
    private static async Task<int> ConferirTotaisAsync(BancoFinny antigo, BancoFinny novo, CancellationToken cancelamento)
    {
        var meses = 0;
        foreach (var conta in await antigo.Contas.Select(item => new ContaId(item.Id)).ToListAsync(cancelamento))
        {
            // Com todas as conexões, a leitura inclui também as parcelas que o Finny completou.
            var conexoes = await antigo.Ciclos.Where(item => item.ContaId == conta.Valor).Select(item => item.Conexao).Distinct().ToArrayAsync(cancelamento);
            var antes = (await Leituras(antigo, conexoes).LerAsync(conta, cancelamento))!;
            var depois = (await Leituras(novo, conexoes).LerAsync(conta, cancelamento))!;
            foreach (var mes in antes.Ciclos.Select(ciclo => ciclo.Mes).Concat(antes.Cobrancas.Select(MesDa)).Distinct())
            {
                if (Tela(antes, mes) != Tela(depois, mes))
                    throw new CopiaRecusada($"A fatura de {mes} ficou diferente no banco novo.");
                // O mês que a tela não abre também tem de somar o mesmo em cada cartão e pessoa.
                if (!Somar(antes, mes).SequenceEqual(Somar(depois, mes)))
                    throw new CopiaRecusada($"Os totais de {mes} ficaram diferentes no banco novo.");
                if (mes != SemVencimento) meses++;
            }
        }
        return meses;
    }

    private static string Tela(LeituraPersistida leitura, string mes) =>
        JsonSerializer.Serialize(ConsultarFaturas.Projetar(leitura, new RecorteDaFatura(Mes: mes), CriteriosDaRevisao.Nenhum));

    private static IEnumerable<(string Cartao, Guid Pessoa, long Centavos)> Somar(LeituraPersistida leitura, string mes) => leitura.Cobrancas
        .Where(item => MesDa(item) == mes)
        .SelectMany(item => Partes(leitura, item).Select(parte => (Cartao: ChaveDoCartao.De(item.Cobranca).Id, parte.Pessoa, parte.Centavos)))
        .GroupBy(parte => (parte.Cartao, parte.Pessoa)).Select(grupo => (grupo.Key.Cartao, grupo.Key.Pessoa, grupo.Sum(parte => parte.Centavos)))
        .Order();

    private static (Guid Pessoa, long Centavos)[] Partes(LeituraPersistida leitura, Ocorrencia item) =>
        leitura.Divisoes.GetValueOrDefault(item.Id) is { } divisao
            ? [(divisao.PrimeiroResponsavelId, divisao.PrimeiraParteCentavos), (divisao.SegundoResponsavelId, divisao.SegundaParteCentavos)]
            : [(leitura.Atribuicoes.GetValueOrDefault(item.Id, Atribuicao.Inicial).ResponsavelId, item.Cobranca.Centavos)];

    /// <summary>O gasto fora do cartão conta no mês da data. Uma compra que ainda não tem fatura soma à parte.</summary>
    private static string MesDa(Ocorrencia item) =>
        item.Cobranca.Mes ?? (item.ForaDoCartao ? Recorrencia.MesDe(item.Cobranca.Data) : SemVencimento);

    private static LeiturasFatura Leituras(BancoFinny banco, string[] conexoes) =>
        new(banco, TimeProvider.System, new ConfiguracaoPluggy(null, null, conexoes), NullLogger<LeiturasFatura>.Instance);

    /// <summary>
    /// O Postgres guarda microssegundos, e o SQLite, um dígito a mais. O arredondamento é feito na memória, antes de comparar, e
    /// não chega ao arquivo.
    /// </summary>
    private static async Task ArredondarInstantesAsync(BancoAntigo antigo, CancellationToken cancelamento)
    {
        foreach (var conta in await antigo.Contas.ToListAsync(cancelamento))
        {
            conta.UltimaLeituraUtil = Arredondar(conta.UltimaLeituraUtil);
            conta.UltimaTentativa = Arredondar(conta.UltimaTentativa);
        }
        await antigo.SaveChangesAsync(cancelamento);
        antigo.ChangeTracker.Clear();

        static DateTimeOffset? Arredondar(DateTimeOffset? instante) =>
            instante?.ToUniversalTime() is { } utc ? utc.AddTicks(-(utc.Ticks % TimeSpan.TicksPerMicrosecond)) : null;
    }

    /// <summary>Cada linha com todas as colunas, em uma ordem que não depende do banco.</summary>
    private static string[] Conteudo(object[] linhas) =>
        [.. linhas.Select(linha => JsonSerializer.Serialize(linha, linha.GetType())).Order(StringComparer.Ordinal)];

    private static IEnumerable<(string Nome, Type Classe)> Tabelas(BancoFinny banco) => banco.Model.GetEntityTypes()
        .Select(tabela => (Nome: tabela.GetTableName()!, Classe: tabela.ClrType)).Where(tabela => !SoNoNovo.Contains(tabela.Nome));

    private static async Task<object[]> LerAsync(BancoFinny banco, Type classe, CancellationToken cancelamento)
    {
        var consulta = (IQueryable<object>)typeof(DbContext).GetMethod(nameof(DbContext.Set), [])!.MakeGenericMethod(classe).Invoke(banco, null)!;
        return await consulta.AsNoTracking().ToArrayAsync(cancelamento);
    }
}
