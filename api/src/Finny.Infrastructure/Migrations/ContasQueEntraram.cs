using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612280024_ContasQueEntraram")]
public sealed class ContasQueEntraram : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE contas_que_entraram (
            id TEXT NOT NULL PRIMARY KEY,
            conta_id TEXT NOT NULL,
            sub TEXT NOT NULL,
            email TEXT NOT NULL CHECK(email = lower(trim(email)) AND email <> ''),
            UNIQUE(conta_id, sub),
            UNIQUE(conta_id, email),
            FOREIGN KEY(conta_id) REFERENCES contas_finny(Id)
        );
        """);

    protected override void Down(MigrationBuilder migration) => migration.DropTable("contas_que_entraram");
}
