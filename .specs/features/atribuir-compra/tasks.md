# Spec 03 · Tasks

**Status**: Aprovado.
**Approved**: 2026-12-21 - user: "Segue a TLC mais adequada para implementar a spec 3. [...] Pode iniciar."
**Slice gate**: `dotnet test api/tests/Finny.Tests --filter FullyQualifiedName~AtribuirCompra --logger "console;verbosity=normal" && node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list atribuir-compra.spec.ts`

**Run backend**: `dotnet test api/tests/Finny.Tests --filter FullyQualifiedName~AtribuirCompra --logger "console;verbosity=normal"`

**Run navegador**: `node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list atribuir-compra.spec.ts`

**Build**: `dotnet build api/Finny.slnx`; `npm --prefix web run build`; `dotnet test api/Finny.slnx`; `node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list`

No Windows, executar os comandos do plano no Git Bash. As suítes novas entram na S1 em `api/tests/Finny.Tests/AtribuirCompraApiTests.cs` e `web/tests/atribuir-compra.spec.ts`. Usar o ID do requisito no início do `DisplayName` xUnit ou do título Playwright. A suíte HTTP usa SQLite temporário e Pluggy fictícia. A suíte de interface reutiliza a preparação de sessão e respostas tipadas da Geral. Os testes de antifalsificação usam a proteção real do servidor.

## Slices

- [x] **S1** Atribuir uma compra a uma pessoa já disponível e conferir a Geral — ATR-01, ATR-02, ATR-08, ATR-19
  Entregar migração, consulta e escrita pelo contrato novo, com **Você** como valor inicial e uma pessoa fictícia semeada apenas na fixture do teste. Abrir o menu na Geral, salvar e conferir a linha e as colunas de **Totais**. Provar upgrade de um banco anterior, distribuição por categoria e o valor total de uma mesma leitura antes e depois da atribuição. A mesma resposta da API serve para preencher a linha e os totais.
- [x] **S2** Proteger a gravação e preservar a atribuição na leitura do banco — ATR-03, ATR-04, ATR-05, ATR-20, ATR-21
  Provar a troca de referência externa com o mesmo ID canônico, a leitura parcial e as recusas para IDs e sessão fora do escopo. Provar a precedência de origem, sessão e antifalsificação e confirmar que os casos recusados preservam o SQLite. Manter a proteção para todos os fluxos de escrita desde S1.
- [x] **S3** Oferecer cadastro, seleção e retorno a Você pelo menu — ATR-09, ATR-10, ATR-11, ATR-12, ATR-13
  Exercitar lista inicialmente só com **Você**, cadastro válido e inválido, nome reservado, equivalência Unicode e cadastro concorrente do mesmo nome em duas compras. No navegador, conferir menu com a opção atual identificada e voltar a **Você**.
- [x] **S4** Mostrar salvamento e recuperar conflito ou resposta indeterminada — ATR-06, ATR-07, ATR-18
  Provar duas edições com a mesma versão, rollback de um cadastro quando a atribuição falha, retorno 5xx depois de confirmar a gravação e timeout enquanto a consulta ainda enxerga a versão anterior. Exercitar foco, cancelamento, clique repetido e o descarte de resultado ao perder a sessão.
  Gate also runs: `node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list login-google.spec.ts geral.spec.ts`.
- [x] **S5** Editar a ocorrência certa em parcelas e distribuir estornos — ATR-14, ATR-15, ATR-16, ATR-17
  Provar uma compra comum, recorrente e parcela individual no grupo, compra de valor zero, ciclo que fechou, ID virtual de sugestão atual, outros lançamentos inelegíveis e um crédito sem par. Cobrir par inequívoco, vínculo ambíguo, substituição de ajuste manual e sugestão fora do total. Ao fechar a entrega, registrar em `docs/entregas.md` o ponto de entrada da interface e o local da regra principal.
  Gate also runs: `dotnet test api/tests/Finny.Tests --filter "FullyQualifiedName~AjusteEstorno|FullyQualifiedName~FaturaApi" --logger "console;verbosity=normal"`.

## Checks

**C1** — Menu, cadastro e Totais na Geral (ATR-09, ATR-11, ATR-19).
Proof: browser - `.specs/features/atribuir-compra/captures/menu-1280.running.png` e `.specs/features/atribuir-compra/captures/cadastro-375.running.png`. Com dados fictícios, capturar a Geral com menu aberto em 1.280 × 900 e com o cadastro aberto em 375 × 844. Comparar alinhamento e estilos com as referências do [contexto](context.md#specific-references). Conferir navegação por teclado, volta de foco, rolagem restrita ao menu longo e ausência de rolagem horizontal na página. Guardar as capturas em `captures/` com o sufixo `.running.png`.

**C2** — Renderizações entre linhas, menu e Totais (ATR-09, ATR-18, ATR-19).
Proof: walk - usar React Profiler com uma fatura fictícia representativa, abrir e fechar o menu, digitar um nome e salvar. Registrar se **Totais** e as linhas com dados inalterados renderizam nas interações locais. Na confirmação, conferir atualização da linha editada e da distribuição.

**C3** — Jornada principal com persistência (ATR-01, ATR-03, ATR-10, ATR-11).
Proof: walk - abrir a Geral com duas compras fictícias de R$ 100,00 e R$ 50,00. Cadastrar um responsável no menu da primeira, conferir a transferência em **Totais**, recarregar, atualizar a origem simulada e conferir de novo. Voltar a atribuição a **Você** e verificar a soma.

## Handoff

O agente executor começa por S1 após o registro das aprovações e a validação TLC via `validate_tasks.py atribuir-compra --execute`. Trabalhar uma fatia por commit local. Após a última fatia, gerar as provas, fazer a conferência na interface e executar a verificação de implementação da TLC. Usar apenas o banco temporário e dados fictícios nas provas. Os quadros vigentes estão vinculados no contexto. O plano não exige editar os arquivos do canvas para executar a feature aprovada.

**Walked:** Independent Test da P1 no servidor real, com SQLite temporário, origem bancária fictícia e identidade de teste. **Você** começou com R$ 150,00. O cadastro de Ana em Mercado levou a R$ 50,00 e R$ 100,00. Os valores se mantiveram após recarregar e após uma atualização em que o banco trocou a referência da compra. Escolher **Você** devolveu os R$ 150,00. Em 1.280 px e em 375 px, a página não rolou para o lado.

**Pictures:** [menu em 1.280 × 900](captures/menu-1280.running.png) e [cadastro com nome recusado em 375 × 844](captures/cadastro-375.running.png).

**Renders (C2):** Fatura com 60 linhas. Abrir e fechar o menu renderiza só a célula da compra, e digitar o nome não renderiza componente. Ao enviar, as linhas renderizam porque todos os controles ficam bloqueados, e **Totais** não renderiza. Na confirmação, **Totais** renderiza uma vez.

**Dispatched:** Verifier em 5a163d3, aprovado. Telas em 5a163d3 e, após o ajuste ao canvas, rodada 2 em a9c68b0, aprovadas. Relatórios em [verificação](verification.md) e [telas](screens.md).
