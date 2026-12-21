using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210002_SituacaoCiclo")]
public sealed class SituacaoCiclo : Migration
{
    protected override void Up(MigrationBuilder migration) =>
        migration.AddColumn<bool>("Aberto", "ciclos_cartao", nullable: false, defaultValue: true);

    protected override void Down(MigrationBuilder migration) =>
        migration.DropColumn("Aberto", "ciclos_cartao");
}
