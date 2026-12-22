using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612220013_TiposDeLancamento")]
public sealed class TiposDeLancamento : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        // Sem linha, a compra é Compra do mês. Voltar a esse tipo conserva a linha para a versão não recomeçar.
        migration.Sql("""
            CREATE TABLE tipos_lancamento (
                ContaId TEXT NOT NULL, LancamentoId TEXT NOT NULL,
                Tipo TEXT NOT NULL CHECK(Tipo IN ('compra-do-mes', 'recorrente')),
                Versao INTEGER NOT NULL CHECK(Versao > 0),
                PRIMARY KEY(ContaId, LancamentoId),
                FOREIGN KEY(ContaId, LancamentoId) REFERENCES lancamentos(ContaId, Id)
            );
            """);
    }

    protected override void Down(MigrationBuilder migration) => migration.DropTable("tipos_lancamento");
}
