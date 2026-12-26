using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612260023_AcessosDoResponsavel")]
public sealed class AcessosDoResponsavel : Migration
{
    // Sem chave para responsaveis, porque Você não tem linha lá.
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE acessos_do_responsavel (
            id TEXT NOT NULL PRIMARY KEY,
            conta_id TEXT NOT NULL, responsavel_id TEXT NOT NULL,
            email TEXT NOT NULL CHECK(email = lower(trim(email)) AND email <> ''),
            sub TEXT,
            versao INTEGER NOT NULL CHECK(versao > 0),
            UNIQUE(conta_id, responsavel_id, email),
            FOREIGN KEY(conta_id) REFERENCES contas_finny(Id)
        );
        """);

    protected override void Down(MigrationBuilder migration) => migration.DropTable("acessos_do_responsavel");
}
