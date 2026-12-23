# Spec 07.4 · Selecionar vários lançamentos

**Break the plan:** round 1 - critical: 2, high: 4 - A prévia inclui as divisões das parcelas alcançadas e valida as versões de todos os alvos. O contrato identifica tentativas repetidas. A seleção usa as ocorrências elegíveis do resultado mesmo em grupos de compra e estorno. A ocultação acompanha a substituição confirmada no ciclo. Cada ação tem sua própria elegibilidade e a atribuição do Pix recorrente exige alcance.

## Problem

Na fatura em aberto, a ADM precisa trocar o responsável de cada lançamento separadamente. Quando quer retirar uma compra do total que usa para organizar os gastos, também precisa fazer a conta à parte. A [AD-063](../../STATE.md) coloca essa jornada logo depois da correção dos lançamentos da fatura.

A ADM consegue marcar um conjunto de lançamentos, atribuí-lo a uma pessoa de uma vez e controlar quais valores participam dos totais.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Alterar lançamentos que sumiram do resultado, sobrescrever uma revisão concorrente ou gravar parte de um lote | A interface envia os IDs do resultado confirmado, a prévia vincula IDs e versões, e o servidor compara o estado esperado na transação | 5, 10 |
| Substituir uma divisão sem confirmar o conjunto afetado | O servidor monta a prévia dos alvos após expandir o alcance das parcelas e exige a confirmação para alvos divididos | 8, 9 |
| Perder valores do banco, outras parcelas, responsáveis ou divisões ao ocultar | A ocultação é uma revisão local da ocorrência e os agregados descontam seu valor com sinal | 13, 14 |
| Restaurar lançamentos fora do recorte anunciado | A ação de restauração envia os IDs ocultos do cartão-resumo em exibição | 17 |

## External behavior

None - as ações escrevem no SQLite do Finny. A importação existente da Pluggy continua sendo fonte dos lançamentos.

## Shape

A entrega reaproveita a revisão da Geral, a atribuição e o alcance de parcelas. O servidor decide elegibilidade, persistência e totais. A interface usa o resultado da revisão para decidir os IDs, as contagens e as ações da seleção.

1. A ADM marca linhas em `ListaPorBanco` (exists), usando o resultado de `useRevisao` (exists).
2. O lote e a escolha de destino e alcance entram por `FaturaController` (exists), que aplica as regras de autorização vigentes.
3. O caso de uso (new) valida as ocorrências e usa `BancoFinny` (exists) para gravar a ação inteira.
4. `ConsultarFaturas` (exists) monta a resposta com a lista e seus totais. A Geral carrega de novo o recorte e a revisão ativos.

```mermaid
sequenceDiagram
    participant L as ListaPorBanco / useRevisao
    participant C as FaturaController
    participant B as Caso de uso / BancoFinny
    participant F as ConsultarFaturas
    L->>C: 1–2. IDs, ação e alcance
    C->>B: 3. Valida e grava o lote
    B->>F: 4. Lê a fatura a partir da revisão persistida
    F-->>L: 4. Atualiza o recorte e a lista
```

**Changes underneath**

| Front | What changes |
| --- | --- |
| domain | Ocultação na revisão de uma ocorrência. A compra continua presente na lista. |
| stored data | Ocorrências existentes começam visíveis. A ocultação segue a ocorrência da parcela no ciclo. |
| readers | `CartaoDaFatura`, `ResumoFatura`, `ResumoPessoal`, `PixEOutros` e `ListaPorBanco` consultam o mesmo estado. A conferência bancária da 07.3 continua lendo os valores importados. |
| shared code | `ConsultarFaturas` fornece a consulta da Geral e as respostas das edições em `FaturaController`. `AtribuirCompra` e `EditarParcelas` fornecem as regras reutilizadas pela edição em lote. |

```mermaid
erDiagram
    OCORRENCIA ||--o| REVISAO : recebe
```

New: estado de ocultação na revisão. A revisão pertence a uma ocorrência e começa com `OcultaDoTotal = false` (door 1).

```mermaid
stateDiagram-v2
    [*] --> NoTotal
    NoTotal --> ForaDoTotal: Ocultar do total
    ForaDoTotal --> NoTotal: Mostrar / Mostrar todos / Desfazer
```

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/faturas/aberta` | Filtros atuais | `FaturaAberta` com ocultação por linha e contagem e soma dos ocultos no recorte | 200, 400, 401, 404 | Sessão com acesso à fatura |
| `POST /api/faturas/aberta/lancamentos/lote/previa` | IDs distintos, ação e, na atribuição, destino e alcance | Alvos, divisões afetadas e versões esperadas | 200, 400, 401, 403, 404, 409 | ADM com permissão para todo o lote |
| `POST /api/faturas/aberta/lancamentos/lote` | Referência da prévia, confirmação quando cabível e ID de operação | Fatura editada e referência para desfazer | 200, 400, 401, 403, 404, 409 | ADM com permissão para todo o lote |
| `POST /api/faturas/aberta/lancamentos/lote/{id}/desfazer` | Identificador da operação | Fatura após restauração do estado anterior | 200, 401, 403, 404, 409 | ADM com permissão para todo o lote |

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| 1 · Ocultação persistida | `OcultaDoTotal` na revisão local por ocorrência, com valor inicial falso e atualização junto dos demais dados de revisão. | Ocultar pela identidade da compra atingiria outras parcelas. |
| 2 · Contrato HTTP | IDs internos de ocorrências, ação tipada e alcance explícito na atribuição parcelada. A prévia vincula todos os alvos e suas versões ao comando. O ID da operação permite repetir a mesma solicitação. | Encadear requisições de linha deixaria um lote parcialmente aplicado em caso de erro. |

## Criteria

### S1: Marcar e atribuir lançamentos da fatura em aberto (P1)

**Acceptance Criteria**

1. WHEN a ADM marca a primeira linha editável THEN o Finny SHALL mostrar a barra branca **Ações da seleção**, com contagem, soma em centavos e botões de contorno, conforme [Seleção em lote](captures/selecao-em-lote.png) ([estrutura](captures/selecao-em-lote.aria.yml)).
2. WHEN a ADM marca **Selecionar todos** ou **Selecionar visíveis** THEN o Finny SHALL marcar as ocorrências elegíveis do resultado confirmado, inclusive as dos cartões recolhidos. Um agrupamento de compra e estorno expõe as cobranças elegíveis separadamente, e um filtro que encontra só o estorno jamais seleciona a compra. Desmarcar o controle limpa a seleção.
3. WHEN a ADM usa **Selecionar todos de …** na barra THEN o Finny SHALL marcar somente os resultados editáveis dos cartões ou grupos que já têm algum item marcado. O controle indica seleção parcial quando só parte do grupo está marcada.
4. WHEN a ADM usa **Limpar seleção** ou desmarca a última linha THEN o Finny SHALL fechar a barra e deixar a lista disponível. Os controles de seleção funcionam pelo teclado em 1280 × 900 e 375 × 844.
5. WHEN a ADM muda de visão ou recorte de cartões THEN o Finny SHALL limpar as marcas. Com busca, categoria ou origem novas, o Finny SHALL desabilitar o lote durante a consulta e considerar somente as marcas que aparecem no novo resultado confirmado.
6. WHEN a ADM abre **Atribuir a** THEN o Finny SHALL permitir encontrar um responsável existente ou escolher **Criar “nome”** com a busca usada pelo menu da linha, também em **Pix e outros**. Se a seleção contém estorno ou encargo, o controle explica quais itens precisam ser desmarcados antes de atribuir.
7. WHEN a ADM escolhe o destino de lançamentos inteiros THEN o Finny SHALL gravar o mesmo responsável para cada selecionado e atualizar a lista e os totais do recorte.
8. WHEN o lote inclui compra parcelada THEN o Finny SHALL abrir a escolha de alcance da Spec 06. **Todas as parcelas** respeita a elegibilidade da série e planeja cada série uma vez, ainda que duas linhas da mesma série estejam marcadas. A prévia inclui as parcelas alcançadas e suas divisões atuais. Se houver **Pix e outros** recorrente, o lote informa o alcance da atribuição para esses lançamentos separadamente.
9. WHEN a prévia contém lançamentos divididos THEN o Finny SHALL mostrar os alvos que perderiam a divisão e aguardar a confirmação da ADM. **Desfazer** restaura as atribuições e partes anteriores de toda a operação quando as revisões ainda são as esperadas.
10. IF um alvo ficou indisponível, perdeu permissão ou mudou desde a revisão confirmada THEN o Finny SHALL recusar a mudança inteira, sinalizar a falha, manter a seleção ainda válida e permitir nova tentativa. Repetir o mesmo comando com o mesmo ID retorna o resultado gravado. Uma sessão sem permissão recebe 401 ou 403 conforme a autenticação.
11. WHEN a fatura em aberto está sem linhas editáveis THEN o Finny SHALL manter o estado vazio atual da revisão. O controle de selecionar todos aparece apenas com resultados editáveis.

### S2: Ocultar e devolver lançamentos ao total (P1)

**Acceptance Criteria**

12. WHEN a ADM aciona **Ocultar do total** THEN o Finny SHALL guardar a ocultação e mostrar a linha riscada e cinza, com **Fora do total** e **Mostrar**, conforme [Fora do total](captures/fora-do-total.png) ([estrutura](captures/fora-do-total.aria.yml)).
13. WHILE um lançamento está oculto o Finny SHALL retirar sua contribuição dos subtotais do cartão, do banco, da fatura e dos totais por responsável. Em **Pix e outros**, a contribuição sai do total correspondente. Ocultar um crédito de R$ 10,00 aumenta em R$ 10,00 o total em que ele contribuía.
14. WHEN a ADM oculta uma parcela THEN o Finny SHALL gravar a ocultação somente naquela ocorrência, preservar a atribuição e a divisão e mantê-la ao recarregar ou reler a mesma ocorrência. Quando o Finny confirma que o banco substituiu um ajuste manual pela cobrança equivalente no mesmo ciclo, a ocorrência que passa a valer herda a ocultação. A conferência com o total oficial da 07.3 segue os valores bancários de origem.
15. WHILE o cartão-resumo inclui linhas ocultas o Finny SHALL mostrar a quantidade, a soma com sinal e **Mostrar todos**. Reduzir a lista por busca ou categoria preserva o resumo integral do recorte.
16. WHEN a ADM aciona **Mostrar** na linha THEN o Finny SHALL devolver aquela ocorrência aos seus totais, com a composição que já estava gravada.
17. WHEN a ADM aciona **Mostrar todos** THEN o Finny SHALL restaurar as ocorrências ocultas do recorte indicado no cartão-resumo, incluindo as que a busca escondeu.
18. IF a gravação falha ou a ADM usa **Desfazer** após outra edição dos mesmos itens THEN o Finny SHALL manter a consistência de todo o lote, preservando edições posteriores e exibindo o erro quando houver conflito.

## Out of scope

| Excluded | Why |
| --- | --- |
| Calendário, edição de faturas fechadas e exibição da diferença oficial | A revisão desta spec começa pela fatura em aberto. |
| Dividir ou mudar tipos em lote | As ações do canvas são atribuir, ocultar e restaurar. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Atribuição de linha já dividida | Confirmar explicitamente a substituição quando o lote contiver divisões, com **Desfazer** restaurando as partes | Uma troca de responsável afeta duas pessoas | n |
| Alcance de ocultação e restauração | Seguir o canvas em cartões e **Pix e outros**. Restaurar no recorte da visão e dos cartões ativos, sem restringir à busca | A ação fica junto ao total, e o canvas inclui **Pix e outros** | n |
| Estornos, encargos e Pix recorrente | Estornos e encargos participam da seleção para ocultar. A atribuição fica indisponível enquanto houver algum deles marcado. No Pix recorrente, atribuir só a ocorrência selecionada | Preserva a elegibilidade atual de atribuição e impede mudanças acidentais em meses seguintes | n |
| Dados das capturas | Usar os exemplos fictícios nos testes e nas capturas, mantendo o app ligado aos dados da conta | As specs anteriores verificaram a tela assim | n |

**Open questions:** blocks — confirmar as quatro decisões acima e os limites de proteção em **Must never**.

## Answers

- AD-047 — “ocultar da fatura sabe? sair do total” e “aspecto cinza tipo desabilitado tbm e só o mostrar com algum destaque” — critérios 12 a 17.
- AD-063 — “Quero” — incluir no roteiro depois da 07.3.

## Differences from the source

None - the product matches the source. As propostas em aberto na seção Assumptions dependem da decisão do usuário.

## Sources

- [AD-047, AD-048 e AD-063](../../STATE.md#decisions) — binding — ocultação, barra branca e posição no roteiro.
- [Quadro de seleção](../../../design/finny-canvas/project/Finny-2n-Selecao-Em-Lote.dc.html) e [quadro de ocultação](../../../design/finny-canvas/project/Finny-2u-Fora-Do-Total.dc.html) — binding — exportação local do canvas.
- ![Seleção em lote](captures/selecao-em-lote.png) — binding — controles de seleção e barra branca.
- ![Fora do total](captures/fora-do-total.png) — binding — linha oculta e aviso no cartão-resumo.
