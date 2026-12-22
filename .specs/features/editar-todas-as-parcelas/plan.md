# Spec 06 · Editar todas as parcelas

**Approved**: 2026-12-21 - user: "ok deixa pronto ai a documentação"

**Break the plan:** round 1 - critical: 1, high: 2 - confirmar explicitamente a lista de parcelas candidatas, preservar divisões manuais com proporções diferentes e bloquear o lote quando a leitura local não confirmar a elegibilidade.

## Revisão de 2026-12-21

O usuário pediu para voltar à simplicidade: “Se eu passar pra pessoa um parcelado, perguntamos em um modal se é uma ou todas ou cancelar”. Depois de ver o que havia a mais e a proposta de corte, aprovou com “Faz isso, ajusta a doc e tudo mais”.

- **Modal único.** **Só esta parcela**, **Todas as parcelas** ou **Cancelar**. A escolha grava na hora.
- **Saem** a janela de conferência, a rota de prévia e o bloqueio por parcela com outro ajuste. **Todas as parcelas** substitui o ajuste que cada parcela tiver.
- **Editar divisão** vale só para a parcela aberta. **Dividir com** usa o modal.
- **Ficam** o **Desfazer** no aviso e as proteções do servidor.
- **Sem carregamento na linha.** A pedido do usuário, a linha não mostra mais **Salvando…** em nenhuma edição. O modal mostra enquanto grava todas.
- **Visual do modal.** A pedido do usuário, a compra aparece em destaque e cada alcance é um cartão com ícone e explicação curta. **Cancelar** fica embaixo.
- **Desfazer divisão não pergunta.** O usuário achou o modal dúbio nesse caso: “é só desfazer a transação q foi feita”. O Finny volta o que foi dividido junto: todas as parcelas da operação ou só a parcela aberta.

O restante do plano já descreve esta versão. As respostas originais estão em [Answers](#answers). Risco aceito: duas compras iguais, na mesma loja, no mesmo dia e com números de parcela diferentes são editadas juntas. O aviso mostra a contagem e desfaz.

## Problem

Na Geral, a ADM precisa repetir a atribuição ou a divisão em cada parcela de uma compra. Algumas parcelas já importadas pertencem a vencimentos posteriores ao mostrado na tela. A ADM precisa editar todas de uma vez, com uma pergunta só, e poder desfazer.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Alterar parcelas sem a escolha da ADM ou de outra conta. | Gravar só depois da escolha no modal, recusar conflitos de identidade nos dados e resolver o alcance sob a conta autenticada. | 3, 4, 9, 13 |
| Alterar fatura reconhecida como fechada ou inventar uma parcela. | Exigir evidência local atual de ciclo editável e revalidá-la ao gravar e desfazer. | 4, 9, 12 |
| Gravar apenas parte da operação ou editar uma parcela que mudou em outra aba. | Conferir a versão da parcela aberta e gravar todos os alvos na mesma transação. | 7, 9, 12 |
| Duplicar edição ou cadastro ao repetir um pedido. | Vincular a confirmação ao identificador de operação da conta e reconhecer repetição do mesmo pedido. | 10 |
| Ratear o valor bancário errado ou mexer na soma da fatura. | Calcular em centavos por ocorrência e reaproveitar a projeção de compras e estornos. | 6, 11 |

## External behavior

None - a edição consulta e grava dados do Finny. Usa metadados já normalizados pela importação, sem chamada à Pluggy, garantia de que parcelas futuras serão enviadas ou mudança no contrato do conector.

## Shape

Reaproveitar a revisão da Geral, as validações das Specs 03 e 05 e a projeção de **Totais**. A aplicação determina série, alcance, elegibilidade, distribuição e contagens. O SQLite assegura a escrita integral e o frontend apresenta o resultado retornado.

1. `MenuDoResponsavel` e `JanelaDaDivisao` (exists) coletam a ação, e `JanelaDoAlcance` (new) pergunta o alcance. `useAtribuicoes` (exists) coordena gravação, recuperação e atualização da Geral.
2. `FaturaController` (exists) recebe o ID interno da parcela, extrai a conta da sessão e encaminha o comando ao caso de uso de edição de parcelas (new).
3. O caso de uso consulta `LeiturasFatura` (exists), resolve a série no conjunto de ocorrências da conta e calcula os alvos. **Só esta parcela** continua nas rotas atuais.
4. `LeiturasFatura` (exists) confere a versão em transação, escreve `atribuicoes_lancamento` e `divisoes_lancamento` e registra a operação de série (door 1).
5. `FaturaController` devolve a confirmação, e `ConsultarFaturas` (exists) projeta a Geral atual. `useAtribuicoes` atualiza a lista mantendo busca e categoria.

```mermaid
sequenceDiagram
    participant U as useAtribuicoes
    participant J as MenuDoResponsavel / JanelaDoAlcance / JanelaDaDivisao
    participant F as FaturaController
    participant E as Caso de uso de edição de parcelas
    participant L as LeiturasFatura
    participant C as ConsultarFaturas
    J->>U: 1. Ação e alcance
    U->>F: 1. Ação e parcela de referência
    F->>E: 2. Comando e conta da sessão
    E->>L: 3. Ler ocorrências e resolver alvos
    E->>L: 4. Conferir a versão e gravar todas
    F->>C: 5. Projetar a Geral
    F-->>U: 5. Resultado e Geral atualizada
```

**Changes underneath**

| Front | What changes |
| --- | --- |
| Domain | Cada parcela conserva sua identidade interna. A série resolve o alcance da edição e não substitui a chave de conciliação de ocorrências nem o agrupamento usado para estornos. |
| Stored data | Migração aditiva para as operações de série, sem backfill. Resolver os vínculos sobre os dados disponíveis em cada leitura; dados antigos incompletos deixam somente a edição individual. |
| Readers | `ConsultarFaturas` e `LancamentoExibido` informam que a linha é parcelada. `Geral` e `useRevisao` continuam usando a projeção do servidor. |
| Shared code | `AtribuirCompra` mantém a validação de compra e responsável. `DividirLancamento` mantém partes positivas e responsáveis distintos. Os comandos de série verificam o próprio recorte, sem reutilizar `EstaNoRecorte` nas parcelas de ciclos posteriores. `LeiturasFatura` preserva os comandos individuais e a importação. |

```mermaid
erDiagram
    CONTA ||--o{ LANCAMENTO : contém
    CONTA ||--o{ OPERACAO_DE_SERIE : escopa
    OPERACAO_DE_SERIE ||--|{ ALVO : registra
    LANCAMENTO ||--o{ ALVO : referencia
    LANCAMENTO ||--o| ATRIBUICAO : tem
    ATRIBUICAO ||--o| DIVISAO : tem
```

New: operação identificada unicamente por conta e UUID do pedido. Cada alvo aparece uma vez na operação e guarda o estado anterior e a versão confirmada. A série é resolvida na leitura, sem novo identificador bancário, heurística de valor ou migração dos lançamentos.

```mermaid
stateDiagram-v2
    [*] --> Modal: ação em parcela
    Modal --> [*]: Cancelar
    Modal --> Individual: Só esta parcela
    Modal --> Salvando: Todas as parcelas
    Salvando --> Confirmada: gravação recebida ou recuperada
    Salvando --> Modal: recusa com o motivo
    Salvando --> Indeterminada: resposta perdida
    Indeterminada --> Salvando: repetir o mesmo pedido
    Confirmada --> Desfeita: desfazer o lote intacto
    Confirmada --> Conflito: alvo alterado antes de desfazer
```

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/faturas/aberta` | Critérios atuais. | Campos atuais e número/total opcionais na ocorrência parcelada. | `200`, `400`, `401`, `403` | ADM |
| `POST /api/faturas/aberta/lancamentos/{id}/parcelas` | UUID da operação, versão da parcela aberta e a ação com os campos da escolha. | ID da operação, situação da confirmação ou do desfazimento, quantidade alterada e Geral atual. | `200`, `400`, `401`, `403`, `404`, `409` | ADM |
| `POST /api/faturas/aberta/operacoes-de-parcelas/{id}/desfazer` | ID da operação confirmada no caminho. | Resultado do desfazimento e Geral atual. | `200`, `401`, `403`, `404`, `409` | ADM |
| `POST /api/faturas/aberta/lancamentos/{id}/divisao/desfazer` | Rota da Spec 05, com a versão e o valor da parcela aberta. | Versão confirmada, quantidade de parcelas que voltaram e Geral atual. | `200`, `400`, `401`, `403`, `404`, `409` | ADM |

Usar Problem Details para dados inválidos e conflitos, com o motivo mostrado no modal. Usar `404` para recurso ausente no escopo da conta. Preservar os códigos e os pedidos das rotas individuais. As respostas de dividir e de desfazer a divisão ganham `quantidade`.

## Landing

| Decision | Shape | Alternative rejected |
| --- | --- | --- |
| 1 · Operações de série | Registro `(ContaId, OperacaoId)` com UUID escolhido antes da primeira tentativa, ação original, parcela âncora, conteúdo canônico do pedido e estado confirmado/desfeito. Alvos únicos por `(ContaId, OperacaoId, LancamentoId)` com ciclo e valor confirmados, versão de saída e estado anterior de atribuição e divisão. O desfazimento guarda o próprio desfecho na mesma transação. Sem alteração nos dados históricos. | Guardar o estado anterior só no React perderia a confirmação após uma queda e permitiria ao cliente definir o que restaurar. |
| 2 · Contrato aditivo | Rotas de gravação e desfazimento de série em `Surface`. Tipos OpenAPI gerados para o frontend. | Aceitar IDs arbitrários num endpoint de edição em lote deixaria a identidade da série por conta do cliente. |

## Criteria

**Acceptance Criteria**

1. WHEN a ADM escolhe um responsável ou **Dividir com** em uma compra parcelada THEN a Geral SHALL abrir um modal com **Só esta parcela**, **Todas as parcelas** e **Cancelar**, antes de gravar. Cancelar ou Escape preserva o dado salvo e devolve o foco ao controle de origem.
2. WHEN a ADM escolhe **Só esta parcela** THEN o Finny SHALL aplicar a semântica individual vigente, mesmo com série ambígua, preservando as outras ocorrências. Compras avulsas e recorrências seguem o fluxo individual sem o modal.
3. IF faltarem cartão identificado, data original, loja identificável, total maior que um ou número válido, ou houver candidatas concorrentes com o mesmo número THEN o Finny SHALL manter **Só esta parcela** disponível e explicar a indisponibilidade de **Todas as parcelas**. Buscar candidatas na mesma conta por `(conexão, conta de crédito, cartão, loja normalizada, data original, total de parcelas)` antes de filtrar por ciclo editável. Duas candidatas 2/6 impedem a edição conjunta mesmo se uma estiver fechada. Números distintos também podem vir de duas compras iguais feitas no mesmo dia. Nesse caso, elas são editadas juntas.
4. WHEN a ADM escolhe **Todas as parcelas** THEN o Finny SHALL gravar na hora em todas as parcelas importadas e conciliadas em ciclos com estado editável conhecido, inclusive em vencimento posterior. Parcelas fechadas, pendentes e ausentes ficam como estão. O ciclo precisa estar aberto no retrato local, sem vínculo de fatura oficial fechada e com cobertura completa da origem na última tentativa relevante. Dados parciais, atualização em curso e evidência conflitante recusam a edição com o motivo. Busca e categoria da Geral não limitam o alcance. Se só a parcela aberta for editável, a edição vale para ela.
5. WHEN a ADM atribui todas as parcelas elegíveis THEN o Finny SHALL atribuir a cada uma seu valor integral ao responsável escolhido. **Adicionar responsável** pode ser usado no mesmo fluxo e cria um único cadastro na mesma transação da escrita. Se houver falha, o cadastro também é revertido.
6. WHEN a ADM usa **Dividir com** em todas as parcelas THEN o Finny SHALL aplicar metade do valor de cada parcela a cada pessoa, com o centavo ímpar para a primeira. IF qualquer parcela valer menos de dois centavos THEN SHALL recusar a divisão de todas. **Editar divisão** vale só para a parcela aberta.
7. IF outra parcela já tiver responsável ou divisão THEN **Todas as parcelas** SHALL substituir esse ajuste. O **Desfazer** do aviso devolve cada parcela ao ajuste anterior. Uma parcela que já estiver no resultado esperado é mantida como está.
8. WHEN a gravação estiver em curso THEN o modal SHALL mostrar o salvamento e impedir outra gravação ou a saída. O aviso de sucesso informa quantas parcelas foram alteradas. Se nenhuma mudar, o modal informa que todas já estão assim, sem criar uma operação. Uma recusa mostra o motivo no modal e mantém as opções.
9. IF a parcela aberta mudou desde que a ADM abriu o menu THEN o servidor SHALL responder `409` e deixar todas as parcelas como estavam. Se a ADM cancelar, a Geral mostra o estado salvo.
10. WHEN o mesmo pedido confirmado é reenviado com seu UUID THEN o servidor SHALL reconhecer a confirmação sem nova escrita, cadastro ou incremento de versões. IF o mesmo UUID for reenviado com conteúdo diferente THEN SHALL recusar com `409`. Em resposta perdida, a interface repete o mesmo pedido e atualiza a Geral com a confirmação recuperada. Se a operação já tiver sido desfeita, devolver seu estado atual sem reaplicá-la.
11. WHEN a Geral recebe uma confirmação THEN SHALL manter o vencimento, a busca e a categoria, atualizar a lista visível e **Totais** com dados do servidor e preservar o valor bancário da fatura. Quando cada ciclo afetado passar a ser a fatura em aberto, SHALL mostrar as atribuições gravadas para aquele ciclo. Os estornos vinculados continuam seguindo a parcela pelas regras em vigor. Estornos e ajustes ficam fora da edição como alvos.
12. WHEN a ADM usa **Desfazer** no aviso do lote THEN o Finny SHALL restaurar as atribuições e divisões anteriores de todos os alvos alterados, avançando suas versões, somente se todos continuarem editáveis, nos ciclos e valores esperados e nas versões gravadas pela operação. Se um alvo mudou ou fechou, responder `409` sem restaurar nenhum. Repetir desfazimento confirmado devolve o desfecho sem nova escrita. **Desfazer divisão** não pergunta o alcance. IF a divisão atual veio de **Todas as parcelas** THEN SHALL devolver inteiras as parcelas daquela operação que continuam como ela as deixou e em fatura aberta. A que mudou ou fechou depois fica como está. Nos outros casos, inclusive depois de **Editar divisão**, vale só para a parcela aberta. O valor volta ao responsável de cada parcela, e o aviso informa quantas mudaram. O cadastro de responsável criado numa gravação bem-sucedida continua disponível após o desfazimento.
13. IF a sessão não é válida ou carece de acesso THEN a API SHALL responder `401` ou `403`, conforme as rotas atuais. IDs de ocorrência ou de operação de outra conta recebem `404`. A API resolve os alvos em dados da conta atual antes de devolver a gravação ou o desfazimento.

## Out of scope

| Capability | Reason |
| --- | --- |
| Selecionar várias compras diferentes e aplicar uma edição. | O alcance parte de uma única série. |
| Gerar parcelas previstas, criar regra para futuras importações ou editar faturas fechadas. | O lote proposto atua sobre ocorrências importadas e editáveis. |
| Abas por responsável e consulta navegável do histórico. | Specs 07 e 08. O teste de ciclo posterior usa a evolução da própria fatura em aberto. |
| Identificar recorrências, reclassificar estornos e tratar mudança de valor bancário depois de divisão confirmada. | Mantém os comportamentos e os limites das Specs 04 e 05. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Q1 · Parcelas ausentes e fechadas | Aplicar às importadas e editáveis, incluindo ciclos posteriores conhecidos, com contagem. | Mantém o efeito observável e a fatura fechada intacta. | y |
| Q2 · Valores diferentes | Metade por parcela, com o centavo ímpar para a primeira pessoa. | Mantém cada valor bancário íntegro. Editar a proporção em todas saiu na revisão. | y |
| Q3 · Edições existentes | Substituir o ajuste, com **Desfazer** no aviso. | Revisão de 2026-12-21. | y |
| Q4 · Desfazer e proteções | Restaurar o lote inteiro e recusar sobre revisão mais recente ou fatura fechada. | Reversão exata por ocorrência e sem alteração parcial. | y |

**Open questions:** none.

## Answers

Respostas do planejamento. A [revisão](#revisão-de-2026-12-21) substitui a contagem prévia da Q1, a proporção da Q2 e o bloqueio da Q3.

- Q1 · Alcance da edição: "Já importadas e editáveis, com contagem" - criteria 3, 4, 5, 8, 11.
- Q2 · Valores diferentes: "Manter a proporção em cada parcela" - criterion 6.
- Q3 · Ajustes em outras parcelas: "Bloquear diante de ajuste incompatível" - criteria 7, 9.
- Q4 · Desfazimento e proteções: "Pode seguir com essas proteções" - criteria 3, 4, 9, 12, 13.

## Differences from the source

O canvas mostrava a escolha de alcance no menu e dentro de **Editar divisão**. Por decisão do usuário, o produto usa um modal único e deixa **Editar divisão** só para a parcela aberta. Em 22/12/2026, o canvas passou a mostrar esse modal, e o quadro da escolha dentro da divisão saiu (AD-041). No canvas, a seleção em lote também abre o modal. O app ainda não tem seleção em lote.

## Sources

- [Roteiro](../../../docs/entregas.md#sequência-de-specs) · escopo da Spec 06.
- [Conceitos e regras](../../../docs/dominio.md#regras) e [resolução da série](../../../docs/dados.md#parcelas-importadas).
- [Escolher parcelas](../../../design/finny-canvas/project/Finny-2q-Escolher-Parcelas.dc.html) · modal do alcance no canvas.
- [Spec 05](../dividir-lancamento/plan.md) · edição individual, limitação de estornos e contrato de concorrência.

## Handoff

Começar pelo fluxo de atribuição da Geral e pelo caso de uso de resolução da série. Entregar primeiro a atribuição de uma série de exemplo com duas parcelas importadas em ciclos distintos. Em seguida ampliar pela divisão, pela reversão e pela recuperação de conflitos, sempre com o fluxo completo da interface até o SQLite. O construtor pode ajustar a organização interna sem alterar os critérios ou o contrato público.

Usar xUnit com SQLite temporário para colisões de série, inclusão de ciclo futuro, exclusão de ciclo fechado e cobertura incompleta, migração de uma base da Spec 05, concorrência, rollback, arredondamento, desfazimento exato, recuperação de pedido repetido e isolamento por conta. Verificar que duas parcelas de mesmas loja, data e cartão com números distintos são editadas juntas. No Playwright, verificar a Geral em 1280 × 900 e 375 × 844, teclado, foco, confirmação, erro, desfazer e busca ativa. Rodar as suítes do servidor e da web e o build TypeScript. Conferir no React Profiler a abertura do seletor, a edição de valores e a atualização após gravar.

```powershell
dotnet test api/Finny.slnx
npm.cmd --prefix web run build
node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list
```
