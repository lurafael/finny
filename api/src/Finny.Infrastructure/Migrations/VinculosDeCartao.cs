using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612220012_VinculosDeCartao")]
public sealed class VinculosDeCartao : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        // Vinculado sem responsavel_id representa Você. A linha continua após remover o vínculo para preservar a versão.
        migration.Sql("""
            CREATE TABLE vinculos_cartao (
                conta_id TEXT NOT NULL, conexao TEXT NOT NULL, credito TEXT NOT NULL, final_normalizado TEXT NOT NULL,
                vinculado INTEGER NOT NULL CHECK(vinculado IN (0, 1)), responsavel_id TEXT,
                versao INTEGER NOT NULL CHECK(versao > 0),
                PRIMARY KEY(conta_id, conexao, credito, final_normalizado),
                CHECK(vinculado = 1 OR responsavel_id IS NULL),
                FOREIGN KEY(conta_id) REFERENCES contas_finny(Id),
                FOREIGN KEY(conta_id, responsavel_id) REFERENCES responsaveis(ContaId, Id)
            );
            CREATE INDEX IX_vinculos_cartao_conta_id_responsavel_id ON vinculos_cartao(conta_id, responsavel_id);
            """);
        // Os ciclos anteriores ficam sem data própria. A data da conta poderia ser de outro cartão.
        migration.AddColumn<long>("ultima_leitura_util", "ciclos_cartao", nullable: true);
        migration.AddColumn<long>("ultima_leitura_confirmada", "ciclos_cartao", nullable: true);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropColumn("ultima_leitura_util", "ciclos_cartao");
        migration.DropColumn("ultima_leitura_confirmada", "ciclos_cartao");
        migration.DropTable("vinculos_cartao");
    }
}
