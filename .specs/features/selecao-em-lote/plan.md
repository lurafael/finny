# Spec 07.4 · Selecionar vários lançamentos

**Approved**: 2026-12-22 - user: "aprova tudo"
**Break the plan:** round 1 - critical: 2, high: 4 - A prévia inclui as divisões das parcelas alcançadas e valida as versões de todos os alvos. O contrato identifica tentativas repetidas. A seleção usa as ocorrências elegíveis do resultado mesmo em grupos de compra e estorno. A ocultação acompanha a substituição confirmada no ciclo. Cada ação tem sua própria elegibilidade e a atribuição do Pix recorrente exige alcance.

## Problem

Na fatura em aberto, a ADM precisa trocar o responsável de cada lançamento separadamente. Quando quer retirar uma compra do total que usa para organizar os gastos, também precisa fazer a conta à parte. A [AD-063](../../STATE.md) coloca essa jornada logo depois da correção dos lançamentos da fatura.

A ADM consegue marcar um conjunto de lançamentos, atribuí-lo a uma pessoa de uma vez e controlar quais valores participam dos totais.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Alterar lançamentos que sumiram do resultado, sobrescrever uma revisão concorrente ou gravar parte de um lote | A interface envia os IDs do resultado confirmado, a prévia vincula IDs e versões, e o servidor compara o estado esperado na transação | 5, 10 |
| Aplicar uma atribuição em série ou remover divisões com um alcance diferente do escolhido | A confirmação usa uma prévia dos alvos e das versões para cada alcance. A gravação valida a prévia escolhida | 8, 9 |
| Perder valores do banco, outras parcelas, responsáveis ou divisões ao ocultar | A ocultação é uma revisão local da ocorrência e os agregados descontam seu valor com sinal | 13, 14 |
| Restaurar lançamentos que os filtros ativos excluíram | A ação em lote usa as ocorrências ocultas do resultado confirmado da lista. A interface aguarda quando o filtro está carregando | 15, 17 |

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

| 3 · Histórico dos lotes | A operação guarda a referência da prévia e os estados anterior e gravado em `operacoes_lancamentos`. A recorrência carrega a versão do destino dos próximos gastos. | Reutilizar um histórico ancorado em uma única série impediria o desfazimento conjunto de cartões e Pix. |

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
8. WHEN a seleção inclui lançamentos parcelados, recorrentes ou divididos THEN o Finny SHALL abrir um único aviso que resume o efeito antes da gravação. **Confirmar** atribui as parcelas editáveis em faturas abertas e as próximas elegíveis da série, além da ocorrência selecionada e das próximas dos gastos recorrentes. **Aplicar só neste mês** atribui somente as ocorrências selecionadas nesta fatura ou neste mês. **Cancelar** volta à seleção sem gravar. Cada série é planejada uma vez.
9. WHEN uma ocorrência dividida recebe o novo responsável dentro do alcance escolhido THEN o Finny SHALL atribuir o valor inteiro à pessoa e encerrar a divisão daquela ocorrência. **Desfazer** restaura as atribuições e partes anteriores de toda a operação quando as revisões ainda são as esperadas.
10. IF um alvo ficou indisponível, perdeu permissão ou mudou desde a revisão confirmada THEN o Finny SHALL recusar a mudança inteira, sinalizar a falha, manter a seleção ainda válida e permitir nova tentativa. Repetir o mesmo comando com o mesmo ID retorna o resultado gravado. Uma sessão sem permissão recebe 401 ou 403 conforme a autenticação.
11. WHEN a fatura em aberto está sem linhas editáveis THEN o Finny SHALL manter o estado vazio atual da revisão. O controle de selecionar todos aparece apenas com resultados editáveis.

### S2: Ocultar e devolver lançamentos ao total (P1)

**Acceptance Criteria**

12. WHEN a ADM aciona **Ocultar do total** THEN o Finny SHALL guardar a ocultação e mostrar a linha riscada e cinza, com **Fora do total** e **Mostrar**, conforme [Fora do total](captures/fora-do-total.png) ([estrutura](captures/fora-do-total.aria.yml)) e o ajuste visual da AD-068.
13. WHILE um lançamento está oculto o Finny SHALL retirar sua contribuição dos subtotais do cartão, do banco, da fatura e dos totais por responsável. Em **Pix e outros**, a contribuição sai do total correspondente. Ocultar um crédito de R$ 10,00 aumenta em R$ 10,00 o total em que ele contribuía.
14. WHEN a ADM oculta uma parcela THEN o Finny SHALL gravar a ocultação somente naquela ocorrência, preservar a atribuição e a divisão e mantê-la ao recarregar ou reler a mesma ocorrência. Quando o Finny confirma que o banco substituiu um ajuste manual pela cobrança equivalente no mesmo ciclo, a ocorrência que passa a valer herda a ocultação. A conferência com o total oficial da 07.3 segue os valores bancários de origem.
15. WHILE o resultado confirmado da lista inclui linhas ocultas o Finny SHALL mostrar a quantidade e a soma com sinal desses lançamentos junto de **Mostrar todos** no cartão-resumo. A busca e a categoria continuam filtrando a lista. O total da fatura segue o recorte de visão e cartões.
16. WHEN a ADM aciona **Mostrar** na linha THEN o Finny SHALL devolver aquela ocorrência aos seus totais, com a composição que já estava gravada. O botão usa a variante ghost de **Desfazer**.
17. WHEN a ADM aciona **Mostrar todos** THEN o Finny SHALL restaurar somente os ocultos que aparecem no resultado confirmado da visão, dos cartões, da origem, da categoria e da busca ativos.
    - Nubank e Inter têm ocultos. Com Nubank selecionado e busca por «mercado», só os ocultos do Nubank que correspondem à busca voltam ao total.
    - Durante uma mudança de filtro, o botão aguarda o novo resultado confirmado.
18. IF a gravação falha ou a ADM usa **Desfazer** após outra edição dos mesmos itens THEN o Finny SHALL manter a consistência de todo o lote, preservando edições posteriores e exibindo o erro quando houver conflito.

## Out of scope

| Excluded | Why |
| --- | --- |
| Calendário, edição de faturas fechadas e exibição da diferença oficial | A revisão desta spec começa pela fatura em aberto. |
| Dividir ou mudar tipos em lote | As ações do canvas são atribuir, ocultar e restaurar. |

## Assumptions

O lote reaproveita a elegibilidade individual de atribuição. Estornos e encargos podem ser ocultados, e a atribuição fica indisponível enquanto houver um item inelegível marcado. A verificação visual usa os dados fictícios das capturas conforme o padrão da AD-007.

**Open questions:** none

## Answers

- AD-047 — “ocultar da fatura sabe? sair do total” e “aspecto cinza tipo desabilitado tbm e só o mostrar com algum destaque” — critérios 12 a 17.
- AD-063 — “Quero” — incluir no roteiro depois da 07.3.
- Atribuição em lote — “Acho que nao precisa disso, é só seguir para todos, quem esta recorrente altera todos, quem está dividido para de dividir como se tivesse feito a alteração na mao e assim por diante. Pode ser um aviso em tela que parcelados e recorrentes e divididos serão alterados junto, Confirma, Cancela, Marcar somente para esse mês, algo assim, oq acha? Faz sentido com o desenho de sistema q temos?” — criteria 8, 9. A proposta reaproveita os alcances de parcelas e de recorrência, e faz o equivalente a desfazer a divisão e atribuir o valor inteiro em uma transação. A atribuição individual direta hoje recusa uma ocorrência ainda dividida.
- Restauração — “2 - botão mostrar todos? Q botao e esse?” — criteria 15, 17. O controle está no quadro **Fora do total**, junto da quantidade e da soma dos ocultos no cartão da fatura.
- Fechamento da documentação — “Ok. show, entendi é isso ai se to filtrando nubank só eles vao ser desmarcados, segue o filtro ceritnho do que o cara ta vendo na tela. Esse mostrar quero q seja um botão ghost tbm igual o desfazer la. Pode finalizar a documentação” — criteria 8, 9, 12, 15, 16, 17 e AD-066 a AD-068.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Seletor de alcance para parceladas | Um aviso único resume o alcance e o efeito sobre recorrências e divisões e oferece **Confirmar**, **Aplicar só neste mês** e **Cancelar** | y - AD-066 |
| **Mostrar todos** restaura os ocultos da amostra | A ação restaura os ocultos do resultado dos filtros ativos | y - AD-067 |
| **Mostrar** usa botão de contorno | **Mostrar** usa o estilo ghost de **Desfazer** | y - AD-068 |

## Sources

- [AD-047, AD-048 e AD-063](../../STATE.md#decisions) — binding — ocultação, barra branca e posição no roteiro.
- [Quadro de seleção](../../../design/finny-canvas/project/Finny-2n-Selecao-Em-Lote.dc.html) e [quadro de ocultação](../../../design/finny-canvas/project/Finny-2u-Fora-Do-Total.dc.html) — binding — exportação local do canvas.
- ![Seleção em lote](captures/selecao-em-lote.png) — binding — controles de seleção e barra branca.
- ![Fora do total](captures/fora-do-total.png) — binding — linha oculta e aviso no cartão-resumo.
