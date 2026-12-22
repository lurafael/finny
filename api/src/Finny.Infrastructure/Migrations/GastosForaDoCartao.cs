using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612220015_GastosForaDoCartao")]
public sealed class GastosForaDoCartao : Migration
{
    // As linhas atuais são de cartão. O gasto fica na mesma tabela para usar a atribuição, a divisão e o tipo.
    protected override void Up(MigrationBuilder migration) =>
        migration.AddColumn<bool>("ForaDoCartao", "lancamentos", nullable: false, defaultValue: false);

    protected override void Down(MigrationBuilder migration) => migration.DropColumn("ForaDoCartao", "lancamentos");
}
