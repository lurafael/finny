using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210006_SessoesPersistidas")]
public sealed class SessoesPersistidas : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.CreateTable("sessoes", tabela => new
        {
            Chave = tabela.Column<string>(nullable: false),
            Ticket = tabela.Column<byte[]>(nullable: false),
            ExpiraEm = tabela.Column<long>(nullable: false),
        }, constraints: tabela => tabela.PrimaryKey("PK_sessoes", item => item.Chave));
        migration.CreateIndex("IX_sessoes_ExpiraEm", "sessoes", "ExpiraEm");
    }

    protected override void Down(MigrationBuilder migration) => migration.DropTable("sessoes");
}
