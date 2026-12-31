using System.IO.Compression;
using Finny.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Finny.Copia;

/// <summary>
/// Guarda o Postgres inteiro em um arquivo <c>.zip</c>, fora da hospedagem, e o devolve a um banco vazio. O arquivo tem os dados
/// da fatura sem cifra. Ele fica em <c>dados/</c>, que o Git ignora.
/// </summary>
internal static class CopiaDeSeguranca
{
    private const string Versao = "versao.txt";
    private const string Historico = "__EFMigrationsHistory";

    public static async Task<IReadOnlyDictionary<string, int>> GuardarAsync(BancoFinny banco, string arquivo, CancellationToken cancelamento)
    {
        if (File.Exists(arquivo)) throw new CopiaRecusada("Já existe uma cópia com esse nome.");
        // Um retrato só: uma edição durante a cópia não a deixa pela metade.
        await using var transacao = await banco.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancelamento);
        await EscreverHorariosEmUtcAsync(banco, cancelamento);
        var conexao = (NpgsqlConnection)banco.Database.GetDbConnection();
        var versao = (await banco.Database.GetAppliedMigrationsAsync(cancelamento)).Order(StringComparer.Ordinal).LastOrDefault()
            ?? throw new CopiaRecusada("Este banco não tem os dados do Finny.");
        var linhas = new Dictionary<string, int>();
        var parcial = arquivo + ".parcial";
        try
        {
            await using (var saida = new FileStream(parcial, FileMode.CreateNew))
            await using (var zip = new ZipArchive(saida, ZipArchiveMode.Create))
            {
                await EscreverAsync(zip, Versao, versao, cancelamento);
                foreach (var tabela in await TabelasAsync(conexao, cancelamento))
                {
                    var conteudo = await LerAsync(conexao, tabela, cancelamento);
                    await EscreverAsync(zip, tabela, conteudo, cancelamento);
                    linhas[tabela] = Linhas(conteudo).Length;
                }
            }
            File.Move(parcial, arquivo);
        }
        finally
        {
            File.Delete(parcial);
        }
        return linhas;
    }

    public static async Task<IReadOnlyDictionary<string, int>> VoltarAsync(string arquivo, BancoFinny vazio, CancellationToken cancelamento)
    {
        await using var zip = await ZipFile.OpenReadAsync(arquivo, cancelamento);
        var versao = await LerAsync(zip.GetEntry(Versao) ?? throw new CopiaRecusada("O arquivo não é uma cópia do Finny."), cancelamento);
        if (!vazio.Database.GetMigrations().Contains(versao)) throw new CopiaRecusada("A cópia é de uma versão mais nova do Finny.");
        var aplicadas = (await vazio.Database.GetAppliedMigrationsAsync(cancelamento)).Order(StringComparer.Ordinal).ToArray();
        if (aplicadas.Length > 0 && aplicadas[^1] != versao) throw new CopiaRecusada("O banco de destino é de outra versão. Use um banco vazio.");
        await vazio.GetService<IMigrator>().MigrateAsync(versao, cancelamento);

        await using var transacao = await vazio.EntrarNaFilaAsync("copia", cancelamento);
        await EscreverHorariosEmUtcAsync(vazio, cancelamento);
        var conexao = (NpgsqlConnection)vazio.Database.GetDbConnection();
        var tabelas = await TabelasAsync(conexao, cancelamento);
        if (!tabelas.Order().SequenceEqual(zip.Entries.Select(item => item.FullName).Where(nome => nome != Versao).Order()))
            throw new CopiaRecusada("As tabelas da cópia não são as deste banco.");
        foreach (var tabela in tabelas)
            if ((await LerAsync(conexao, tabela, cancelamento)).Contains('\n'))
                throw new CopiaRecusada($"O banco de destino já tem dados em {tabela}. A volta só começa em um banco vazio.");

        var linhas = new Dictionary<string, int>();
        foreach (var tabela in tabelas)
        {
            var guardado = await LerAsync(zip.GetEntry(tabela)!, cancelamento);
            await using (var entrada = await conexao.BeginTextImportAsync(
                $"COPY {tabela} ({await ColunasAsync(conexao, tabela, cancelamento)}) FROM STDIN", cancelamento))
                await entrada.WriteAsync(guardado.AsMemory(), cancelamento);
            var devolvido = Linhas(await LerAsync(conexao, tabela, cancelamento));
            if (!devolvido.SequenceEqual(Linhas(guardado))) throw new CopiaRecusada($"{tabela} ficou diferente da cópia.");
            linhas[tabela] = devolvido.Length;
        }
        await transacao.CommitAsync(cancelamento);
        return linhas;
    }

    /// <summary>O mesmo instante teria outro texto em um servidor com outro fuso, e a conferência falharia.</summary>
    private static Task EscreverHorariosEmUtcAsync(BancoFinny banco, CancellationToken cancelamento) =>
        banco.Database.ExecuteSqlRawAsync("SET LOCAL TimeZone = 'UTC'; SET LOCAL DateStyle = 'ISO, YMD'", cancelamento);

    private static string[] Linhas(string conteudo) =>
        [.. conteudo.Split('\n', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)];

    private static async Task<string> LerAsync(NpgsqlConnection conexao, string tabela, CancellationToken cancelamento)
    {
        using var saida = await conexao.BeginTextExportAsync(
            $"COPY {tabela} ({await ColunasAsync(conexao, tabela, cancelamento)}) TO STDOUT", cancelamento);
        return await saida.ReadToEndAsync(cancelamento);
    }

    private static async Task<string> LerAsync(ZipArchiveEntry item, CancellationToken cancelamento)
    {
        using var leitor = new StreamReader(await item.OpenAsync(cancelamento));
        return await leitor.ReadToEndAsync(cancelamento);
    }

    private static async Task EscreverAsync(ZipArchive zip, string nome, string conteudo, CancellationToken cancelamento)
    {
        await using var saida = new StreamWriter(await zip.CreateEntry(nome).OpenAsync(cancelamento));
        await saida.WriteAsync(conteudo.AsMemory(), cancelamento);
    }

    /// <summary>Em ordem alfabética, para a cópia não depender da ordem em que as colunas nasceram.</summary>
    private static async Task<string> ColunasAsync(NpgsqlConnection conexao, string tabela, CancellationToken cancelamento) =>
        string.Join(", ", await ConsultarAsync(conexao, $"""
            SELECT quote_ident(attname) FROM pg_attribute
            WHERE attrelid = '{tabela}'::regclass AND attnum > 0 AND NOT attisdropped ORDER BY attname COLLATE "C"
            """, cancelamento));

    /// <summary>Uma tabela só vem depois daquelas para as quais aponta.</summary>
    private static async Task<List<string>> TabelasAsync(NpgsqlConnection conexao, CancellationToken cancelamento)
    {
        var faltam = await ConsultarAsync(conexao,
            $"SELECT tablename FROM pg_tables WHERE schemaname = 'public' AND tablename <> '{Historico}' ORDER BY tablename", cancelamento);
        var vinculos = (await ConsultarAsync(conexao,
            "SELECT conrelid::regclass || ' ' || confrelid::regclass FROM pg_constraint WHERE contype = 'f' AND conrelid <> confrelid", cancelamento))
            .Select(item => item.Split(' ')).ToLookup(par => par[0], par => par[1]);
        var ordem = new List<string>();
        while (faltam.Count > 0)
        {
            var prontas = faltam.Where(tabela => vinculos[tabela].All(ordem.Contains)).ToArray();
            if (prontas.Length == 0) throw new CopiaRecusada("As tabelas dependem umas das outras em círculo.");
            ordem.AddRange(prontas);
            faltam.RemoveAll(prontas.Contains);
        }
        return ordem;
    }

    private static async Task<List<string>> ConsultarAsync(NpgsqlConnection conexao, string sql, CancellationToken cancelamento)
    {
        await using var comando = new NpgsqlCommand(sql, conexao);
        await using var leitor = await comando.ExecuteReaderAsync(cancelamento);
        var valores = new List<string>();
        while (await leitor.ReadAsync(cancelamento)) valores.Add(leitor.GetString(0));
        return valores;
    }
}
