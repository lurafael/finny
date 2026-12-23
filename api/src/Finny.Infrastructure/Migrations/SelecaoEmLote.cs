using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612220019_SelecaoEmLote")]
public sealed class SelecaoEmLote : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        ALTER TABLE recorrencias ADD COLUMN VersaoDosProximos INTEGER NOT NULL DEFAULT 0;
        CREATE TABLE operacoes_lancamentos (
            ContaId TEXT NOT NULL REFERENCES contas_finny (Id),
            Id TEXT NOT NULL,
            Referencia TEXT NOT NULL,
            Antes TEXT NOT NULL,
            Depois TEXT NOT NULL,
            Desfeita INTEGER NOT NULL,
            PRIMARY KEY (ContaId, Id)
        );
        """);

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropTable("operacoes_lancamentos");
        migration.DropColumn("VersaoDosProximos", "recorrencias");
    }
}
