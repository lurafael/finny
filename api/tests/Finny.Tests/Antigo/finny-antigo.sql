-- Um finny.db fictício, criado pela última versão com SQLite. CopiaDosDadosTests monta o arquivo a partir daqui.
BEGIN TRANSACTION;
CREATE TABLE "__EFMigrationsHistory" (
    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
    "ProductVersion" TEXT NOT NULL
);
INSERT INTO "__EFMigrationsHistory" VALUES('202612210001_Inicial','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210002_SituacaoCiclo','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210003_Conciliacao','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210004_CoberturaDaLeitura','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210005_InstanteDaTentativa','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210006_DataDaCompra','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210006_SessoesPersistidas','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210007_EstornoManual','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210008_DesfechoDoAjuste','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210009_AtribuicaoDeCompras','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210010_DivisaoDeLancamentos','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612210011_OperacoesDeParcelas','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612220012_VinculosDeCartao','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612220013_TiposDeLancamento','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612220014_RespostaDoVencimento','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612220015_GastosForaDoCartao','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612220016_GastosRecorrentes','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612220017_FaturaCerta','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612220018_ParcelasCalculadas','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612220019_SelecaoEmLote','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612220020_OcultacaoDeLancamentos','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612230021_AtribuicaoDeEstornos','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612240022_LimitesDoResponsavel','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612260023_AcessosDoResponsavel','10.0.16');
INSERT INTO "__EFMigrationsHistory" VALUES('202612280024_ContasQueEntraram','10.0.16');
CREATE TABLE "__EFMigrationsLock" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK___EFMigrationsLock" PRIMARY KEY,
    "Timestamp" TEXT NOT NULL
);
CREATE TABLE acessos_do_responsavel (
    id TEXT NOT NULL PRIMARY KEY,
    conta_id TEXT NOT NULL, responsavel_id TEXT NOT NULL,
    email TEXT NOT NULL CHECK(email = lower(trim(email)) AND email <> ''),
    sub TEXT,
    versao INTEGER NOT NULL CHECK(versao > 0),
    UNIQUE(conta_id, responsavel_id, email),
    FOREIGN KEY(conta_id) REFERENCES contas_finny(Id)
);
INSERT INTO "acessos_do_responsavel" VALUES('57F44948-185A-4988-8C6B-EB0A8E4F4725','3E8226AA-9060-4D30-9001-8AA28B7C222B','4835C81F-B59D-4813-A670-B6D76518E2BE','gabi@exemplo.com',NULL,1);
CREATE TABLE atribuicoes_lancamento (
    ContaId TEXT NOT NULL, LancamentoId TEXT NOT NULL, ResponsavelId TEXT, Versao INTEGER NOT NULL, OcultaDoTotal INTEGER NOT NULL DEFAULT 0, Propria INTEGER NOT NULL DEFAULT 0,
    PRIMARY KEY(ContaId, LancamentoId),
    FOREIGN KEY(ContaId, LancamentoId) REFERENCES lancamentos(ContaId, Id),
    FOREIGN KEY(ContaId, ResponsavelId) REFERENCES responsaveis(ContaId, Id)
);
INSERT INTO "atribuicoes_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','6E0DB1CA-34C1-41A7-9520-D212009DBBF0','4835C81F-B59D-4813-A670-B6D76518E2BE',2,0,0);
INSERT INTO "atribuicoes_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','EA2BD54E-554B-4E4E-A4A6-935952CCB486','F1BEFC2B-EFF0-420F-AD14-E579D1BA687F',1,0,0);
INSERT INTO "atribuicoes_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','84094283-5BF0-4DB3-AAA1-78030011B265',NULL,1,1,0);
INSERT INTO "atribuicoes_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','2EA969AD-5711-4B2E-81FC-55CB16893C42','F1BEFC2B-EFF0-420F-AD14-E579D1BA687F',1,0,0);
INSERT INTO "atribuicoes_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','6ACF5643-8291-49CF-95B1-061E2B053979','F1BEFC2B-EFF0-420F-AD14-E579D1BA687F',1,0,0);
INSERT INTO "atribuicoes_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','46B98E5A-960C-4D00-B984-679F017918C8','4835C81F-B59D-4813-A670-B6D76518E2BE',2,0,0);
CREATE TABLE ciclos_cartao (
    Id TEXT NOT NULL PRIMARY KEY,
    ContaId TEXT NOT NULL REFERENCES contas_finny(Id) ON DELETE CASCADE,
    Conexao TEXT NOT NULL, Credito TEXT NOT NULL, Instituicao TEXT NOT NULL,
    Final TEXT, Bandeira TEXT, Mes TEXT NOT NULL, Vencimento TEXT
, "Aberto" INTEGER NOT NULL DEFAULT 1, "DadosConfirmados" INTEGER NOT NULL DEFAULT 0, "ultima_leitura_util" INTEGER NULL, "ultima_leitura_confirmada" INTEGER NULL);
INSERT INTO "ciclos_cartao" VALUES('97562312-AE39-4530-A506-7054267C4C9D','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','Nubank','5530',NULL,'2027-01',NULL,1,1,1798470000000,1798470000000);
INSERT INTO "ciclos_cartao" VALUES('D514C068-1CFD-4E80-B0FA-9B8F4BDB2573','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','itau','Itaú','1234',NULL,'2027-01',NULL,1,1,1798470000000,1798470000000);
CREATE TABLE cobertura (
    Id TEXT NOT NULL PRIMARY KEY,
    ContaId TEXT NOT NULL REFERENCES contas_finny(Id) ON DELETE CASCADE,
    Conexao TEXT NOT NULL, Credito TEXT, Nome TEXT NOT NULL, Completa INTEGER NOT NULL, Motivo TEXT
);
INSERT INTO "cobertura" VALUES('14F5A217-2857-46A4-AD7B-1CC6B4D53CD5','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','Nubank',1,NULL);
INSERT INTO "cobertura" VALUES('A142109A-81C6-47C9-BF71-ABAA3FDBEA4B','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','itau','Itaú',1,NULL);
CREATE TABLE contas_finny (
    Id TEXT NOT NULL PRIMARY KEY,
    UltimaLeituraUtil TEXT
, "HouveDadosNaTentativa" INTEGER NOT NULL DEFAULT 0, "UltimaTentativa" TEXT NULL);
INSERT INTO "contas_finny" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','2026-12-28 15:00:00+00:00',1,'2026-12-28 15:00:00+00:00');
CREATE TABLE contas_que_entraram (
    id TEXT NOT NULL PRIMARY KEY,
    conta_id TEXT NOT NULL,
    sub TEXT NOT NULL,
    email TEXT NOT NULL CHECK(email = lower(trim(email)) AND email <> ''),
    UNIQUE(conta_id, sub),
    UNIQUE(conta_id, email),
    FOREIGN KEY(conta_id) REFERENCES contas_finny(Id)
);
INSERT INTO "contas_que_entraram" VALUES('A8768672-317D-4619-B023-334FBF3CD446','3E8226AA-9060-4D30-9001-8AA28B7C222B','sub-da-gabi','gabi@exemplo.com');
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
INSERT INTO "divisoes_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','6E0DB1CA-34C1-41A7-9520-D212009DBBF0','4835C81F-B59D-4813-A670-B6D76518E2BE',NULL,1000,2000);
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
INSERT INTO "edicoes_recorrencia" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','46B98E5A-960C-4D00-B984-679F017918C8',2,NULL,NULL,NULL,NULL,NULL,NULL);
CREATE TABLE faturas_fechadas (
    ContaId TEXT NOT NULL, Conexao TEXT NOT NULL, Credito TEXT NOT NULL, Referencia TEXT NOT NULL,
    Vencimento TEXT NOT NULL, Fechamento TEXT, TotalCentavos INTEGER,
    PRIMARY KEY(ContaId, Conexao, Referencia),
    FOREIGN KEY(ContaId) REFERENCES contas_finny(Id)
);
INSERT INTO "faturas_fechadas" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','dez','2026-12-10','2026-11-30',50000);
CREATE TABLE lancamentos (
    Id TEXT NOT NULL PRIMARY KEY,
    ContaId TEXT NOT NULL REFERENCES contas_finny(Id) ON DELETE CASCADE,
    Conexao TEXT NOT NULL, Credito TEXT NOT NULL, Referencia TEXT NOT NULL,
    IdentificadorInstituicao TEXT, Final TEXT, Bandeira TEXT, Descricao TEXT NOT NULL,
    Data TEXT NOT NULL, Centavos INTEGER NOT NULL, Natureza INTEGER NOT NULL,
    Mes TEXT, FaturaOficial TEXT, Parcela INTEGER, TotalParcelas INTEGER, DescricaoOrigem TEXT
, "MotivoPendente" TEXT NULL, "DataCompra" TEXT NULL, "Manual" INTEGER NOT NULL DEFAULT 0, "Desfecho" TEXT NULL, "CreditoSubstitutoId" TEXT NULL, "RespostaMes" TEXT NULL, "RespostaDaFatura" INTEGER NOT NULL DEFAULT 0, "ForaDoCartao" INTEGER NOT NULL DEFAULT 0, RecorrenciaId TEXT, RecorrenciaMes TEXT, Lancamento TEXT, MesPrevisto TEXT, Calculada INTEGER NOT NULL DEFAULT 0, CompraChave TEXT, HoraCompra TEXT);
INSERT INTO "lancamentos" VALUES('0CD79FFF-6A66-4AC6-82EF-CEB5E19CB4DF','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','calculada:0cd79fff-6a66-4ac6-82ef-ceb5e19cb4df',NULL,'5530',NULL,'Notebook 07/10','2026-12-10',50000,0,'2027-05',NULL,7,10,NULL,NULL,'2026-10-02',0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,NULL,1,'item|nubank|5530|NOTEBOOK|2026-10-02|10|',NULL);
INSERT INTO "lancamentos" VALUES('18180679-6979-4264-8DA2-ABCACDF2C933','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','calculada:18180679-6979-4264-8da2-abcacdf2c933',NULL,'5530',NULL,'Notebook 10/10','2026-12-10',50000,0,'2027-08',NULL,10,10,NULL,NULL,'2026-10-02',0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,NULL,1,'item|nubank|5530|NOTEBOOK|2026-10-02|10|',NULL);
INSERT INTO "lancamentos" VALUES('2EA95876-A390-4225-AAB5-3422FEA09BCD','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','calculada:2ea95876-a390-4225-aab5-3422fea09bcd',NULL,'5530',NULL,'Notebook 08/10','2026-12-10',50000,0,'2027-06',NULL,8,10,NULL,NULL,'2026-10-02',0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,NULL,1,'item|nubank|5530|NOTEBOOK|2026-10-02|10|',NULL);
INSERT INTO "lancamentos" VALUES('2EA969AD-5711-4B2E-81FC-55CB16893C42','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','note-3',NULL,'5530',NULL,'Notebook 03/10','2026-12-10',50000,0,'2027-01',NULL,3,10,NULL,NULL,'2026-10-02',0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,'2027-01',0,NULL,NULL);
INSERT INTO "lancamentos" VALUES('6E0DB1CA-34C1-41A7-9520-D212009DBBF0','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','itau','ref-itau',NULL,'1234',NULL,'Padaria','2026-12-10',3000,0,'2027-01',NULL,NULL,NULL,NULL,NULL,NULL,0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,'2027-01',0,NULL,NULL);
INSERT INTO "lancamentos" VALUES('7A10B88F-C927-4F28-BC19-F1606E206442','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','itau','sem-mes',NULL,'1234',NULL,'Sem vencimento','2026-12-10',990,0,NULL,NULL,NULL,NULL,NULL,'vencimento',NULL,0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,NULL,0,NULL,NULL);
INSERT INTO "lancamentos" VALUES('84094283-5BF0-4DB3-AAA1-78030011B265','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','mercado',NULL,'5530',NULL,'Mercado','2026-12-10',12345,0,'2027-01',NULL,NULL,NULL,NULL,NULL,NULL,0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,'2027-01',0,NULL,'18:30:05');
INSERT INTO "lancamentos" VALUES('847560E4-F6FB-4176-933D-F86D2040E21D','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','note-2',NULL,'5530',NULL,'Notebook 02/10','2026-11-02',50000,0,'2026-12','dez',2,10,NULL,NULL,'2026-10-02',0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,NULL,0,NULL,NULL);
INSERT INTO "lancamentos" VALUES('A654D9EF-3BDF-494A-BA02-7EA0B43CB2E5','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','calculada:a654d9ef-3bdf-494a-ba02-7ea0b43cb2e5',NULL,'5530',NULL,'Notebook 09/10','2026-12-10',50000,0,'2027-07',NULL,9,10,NULL,NULL,'2026-10-02',0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,NULL,1,'item|nubank|5530|NOTEBOOK|2026-10-02|10|',NULL);
INSERT INTO "lancamentos" VALUES('B818CCE1-3D2A-424B-A143-779268D44BEA','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','calculada:b818cce1-3d2a-424b-a143-779268d44bea',NULL,'5530',NULL,'Notebook 04/10','2026-12-10',50000,0,'2027-02',NULL,4,10,NULL,NULL,'2026-10-02',0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,NULL,1,'item|nubank|5530|NOTEBOOK|2026-10-02|10|',NULL);
INSERT INTO "lancamentos" VALUES('BDDD2C8B-127F-4B84-A48D-E7E1B8B53A0B','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','calculada:bddd2c8b-127f-4b84-a48d-e7e1b8b53a0b',NULL,'5530',NULL,'Notebook 05/10','2026-12-10',50000,0,'2027-03',NULL,5,10,NULL,NULL,'2026-10-02',0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,NULL,1,'item|nubank|5530|NOTEBOOK|2026-10-02|10|',NULL);
INSERT INTO "lancamentos" VALUES('D3267134-3189-4F0F-BEC1-D2769070EC4F','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','calculada:d3267134-3189-4f0f-bec1-d2769070ec4f',NULL,'5530',NULL,'Notebook 06/10','2026-12-10',50000,0,'2027-04',NULL,6,10,NULL,NULL,'2026-10-02',0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,NULL,1,'item|nubank|5530|NOTEBOOK|2026-10-02|10|',NULL);
INSERT INTO "lancamentos" VALUES('DB3D25DF-2AD7-429C-838C-DA51279A5984','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','itau','estorno',NULL,'1234',NULL,'Estorno da loja','2026-12-10',-1500,2,'2027-01',NULL,NULL,NULL,NULL,NULL,NULL,0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,'2027-01',0,NULL,NULL);
INSERT INTO "lancamentos" VALUES('EA2BD54E-554B-4E4E-A4A6-935952CCB486','3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','ref-nubank',NULL,'5530',NULL,'Oficina','2026-12-10',77700,0,'2027-01',NULL,NULL,NULL,NULL,NULL,NULL,0,NULL,NULL,NULL,0,0,NULL,NULL,NULL,'2027-01',0,NULL,NULL);
INSERT INTO "lancamentos" VALUES('6ACF5643-8291-49CF-95B1-061E2B053979','3E8226AA-9060-4D30-9001-8AA28B7C222B','','','manual:6acf5643-8291-49cf-95b1-061e2b053979',NULL,NULL,NULL,'Aluguel dividido','2026-12-27',5000,0,NULL,NULL,NULL,NULL,NULL,NULL,NULL,1,NULL,NULL,NULL,0,1,NULL,NULL,NULL,NULL,0,NULL,NULL);
INSERT INTO "lancamentos" VALUES('46B98E5A-960C-4D00-B984-679F017918C8','3E8226AA-9060-4D30-9001-8AA28B7C222B','','','manual:46b98e5a-960c-4d00-b984-679f017918c8',NULL,NULL,NULL,'Luz','2026-12-27',5000,0,NULL,NULL,NULL,NULL,NULL,NULL,NULL,1,NULL,NULL,NULL,0,1,'A8ADD393-23F7-44E3-BFDB-C3614685D92C','2026-12',NULL,NULL,0,NULL,NULL);
CREATE TABLE limites_do_responsavel (
    conta_id TEXT NOT NULL, responsavel_id TEXT NOT NULL,
    parcelados_centavos INTEGER CHECK(parcelados_centavos > 0),
    compras_do_mes_centavos INTEGER CHECK(compras_do_mes_centavos > 0),
    versao INTEGER NOT NULL CHECK(versao > 0),
    PRIMARY KEY(conta_id, responsavel_id),
    FOREIGN KEY(conta_id) REFERENCES contas_finny(Id)
);
INSERT INTO "limites_do_responsavel" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','4835C81F-B59D-4813-A670-B6D76518E2BE',20000,NULL,1);
CREATE TABLE operacoes_lancamentos (
    ContaId TEXT NOT NULL REFERENCES contas_finny (Id),
    Id TEXT NOT NULL,
    Referencia TEXT NOT NULL,
    Antes TEXT NOT NULL,
    Depois TEXT NOT NULL,
    Desfeita INTEGER NOT NULL,
    PRIMARY KEY (ContaId, Id)
);
INSERT INTO "operacoes_lancamentos" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','5BB94D9F-9411-4F07-B37F-F013D0C2BCBE','CfDJ8DF4CpuehNZMovcLSzZyX9Bm319Ld-qPtfZAIISdPHRiJ-Z-F5WL24goDjFmL7zWSSuRGF9WtcCHFOzfLWb1AH20uXjFErnZSuCR_nFzL3xtc-iRWBCx24G66ApBL4FDiOb2QGYLt2f569wqx305U_fbo4-hPUliChQWzDxm5iSj6Vf_sYCLJbhl_05g22LmrfIhOEVauD4DXRpO7R7flR94gNnuenoBCH4GDhvgWtWEQCfBYCCBHeHZ0h1QAKrd84JlZhIiS26S-sF8ka2-JdWGgmD_Ku1w2ZD113gzzGuEFKCHz6hKBZGIkZul4Czv6bDDrAiHeJqsS3EEXAwgqXur1eo4MLUO_HZRRH54zlIkM4wowcszNpwquWCSb8E5ejjZ9RFxSR5EzaQiXEesnNErsYzjCHnlw14aj4-ebaIs8UMxsd_Gs5FcIInSgbk1WeSya1Flxvjf0gJEcNdukq889vNmZJAJLzNXlnDsr4nGAVN2f5Da4443gtfLXZzSUSNWb-xMqgYCINaPR-nYu7OWOUWx6oQ_CTiOLLGS0rPVLvJ4B-GVGiGe4q2XtGD_NoW2d0pLldjY0UZpAW9JVlzvLMjCJZAVOb_8OR0Cupf5Wagga25vINc7bBFg6DhS2QZL_WKESO0GO1XCvlqLWFsgwzCUPfJOGb0H7YpVVWtkOIQFb3pWJCGRfiXYQYOJv9L3fuMgCazKgYTOqwZbJ5fl5LwY9HOxWb23j3JABH818lYuPdZ-tQbbDUdh-0fWY7A1ZjImcKmO-agGSMPXwBqj2TdWs12E36Jo4zXSYxIC-zZvV7qDFuZn6n8KyTv7BvT9GfLWMOZD-7Db9cwhxn-6wFgw-3EAy-HQcJq4MrYcKQ61_C4UsFdXU_OJxspIa0qtBdxHpVB2zhpcULp-VQE2RUkAe2CkfFENCfJs1vizKz_hy13msJcvAzEmUdpJAgKwrgKyDHz4e4GtGQAp4d-h8vvy7qMVUhvEIF4rluisXtT7lKagkmzEOX15lCOavqK1LfrRgUB3OUcMJFsR8Dif6CUrG4eLGLrrYc6TztysmjDNpgXd6Zf4IN7vHcEQ2GTJKkBD_cI0pwpO6QeDB8R-LqmeOY_FllUTfTqxK39eXjvVSBXhUPp8s80oA-SJT3o9HeBLmf1knT-nyrlkIHy2IlXo_rX-heG362yaG9fjdUFdtaHe0hZ47Goy362jLIfHEa-MvsfPX29ZXIsNAjDcrivvfQyiBiEv4K7o4Na18QU_Mo_CxYGCYanIhpNDzA','{"Alvos":[{"Id":"ea2bd54e-554b-4e4e-a4a6-935952ccb486","Data":"2026-12-10","Mes":"2027-01","Centavos":77700,"Versao":0,"VersaoTipo":0,"Estado":{"ResponsavelId":"00000000-0000-0000-0000-000000000000","Divisao":null,"Propria":false},"RecorrenciaId":null,"OcultaDoTotal":false}],"Proximos":[],"ExigeConfirmacao":false,"Acao":"atribuir"}','{"Alvos":[{"Id":"ea2bd54e-554b-4e4e-a4a6-935952ccb486","Data":"2026-12-10","Mes":"2027-01","Centavos":77700,"Versao":1,"VersaoTipo":0,"Estado":{"ResponsavelId":"f1befc2b-eff0-420f-ad14-e579d1ba687f","Divisao":null,"Propria":false},"RecorrenciaId":null,"OcultaDoTotal":false}],"Proximos":[],"ExigeConfirmacao":false,"Acao":"atribuir"}',0);
INSERT INTO "operacoes_lancamentos" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','A2665A45-6A33-4F2D-9A1C-F23F5B67B591','CfDJ8DF4CpuehNZMovcLSzZyX9B4L50Q9VXa6tv-03Xsh9BElpV7g7lT00gxpo-6Zi2OIUJVyHXSY81ifFy-y4N6fPdmV4GsBJh_d58RxpK1m_j4wjduFpqOulvhJ_94FM0grMT4ItSw-EtgdkOYDVcZNKm-OxJgTSQ09lMWPVwyt3VcoEPlrtZCiTP-9wN2J_wybNQ1xumQZKh9IsK-Va-BkXYaBqApXaLQfelUE6N9hZ2cApwCtgMmBre9YUs1CvI9srbldDkiz2wCT_UqCX0YKDL50fEmy-Mlim332WYtHYj-1fbzD8oWMaWv_2ev_rRhLiiXKxZZAr-d93NdbDn77tow_lwbzHsZbdTqGpUt8sTVVIrseZPX58xLpx8jfAHUFnt9vvNxJRzzkiWmGYGHeI0eyYjbr8elZnIso-Ud29QKIu9l66SrnHiDuVf4texjl7ujo6-IT6nERiYrgU63dBxsMy94Fj7xNIIL1KVoB39ywnRAIjaH-OZ2CcausbTSSMZQzma1fWROpDjsScPfAKFAZafqnq4yEcHQemO5BATUlzcYKPZnUHt3ye41EHJ9RdaNTeM_ceV9-U8W4-IO2cBdV-OOxWBhjO9vuzNb7qiw0I8fn-6xgFBePjnsvilrgNW0hMLYW_C8sL-H8TSUWc1cQzswED4ImUB-nD0SiRe5FAwWBG-2AfdVwvvh8xOuVv5LS6z-sIb6qklkLRzGwJ2bZbUavc_9mFtOmCZTFqL7uxWIJAPCM3R5Lt7_QI2p0II6jYbNDZrPYf1IRlOovJxmJflYxuLDN9BKPgHdFsWs1Sta1ssySdZr_6pcDaFGQ35uLP0oNrMWewAByJTLn9XjNcNfFHeLcHjpBMECKKyXkfuR2AifLfWrvFqJ5PcRuXBxZPgtp-vUbKJWmqefSu93B3YYchmYZn_A3Yz1_qtNDAyOc4XEVrzJXy9Ouc7dbuyNw4uP6YhSaHGYiS2XPxykRpLPFkulRu0wb9Q50xcZY8e48UauMec0usbJvdh3cP8ME8x7-Xlt8RJlynum15CLIf_05e6hqcqQ2KWwHnHONmRORYa1KiXIvHJOTJeWWH3KB7bYSVC-pedJxhoHmRD3a6LmxJjOBDR9hpfyyptuxPzLoyTO9f4fzM1N17KDHPzImH-lrZbCtj04wNtJMEZwRfN8w6uHTrhfkdxwxU11','{"Alvos":[{"Id":"84094283-5bf0-4db3-aaa1-78030011b265","Data":"2026-12-10","Mes":"2027-01","Centavos":12345,"Versao":0,"VersaoTipo":1,"Estado":{"ResponsavelId":"00000000-0000-0000-0000-000000000000","Divisao":null,"Propria":false},"RecorrenciaId":null,"OcultaDoTotal":false}],"Proximos":[],"ExigeConfirmacao":false,"Acao":"ocultar"}','{"Alvos":[{"Id":"84094283-5bf0-4db3-aaa1-78030011b265","Data":"2026-12-10","Mes":"2027-01","Centavos":12345,"Versao":1,"VersaoTipo":1,"Estado":{"ResponsavelId":"00000000-0000-0000-0000-000000000000","Divisao":null,"Propria":false},"RecorrenciaId":null,"OcultaDoTotal":true}],"Proximos":[],"ExigeConfirmacao":false,"Acao":"ocultar"}',0);
CREATE TABLE operacoes_parcelas (
    ContaId TEXT NOT NULL, OperacaoId TEXT NOT NULL, Acao TEXT NOT NULL, AncoraId TEXT NOT NULL,
    Pedido TEXT NOT NULL, Estado TEXT NOT NULL CHECK(Estado IN ('confirmada', 'desfeita')),
    PRIMARY KEY(ContaId, OperacaoId),
    FOREIGN KEY(ContaId, AncoraId) REFERENCES lancamentos(ContaId, Id)
);
INSERT INTO "operacoes_parcelas" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','AC17FF9A-8304-4FE0-A906-F8E86A777E6E','atribuir','2EA969AD-5711-4B2E-81FC-55CB16893C42','{"ancora":"2ea969ad-5711-4b2e-81fc-55cb16893c42","Versao":0,"Edicao":{"Acao":"atribuir","ResponsavelId":"f1befc2b-eff0-420f-ad14-e579d1ba687f","Nome":null,"PrimeiroResponsavelId":null,"SegundoResponsavelId":null}}','confirmada');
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
INSERT INTO "operacoes_parcelas_alvos" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','AC17FF9A-8304-4FE0-A906-F8E86A777E6E','2EA969AD-5711-4B2E-81FC-55CB16893C42','2027-01',50000,1,NULL,NULL,NULL,NULL,NULL);
CREATE TABLE recorrencias (
    ContaId TEXT NOT NULL, Id TEXT NOT NULL, Descricao TEXT NOT NULL, Centavos INTEGER NOT NULL CHECK(Centavos > 0),
    PrimeiraData TEXT NOT NULL, Frequencia TEXT NOT NULL CHECK(Frequencia IN ('mes', 'ano')), UltimoMes TEXT,
    ResponsavelId TEXT, PrimeiroResponsavelId TEXT, SegundoResponsavelId TEXT,
    PrimeiraParteCentavos INTEGER, SegundaParteCentavos INTEGER, VersaoDosProximos INTEGER NOT NULL DEFAULT 0,
    PRIMARY KEY(ContaId, Id),
    CHECK((PrimeiraParteCentavos IS NULL) = (SegundaParteCentavos IS NULL)),
    CHECK(PrimeiraParteCentavos IS NULL OR PrimeiraParteCentavos + SegundaParteCentavos = Centavos),
    FOREIGN KEY(ContaId) REFERENCES contas_finny(Id),
    FOREIGN KEY(ContaId, ResponsavelId) REFERENCES responsaveis(ContaId, Id),
    FOREIGN KEY(ContaId, PrimeiroResponsavelId) REFERENCES responsaveis(ContaId, Id),
    FOREIGN KEY(ContaId, SegundoResponsavelId) REFERENCES responsaveis(ContaId, Id)
);
INSERT INTO "recorrencias" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','A8ADD393-23F7-44E3-BFDB-C3614685D92C','Luz',5000,'2026-12-27','mes',NULL,'4835C81F-B59D-4813-A670-B6D76518E2BE',NULL,NULL,NULL,NULL,1);
CREATE TABLE referencias_alternativas (
    ContaId TEXT NOT NULL, Conexao TEXT NOT NULL, Referencia TEXT NOT NULL, LancamentoId TEXT NOT NULL,
    PRIMARY KEY(ContaId, Conexao, Referencia),
    FOREIGN KEY(ContaId, LancamentoId) REFERENCES lancamentos(ContaId, Id) ON DELETE CASCADE
);
INSERT INTO "referencias_alternativas" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','item','mercado-antigo','84094283-5BF0-4DB3-AAA1-78030011B265');
CREATE TABLE responsaveis (
    ContaId TEXT NOT NULL REFERENCES contas_finny(Id),
    Id TEXT NOT NULL, Nome TEXT NOT NULL, NomeNormalizado TEXT NOT NULL,
    PRIMARY KEY(ContaId, Id)
);
INSERT INTO "responsaveis" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','4835C81F-B59D-4813-A670-B6D76518E2BE','Gabi','GABI');
INSERT INTO "responsaveis" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','F1BEFC2B-EFF0-420F-AD14-E579D1BA687F','Bia','BIA');
CREATE TABLE "sessoes" (
    "Chave" TEXT NOT NULL CONSTRAINT "PK_sessoes" PRIMARY KEY,
    "Ticket" BLOB NOT NULL,
    "ExpiraEm" INTEGER NOT NULL
);
INSERT INTO "sessoes" VALUES('sessao-1',X'01',1798529449000);
INSERT INTO "sessoes" VALUES('sessao-2',X'01',1798529452000);
CREATE TABLE tipos_lancamento (
    ContaId TEXT NOT NULL, LancamentoId TEXT NOT NULL,
    Tipo TEXT NOT NULL CHECK(Tipo IN ('compra-do-mes', 'recorrente')),
    Versao INTEGER NOT NULL CHECK(Versao > 0),
    PRIMARY KEY(ContaId, LancamentoId),
    FOREIGN KEY(ContaId, LancamentoId) REFERENCES lancamentos(ContaId, Id)
);
INSERT INTO "tipos_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','84094283-5BF0-4DB3-AAA1-78030011B265','recorrente',1);
INSERT INTO "tipos_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','6ACF5643-8291-49CF-95B1-061E2B053979','compra-do-mes',1);
INSERT INTO "tipos_lancamento" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','46B98E5A-960C-4D00-B984-679F017918C8','recorrente',1);
CREATE TABLE vinculos_cartao (
    conta_id TEXT NOT NULL, conexao TEXT NOT NULL, credito TEXT NOT NULL, final_normalizado TEXT NOT NULL,
    vinculado INTEGER NOT NULL CHECK(vinculado IN (0, 1)), responsavel_id TEXT,
    versao INTEGER NOT NULL CHECK(versao > 0),
    PRIMARY KEY(conta_id, conexao, credito, final_normalizado),
    CHECK(vinculado = 1 OR responsavel_id IS NULL),
    FOREIGN KEY(conta_id) REFERENCES contas_finny(Id),
    FOREIGN KEY(conta_id, responsavel_id) REFERENCES responsaveis(ContaId, Id)
);
INSERT INTO "vinculos_cartao" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','item','itau','1234',1,'4835C81F-B59D-4813-A670-B6D76518E2BE',1);
INSERT INTO "vinculos_cartao" VALUES('3E8226AA-9060-4D30-9001-8AA28B7C222B','item','nubank','5530',1,NULL,1);
CREATE INDEX IX_ciclos_cartao_ContaId ON ciclos_cartao(ContaId);
CREATE UNIQUE INDEX IX_lancamentos_ContaId_Conexao_Referencia ON lancamentos(ContaId, Conexao, Referencia);
CREATE INDEX IX_cobertura_ContaId ON cobertura(ContaId);
CREATE UNIQUE INDEX IX_lancamentos_ContaId_Id ON lancamentos(ContaId, Id);
CREATE INDEX IX_referencias_alternativas_ContaId_LancamentoId
    ON referencias_alternativas(ContaId, LancamentoId);
CREATE INDEX "IX_sessoes_ExpiraEm" ON "sessoes" ("ExpiraEm");
CREATE UNIQUE INDEX IX_responsaveis_ContaId_NomeNormalizado ON responsaveis(ContaId, NomeNormalizado);
CREATE INDEX IX_atribuicoes_lancamento_ContaId_ResponsavelId
    ON atribuicoes_lancamento(ContaId, ResponsavelId);
CREATE INDEX IX_divisoes_lancamento_ContaId_PrimeiroResponsavelId
    ON divisoes_lancamento(ContaId, PrimeiroResponsavelId);
CREATE INDEX IX_divisoes_lancamento_ContaId_SegundoResponsavelId
    ON divisoes_lancamento(ContaId, SegundoResponsavelId);
CREATE INDEX IX_operacoes_parcelas_alvos_ContaId_LancamentoId
    ON operacoes_parcelas_alvos(ContaId, LancamentoId);
CREATE INDEX IX_vinculos_cartao_conta_id_responsavel_id ON vinculos_cartao(conta_id, responsavel_id);
CREATE UNIQUE INDEX IX_lancamentos_ContaId_RecorrenciaId_RecorrenciaMes
    ON lancamentos(ContaId, RecorrenciaId, RecorrenciaMes);
CREATE UNIQUE INDEX IX_lancamentos_calculada ON lancamentos (ContaId, CompraChave, Parcela) WHERE Calculada = 1;
COMMIT;
