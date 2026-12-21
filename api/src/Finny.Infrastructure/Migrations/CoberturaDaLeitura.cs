using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210004_CoberturaDaLeitura")]
public sealed class CoberturaDaLeitura : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.AddColumn<bool>("DadosConfirmados", "ciclos_cartao", nullable: false, defaultValue: false);
        migration.AddColumn<bool>("HouveDadosNaTentativa", "contas_finny", nullable: false, defaultValue: false);
        migration.Sql("""
            UPDATE ciclos_cartao SET DadosConfirmados = 1 WHERE Aberto = 1 AND EXISTS (
                SELECT 1 FROM cobertura
                WHERE cobertura.ContaId = ciclos_cartao.ContaId AND cobertura.Conexao = ciclos_cartao.Conexao
                  AND cobertura.Credito = ciclos_cartao.Credito AND cobertura.Completa = 1
            );
            UPDATE contas_finny SET HouveDadosNaTentativa = 1 WHERE UltimaLeituraUtil IS NOT NULL;
            """);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropColumn("DadosConfirmados", "ciclos_cartao");
        migration.DropColumn("HouveDadosNaTentativa", "contas_finny");
    }
}
