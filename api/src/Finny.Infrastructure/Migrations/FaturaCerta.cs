using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612220017_FaturaCerta")]
public sealed class FaturaCerta : Migration
{
    // Nenhum mês é recalculado aqui. A primeira leitura completa preenche os dados novos e corrige os meses.
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE faturas_fechadas (
            ContaId TEXT NOT NULL, Conexao TEXT NOT NULL, Credito TEXT NOT NULL, Referencia TEXT NOT NULL,
            Vencimento TEXT NOT NULL, Fechamento TEXT, TotalCentavos INTEGER,
            PRIMARY KEY(ContaId, Conexao, Referencia),
            FOREIGN KEY(ContaId) REFERENCES contas_finny(Id)
        );
        ALTER TABLE lancamentos ADD COLUMN Lancamento TEXT;
        ALTER TABLE lancamentos ADD COLUMN MesPrevisto TEXT;
        """);

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropColumn("Lancamento", "lancamentos");
        migration.DropColumn("MesPrevisto", "lancamentos");
        migration.DropTable("faturas_fechadas");
    }
}
