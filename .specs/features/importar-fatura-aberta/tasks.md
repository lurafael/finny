# Importar a fatura em aberto · Tasks

**Approved**: 2026-12-21 - user: "Sim"

**Slice gate**: `dotnet build api/Finny.slnx && dotnet test api/tests/Finny.Tests --no-build --logger "console;verbosity=normal" && node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list`

**Run backend**: `dotnet test api/tests/Finny.Tests --logger "console;verbosity=normal"`

**Run navegador**: `node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list`

**Build**: `dotnet --version && node --version && npm --version`; `test ! -d api && test ! -d web || dotnet build api/Finny.slnx`; `test ! -d api && test ! -d web || npm --prefix web run build`; `test ! -d api && test ! -d web || dotnet test api/Finny.slnx`; `test ! -d api && test ! -d web || node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list`

O repositório atual começa sem os projetos `api` e `web`. O Build verifica as ferramentas nesse estado. Assim que uma das duas pastas existe, passa a exigir todos os comandos de projeto. Usar Git Bash para os comandos do plano. Os scripts npm executam as CLIs pelo `node` para funcionar no caminho do workspace com `&`.

## Slices

- [x] **S1** Abrir a Geral e ver a primeira fatura persistida, com uma conexão simulada e um cartão — FAT-01, FAT-04, FAT-21, FAT-22
  Where: solução .NET, migração SQLite inicial, API e projeção de consulta, tipos OpenAPI, rota Geral React e bases dos testes. Provar no navegador a transição da primeira leitura para os dados. Provar por HTTP que a conta e os dados vêm do escopo local.
- [x] **S2** Conferir o recorte e os subtotais de mais de um cartão — FAT-02, FAT-05, FAT-06, FAT-07
  Where: escolha de ciclo na aplicação, normalização e consultas de cartão, projeção monetária e lista da Geral. Cobrir mês de compra diferente, cartão adicional, final ausente, pagamento, estorno, encargo e reabertura após reiniciar.
- [x] **S3** Atualizar a fatura sem piscar a lista nem repetir a mesma leitura — FAT-08, FAT-09, FAT-13, FAT-24
  Where: ação da Geral, estilos responsivos, coordenação por conta e atualização por identidade de origem. Provar o estado em trânsito, o empilhamento em tela estreita e as duas requisições simultâneas.
- [x] **S4** Conciliar uma cobrança com nova referência e guardar os casos sem evidência — FAT-03, FAT-10, FAT-11, FAT-12
  Where: processamento em lote das referências, migração de referências alternativas e pendências, normalização dos atributos e omissão da cobrança pendente da lista e dos valores. Verificar a resolução da pendência em leitura posterior.
- [x] **S5** Distinguir subtotal parcial de zero confirmado e preservar a leitura — FAT-14, FAT-15, FAT-16, FAT-17
  Where: cobertura persistida e transação da importação, estados da Geral e testes de página incompleta e falha de gravação. Provar o aviso e a lista vazia com dados de origens simuladas.
- [x] **S6** Recuperar a atualização após falha total — FAT-18, FAT-19, FAT-20, FAT-23
  Where: projeções com e sem dados úteis, ação **Tentar de novo**, mapeamento HTTP e diagnóstico do servidor. Provar a recuperação, a preservação da data útil e o corpo seguro em falha interna.

## Checks

**C1** - Composição da primeira leitura (FAT-01)
Proof: browser - salvar `.specs/features/importar-fatura-aberta/captures/Finny-3f-Primeira-Leitura.running.png` a 1280 × 900.

**C2** - Composição da fatura em aberto (FAT-04)
Proof: browser - salvar `.specs/features/importar-fatura-aberta/captures/Finny-3-Geral.running.png` a 1280 × 3412.

**C3** - Composição da atualização com valores anteriores (FAT-08)
Proof: browser - salvar `.specs/features/importar-fatura-aberta/captures/Finny-3g-Atualizando.running.png` a 1280 × 3412.

**C4** - Composição do subtotal parcial (FAT-15)
Proof: browser - salvar `.specs/features/importar-fatura-aberta/captures/Finny-3-Geral-Incompleta.running.png` a 1280 × 3176.

**C5** - Composição da fatura zerada (FAT-16)
Proof: browser - salvar `.specs/features/importar-fatura-aberta/captures/Finny-3h-Sem-Lancamentos.running.png` a 1280 × 1753.

**C6** - Composição da falha sem leitura útil (FAT-18)
Proof: browser - salvar `.specs/features/importar-fatura-aberta/captures/Finny-3e-Indisponivel.running.png` a 1280 × 1270.

**C7** - Jornada local com a Pluggy (FAT-04, FAT-07, FAT-21)
Proof: walk - importar pela Geral em localhost, conferir vencimento, cobertura, **Totais** e lista por cartão e reabrir a leitura persistida. Registrar somente o resultado da verificação.

## Handoff

**Walked:** Em localhost, a primeira abertura iniciou a leitura real pela Pluggy. A Geral abriu o vencimento e os valores com cobertura parcial. Reabrir a página devolveu a mesma fatura persistida. Em uma sessão separada, usamos respostas fictícias com os cartões de exemplo do canvas para abrir a primeira leitura, a Geral completa, a leitura parcial, a fatura zerada e a falha sem dados. O estado de atualização foi alcançado pelo botão **Atualizar dados do banco**. A tentativa após falha, a falha com dados e os casos de conciliação foram exercitados pela suíte de navegador e pelos testes HTTP com SQLite temporário.

**Dispatched:** Verifier e revisão de telas, rodada 1, em `6468a58071ba5552aa84b872480f496ec98d1c49`. Ambos retornaram. Revisão de telas, rodada 2, em `d38382b62087ba83a53c22ccc97e312dcef0f5f0`, retornou com diferenças visuais documentadas em `screens.md`.

**Settled mid-build:** user: "vc precisa seguir o canva, nao é pra ter diferenças visuais, vc esta componentizando com base no canva?" A conferência local dos seis quadros após o ajuste está em `screens.md`.
