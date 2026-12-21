using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210009_AtribuicaoDeCompras")]
public sealed class AtribuicaoDeCompras : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.Sql("""
            CREATE TABLE responsaveis (
                ContaId TEXT NOT NULL REFERENCES contas_finny(Id),
                Id TEXT NOT NULL, Nome TEXT NOT NULL, NomeNormalizado TEXT NOT NULL,
                PRIMARY KEY(ContaId, Id)
            );
            CREATE UNIQUE INDEX IX_responsaveis_ContaId_NomeNormalizado ON responsaveis(ContaId, NomeNormalizado);
            CREATE TABLE atribuicoes_lancamento (
                ContaId TEXT NOT NULL, LancamentoId TEXT NOT NULL, ResponsavelId TEXT, Versao INTEGER NOT NULL,
                PRIMARY KEY(ContaId, LancamentoId),
                FOREIGN KEY(ContaId, LancamentoId) REFERENCES lancamentos(ContaId, Id),
                FOREIGN KEY(ContaId, ResponsavelId) REFERENCES responsaveis(ContaId, Id)
            );
            CREATE INDEX IX_atribuicoes_lancamento_ContaId_ResponsavelId
                ON atribuicoes_lancamento(ContaId, ResponsavelId);
            """);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropTable("atribuicoes_lancamento");
        migration.DropTable("responsaveis");
    }
}
