# Spec 07.4 · Selecionar vários lançamentos

**Approved**: 2026-12-22 - user: "aprova tudo"
**Break the plan:** round 1 - critical: 2, high: 4 - A prévia inclui as divisões das parcelas alcançadas e valida as versões de todos os alvos. O contrato identifica tentativas repetidas. A compra com estornos entra inteira na seleção (AD-072). A ocultação acompanha a substituição confirmada no ciclo. Cada ação tem sua própria elegibilidade e a atribuição do Pix recorrente exige alcance.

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
2. WHEN a ADM marca **Selecionar todos** ou **Selecionar visíveis** THEN o Finny SHALL marcar as ocorrências elegíveis do resultado confirmado, inclusive as dos cartões recolhidos. A compra que reúne parcelas e estornos é uma linha só, com uma caixa, e entra sempre inteira, mesmo quando o filtro encontra só uma parte dela, conforme [Compra com estornos](captures/compra-com-estornos.png) ([estrutura](captures/compra-com-estornos.aria.yml)). O servidor recusa com 409 um lote que leve só parte dela (AD-072). Desmarcar o controle limpa a seleção.
3. WHEN a ADM usa a caixa no cabeçalho de um banco, de um cartão ou de **Pix e outros** THEN o Finny SHALL marcar ou desmarcar os resultados editáveis daquele grupo, mesmo fechado, sem abrir nem fechar o grupo. A caixa indica seleção parcial, e o cabeçalho mostra quantos estão marcados, como **3 de 4** (AD-069).
4. WHEN a ADM usa **Limpar seleção** ou desmarca a última linha THEN o Finny SHALL fechar a barra e deixar a lista disponível. Os controles de seleção funcionam pelo teclado em 1280 × 900 e 375 × 844.
5. WHEN a ADM muda de visão ou recorte de cartões THEN o Finny SHALL limpar as marcas. Com busca, categoria ou origem novas, o Finny SHALL desabilitar o lote durante a consulta e considerar somente as marcas que aparecem no novo resultado confirmado.
6. WHEN a ADM abre **Atribuir a** THEN o Finny SHALL permitir encontrar um responsável existente ou escolher **Criar “nome”** com a busca usada pelo menu da linha, também em **Pix e outros**. **Atribuir a** vale para tudo o que está marcado, inclusive estornos e encargos. Com dois ou mais marcados, a barra mostra uma linha para cada tipo presente, mesmo que seja um só. A compra com estornos conta como uma compra, pelo valor líquido (AD-072), conforme [Seleção com estornos e encargos](captures/selecao-com-estornos.png) ([estrutura](captures/selecao-com-estornos.aria.yml)). **Desmarcar** tira da seleção todos os daquele tipo (AD-071).
7. WHEN a ADM escolhe o destino de lançamentos inteiros THEN o Finny SHALL gravar o mesmo responsável para cada lançamento selecionado e atualizar a lista e os totais do recorte. No estorno ou encargo, a pessoa escolhida prevalece sobre a da compra a que ele está ligado, muda só naquela fatura e continua depois de atualizar os dados. **Desfazer** volta à regra anterior (AD-071). Na compra com estornos, o menu de responsável fica na linha principal, sem **Dividir**, e troca todas as parcelas e estornos dela. As linhas de dentro mostram o responsável sem caixa nem menu e mantêm **Confirmar** e **Desfazer** do estorno (AD-072).
8. WHEN a seleção inclui lançamentos parcelados, recorrentes ou divididos THEN o Finny SHALL abrir um único aviso que resume o efeito antes da gravação. **Confirmar** atribui as parcelas editáveis em faturas abertas e as próximas elegíveis da série, além da ocorrência selecionada e das próximas dos gastos recorrentes. **Aplicar só neste mês** atribui somente as ocorrências selecionadas nesta fatura ou neste mês. **Cancelar** volta à seleção sem gravar. Cada série é planejada uma vez.
9. WHEN uma ocorrência dividida recebe o novo responsável dentro do alcance escolhido THEN o Finny SHALL atribuir o valor inteiro à pessoa e encerrar a divisão daquela ocorrência. **Desfazer** restaura as atribuições e partes anteriores de toda a operação quando as revisões ainda são as esperadas.
10. IF um alvo ficou indisponível, perdeu permissão ou mudou desde a revisão confirmada THEN o Finny SHALL recusar a mudança inteira, sinalizar a falha, manter a seleção ainda válida e permitir nova tentativa. Repetir o mesmo comando com o mesmo ID retorna o resultado gravado. Uma sessão sem permissão recebe 401 ou 403 conforme a autenticação.
11. WHEN a fatura em aberto está sem linhas editáveis THEN o Finny SHALL manter o estado vazio atual da revisão. O controle de selecionar todos aparece apenas com resultados editáveis.

### S2: Ocultar e devolver lançamentos ao total (P1)

**Acceptance Criteria**

12. WHEN a ADM aciona **Ocultar do total** THEN o Finny SHALL guardar a ocultação e mostrar a linha riscada e cinza, com **Fora do total** e **Mostrar**, conforme [Fora do total](captures/fora-do-total.png) ([estrutura](captures/fora-do-total.aria.yml)) e o ajuste visual da AD-068.
13. WHILE um lançamento está oculto o Finny SHALL retirar sua contribuição dos subtotais do cartão, do banco, da fatura e dos totais por responsável. Em **Pix e outros**, a contribuição sai do total correspondente. Ocultar um crédito de R$ 10,00 aumenta em R$ 10,00 o total em que ele contribuía.
14. WHEN a ADM oculta uma parcela THEN o Finny SHALL gravar a ocultação somente naquela ocorrência, preservar a atribuição e a divisão e mantê-la ao recarregar ou reler a mesma ocorrência. Quando o Finny confirma que o banco substituiu um ajuste manual pela cobrança equivalente no mesmo ciclo, a ocorrência que passa a valer herda a ocultação. A compra com estornos é ocultada e mostrada inteira, e o estorno confirmado depois segue a ocultação dela (AD-072). A conferência com o total oficial da 07.3 segue os valores bancários de origem.
15. WHILE o resultado confirmado da lista inclui linhas ocultas o Finny SHALL mostrar a quantidade e a soma com sinal desses lançamentos junto de **Mostrar todos** no cartão-resumo. A busca e a categoria continuam filtrando a lista. O total da fatura segue o recorte de visão e cartões.
16. WHEN a ADM aciona **Mostrar** na linha THEN o Finny SHALL devolver aquela ocorrência aos seus totais, com a composição que já estava gravada. O botão usa a variante ghost de **Desfazer**.
17. WHEN a ADM aciona **Mostrar todos** THEN o Finny SHALL restaurar somente os ocultos que aparecem no resultado confirmado da visão, dos cartões, da origem, da categoria e da busca ativos.
    - Nubank e Inter têm ocultos. Com Nubank selecionado e busca por «mercado», só os ocultos do Nubank que correspondem à busca voltam ao total.
    - Durante uma mudança de filtro, o botão aguarda o novo resultado confirmado.
18. IF a gravação falha ou a ADM usa **Desfazer** após outra edição dos mesmos itens THEN o Finny SHALL manter a consistência de todo o lote, preservando edições posteriores e exibindo o erro quando houver conflito.

### S3: Devolver ao total pelo filtro Ocultos (P1)

**Acceptance Criteria**

19. WHILE há lançamentos ocultos no recorte o Finny SHALL mostrar o filtro **Ocultos** junto das categorias, com a quantidade. Ele lista só os ocultos, combina com a busca, a origem e os cartões, e não cria coluna em **Totais**. Quando o último oculto volta, o filtro some e a lista volta para **Todos** (AD-073).
20. WHILE o filtro **Ocultos** está ativo o Finny SHALL mostrar caixas nas linhas ocultas, no cartão, no banco, em **Pix e outros** e em **Selecionar todos**, conforme [Filtro Ocultos](captures/filtro-ocultos.png) ([estrutura](captures/filtro-ocultos.aria.yml)). A barra mostra a soma dos ocultos marcados e **Mostrar no total**, sem **Atribuir a** nem **Ocultar do total**. Fora do filtro, a linha oculta continua sem caixa (AD-073).
21. WHEN a ADM aciona **Mostrar no total** THEN o Finny SHALL devolver somente os marcados, em uma operação que **Desfazer** reverte (AD-073).

## Out of scope

| Excluded | Why |
| --- | --- |
| Calendário, edição de faturas fechadas e exibição da diferença oficial | A revisão desta spec começa pela fatura em aberto. |
| Dividir ou mudar tipos em lote | As ações do canvas são atribuir, ocultar e restaurar. |

## Assumptions

O lote atribui e oculta compras, estornos e encargos. Sem uma escolha da ADM, o estorno continua a acompanhar a compra ligada a ele (AD-011), e os demais estornos e encargos ficam com **Você**. Quando o banco substitui um estorno manual na mesma fatura, o crédito do banco recebe a pessoa escolhida para o ajuste. A verificação visual usa os dados fictícios das capturas conforme o padrão da AD-007.

**Open questions:** none

## Answers

- AD-047 — “ocultar da fatura sabe? sair do total” e “aspecto cinza tipo desabilitado tbm e só o mostrar com algum destaque” — critérios 12 a 17.
- AD-063 — “Quero” — incluir no roteiro depois da 07.3.
- Atribuição em lote — “Acho que nao precisa disso, é só seguir para todos, quem esta recorrente altera todos, quem está dividido para de dividir como se tivesse feito a alteração na mao e assim por diante. Pode ser um aviso em tela que parcelados e recorrentes e divididos serão alterados junto, Confirma, Cancela, Marcar somente para esse mês, algo assim, oq acha? Faz sentido com o desenho de sistema q temos?” — criteria 8, 9. A proposta reaproveita os alcances de parcelas e de recorrência, e faz o equivalente a desfazer a divisão e atribuir o valor inteiro em uma transação. A atribuição individual direta hoje recusa uma ocorrência ainda dividida.
- Restauração — “2 - botão mostrar todos? Q botao e esse?” — criteria 15, 17. O controle está no quadro **Fora do total**, junto da quantidade e da soma dos ocultos no cartão da fatura.
- Fechamento da documentação — “Ok. show, entendi é isso ai se to filtrando nubank só eles vao ser desmarcados, segue o filtro ceritnho do que o cara ta vendo na tela. Esse mostrar quero q seja um botão ghost tbm igual o desfazer la. Pode finalizar a documentação” — criteria 8, 9, 12, 15, 16, 17 e AD-066 a AD-068.
- Barra e seleção por cartão, em 23/12/2026 — “o C perdao” sobre a barra separada por tipo, “só n entendi esse botao só este nao quero isso” e “atualiza canva e doc ok” — criteria 3, 6, 7, AD-069 e AD-070.
- Estornos e encargos em **Atribuir a**, em 23/12/2026 — “tira e deixa um atribuir a e desmarcar, para compras e estorno, posso querer levar junto entende” e, diante da barra com um **Atribuir a** só, “Isso ai pode fazer, atualiza tudo em” — criteria 6, 7 e AD-071.
- Compra com estornos, em 23/12/2026 — “essa compra é a compra inteira”, “precisam ser selecionadas inteiras”, “nao faça sumir o negocio se tiver 2 selecoes ainda”, “pq o dono nao pode ser torcado ali na linha principal?” e, diante da proposta, “Isso a sugestao e o desfazer continuam. Pode implementar, ajustar doc e canva” — criteria 2, 6, 7, 14 e AD-072.
- Filtro **Ocultos**, em 23/12/2026 — “se eu oculto tudo perco o checkbox, ai tenho q clicar em mostrar um a um”, “Nao da pra ter algo como marcar ocultos ou mesmo um filtro em algum lugar?” e, diante do resumo “só o filtro e a seleção dentro dele”, “ok” — criteria 19 a 21 e AD-073.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Seletor de alcance para parceladas | Um aviso único resume o alcance e o efeito sobre recorrências e divisões e oferece **Confirmar**, **Aplicar só neste mês** e **Cancelar** | y - AD-066 |
| **Mostrar todos** restaura os ocultos da amostra | A ação restaura os ocultos do resultado dos filtros ativos | y - AD-067 |
| **Mostrar** usa botão de contorno | **Mostrar** usa o estilo ghost de **Desfazer** | y - AD-068 |
| **Responsável** com menu em estornos e encargos | O responsável do estorno ou encargo avulso aparece sem menu na linha, como já era no app, e muda pela seleção. A compra com estornos tem menu na linha principal | n - diferença anterior a esta spec |

## Sources

- [AD-047, AD-048 e AD-063](../../STATE.md#decisions) — binding — ocultação, barra branca e posição no roteiro.
- [Quadro de seleção](../../../design/finny-canvas/project/Finny-2n-Selecao-Em-Lote.dc.html) e [quadro de ocultação](../../../design/finny-canvas/project/Finny-2u-Fora-Do-Total.dc.html) — binding — exportação local do canvas.
- ![Seleção em lote](captures/selecao-em-lote.png) — binding — controles de seleção e barra branca.
- ![Fora do total](captures/fora-do-total.png) — binding — linha oculta e aviso no cartão-resumo.
- ![Seleção com estornos e encargos](captures/selecao-com-estornos.png) — binding — barra separada por tipo e caixas no banco e no cartão.
- ![Compra com estornos](captures/compra-com-estornos.png) — binding — caixa e responsável na linha principal da compra.
- ![Filtro Ocultos](captures/filtro-ocultos.png) — binding — filtro, caixas e **Mostrar no total**.
