# Spec 06 · Editar todas as parcelas

**Approved**: 2026-12-21 - user: "ok deixa pronto ai a documentação"

**Break the plan:** round 1 - critical: 1, high: 2 - confirmar explicitamente a lista de parcelas candidatas, preservar divisões manuais com proporções diferentes e bloquear o lote quando a leitura local não confirmar a elegibilidade.

## Problem

Na Geral, a ADM precisa repetir a atribuição ou a divisão em cada parcela de uma compra. Algumas parcelas já importadas pertencem a vencimentos posteriores ao mostrado na tela. A edição de uma série precisa indicar quais parcelas serão afetadas e permitir que a ADM confira o resultado sem mudar de vencimento.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Alterar parcelas sem confirmação da ADM ou de outra conta. | Mostrar e exigir confirmação explícita dos candidatos, recusar conflitos de identidade nos dados e resolver o alcance sob a conta autenticada. | 3, 4, 9, 13 |
| Alterar fatura reconhecida como fechada ou inventar uma parcela. | Exigir evidência local atual de ciclo editável e revalidá-la ao gravar e desfazer. | 4, 9, 12 |
| Gravar apenas parte da operação ou apagar revisão concorrente. | Conferir o conjunto, valores, ciclos e versões dentro da mesma transação que grava todos os alvos. | 7, 9, 12 |
| Duplicar edição ou cadastro ao repetir um pedido. | Vincular a confirmação ao identificador de operação da conta e reconhecer repetição do mesmo pedido. | 10 |
| Ratear o valor bancário errado ou mexer na soma da fatura. | Calcular em centavos por ocorrência e reaproveitar a projeção de compras e estornos. | 6, 11 |

## External behavior

None - a edição consulta e grava dados do Finny. Usa metadados já normalizados pela importação, sem chamada à Pluggy, garantia de que parcelas futuras serão enviadas ou mudança no contrato do conector.

## Shape

Reaproveitar a revisão da Geral, as validações das Specs 03 e 05 e a projeção de **Totais**. A aplicação determina série, alcance, elegibilidade, distribuição e contagens. O SQLite assegura a escrita integral e o frontend apresenta o resultado retornado.

1. `MenuDoResponsavel` e `JanelaDaDivisao` (exists) coletam ação e alcance. `useAtribuicoes` (exists) coordena prévia, confirmação, recuperação e atualização da Geral.
2. `FaturaController` (exists) recebe o ID interno da parcela, extrai a conta da sessão e encaminha o comando ao caso de uso de edição de parcelas (new).
3. O caso de uso consulta `LeiturasFatura` (exists), resolve a série no conjunto de ocorrências da conta e calcula os alvos. **Só esta parcela** continua nas rotas atuais.
4. `LeiturasFatura` (exists) revalida a prévia em transação, escreve `atribuicoes_lancamento` e `divisoes_lancamento` e registra a operação de série (door 1).
5. `FaturaController` devolve a confirmação, e `ConsultarFaturas` (exists) projeta a Geral atual. `useAtribuicoes` atualiza a lista mantendo busca e categoria.

```mermaid
sequenceDiagram
    participant U as useAtribuicoes
    participant J as MenuDoResponsavel / JanelaDaDivisao
    participant F as FaturaController
    participant E as Caso de uso de edição de parcelas
    participant L as LeiturasFatura
    participant C as ConsultarFaturas
    J->>U: 1. Ação e alcance
    U->>F: 1. Ação e parcela de referência
    F->>E: 2. Comando e conta da sessão
    E->>L: 3. Ler ocorrências e resolver alvos
    E->>L: 4. Revalidar e gravar a confirmação
    F->>C: 5. Projetar a Geral
    F-->>U: 5. Resultado e Geral atualizada
```

**Changes underneath**

| Front | What changes |
| --- | --- |
| Domain | Cada parcela conserva sua identidade interna. A série resolve o alcance da edição e não substitui a chave de conciliação de ocorrências nem o agrupamento usado para estornos. |
| Stored data | Migração aditiva para as operações de série, sem backfill. Resolver os vínculos sobre os dados disponíveis em cada leitura; dados antigos incompletos deixam somente a edição individual. |
| Readers | `ConsultarFaturas` e `LancamentoExibido` informam que a linha é parcelada. As novas respostas descrevem parcelas editáveis e excluídas. `Geral` e `useRevisao` continuam usando a projeção do servidor. |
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
    [*] --> Seletor: ação em parcela
    Seletor --> Individual: Só esta parcela
    Seletor --> Previa: Todas as parcelas
    Previa --> Seletor: Voltar ou cancelar
    Previa --> Salvando: confirmar alvos
    Salvando --> Confirmada: confirmação recebida ou recuperada
    Salvando --> Previa: conflito e nova leitura
    Salvando --> Recuperando: resposta perdida
    Recuperando --> Confirmada: pedido já aplicado
    Recuperando --> Salvando: repetir o mesmo pedido
    Confirmada --> Desfeita: desfazer o lote intacto
    Confirmada --> Conflito: alvo alterado antes de desfazer
```

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/faturas/aberta` | Critérios atuais. | Campos atuais e número/total opcionais na ocorrência parcelada. | `200`, `400`, `401`, `403` | ADM |
| `POST /api/faturas/aberta/lancamentos/{id}/parcelas/previa` | Ação e os campos da escolha de responsável ou divisão aplicáveis. | Alvos em ordem de parcela, com ID, número, ciclo, valor, versão e resultado proposto. Contagem de parcelas a alterar e motivos das exclusões. Retrato opaco ou estruturado que permita conferir os alvos e as versões na confirmação. | `200`, `400`, `401`, `403`, `404`, `409` | ADM |
| `POST /api/faturas/aberta/lancamentos/{id}/parcelas` | UUID da operação, mesma escolha da prévia, confirmação explícita da ADM e retrato dos alvos confirmados. | ID da operação, situação da confirmação ou do desfazimento, quantidade alterada e Geral atual. | `200`, `400`, `401`, `403`, `404`, `409` | ADM |
| `POST /api/faturas/aberta/operacoes-de-parcelas/{id}/desfazer` | ID da operação confirmada no caminho. | Resultado do desfazimento e Geral atual. | `200`, `401`, `403`, `404`, `409` | ADM |

Usar Problem Details para dados inválidos e conflitos, com motivo que permita à interface pedir nova prévia. Usar `404` para recurso ausente no escopo da conta. Preservar códigos e payloads das rotas individuais.

## Landing

| Decision | Shape | Alternative rejected |
| --- | --- | --- |
| 1 · Operações de série | Registro `(ContaId, OperacaoId)` com UUID escolhido antes da primeira tentativa, ação original, parcela âncora, conteúdo canônico do pedido e estado confirmado/desfeito. Alvos únicos por `(ContaId, OperacaoId, LancamentoId)` com ciclo e valor confirmados, versão de saída e estado anterior de atribuição e divisão. O desfazimento guarda o próprio desfecho na mesma transação. Sem alteração nos dados históricos. | Guardar o estado anterior só no React perderia a confirmação após uma queda e permitiria ao cliente definir o que restaurar. |
| 2 · Contrato aditivo | Rotas de prévia, confirmação e desfazimento de série em `Surface`. Tipos OpenAPI gerados para o frontend. | Aceitar IDs arbitrários num endpoint de edição em lote deixaria a identidade da série por conta do cliente. |

## Criteria

**Acceptance Criteria**

1. WHEN a ADM seleciona um responsável ou **Dividir com** em uma compra parcelada THEN a Geral SHALL mostrar **Só esta parcela**, **Todas as parcelas** e **Voltar**, antes de gravar. WHEN abre **Editar divisão** THEN a janela SHALL iniciar em **Só esta parcela** e apresentar os dois alcances. Cancelar, voltar ou fechar preserva o dado salvo e devolve o foco ao controle de origem. [Seletor](../../../design/finny-canvas/project/Finny-2q-Escolher-Parcelas.dc.html) · [Janela](../../../design/finny-canvas/project/Finny-2r-Dividir-Parcela.dc.html)
2. WHEN a ADM confirma **Só esta parcela** THEN o Finny SHALL aplicar a semântica individual vigente, mesmo com série ambígua, preservando as outras ocorrências. Compras avulsas e recorrências seguem o fluxo individual sem seletor.
3. IF faltarem cartão identificado, data original, loja identificável, total maior que um ou número válido, ou houver candidatas concorrentes com o mesmo número THEN o Finny SHALL manter **Só esta parcela** disponível e explicar a indisponibilidade de **Todas as parcelas**. Buscar candidatas na mesma conta por `(conexão, conta de crédito, cartão, loja normalizada, data original, total de parcelas)` antes de filtrar por ciclo editável. Duas candidatas 2/6 impedem a edição conjunta mesmo se uma estiver fechada. Números distintos também podem vir de duas compras iguais feitas no mesmo dia. A composição do conjunto é uma sugestão para conferência, inclusive quando todos os números estão presentes.
4. WHEN a ADM escolhe **Todas as parcelas** THEN a prévia SHALL listar cartão, loja, data original, número, valor, vencimento e ajuste atual de cada alvo, distinguir parcelas fechadas, pendentes e ausentes e pedir confirmação explícita de que as parcelas listadas pertencem à mesma compra. Se houver dúvida, a ADM pode cancelar e editar uma por vez. Considerar apenas parcelas importadas e conciliadas em ciclos com estado editável conhecido, inclusive em vencimento posterior. O ciclo precisa estar aberto no retrato local, sem vínculo de fatura oficial fechada e com cobertura completa da origem na última tentativa relevante. Dados parciais, atualização em curso que possa afetar a elegibilidade e evidência conflitante bloqueiam a confirmação em série até nova leitura útil. Busca e categoria da Geral não limitam o alcance. Se a âncora for a única parcela editável, indicar o motivo e oferecer a edição individual.
5. WHEN a ADM confirma a atribuição de todas as parcelas elegíveis THEN o Finny SHALL atribuir a cada uma seu valor integral ao responsável escolhido. **Adicionar responsável** pode ser usado no mesmo fluxo e cria um único cadastro na mesma transação da escrita. Se houver falha, o cadastro também é revertido.
6. WHEN a ADM confirma uma divisão em série THEN o Finny SHALL calcular cada divisão a partir do valor próprio da parcela. **Dividir com** aplica metade a cada pessoa, com o centavo ímpar para a primeira. **Editar divisão** usa a razão entre a primeira parte e o valor da âncora, arredonda a primeira parte para cima quando houver fração de centavo e atribui o restante à segunda. Nas extremidades, reservar pelo menos um centavo para cada parte. Exemplo: R$ 60,00 de R$ 100,00 na âncora equivale a R$ 60,01 e R$ 40,00 numa parcela de R$ 100,01. IF qualquer parcela valer menos de dois centavos THEN a prévia SHALL recusar a divisão da série inteira.
7. IF o estado já revisado de uma parcela for incompatível com a ação THEN o Finny SHALL recusar a operação inteira e identificar o alvo. Para atribuir ou iniciar uma divisão, aceitar uma parcela sem revisão ou com a mesma atribuição inteira de origem da âncora. Para editar ou desfazer uma divisão, exigir a mesma dupla, na mesma ordem, com as partes correspondentes à proporção anterior da âncora usando a regra do critério 6. Por exemplo, uma divisão de 80/20 bloqueia a edição em série de uma divisão de 60/40 mesmo com as mesmas pessoas. Uma parcela que já estiver exatamente no resultado esperado é mantida como está e aparece como sem alteração. Atribuição inteira em parcela dividida exige desfazer a divisão primeiro.
8. WHEN a confirmação estiver em curso THEN a Geral SHALL mostrar o salvamento e impedir nova confirmação local. O aviso de sucesso informa quantas parcelas foram alteradas. Se nenhuma mudar, a prévia informa que as parcelas já têm o resultado escolhido e encerra a ação sem criar uma operação reversível. Uma falha mantém os dados confirmados na tela e preserva a escolha da ADM para nova prévia ou tentativa, conforme o motivo.
9. IF os alvos, versões, valores, identidade da série, elegibilidade ou ciclos mudarem entre prévia e confirmação THEN o servidor SHALL responder `409` e deixar todas as parcelas como estavam antes do pedido. A Geral exige nova prévia, sem reaplicar silenciosamente o pedido a outro conjunto.
10. WHEN o mesmo pedido confirmado é reenviado com seu UUID THEN o servidor SHALL reconhecer a confirmação sem nova escrita, cadastro ou incremento de versões. IF o mesmo UUID for reenviado com conteúdo diferente THEN SHALL recusar com `409`. Em resposta perdida, a interface repete o mesmo pedido e atualiza a Geral com a confirmação recuperada. Se a operação já tiver sido desfeita, devolver seu estado atual sem reaplicá-la.
11. WHEN a Geral recebe uma confirmação THEN SHALL manter o vencimento, a busca e a categoria, atualizar a lista visível e **Totais** com dados do servidor e preservar o valor bancário da fatura. Quando cada ciclo afetado passar a ser a fatura em aberto, SHALL mostrar as atribuições gravadas para aquele ciclo. Os estornos vinculados continuam seguindo a parcela pelas regras em vigor. Estornos e ajustes ficam fora da edição como alvos.
12. WHEN a ADM usa **Desfazer** no aviso do lote THEN o Finny SHALL restaurar as atribuições e divisões anteriores de todos os alvos alterados, avançando suas versões, somente se todos continuarem editáveis, nos ciclos e valores esperados e nas versões gravadas pela operação. Se um alvo mudou ou fechou, responder `409` sem restaurar nenhum. Repetir desfazimento confirmado devolve o desfecho sem nova escrita. **Desfazer divisão** no menu segue o alcance escolhido e restaura o responsável anterior de cada parcela envolvida. O cadastro de responsável criado numa gravação bem-sucedida continua disponível após o desfazimento.
13. IF a sessão não é válida ou carece de acesso THEN a API SHALL responder `401` ou `403`, conforme as rotas atuais. IDs de ocorrência ou de operação de outra conta recebem `404`. A API resolve os alvos em dados da conta atual antes de devolver prévia, confirmação ou desfazimento.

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
| Q2 · Valores diferentes | Proporção por parcela, com a fração para a primeira pessoa. | Mantém a regra de metade e cada valor bancário íntegro. | y |
| Q3 · Edições existentes | Bloquear quando houver ajuste incompatível. | Evita descartar uma revisão anterior sem a ADM perceber. | y |
| Q4 · Desfazer e proteções | Restaurar o lote inteiro e recusar sobre revisão mais recente ou fatura fechada. | Reversão exata por ocorrência e sem alteração parcial. | y |

**Open questions:** none.

## Answers

- Q1 · Alcance da edição: "Já importadas e editáveis, com contagem" - criteria 3, 4, 5, 8, 11.
- Q2 · Valores diferentes: "Manter a proporção em cada parcela" - criterion 6.
- Q3 · Ajustes em outras parcelas: "Bloquear diante de ajuste incompatível" - criteria 7, 9.
- Q4 · Desfazimento e proteções: "Pode seguir com essas proteções" - criteria 3, 4, 9, 12, 13.

## Differences from the source

O canvas é a referência para a escolha de alcance e a edição da parcela. A prévia acrescenta a confirmação dos alvos após **Todas as parcelas**. O protótipo guarda o rótulo do alcance na ocorrência selecionada e o produto deve gravar cada parcela confirmada. Os critérios 3, 4 e 8 descrevem os estados adicionais sem alterar os quadros nesta etapa de documentação.

## Notas da implementação

- **Critério 7, mesma proporção.** O arredondamento pode deixar um centavo de diferença entre parcelas gravadas juntas. Duas divisões são iguais quando uma só proporção explica as duas pela regra do critério 6. Assim, o lote continua editável por qualquer parcela, e uma diferença real, como 80/20 e 60/40, segue bloqueada. [RegraDaEdicao.cs](../../../api/src/Finny.Application/RegraDaEdicao.cs)
- **Critério 7, desfazer.** Uma parcela inteira já está no resultado de **Desfazer divisão** e aparece como sem alteração.

## Sources

- [Roteiro](../../../docs/entregas.md#sequência-de-specs) · escopo da Spec 06.
- [Conceitos e regras](../../../docs/dominio.md#regras) e [resolução da série](../../../docs/dados.md#parcelas-importadas).
- [Escolher parcelas](../../../design/finny-canvas/project/Finny-2q-Escolher-Parcelas.dc.html) e [Dividir parcela](../../../design/finny-canvas/project/Finny-2r-Dividir-Parcela.dc.html) · referências do canvas para os controles.
- [Spec 05](../dividir-lancamento/plan.md) · edição individual, limitação de estornos e contrato de concorrência.

## Handoff

Começar pelo fluxo de atribuição da Geral e pelo caso de uso de resolução da série. Entregar primeiro a atribuição de uma série de exemplo com duas parcelas importadas em ciclos distintos. Em seguida ampliar pela divisão, pela reversão e pela recuperação de conflitos, sempre com o fluxo completo da interface até o SQLite. O construtor pode ajustar a organização interna sem alterar os critérios ou o contrato público.

Usar xUnit com SQLite temporário para colisões de série, inclusão de ciclo futuro, exclusão de ciclo fechado e cobertura incompleta, migração de uma base da Spec 05, concorrência, rollback, arredondamento, desfazimento exato, recuperação de pedido repetido e isolamento por conta. Verificar que duas parcelas de mesmas loja, data e cartão com números distintos exigem a confirmação da lista, mesmo se parecerem completar a série. No Playwright, verificar a Geral em 1280 × 900 e 375 × 844, teclado, foco, confirmação, erro, desfazer e busca ativa. Rodar as suítes do servidor e da web e o build TypeScript. Conferir no React Profiler a abertura do seletor, a edição de valores e a atualização após gravar.

```powershell
dotnet test api/Finny.slnx
npm.cmd --prefix web run build
node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list
```
