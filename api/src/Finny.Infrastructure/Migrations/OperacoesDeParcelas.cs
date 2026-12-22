using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210011_OperacoesDeParcelas")]
public sealed class OperacoesDeParcelas : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        // Um responsável anterior nulo representa Você. Sem PrimeiraParteAnterior, a parcela estava inteira.
        migration.Sql("""
            CREATE TABLE operacoes_parcelas (
                ContaId TEXT NOT NULL, OperacaoId TEXT NOT NULL, Acao TEXT NOT NULL, AncoraId TEXT NOT NULL,
                Pedido TEXT NOT NULL, Estado TEXT NOT NULL CHECK(Estado IN ('confirmada', 'desfeita')),
                PRIMARY KEY(ContaId, OperacaoId),
                FOREIGN KEY(ContaId, AncoraId) REFERENCES lancamentos(ContaId, Id)
            );
            CREATE TABLE operacoes_parcelas_alvos (
                ContaId TEXT NOT NULL, OperacaoId TEXT NOT NULL, LancamentoId TEXT NOT NULL,
                Mes TEXT NOT NULL, Centavos INTEGER NOT NULL, VersaoConfirmada INTEGER NOT NULL,
                ResponsavelAnteriorId TEXT, PrimeiroAnteriorId TEXT, SegundoAnteriorId TEXT,
                PrimeiraParteAnterior INTEGER, SegundaParteAnterior INTEGER,
                PRIMARY KEY(ContaId, OperacaoId, LancamentoId),
                CHECK((PrimeiraParteAnterior IS NULL) = (SegundaParteAnterior IS NULL)),
                FOREIGN KEY(ContaId, OperacaoId) REFERENCES operacoes_parcelas(ContaId, OperacaoId),
                FOREIGN KEY(ContaId, LancamentoId) REFERENCES lancamentos(ContaId, Id),
                FOREIGN KEY(ContaId, ResponsavelAnteriorId) REFERENCES responsaveis(ContaId, Id),
                FOREIGN KEY(ContaId, PrimeiroAnteriorId) REFERENCES responsaveis(ContaId, Id),
                FOREIGN KEY(ContaId, SegundoAnteriorId) REFERENCES responsaveis(ContaId, Id)
            );
            CREATE INDEX IX_operacoes_parcelas_alvos_ContaId_LancamentoId
                ON operacoes_parcelas_alvos(ContaId, LancamentoId);
            """);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropTable("operacoes_parcelas_alvos");
        migration.DropTable("operacoes_parcelas");
    }
}
