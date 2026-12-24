using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612240022_LimitesDoResponsavel")]
public sealed class LimitesDoResponsavel : Migration
{
    // Sem chave para responsaveis, porque Você não tem linha lá. A linha continua sem limites para preservar a versão.
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE limites_do_responsavel (
            conta_id TEXT NOT NULL, responsavel_id TEXT NOT NULL,
            parcelados_centavos INTEGER CHECK(parcelados_centavos > 0),
            compras_do_mes_centavos INTEGER CHECK(compras_do_mes_centavos > 0),
            versao INTEGER NOT NULL CHECK(versao > 0),
            PRIMARY KEY(conta_id, responsavel_id),
            FOREIGN KEY(conta_id) REFERENCES contas_finny(Id)
        );
        """);

    protected override void Down(MigrationBuilder migration) => migration.DropTable("limites_do_responsavel");
}
