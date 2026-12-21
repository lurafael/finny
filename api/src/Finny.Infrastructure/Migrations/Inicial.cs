using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Finny.Infrastructure.Migrations;

[DbContext(typeof(BancoFinny))]
[Migration("202612210001_Inicial")]
public sealed class Inicial : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.Sql("""
            CREATE TABLE contas_finny (
                Id TEXT NOT NULL PRIMARY KEY,
                UltimaLeituraUtil TEXT
            );
            CREATE TABLE ciclos_cartao (
                Id TEXT NOT NULL PRIMARY KEY,
                ContaId TEXT NOT NULL REFERENCES contas_finny(Id) ON DELETE CASCADE,
                Conexao TEXT NOT NULL, Credito TEXT NOT NULL, Instituicao TEXT NOT NULL,
                Final TEXT, Bandeira TEXT, Mes TEXT NOT NULL, Vencimento TEXT
            );
            CREATE INDEX IX_ciclos_cartao_ContaId ON ciclos_cartao(ContaId);
            CREATE TABLE lancamentos (
                Id TEXT NOT NULL PRIMARY KEY,
                ContaId TEXT NOT NULL REFERENCES contas_finny(Id) ON DELETE CASCADE,
                Conexao TEXT NOT NULL, Credito TEXT NOT NULL, Referencia TEXT NOT NULL,
                IdentificadorInstituicao TEXT, Final TEXT, Bandeira TEXT, Descricao TEXT NOT NULL,
                Data TEXT NOT NULL, Centavos INTEGER NOT NULL, Natureza INTEGER NOT NULL,
                Mes TEXT, FaturaOficial TEXT, Parcela INTEGER, TotalParcelas INTEGER, DescricaoOrigem TEXT
            );
            CREATE UNIQUE INDEX IX_lancamentos_ContaId_Conexao_Referencia ON lancamentos(ContaId, Conexao, Referencia);
            CREATE TABLE cobertura (
                Id TEXT NOT NULL PRIMARY KEY,
                ContaId TEXT NOT NULL REFERENCES contas_finny(Id) ON DELETE CASCADE,
                Conexao TEXT NOT NULL, Credito TEXT, Nome TEXT NOT NULL, Completa INTEGER NOT NULL, Motivo TEXT
            );
            CREATE INDEX IX_cobertura_ContaId ON cobertura(ContaId);
            """);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropTable("cobertura");
        migration.DropTable("lancamentos");
        migration.DropTable("ciclos_cartao");
        migration.DropTable("contas_finny");
    }
}
