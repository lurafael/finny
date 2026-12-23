using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612220018_ParcelasCalculadas")]
public sealed class ParcelasCalculadas : Migration
{
    // Nenhuma parcela é criada aqui. A primeira leitura completa preenche o horário e cria as que faltam.
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        ALTER TABLE lancamentos ADD COLUMN Calculada INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE lancamentos ADD COLUMN CompraChave TEXT;
        ALTER TABLE lancamentos ADD COLUMN HoraCompra TEXT;
        CREATE UNIQUE INDEX IX_lancamentos_calculada ON lancamentos (ContaId, CompraChave, Parcela) WHERE Calculada = 1;
        """);

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropIndex("IX_lancamentos_calculada", "lancamentos");
        migration.DropColumn("Calculada", "lancamentos");
        migration.DropColumn("CompraChave", "lancamentos");
        migration.DropColumn("HoraCompra", "lancamentos");
    }
}
