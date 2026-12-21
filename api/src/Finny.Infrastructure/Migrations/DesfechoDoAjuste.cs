using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210008_DesfechoDoAjuste")]
public sealed class DesfechoDoAjuste : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.AddColumn<string>("Desfecho", "lancamentos", nullable: true);
        migration.AddColumn<Guid>("CreditoSubstitutoId", "lancamentos", nullable: true);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropColumn("CreditoSubstitutoId", "lancamentos");
        migration.DropColumn("Desfecho", "lancamentos");
    }
}
