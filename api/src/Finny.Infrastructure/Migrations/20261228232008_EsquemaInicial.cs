using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finny.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EsquemaInicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "chaves_de_protecao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xml = table.Column<string>(type: "text", nullable: false, collation: "C")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chaves_de_protecao", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "contas_finny",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ultima_leitura_util = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ultima_tentativa = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    houve_dados_na_tentativa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contas_finny", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sessoes",
                columns: table => new
                {
                    chave = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    ticket = table.Column<byte[]>(type: "bytea", nullable: false),
                    expira_em = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sessoes", x => x.chave);
                });

            migrationBuilder.CreateTable(
                name: "tentativas_de_login",
                columns: table => new
                {
                    id = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    vinculo = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    estado = table.Column<int>(type: "integer", nullable: false),
                    expira_em = table.Column<long>(type: "bigint", nullable: false),
                    sub = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    email = table.Column<string>(type: "text", nullable: true, collation: "C")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tentativas_de_login", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "acessos_do_responsavel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    responsavel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    sub = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    versao = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_acessos_do_responsavel", x => x.id);
                    table.CheckConstraint("CK_acessos_do_responsavel_email", "email = lower(btrim(email)) AND email <> ''");
                    table.CheckConstraint("CK_acessos_do_responsavel_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_acessos_do_responsavel_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ciclos_cartao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conexao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    credito = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    instituicao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    final = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    bandeira = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    mes = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    vencimento = table.Column<DateOnly>(type: "date", nullable: true),
                    aberto = table.Column<bool>(type: "boolean", nullable: false),
                    dados_confirmados = table.Column<bool>(type: "boolean", nullable: false),
                    ultima_leitura_util = table.Column<long>(type: "bigint", nullable: true),
                    ultima_leitura_confirmada = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ciclos_cartao", x => x.id);
                    table.ForeignKey(
                        name: "FK_ciclos_cartao_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cobertura",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conexao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    credito = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    nome = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    completa = table.Column<bool>(type: "boolean", nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: true, collation: "C")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cobertura", x => x.id);
                    table.ForeignKey(
                        name: "FK_cobertura_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "contas_que_entraram",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sub = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    email = table.Column<string>(type: "text", nullable: false, collation: "C")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contas_que_entraram", x => x.id);
                    table.CheckConstraint("CK_contas_que_entraram_email", "email = lower(btrim(email)) AND email <> ''");
                    table.ForeignKey(
                        name: "FK_contas_que_entraram_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "faturas_fechadas",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conexao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    referencia = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    credito = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    vencimento = table.Column<DateOnly>(type: "date", nullable: false),
                    fechamento = table.Column<DateOnly>(type: "date", nullable: true),
                    total_centavos = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_faturas_fechadas", x => new { x.conta_id, x.conexao, x.referencia });
                    table.ForeignKey(
                        name: "FK_faturas_fechadas_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lancamentos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conexao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    credito = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    referencia = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    identificador_instituicao = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    final = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    bandeira = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    descricao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    data_compra = table.Column<DateOnly>(type: "date", nullable: true),
                    hora_compra = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    centavos = table.Column<long>(type: "bigint", nullable: false),
                    natureza = table.Column<int>(type: "integer", nullable: false),
                    mes = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    fatura_oficial = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    lancamento = table.Column<DateOnly>(type: "date", nullable: true),
                    mes_previsto = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    parcela = table.Column<int>(type: "integer", nullable: true),
                    total_parcelas = table.Column<int>(type: "integer", nullable: true),
                    descricao_origem = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    motivo_pendente = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    manual = table.Column<bool>(type: "boolean", nullable: false),
                    fora_do_cartao = table.Column<bool>(type: "boolean", nullable: false),
                    recorrencia_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recorrencia_mes = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    desfecho = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    credito_substituto_id = table.Column<Guid>(type: "uuid", nullable: true),
                    calculada = table.Column<bool>(type: "boolean", nullable: false),
                    compra_chave = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    resposta_mes = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    resposta_da_fatura = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lancamentos", x => x.id);
                    table.UniqueConstraint("AK_lancamentos_conta_id_id", x => new { x.conta_id, x.id });
                    table.ForeignKey(
                        name: "FK_lancamentos_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "limites_do_responsavel",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    responsavel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parcelados_centavos = table.Column<long>(type: "bigint", nullable: true),
                    compras_do_mes_centavos = table.Column<long>(type: "bigint", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_limites_do_responsavel", x => new { x.conta_id, x.responsavel_id });
                    table.CheckConstraint("CK_limites_do_responsavel_valores", "parcelados_centavos > 0 AND compras_do_mes_centavos > 0");
                    table.CheckConstraint("CK_limites_do_responsavel_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_limites_do_responsavel_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "operacoes_lancamentos",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    referencia = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    antes = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    depois = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    desfeita = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_operacoes_lancamentos", x => new { x.conta_id, x.id });
                    table.ForeignKey(
                        name: "FK_operacoes_lancamentos_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "responsaveis",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    nome_normalizado = table.Column<string>(type: "text", nullable: false, collation: "C")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_responsaveis", x => new { x.conta_id, x.id });
                    table.ForeignKey(
                        name: "FK_responsaveis_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "operacoes_parcelas",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    acao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    ancora_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pedido = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    estado = table.Column<string>(type: "text", nullable: false, collation: "C")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_operacoes_parcelas", x => new { x.conta_id, x.operacao_id });
                    table.CheckConstraint("CK_operacoes_parcelas_estado", "estado IN ('confirmada', 'desfeita')");
                    table.ForeignKey(
                        name: "FK_operacoes_parcelas_lancamentos_conta_id_ancora_id",
                        columns: x => new { x.conta_id, x.ancora_id },
                        principalTable: "lancamentos",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "referencias_alternativas",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conexao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    referencia = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencias_alternativas", x => new { x.conta_id, x.conexao, x.referencia });
                    table.ForeignKey(
                        name: "FK_referencias_alternativas_lancamentos_conta_id_lancamento_id",
                        columns: x => new { x.conta_id, x.lancamento_id },
                        principalTable: "lancamentos",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tipos_lancamento",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    versao = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tipos_lancamento", x => new { x.conta_id, x.lancamento_id });
                    table.CheckConstraint("CK_tipos_lancamento_tipo", "tipo IN ('compra-do-mes', 'recorrente')");
                    table.CheckConstraint("CK_tipos_lancamento_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_tipos_lancamento_lancamentos_conta_id_lancamento_id",
                        columns: x => new { x.conta_id, x.lancamento_id },
                        principalTable: "lancamentos",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "atribuicoes_lancamento",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    responsavel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false),
                    oculta_do_total = table.Column<bool>(type: "boolean", nullable: false),
                    propria = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_atribuicoes_lancamento", x => new { x.conta_id, x.lancamento_id });
                    table.ForeignKey(
                        name: "FK_atribuicoes_lancamento_lancamentos_conta_id_lancamento_id",
                        columns: x => new { x.conta_id, x.lancamento_id },
                        principalTable: "lancamentos",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_atribuicoes_lancamento_responsaveis_conta_id_responsavel_id",
                        columns: x => new { x.conta_id, x.responsavel_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "edicoes_recorrencia",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    versao_confirmada = table.Column<int>(type: "integer", nullable: false),
                    responsavel_anterior_id = table.Column<Guid>(type: "uuid", nullable: true),
                    proximos_responsavel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    proximos_primeiro_id = table.Column<Guid>(type: "uuid", nullable: true),
                    proximos_segundo_id = table.Column<Guid>(type: "uuid", nullable: true),
                    proximos_primeira_parte = table.Column<long>(type: "bigint", nullable: true),
                    proximos_segunda_parte = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_edicoes_recorrencia", x => new { x.conta_id, x.lancamento_id });
                    table.CheckConstraint("CK_edicoes_recorrencia_partes_juntas", "(proximos_primeira_parte IS NULL) = (proximos_segunda_parte IS NULL)");
                    table.ForeignKey(
                        name: "FK_edicoes_recorrencia_lancamentos_conta_id_lancamento_id",
                        columns: x => new { x.conta_id, x.lancamento_id },
                        principalTable: "lancamentos",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_edicoes_recorrencia_responsaveis_conta_id_proximos_primeiro~",
                        columns: x => new { x.conta_id, x.proximos_primeiro_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_edicoes_recorrencia_responsaveis_conta_id_proximos_responsa~",
                        columns: x => new { x.conta_id, x.proximos_responsavel_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_edicoes_recorrencia_responsaveis_conta_id_proximos_segundo_~",
                        columns: x => new { x.conta_id, x.proximos_segundo_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_edicoes_recorrencia_responsaveis_conta_id_responsavel_anter~",
                        columns: x => new { x.conta_id, x.responsavel_anterior_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "recorrencias",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    descricao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    centavos = table.Column<long>(type: "bigint", nullable: false),
                    primeira_data = table.Column<DateOnly>(type: "date", nullable: false),
                    frequencia = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    ultimo_mes = table.Column<string>(type: "text", nullable: true, collation: "C"),
                    responsavel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    primeiro_responsavel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    segundo_responsavel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    primeira_parte_centavos = table.Column<long>(type: "bigint", nullable: true),
                    segunda_parte_centavos = table.Column<long>(type: "bigint", nullable: true),
                    versao_dos_proximos = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recorrencias", x => new { x.conta_id, x.id });
                    table.CheckConstraint("CK_recorrencias_frequencia", "frequencia IN ('mes', 'ano')");
                    table.CheckConstraint("CK_recorrencias_partes_juntas", "(primeira_parte_centavos IS NULL) = (segunda_parte_centavos IS NULL)");
                    table.CheckConstraint("CK_recorrencias_partes_somam", "primeira_parte_centavos IS NULL OR primeira_parte_centavos + segunda_parte_centavos = centavos");
                    table.CheckConstraint("CK_recorrencias_valor", "centavos > 0");
                    table.ForeignKey(
                        name: "FK_recorrencias_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recorrencias_responsaveis_conta_id_primeiro_responsavel_id",
                        columns: x => new { x.conta_id, x.primeiro_responsavel_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recorrencias_responsaveis_conta_id_responsavel_id",
                        columns: x => new { x.conta_id, x.responsavel_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recorrencias_responsaveis_conta_id_segundo_responsavel_id",
                        columns: x => new { x.conta_id, x.segundo_responsavel_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vinculos_cartao",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conexao = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    credito = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    final_normalizado = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    vinculado = table.Column<bool>(type: "boolean", nullable: false),
                    responsavel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vinculos_cartao", x => new { x.conta_id, x.conexao, x.credito, x.final_normalizado });
                    table.CheckConstraint("CK_vinculos_cartao_responsavel", "vinculado OR responsavel_id IS NULL");
                    table.CheckConstraint("CK_vinculos_cartao_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_vinculos_cartao_contas_finny_conta_id",
                        column: x => x.conta_id,
                        principalTable: "contas_finny",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_vinculos_cartao_responsaveis_conta_id_responsavel_id",
                        columns: x => new { x.conta_id, x.responsavel_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "operacoes_parcelas_alvos",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mes = table.Column<string>(type: "text", nullable: false, collation: "C"),
                    centavos = table.Column<long>(type: "bigint", nullable: false),
                    versao_confirmada = table.Column<int>(type: "integer", nullable: false),
                    responsavel_anterior_id = table.Column<Guid>(type: "uuid", nullable: true),
                    primeiro_anterior_id = table.Column<Guid>(type: "uuid", nullable: true),
                    segundo_anterior_id = table.Column<Guid>(type: "uuid", nullable: true),
                    primeira_parte_anterior = table.Column<long>(type: "bigint", nullable: true),
                    segunda_parte_anterior = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_operacoes_parcelas_alvos", x => new { x.conta_id, x.operacao_id, x.lancamento_id });
                    table.CheckConstraint("CK_operacoes_parcelas_alvos_partes_juntas", "(primeira_parte_anterior IS NULL) = (segunda_parte_anterior IS NULL)");
                    table.ForeignKey(
                        name: "FK_operacoes_parcelas_alvos_lancamentos_conta_id_lancamento_id",
                        columns: x => new { x.conta_id, x.lancamento_id },
                        principalTable: "lancamentos",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_operacoes_parcelas_alvos_operacoes_parcelas_conta_id_operac~",
                        columns: x => new { x.conta_id, x.operacao_id },
                        principalTable: "operacoes_parcelas",
                        principalColumns: new[] { "conta_id", "operacao_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_operacoes_parcelas_alvos_responsaveis_conta_id_primeiro_ant~",
                        columns: x => new { x.conta_id, x.primeiro_anterior_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_operacoes_parcelas_alvos_responsaveis_conta_id_responsavel_~",
                        columns: x => new { x.conta_id, x.responsavel_anterior_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_operacoes_parcelas_alvos_responsaveis_conta_id_segundo_ante~",
                        columns: x => new { x.conta_id, x.segundo_anterior_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "divisoes_lancamento",
                columns: table => new
                {
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lancamento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    primeiro_responsavel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    segundo_responsavel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    primeira_parte_centavos = table.Column<long>(type: "bigint", nullable: false),
                    segunda_parte_centavos = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_divisoes_lancamento", x => new { x.conta_id, x.lancamento_id });
                    table.CheckConstraint("CK_divisoes_lancamento_partes_positivas", "primeira_parte_centavos > 0 AND segunda_parte_centavos > 0");
                    table.CheckConstraint("CK_divisoes_lancamento_pessoas_diferentes", "primeiro_responsavel_id IS DISTINCT FROM segundo_responsavel_id");
                    table.ForeignKey(
                        name: "FK_divisoes_lancamento_atribuicoes_lancamento_conta_id_lancame~",
                        columns: x => new { x.conta_id, x.lancamento_id },
                        principalTable: "atribuicoes_lancamento",
                        principalColumns: new[] { "conta_id", "lancamento_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_divisoes_lancamento_responsaveis_conta_id_primeiro_responsa~",
                        columns: x => new { x.conta_id, x.primeiro_responsavel_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_divisoes_lancamento_responsaveis_conta_id_segundo_responsav~",
                        columns: x => new { x.conta_id, x.segundo_responsavel_id },
                        principalTable: "responsaveis",
                        principalColumns: new[] { "conta_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_acessos_do_responsavel_conta_id_responsavel_id_email",
                table: "acessos_do_responsavel",
                columns: new[] { "conta_id", "responsavel_id", "email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_atribuicoes_lancamento_conta_id_responsavel_id",
                table: "atribuicoes_lancamento",
                columns: new[] { "conta_id", "responsavel_id" });

            migrationBuilder.CreateIndex(
                name: "IX_ciclos_cartao_conta_id",
                table: "ciclos_cartao",
                column: "conta_id");

            migrationBuilder.CreateIndex(
                name: "IX_cobertura_conta_id",
                table: "cobertura",
                column: "conta_id");

            migrationBuilder.CreateIndex(
                name: "IX_contas_que_entraram_conta_id_email",
                table: "contas_que_entraram",
                columns: new[] { "conta_id", "email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_contas_que_entraram_conta_id_sub",
                table: "contas_que_entraram",
                columns: new[] { "conta_id", "sub" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_divisoes_lancamento_conta_id_primeiro_responsavel_id",
                table: "divisoes_lancamento",
                columns: new[] { "conta_id", "primeiro_responsavel_id" });

            migrationBuilder.CreateIndex(
                name: "IX_divisoes_lancamento_conta_id_segundo_responsavel_id",
                table: "divisoes_lancamento",
                columns: new[] { "conta_id", "segundo_responsavel_id" });

            migrationBuilder.CreateIndex(
                name: "IX_edicoes_recorrencia_conta_id_proximos_primeiro_id",
                table: "edicoes_recorrencia",
                columns: new[] { "conta_id", "proximos_primeiro_id" });

            migrationBuilder.CreateIndex(
                name: "IX_edicoes_recorrencia_conta_id_proximos_responsavel_id",
                table: "edicoes_recorrencia",
                columns: new[] { "conta_id", "proximos_responsavel_id" });

            migrationBuilder.CreateIndex(
                name: "IX_edicoes_recorrencia_conta_id_proximos_segundo_id",
                table: "edicoes_recorrencia",
                columns: new[] { "conta_id", "proximos_segundo_id" });

            migrationBuilder.CreateIndex(
                name: "IX_edicoes_recorrencia_conta_id_responsavel_anterior_id",
                table: "edicoes_recorrencia",
                columns: new[] { "conta_id", "responsavel_anterior_id" });

            migrationBuilder.CreateIndex(
                name: "IX_lancamentos_conta_id_compra_chave_parcela",
                table: "lancamentos",
                columns: new[] { "conta_id", "compra_chave", "parcela" },
                unique: true,
                filter: "calculada");

            migrationBuilder.CreateIndex(
                name: "IX_lancamentos_conta_id_conexao_referencia",
                table: "lancamentos",
                columns: new[] { "conta_id", "conexao", "referencia" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lancamentos_conta_id_recorrencia_id_recorrencia_mes",
                table: "lancamentos",
                columns: new[] { "conta_id", "recorrencia_id", "recorrencia_mes" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_operacoes_parcelas_conta_id_ancora_id",
                table: "operacoes_parcelas",
                columns: new[] { "conta_id", "ancora_id" });

            migrationBuilder.CreateIndex(
                name: "IX_operacoes_parcelas_alvos_conta_id_lancamento_id",
                table: "operacoes_parcelas_alvos",
                columns: new[] { "conta_id", "lancamento_id" });

            migrationBuilder.CreateIndex(
                name: "IX_operacoes_parcelas_alvos_conta_id_primeiro_anterior_id",
                table: "operacoes_parcelas_alvos",
                columns: new[] { "conta_id", "primeiro_anterior_id" });

            migrationBuilder.CreateIndex(
                name: "IX_operacoes_parcelas_alvos_conta_id_responsavel_anterior_id",
                table: "operacoes_parcelas_alvos",
                columns: new[] { "conta_id", "responsavel_anterior_id" });

            migrationBuilder.CreateIndex(
                name: "IX_operacoes_parcelas_alvos_conta_id_segundo_anterior_id",
                table: "operacoes_parcelas_alvos",
                columns: new[] { "conta_id", "segundo_anterior_id" });

            migrationBuilder.CreateIndex(
                name: "IX_recorrencias_conta_id_primeiro_responsavel_id",
                table: "recorrencias",
                columns: new[] { "conta_id", "primeiro_responsavel_id" });

            migrationBuilder.CreateIndex(
                name: "IX_recorrencias_conta_id_responsavel_id",
                table: "recorrencias",
                columns: new[] { "conta_id", "responsavel_id" });

            migrationBuilder.CreateIndex(
                name: "IX_recorrencias_conta_id_segundo_responsavel_id",
                table: "recorrencias",
                columns: new[] { "conta_id", "segundo_responsavel_id" });

            migrationBuilder.CreateIndex(
                name: "IX_referencias_alternativas_conta_id_lancamento_id",
                table: "referencias_alternativas",
                columns: new[] { "conta_id", "lancamento_id" });

            migrationBuilder.CreateIndex(
                name: "IX_responsaveis_conta_id_nome_normalizado",
                table: "responsaveis",
                columns: new[] { "conta_id", "nome_normalizado" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sessoes_expira_em",
                table: "sessoes",
                column: "expira_em");

            migrationBuilder.CreateIndex(
                name: "IX_vinculos_cartao_conta_id_responsavel_id",
                table: "vinculos_cartao",
                columns: new[] { "conta_id", "responsavel_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "acessos_do_responsavel");

            migrationBuilder.DropTable(
                name: "chaves_de_protecao");

            migrationBuilder.DropTable(
                name: "ciclos_cartao");

            migrationBuilder.DropTable(
                name: "cobertura");

            migrationBuilder.DropTable(
                name: "contas_que_entraram");

            migrationBuilder.DropTable(
                name: "divisoes_lancamento");

            migrationBuilder.DropTable(
                name: "edicoes_recorrencia");

            migrationBuilder.DropTable(
                name: "faturas_fechadas");

            migrationBuilder.DropTable(
                name: "limites_do_responsavel");

            migrationBuilder.DropTable(
                name: "operacoes_lancamentos");

            migrationBuilder.DropTable(
                name: "operacoes_parcelas_alvos");

            migrationBuilder.DropTable(
                name: "recorrencias");

            migrationBuilder.DropTable(
                name: "referencias_alternativas");

            migrationBuilder.DropTable(
                name: "sessoes");

            migrationBuilder.DropTable(
                name: "tentativas_de_login");

            migrationBuilder.DropTable(
                name: "tipos_lancamento");

            migrationBuilder.DropTable(
                name: "vinculos_cartao");

            migrationBuilder.DropTable(
                name: "atribuicoes_lancamento");

            migrationBuilder.DropTable(
                name: "operacoes_parcelas");

            migrationBuilder.DropTable(
                name: "responsaveis");

            migrationBuilder.DropTable(
                name: "lancamentos");

            migrationBuilder.DropTable(
                name: "contas_finny");
        }
    }
}
