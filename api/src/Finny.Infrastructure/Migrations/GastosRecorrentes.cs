using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612220016_GastosRecorrentes")]
public sealed class GastosRecorrentes : Migration
{
    // Um responsável nulo representa Você. Sem PrimeiraParteCentavos, os próximos meses nascem inteiros.
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE recorrencias (
            ContaId TEXT NOT NULL, Id TEXT NOT NULL, Descricao TEXT NOT NULL, Centavos INTEGER NOT NULL CHECK(Centavos > 0),
            PrimeiraData TEXT NOT NULL, Frequencia TEXT NOT NULL CHECK(Frequencia IN ('mes', 'ano')), UltimoMes TEXT,
            ResponsavelId TEXT, PrimeiroResponsavelId TEXT, SegundoResponsavelId TEXT,
            PrimeiraParteCentavos INTEGER, SegundaParteCentavos INTEGER,
            PRIMARY KEY(ContaId, Id),
            CHECK((PrimeiraParteCentavos IS NULL) = (SegundaParteCentavos IS NULL)),
            CHECK(PrimeiraParteCentavos IS NULL OR PrimeiraParteCentavos + SegundaParteCentavos = Centavos),
            FOREIGN KEY(ContaId) REFERENCES contas_finny(Id),
            FOREIGN KEY(ContaId, ResponsavelId) REFERENCES responsaveis(ContaId, Id),
            FOREIGN KEY(ContaId, PrimeiroResponsavelId) REFERENCES responsaveis(ContaId, Id),
            FOREIGN KEY(ContaId, SegundoResponsavelId) REFERENCES responsaveis(ContaId, Id)
        );
        ALTER TABLE lancamentos ADD COLUMN RecorrenciaId TEXT;
        ALTER TABLE lancamentos ADD COLUMN RecorrenciaMes TEXT;
        CREATE UNIQUE INDEX IX_lancamentos_ContaId_RecorrenciaId_RecorrenciaMes
            ON lancamentos(ContaId, RecorrenciaId, RecorrenciaMes);
        CREATE TABLE edicoes_recorrencia (
            ContaId TEXT NOT NULL, LancamentoId TEXT NOT NULL, VersaoConfirmada INTEGER NOT NULL,
            ResponsavelAnteriorId TEXT, ProximosResponsavelId TEXT, ProximosPrimeiroId TEXT, ProximosSegundoId TEXT,
            ProximosPrimeiraParte INTEGER, ProximosSegundaParte INTEGER,
            PRIMARY KEY(ContaId, LancamentoId),
            CHECK((ProximosPrimeiraParte IS NULL) = (ProximosSegundaParte IS NULL)),
            FOREIGN KEY(ContaId, LancamentoId) REFERENCES lancamentos(ContaId, Id),
            FOREIGN KEY(ContaId, ResponsavelAnteriorId) REFERENCES responsaveis(ContaId, Id),
            FOREIGN KEY(ContaId, ProximosResponsavelId) REFERENCES responsaveis(ContaId, Id),
            FOREIGN KEY(ContaId, ProximosPrimeiroId) REFERENCES responsaveis(ContaId, Id),
            FOREIGN KEY(ContaId, ProximosSegundoId) REFERENCES responsaveis(ContaId, Id)
        );
        """);

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropTable("edicoes_recorrencia");
        migration.DropIndex("IX_lancamentos_ContaId_RecorrenciaId_RecorrenciaMes", "lancamentos");
        migration.DropColumn("RecorrenciaId", "lancamentos");
        migration.DropColumn("RecorrenciaMes", "lancamentos");
        migration.DropTable("recorrencias");
    }
}
