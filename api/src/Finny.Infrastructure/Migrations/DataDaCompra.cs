using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210006_DataDaCompra")]
public sealed class DataDaCompra : Migration
{
    protected override void Up(MigrationBuilder migration) =>
        migration.AddColumn<DateOnly>("DataCompra", "lancamentos", type: "TEXT", nullable: true);

    protected override void Down(MigrationBuilder migration) =>
        migration.DropColumn("DataCompra", "lancamentos");
}
