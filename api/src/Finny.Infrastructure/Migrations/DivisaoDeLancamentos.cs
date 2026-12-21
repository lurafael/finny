using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210010_DivisaoDeLancamentos")]
public sealed class DivisaoDeLancamentos : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        // O responsável nulo representa Você. IS NOT compara também os nulos.
        migration.Sql("""
            CREATE TABLE divisoes_lancamento (
                ContaId TEXT NOT NULL, LancamentoId TEXT NOT NULL,
                PrimeiroResponsavelId TEXT, SegundoResponsavelId TEXT,
                PrimeiraParteCentavos INTEGER NOT NULL
                    CHECK(typeof(PrimeiraParteCentavos) = 'integer' AND PrimeiraParteCentavos > 0),
                SegundaParteCentavos INTEGER NOT NULL
                    CHECK(typeof(SegundaParteCentavos) = 'integer' AND SegundaParteCentavos > 0),
                PRIMARY KEY(ContaId, LancamentoId),
                CHECK(PrimeiroResponsavelId IS NOT SegundoResponsavelId),
                FOREIGN KEY(ContaId, LancamentoId) REFERENCES atribuicoes_lancamento(ContaId, LancamentoId),
                FOREIGN KEY(ContaId, PrimeiroResponsavelId) REFERENCES responsaveis(ContaId, Id),
                FOREIGN KEY(ContaId, SegundoResponsavelId) REFERENCES responsaveis(ContaId, Id)
            );
            CREATE INDEX IX_divisoes_lancamento_ContaId_PrimeiroResponsavelId
                ON divisoes_lancamento(ContaId, PrimeiroResponsavelId);
            CREATE INDEX IX_divisoes_lancamento_ContaId_SegundoResponsavelId
                ON divisoes_lancamento(ContaId, SegundoResponsavelId);
            """);
    }

    protected override void Down(MigrationBuilder migration) => migration.DropTable("divisoes_lancamento");
}
