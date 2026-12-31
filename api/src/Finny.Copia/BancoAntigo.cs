using Finny.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Finny.Copia;

/// <summary>
/// O <c>finny.db</c>, lido com as mesmas classes do banco novo. Ele é copiado para a memória, e nada é gravado no arquivo.
/// </summary>
internal sealed class BancoAntigo(DbContextOptions<BancoFinny> opcoes) : BancoFinny(opcoes)
{
    private const string UltimaMigracao = "202612280024_ContasQueEntraram";

    /// <summary>As tabelas que já nasceram com as colunas no formato <c>conta_id</c>. As outras usavam <c>ContaId</c>.</summary>
    private static readonly HashSet<string> ComNomesNovos =
        ["vinculos_cartao", "limites_do_responsavel", "acessos_do_responsavel", "contas_que_entraram"];

    public static async Task<BancoAntigo> AbrirAsync(string arquivo, CancellationToken cancelamento)
    {
        if (!File.Exists(arquivo)) throw new CopiaRecusada("O arquivo do banco antigo não existe.");
        var memoria = new SqliteConnection("Data Source=:memory:");
        await memoria.OpenAsync(cancelamento);
        await using (var original = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = arquivo, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
        {
            await original.OpenAsync(cancelamento);
            original.BackupDatabase(memoria);
        }
        var antigo = new BancoAntigo(new DbContextOptionsBuilder<BancoFinny>().UseSqlite(memoria, contextOwnsConnection: true).Options);
        var migracoes = await antigo.Database.GetAppliedMigrationsAsync(cancelamento);
        if (migracoes.Order(StringComparer.Ordinal).LastOrDefault() == UltimaMigracao) return antigo;
        await antigo.DisposeAsync();
        throw new CopiaRecusada("O banco antigo não está na última versão. Abra o Finny da main uma vez e tente de novo.");
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        base.OnModelCreating(modelo);
        foreach (var tabela in modelo.Model.GetEntityTypes().Where(tabela => !ComNomesNovos.Contains(tabela.GetTableName()!)))
            foreach (var coluna in tabela.GetProperties().Where(coluna =>
                !(tabela.GetTableName() == "ciclos_cartao" && coluna.Name is "UltimaLeituraUtil" or "UltimaLeituraConfirmada")))
                coluna.SetColumnName(coluna.Name);
    }
}
