using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612230021_AtribuicaoDeEstornos")]
public sealed class AtribuicaoDeEstornos : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql(
        "ALTER TABLE atribuicoes_lancamento ADD COLUMN Propria INTEGER NOT NULL DEFAULT 0;");

    protected override void Down(MigrationBuilder migration) =>
        migration.DropColumn("Propria", "atribuicoes_lancamento");
}
