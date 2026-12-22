using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612220014_RespostaDoVencimento")]
public sealed class RespostaDoVencimento : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        // Sem mês, a compra ainda não teve resposta.
        migration.AddColumn<string>("RespostaMes", "lancamentos", nullable: true);
        migration.AddColumn<bool>("RespostaDaFatura", "lancamentos", nullable: false, defaultValue: false);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropColumn("RespostaMes", "lancamentos");
        migration.DropColumn("RespostaDaFatura", "lancamentos");
    }
}
