using System.Collections.Concurrent;
using Finny.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Finny.Tests;

/// <summary>
/// Um banco Postgres vazio por teste. O servidor é o de <c>FINNY_POSTGRES_DE_TESTE</c> ou, sem essa variável, o local da porta
/// 54329. Ele nunca é o do <c>.env</c>.
/// </summary>
internal sealed class BancoDeTeste : IDisposable
{
    private static readonly string Servidor = Environment.GetEnvironmentVariable("FINNY_POSTGRES_DE_TESTE")
        ?? "Host=127.0.0.1;Port=54329;Username=finny";

    /// <summary>Criar um banco demora mais do que esvaziar. Os desta execução voltam para cá limpos e saem do servidor no fim.</summary>
    private static readonly ConcurrentBag<string> Livres = [];
    private static readonly ConcurrentBag<string> Criados = [];

    private readonly string nome = Livres.TryTake(out var livre) ? livre : Criar();

    static BancoDeTeste() => AppDomain.CurrentDomain.ProcessExit += (_, _) =>
    {
        Parallel.ForEach(Criados, banco => NoServidor($"DROP DATABASE IF EXISTS {banco} WITH (FORCE)"));
    };

    public string Conexao => ConexaoCom(nome);

    private static string ConexaoCom(string banco) =>
        new NpgsqlConnectionStringBuilder(Servidor) { Database = banco, MaxPoolSize = 20 }.ToString();

    private static string Criar()
    {
        var novo = $"finny_teste_{Guid.NewGuid():N}";
        NoServidor($"CREATE DATABASE {novo}");
        Criados.Add(novo);
        using var banco = new BancoFinny(new DbContextOptionsBuilder<BancoFinny>().UseNpgsql(ConexaoCom(novo)).Options);
        banco.Database.Migrate();
        return novo;
    }

    public async Task<NpgsqlConnection> AbrirAsync(CancellationToken cancelamento = default)
    {
        var conexao = new NpgsqlConnection(Conexao);
        await conexao.OpenAsync(cancelamento);
        return conexao;
    }

    public Task Executar(string sql) => Usar(sql, async comando => await comando.ExecuteNonQueryAsync());

    /// <summary>O primeiro valor em texto. Nulo vale o mesmo que nenhum resultado.</summary>
    public Task<string?> Escalar(string sql) => Usar(sql, async comando =>
        await comando.ExecuteScalarAsync() is { } valor and not DBNull ? valor.ToString() : null);

    public Task<long> Contar(string tabela) => Usar($"SELECT count(*) FROM {tabela}", async comando => (long)(await comando.ExecuteScalarAsync())!);

    public Task<Guid[]> Ids(string filtro) => Usar($"SELECT id FROM lancamentos WHERE {filtro}", async comando =>
    {
        await using var leitor = await comando.ExecuteReaderAsync();
        var ids = new List<Guid>();
        while (await leitor.ReadAsync()) ids.Add(leitor.GetGuid(0));
        return ids.ToArray();
    });

    /// <summary>Faz o banco recusar esta gravação, para o teste conferir que nada ficou pela metade.</summary>
    public Task Falhar(string operacao, string tabela, string quando = "true") => Executar($"""
        CREATE FUNCTION falhar() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            IF {quando} THEN RAISE EXCEPTION 'falha de gravação simulada'; END IF;
            RETURN COALESCE(NEW, OLD);
        END $$;
        CREATE TRIGGER falha BEFORE {operacao} ON {tabela} FOR EACH ROW EXECUTE FUNCTION falhar();
        """);

    public Task PararDeFalhar() => Executar("DROP FUNCTION falhar() CASCADE");

    /// <summary>Um banco com alguma consulta ainda em andamento não volta para a fila, para um teste não afetar o seguinte.</summary>
    public void Dispose()
    {
        using var conexao = new NpgsqlConnection(Conexao);
        conexao.Open();
        using var ocupado = new NpgsqlCommand(
            "SELECT EXISTS (SELECT FROM pg_stat_activity WHERE datname = current_database() AND pid <> pg_backend_pid() AND state <> 'idle')", conexao);
        if ((bool)ocupado.ExecuteScalar()!) return;
        using var limpar = new NpgsqlCommand("""
            DO $$
            DECLARE tabela text;
            BEGIN
                DROP FUNCTION IF EXISTS falhar() CASCADE;
                SET LOCAL session_replication_role = replica;
                FOR tabela IN SELECT tablename FROM pg_tables WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'
                LOOP EXECUTE format('DELETE FROM %I', tabela); END LOOP;
            END $$
            """, conexao);
        limpar.ExecuteNonQuery();
        Livres.Add(nome);
    }

    private async Task<T> Usar<T>(string sql, Func<NpgsqlCommand, Task<T>> ler)
    {
        await using var conexao = await AbrirAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);
        return await ler(comando);
    }

    private static void NoServidor(string sql)
    {
        using var conexao = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(Servidor) { Database = "postgres" }.ToString());
        conexao.Open();
        using var comando = new NpgsqlCommand(sql, conexao);
        comando.ExecuteNonQuery();
    }
}
