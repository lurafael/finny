using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210005_InstanteDaTentativa")]
public sealed class InstanteDaTentativa : Migration
{
    protected override void Up(MigrationBuilder migration) =>
        migration.AddColumn<DateTimeOffset>("UltimaTentativa", "contas_finny", nullable: true);

    protected override void Down(MigrationBuilder migration) =>
        migration.DropColumn("UltimaTentativa", "contas_finny");
}
