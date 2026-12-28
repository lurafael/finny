using System.Security.Cryptography;
using Finny.Copia;
using Finny.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Finny.Tests;

/// <summary>Spec 09 · S4a, critério 34. O banco antigo é fictício e foi criado pela última versão com SQLite.</summary>
public sealed class CopiaDosDadosTests : IDisposable
{
    private readonly BancoDeTeste banco = new();
    private readonly string antigo = Path.Combine(Path.GetTempPath(), $"finny-antigo-{Guid.NewGuid():N}.db");

    public CopiaDosDadosTests()
    {
        using var leitor = new StreamReader(typeof(CopiaDosDadosTests).Assembly.GetManifestResourceStream("finny-antigo.sql")!);
        NoAntigo("PRAGMA foreign_keys = OFF; " + leitor.ReadToEnd());
    }

    [Fact(DisplayName = "34 a cópia leva todas as linhas, com os mesmos totais, e não altera o arquivo antigo")]
    public async Task CopiarTudo()
    {
        var original = Resumo();
        var resultado = await Copiar();
        Assert.Equal(original, Resumo());

        Assert.Equal(20, resultado.LinhasPorTabela.Count);
        foreach (var (tabela, linhas) in resultado.LinhasPorTabela)
        {
            Assert.True(linhas > 0, $"{tabela} está vazia e não prova a cópia.");
            Assert.Equal(NoAntigo($"SELECT count(*) FROM {tabela}"), linhas.ToString());
            Assert.Equal(linhas, await banco.Contar(tabela));
        }
        Assert.Equal(9, resultado.MesesConferidos);

        // A mesma soma, escrita direto no SQL de cada banco, sem passar pelas classes do Finny.
        Assert.Equal(
            NoAntigo("SELECT group_concat(linha, ' ') FROM (SELECT coalesce(Mes, '-') || Final || '=' || sum(Centavos) AS linha FROM lancamentos GROUP BY Mes, Final ORDER BY 1)"),
            await banco.Escalar("SELECT string_agg(linha, ' ' ORDER BY linha) FROM (SELECT coalesce(mes, '-') || final || '=' || sum(centavos) AS linha FROM lancamentos GROUP BY mes, final) soma"));
        Assert.Equal(NoAntigo("SELECT HoraCompra || '|' || Data || '|' || Calculada FROM lancamentos WHERE Referencia = 'mercado'"),
            await banco.Escalar("SELECT hora_compra || '|' || data || '|' || calculada::int FROM lancamentos WHERE referencia = 'mercado'"));
    }

    [Theory(DisplayName = "34 se um valor muda no caminho, nada fica no banco novo")]
    [InlineData("contas_finny", "NEW.ultima_tentativa = NEW.ultima_tentativa + interval '1 second'")]
    [InlineData("lancamentos", "NEW.centavos = NEW.centavos + 1")]
    [InlineData("divisoes_lancamento", "NEW.primeira_parte_centavos = NEW.primeira_parte_centavos + 1")]
    [InlineData("atribuicoes_lancamento", "NEW.responsavel_id = NULL")]
    [InlineData("limites_do_responsavel", "NEW.parcelados_centavos = 1")]
    public async Task DesfazerCopiaDiferente(string tabela, string mudanca)
    {
        await banco.Executar($"""
            CREATE FUNCTION falhar() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN {mudanca}; RETURN NEW; END $$;
            CREATE TRIGGER falha BEFORE INSERT ON {tabela} FOR EACH ROW EXECUTE FUNCTION falhar();
            """);
        await Assert.ThrowsAsync<CopiaRecusada>(Copiar);
        await ExigirVazio();
        await banco.PararDeFalhar();
        await Copiar();
    }

    [Fact(DisplayName = "34 se uma gravação falha, nada fica no banco novo")]
    public async Task DesfazerCopiaInterrompida()
    {
        await banco.Falhar("INSERT", "limites_do_responsavel");
        await Assert.ThrowsAsync<DbUpdateException>(Copiar);
        await ExigirVazio();
    }

    [Fact(DisplayName = "34 a cópia recusa um banco novo que já tem dados e um banco antigo de outra versão")]
    public async Task ConferirAntesDeCopiar()
    {
        await Copiar();
        Assert.Contains("já tem dados", (await Assert.ThrowsAsync<CopiaRecusada>(Copiar)).Message);
        NoAntigo("DELETE FROM __EFMigrationsHistory WHERE MigrationId = '202612280024_ContasQueEntraram'");
        Assert.Contains("última versão", (await Assert.ThrowsAsync<CopiaRecusada>(Copiar)).Message);
    }

    private async Task<ResultadoDaCopia> Copiar()
    {
        await using var novo = new BancoFinny(new DbContextOptionsBuilder<BancoFinny>().UseNpgsql(banco.Conexao).Options);
        return await CopiaDosDados.ExecutarAsync(antigo, novo, CancellationToken.None);
    }

    private async Task ExigirVazio()
    {
        foreach (var tabela in new[] { "contas_finny", "lancamentos", "responsaveis", "sessoes" }) Assert.Equal(0, await banco.Contar(tabela));
    }

    private string Resumo() => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(antigo)));

    private string? NoAntigo(string sql)
    {
        using var conexao = new SqliteConnection($"Data Source={antigo};Pooling=False");
        conexao.Open();
        using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return comando.ExecuteScalar()?.ToString();
    }

    public void Dispose()
    {
        banco.Dispose();
        File.Delete(antigo);
    }
}
