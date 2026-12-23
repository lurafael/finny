using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612220020_OcultacaoDeLancamentos")]
public sealed class OcultacaoDeLancamentos : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql(
        "ALTER TABLE atribuicoes_lancamento ADD COLUMN OcultaDoTotal INTEGER NOT NULL DEFAULT 0;");

    protected override void Down(MigrationBuilder migration) =>
        migration.DropColumn("OcultaDoTotal", "atribuicoes_lancamento");
}
