using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210007_EstornoManual")]
public sealed class EstornoManual : Migration
{
    protected override void Up(MigrationBuilder migration) =>
        migration.AddColumn<bool>("Manual", "lancamentos", nullable: false, defaultValue: false);

    protected override void Down(MigrationBuilder migration) =>
        migration.DropColumn("Manual", "lancamentos");
}
