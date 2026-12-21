using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210003_Conciliacao")]
public sealed class Conciliacao : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.AddColumn<string>("MotivoPendente", "lancamentos", nullable: true);
        migration.Sql("""
            CREATE UNIQUE INDEX IX_lancamentos_ContaId_Id ON lancamentos(ContaId, Id);
            CREATE TABLE referencias_alternativas (
                ContaId TEXT NOT NULL, Conexao TEXT NOT NULL, Referencia TEXT NOT NULL, LancamentoId TEXT NOT NULL,
                PRIMARY KEY(ContaId, Conexao, Referencia),
                FOREIGN KEY(ContaId, LancamentoId) REFERENCES lancamentos(ContaId, Id) ON DELETE CASCADE
            );
            CREATE INDEX IX_referencias_alternativas_ContaId_LancamentoId
                ON referencias_alternativas(ContaId, LancamentoId);
            UPDATE lancamentos SET MotivoPendente = 'vencimento' WHERE Mes IS NULL;
            """);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropTable("referencias_alternativas");
        migration.DropIndex("IX_lancamentos_ContaId_Id", "lancamentos");
        migration.DropColumn("MotivoPendente", "lancamentos");
    }
}
