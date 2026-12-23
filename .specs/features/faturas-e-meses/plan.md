# Spec 08 · Virada da fatura e últimas parcelas

[Índice do Finny](../../../README.md) · [Estado do projeto](../../STATE.md#handoff) · [Roteiro](../../../docs/entregas.md#virada-da-fatura-e-últimas-parcelas)

**Settled mid-build:** none
**Review:** not sent
**Fix pass:** none yet
**Break the plan:** round 1 - critical: 2 - a fatura que chega antes do `billId` levava as compras para janeiro: elas ficam no mês salvo (criterion 9); compras idênticas recriadas pela Pluggy sumiam do banco fechado: passam a ser pareadas (criterion 11). High: 5, todas incorporadas - `billId` antes da fatura (criterion 9), resposta das edições no mês da tela (criterion 14), Pix recorrente mudado em um mês passado (criterion 19), conexão recriada e cartão aberto por resposta (criterion 8)

## Problem

O Finny mostra um mês só: o mais antigo que ainda tem uma fatura aberta. Cada banco fecha em um dia, entre 23 e 31. Quando o primeiro fecha, os cartões dele somem da tela e do total, e a aba de uma pessoa some se só ela tinha cartões naquele banco (AD-079). Quando o último fecha, a tela passa para o mês seguinte e não há como voltar.

Quem paga é a ADM. A fatura fecha no fim do mês e vence entre os dias 02 e 09 do mês seguinte. No dia de pagar, o detalhe já não está na tela. O nome também confunde: a fatura com as compras de dezembro aparece como **Janeiro**, o mês em que vence.

Além disso, nada na tela diz quanto a próxima fatura vai aliviar quando as parcelas terminam.

Com esta entrega, a ADM vê o mês pelo nome das compras, acompanha cada banco fechar sem perder valores, volta ao mês anterior para pagar, já arruma o mês seguinte e vê quanto as próximas duas faturas aliviam.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Um banco que fechou sumir do mês ou do total enquanto a ADM ainda precisa pagar | `CartoesDoMes` reúne os ciclos abertos e os fechados do mês, e o cartão aberto por resposta da ADM | 7, 8 |
| As compras de um banco mudarem de mês porque a fatura e o `billId` chegaram em leituras diferentes | `MesDaFatura.Decidir` mantém o mês salvo até as duas informações baterem | 9 |
| Somar a mesma cobrança duas vezes ou contar a que o banco cancelou | Cada cobrança tem um só `Mes`. No banco fechado, a soma segue a AD-065, com `AusenteNaLeitura` (door 2). Conexão fora da configuração não entra | 8, 9 |
| Perder o responsável ou a divisão quando a fatura fecha | A cobrança mantém o ID interno, e a edição está ligada a ele. `ConciliarCobrancas` pareia as compras idênticas recriadas | 11 |
| Editar um mês e cair em outro, ou gravar na compra errada | A gravação usa o ID da compra. As respostas das edições vêm no mês da tela, e a prévia do lote confere o mês pedido | 14, 15 |
| Mudar uma fatura fechada ao editar **Todas as parcelas** de um mês aberto | `PlanoDeParcelas` inclui parcela fechada só quando ela é a escolhida | 16 |
| Pix de um mês entrar no valor de outro | `PixEOutros.DoMes` recebe o mês da tela | 19 |

## External behavior

| Behavior relied on | Verified by | Evidence |
| --- | --- | --- |
| A fatura em aberto não aparece em `/bills`. Ela entra na lista depois que fecha. | production | 2026-12-23: das 65 faturas salvas de cinco bancos, a mais nova vence em 07/12/2026. Nenhuma é a de janeiro, ainda aberta. |
| Os cinco bancos vencem no mês seguinte ao do fechamento. | production | 2026-12-23: nenhuma das 49 faturas com data de fechamento vence no mesmo mês em que fechou. |
| A data de fechamento pode faltar. | production | 2026-12-23: falta em 16 das 65 faturas, todas do Santander. |
| Uma cobrança pode chegar depois do fechamento da fatura dela. | production | 2026-12-22, na [Spec 07.3](../fatura-certa-sem-pluggy/plan.md#external-behavior): 37 lançamentos do Santander chegaram em 01/12, com o fechamento em 30/11. |
| Perto do fechamento, a Pluggy pode apagar uma transação e recriá-la com outro ID. | doc | [Statement cycle](https://docs.pluggy.ai/en/docs/products/credit-card-statement-cycle), consultada em 2026-12-23. |
| Enquanto a fatura está aberta, as cobranças vêm sem `billId`. | production | 2026-12-23: nenhuma cobrança salva da fatura de janeiro tem `billId`, e as da fatura fechada de dezembro têm. |
| Faturas e transações vêm de consultas diferentes, então uma pode chegar antes da outra. O critério 9 trata as duas ordens. | doc | [Installments](https://docs.pluggy.ai/en/docs/products/credit-card-installments). |

Nenhum fechamento aconteceu ainda com o Finny em uso. A demora entre o banco fechar e a Pluggy avisar não é conhecida, e o plano não depende dela: **Fechada** só aparece quando a fatura chega.

## Shape

Reaproveita a projeção da fatura, os ciclos e a tabela `faturas_fechadas`. Hoje cada consumidor pergunta qual é o mês aberto, e passa a receber o mês pedido. As regras ficam em `Finny.Application`, onde o xUnit alcança, e a web só mostra o que o servidor decide.

1. `GET /api/faturas/aberta?mes=` -> `FaturaController` (exists) valida o formato e entrega o mês.
2. `MesesDaFatura` (new) diz quais meses podem ser abertos, qual é o inicial, o nome de cada um e os vizinhos.
3. `ConsultarFaturas.Projetar` (exists) reúne os cartões do mês, abertos e fechados, e soma cada um.
4. `UltimasParcelas` (new) calcula o que termina no mês da tela e no seguinte para a pessoa da aba.
5. out: `FaturaAberta` com o mês, os bancos fechados e as últimas parcelas (door 1). `Geral.tsx` (exists) guarda o mês no endereço.
6. `LeiturasFatura.GravarAsync` (exists) mantém o mês das compras durante a virada, pareia as recriadas e marca, em cada leitura completa, as que o banco deixou de enviar (door 2).

```mermaid
flowchart LR
    W["5. Geral.tsx (exists), mês no endereço"] -->|"1. mes"| C["1. FaturaController (exists)"]
    C --> M["2. MesesDaFatura (new)"]
    M --> P["3. ConsultarFaturas.Projetar (exists)"]
    P --> U["4. UltimasParcelas (new)"]
    U -->|"5. FaturaAberta (door 1)"| W
    B["6. LeiturasFatura.GravarAsync (exists)"] -->|"ciclo, fatura e ausência (door 2)"| P
```

```mermaid
erDiagram
    CONTA_DE_CREDITO ||--o{ CICLO : "tem um por cartão e mês"
    CONTA_DE_CREDITO ||--o{ FATURA_FECHADA : "recebe do banco"
    CICLO ||--o{ COBRANCA : "reúne"
    FATURA_FECHADA ||--o{ COBRANCA : "identifica"
    COBRANCA ||--o| ATRIBUICAO : "é de"
    COBRANCA ||--o| DIVISAO : "tem partes em"
```

New: nenhuma entidade. `COBRANCA` ganha a marca `AusenteNaLeitura` (door 2).

```mermaid
stateDiagram-v2
    [*] --> Aberta : chega a primeira cobrança do mês
    Aberta --> Virando : chega só a fatura ou só o billId
    Virando --> Fechada : a fatura e o billId batem
    Aberta --> Fechada : a leitura traz a fatura daquele mês ou de um posterior
    Fechada --> Fechada : chega uma cobrança atrasada com o billId dela
    Fechada --> [*]
```

O estado é de cada conta de crédito. Em **Virando**, os valores ficam no mês salvo. Se a fatura já chegou, a tela mostra **Fechada**. Se só o `billId` chegou, o banco continua aberto. O mês fica misto enquanto só uma parte dos bancos fechou.

**Changes underneath**

| Front | What changes |
| --- | --- |
| domain | O **mês** da tela passa a ser o das compras, um antes do vencimento. O identificador salvo continua o do vencimento: `2027-01` é **Dezembro de 2026** |
| stored data | Coluna nova com valor padrão. Nada é recalculado, e a primeira leitura completa preenche a marca |
| readers | Navegação, título da fatura, lista por banco, abas, **Totais**, **Outros cartões e Pix**, a pergunta das compras sem vencimento, os avisos de leitura e **Configurações** |
| shared code | `MesAberto` - chamada em `CartoesConfigurados.cs`, `ComprasSemVencimento.cs`, `FaturaAberta.cs`, `OutrosCartoes.cs`, `LeiturasFatura.cs`. Continua sendo o mês inicial e o das perguntas sem vencimento |
| shared code | `CiclosAbertos` - chamada em `CartoesConfigurados.cs`, `ComprasSemVencimento.cs`, `FaturaAberta.cs`, `OutrosCartoes.cs`. Os leitores de tela passam a usar `CartoesDoMes`. As perguntas continuam só com os abertos |
| shared code | `LancamentosDoRecorte` - chamada em `AtribuirCompra.cs`, `CartoesConfigurados.cs`, `ClassificarCompra.cs`, `FaturaAberta.cs`, `LotesDaFatura.cs`. Recebe o mês (critérios 9, 12 e 15) |
| shared code | `PixEOutros.DoMes` - chamada em `AtribuirCompra.cs`, `ClassificarCompra.cs`, `FaturaAberta.cs`, `LotesDaFatura.cs`, `PixEOutros.cs` (critério 19) |
| shared code | `SerieDeParcelas.Situar` - chamada em `PlanoDeParcelas.cs`, `LotesDaFatura.cs`, `SerieDeParcelas.cs` (critérios 16 e 17) |
| shared code | `MesDaFatura.Decidir` e `AtualizarCobranca` - chamadas em `LeiturasFatura.cs`. O mês salvo deixa de ser apagado quando chega um `billId` desconhecido, e `CalculadasPersistidas` continua sem confirmar parcelas enquanto a fatura não é conhecida (critério 9) |
| shared code | `ConciliarCobrancas.Resolver` - chamada em `LeiturasFatura.cs` (critério 11) |
| shared code | `AbrirCartoesConfirmados` - chamada em `LeiturasFatura.cs`. Vale para o mês da tela, e não só para o inicial (critério 8) |
| shared code | `EditarProximosAsync` - chamada em `LeiturasFatura.cs`, em atribuir, dividir e desfazer (critério 19) |
| shared code | `consultarFatura` - chamada em `Geral.tsx`, `useAtribuicoes.ts`, `useRevisao.ts`, `useTipos.ts`. Todas passam o mês da tela (critério 14) |
| shared code | `CoberturaDaFatura.Integral` e `DosCartoes` - chamadas em `FaturaAberta.cs`, `OutrosCartoes.cs`, `CartoesConfigurados.cs` (critério 10) |

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/faturas/aberta` | Os parâmetros atuais e `mes`, no formato `2027-01`. Sem ele, vale o mês inicial | `FaturaAberta` com os campos da door 1 | 200, 400 `mes` malformado, 401, 404 mês ou aba indisponível | Sessão da ADM |
| `POST /api/faturas/aberta/lancamentos/lote/previa` | Os filtros ganham `mes` | Sem mudança | 200, 400, 401, 404, 409 | Sessão da ADM |
| Rotas de edição, desfazimento, **Pix e outros** e atualização que devolvem a fatura | `mes` opcional na consulta. A gravação continua pelo ID | A fatura do mês pedido. Sem `mes`, a do inicial | Os atuais (401, 404 e 409 incluídos), e 400 `mes` malformado | Sessão da ADM |

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| 1 · Contrato da resposta | `Mes`: identificador, nome por extenso, mês do vencimento, anterior e próximo, com identificador e nome. Cada item de `Bancos` e de `Cartoes`: `Fechada`, com a data ou nula. `UltimasParcelas`: até dois grupos, com mês em que terminam, mês que alivia, total e linhas | Uma rota própria para o histórico duplicaria o contrato inteiro e as regras de aba, filtro e busca |
| 2 · Coluna no banco local | `lancamentos.AusenteNaLeitura INTEGER NOT NULL DEFAULT 0`. Uma leitura completa da conta grava 1 na cobrança do banco que não veio e 0 na que veio. Leitura incompleta não muda nada | Contar só o que tem `billId` esvaziaria a fatura quando ela chega antes das transações. Contar tudo que tem o mês somaria a cobrança cancelada (AD-065) |

- Nothing else in this change is hard to reverse

## Criteria

### S1: Acompanhar a virada e voltar para pagar (P1)

A ADM abre o mês, vê quais bancos fecharam, vai ao mês seguinte e volta sem perder nada.

**Acceptance Criteria**

1. O Finny SHALL dar ao mês o nome do mês anterior ao vencimento, em todos os textos que hoje usam o mês do vencimento.
   - vencimento `2027-01` → **Dezembro de 2026**, com **vence em janeiro**; `2027-02` → **Janeiro de 2027**
   - o cartão continua com **vence em** e o dia dele, quando o banco informa
2. WHEN a ADM abre a **Geral** sem mês no endereço THEN o Finny SHALL mostrar o mês mais antigo com alguma fatura aberta. IF nenhuma está aberta THEN SHALL mostrar o mês mais novo que fechou.
   - Nubank fechou dezembro e Itaú não → abre em dezembro; todos fecharam dezembro → abre em janeiro
3. O Finny SHALL permitir abrir do primeiro mês com ciclo salvo até o mês seguinte ao inicial, e mais adiante só até o primeiro mês aberto de alguma conta.
   - só dezembro em aberto → de dezembro a janeiro; um banco sem leitura preso em dezembro e outro já em fevereiro → até fevereiro
4. WHEN a ADM usa a seta **Mês anterior** ou **Próximo mês** THEN o Finny SHALL mostrar o mês escolhido, guardá-lo no endereço, manter a aba da pessoa, voltar a todos os cartões e limpar busca e seleção. A seta sem mês disponível fica desabilitada.
5. IF a pessoa da aba não tem cartão no mês escolhido THEN o Finny SHALL abrir a **Geral** daquele mês. IF o mês do endereço não está disponível THEN SHALL abrir o mês inicial.
6. WHILE uma gravação ou atualização está em andamento as setas SHALL ficar bloqueadas, como as abas hoje. IF a consulta do mês falha THEN o Finny SHALL mostrar o aviso atual, com **Tentar de novo**, sem mostrar valores de outro mês.
7. WHEN a leitura traz a fatura fechada de um banco THEN a linha dele SHALL mostrar **Fechada**, a data do fechamento, quando houver, e o botão **Ver janeiro**, com o nome do mês seguinte, conforme [Visual aprovado](captures/visual-aprovado.png) ([estrutura](captures/visual-aprovado.html)). O banco continua na lista e no total.
   - banco com duas contas e só uma fechada → **Fechada** no cartão, e não no banco
   - o mês seguinte não pode ser aberto → sem botão
8. O Finny SHALL oferecer a aba de quem tem cartão no mês, mesmo com a fatura fechada, e contar os mesmos cartões em **Configurações**. Um cartão que só tem cobrança na fatura fechada também entra.
   - cartão aberto porque a ADM respondeu **É desta fatura** → continua naquele mês depois da virada
   - conexão que saiu da configuração → os cartões dela não entram no mês nem decidem o mês inicial
   - o único cartão da Mãe fechou, e o Itaú de Você não → a aba **Mãe** continua, com o mesmo valor
9. No banco fechado, a soma SHALL reunir as cobranças com a fatura daquele mês, os ajustes manuais, as parcelas calculadas ainda válidas e as cobranças sem fatura que o banco ainda envia (AD-065). O total do mês SHALL ser a soma dos lançamentos, sem comparar com o valor oficial na tela.
   - a fatura chega, e nenhuma cobrança da conta traz ainda o `billId` dela → todas ficam em dezembro, e o valor não cai
   - as cobranças trazem o `billId`, e a fatura não chegou ou a consulta dela falhou → ficam em dezembro, com o banco ainda aberto
   - a primeira cobrança traz o `billId` da fatura conhecida → as que vêm sem ele são reavaliadas, como hoje, e podem ir para janeiro
   - uma cobrança sem `billId` deixa de vir em uma leitura completa → sai da soma; em uma leitura incompleta → fica
   - pagamento da fatura → não entra
10. WHILE a fatura está fechada, a falta dela em uma leitura nova SHALL NOT marcar o cartão como incompleto nem mostrar aviso de dados anteriores.
11. WHEN a fatura fecha THEN o responsável, a divisão, o tipo e o que está oculto SHALL continuar iguais em cada compra que o Finny reconhece.
   - duas compras idênticas voltam com outros IDs, em leitura completa e na mesma quantidade → são pareadas na ordem em que foram salvas, e o valor e as edições ficam
   - voltam em quantidade diferente → as antigas continuam na soma, e as novas ficam pendentes, sem contar em dobro
12. Com todos os bancos do mês fechados, o título SHALL ser **Faturas fechadas**, e o texto **Os valores podem mudar até o fechamento.** some. Com algum aberto, o título continua **Faturas em aberto**.

### S2: Arrumar cada mês (P1)

A ADM divide e atribui compras no mês que está vendo, seja o fechado, seja o próximo.

**Acceptance Criteria**

13. WHEN a ADM atribui, divide, desfaz a divisão ou troca o tipo de uma compra em um mês que pode ser aberto THEN o Finny SHALL gravar como hoje, com a fatura aberta ou fechada.
   - compra de um mês que não pode ser aberto → 404, como hoje
14. WHEN a edição, o desfazimento ou **Atualizar dados do banco** termina THEN a tela SHALL continuar no mesmo mês e na mesma aba, com os valores novos, o aviso de confirmação e **Desfazer**.
   - a gravação falha em um mês que não é o inicial → a tela confere a compra naquele mês e não diz que ela saiu da fatura
15. WHEN a ADM usa **Atribuir a** em vários lançamentos THEN a prévia SHALL considerar o mês da tela, e **Aplicar só neste mês** SHALL alcançar só os selecionados. IF o lançamento não está no mês pedido THEN a resposta SHALL ser 409.
16. WHEN a ADM escolhe **Todas as parcelas** em uma compra de fatura fechada THEN o Finny SHALL mudar a parcela escolhida e as que estão em faturas abertas. Em uma compra de fatura aberta, as parcelas de faturas fechadas SHALL ficar como estão (AD-013).
   - parcela 3/5 fechada, 4/5 e 5/5 abertas, 2/5 fechada antes → muda 3, 4 e 5
17. WHEN a ADM desfaz uma edição depois que a fatura fechou THEN o Finny SHALL restaurar o estado anterior, se a compra não mudou e o mês ainda pode ser aberto.
18. WHILE a fatura do lançamento está fechada o Finny SHALL aceitar as mesmas ações da aberta, incluindo **Ocultar do total**, **Mostrar**, confirmar estorno e desfazê-lo, sem bloqueio nem aviso extra (AD-086). As perguntas das compras sem vencimento aparecem só no mês inicial.
   - compra de R$ 50,00 ocultada em dezembro já fechado → o total de dezembro cai R$ 50,00
19. **Pix e outros** SHALL mostrar e somar os gastos com data no mês da tela. O dia da fatura não muda o mês do gasto (AD-053).
   - Pix de 28/12 → na tela **Dezembro**, mesmo em janeiro; Pix de 02/01 → na tela **Janeiro**, mesmo com faturas de dezembro abertas
   - recorrente todo dia 10 → em dezembro, o de 10/12; em janeiro, o de 10/01, criado quando janeiro chega, como hoje
   - em dezembro, **Este e os próximos** com o gasto de janeiro já criado → janeiro muda também, como na seleção em lote, e **Desfazer** devolve os dois
   - em dezembro, trocar para **Compra do mês** com o de janeiro já criado → janeiro sai, e **Desfazer** traz de volta
20. **+ Novo** SHALL ficar disponível em todos os meses. WHEN o gasto tem data em outro mês THEN o aviso SHALL dizer o mês, como hoje.

### S3: Saber quanto as próximas faturas aliviam (P1)

Na aba da pessoa, uma linha diz quanto deixa de vir nas próximas duas faturas.

**Acceptance Criteria**

21. WHILE a aba de uma pessoa tem parcelas dela que terminam no mês da tela ou no seguinte o Finny SHALL mostrar **Últimas parcelas** entre a faixa de gastos e a lista por banco, conforme [Visual aprovado](captures/visual-aprovado.png) ([estrutura](captures/visual-aprovado.html)).
   - R$ 200,00 terminam em dezembro e R$ 120,00 em janeiro → **janeiro alivia R$ 200,00, fevereiro mais R$ 120,00**
   - só em janeiro → **fevereiro alivia R$ 120,00**; em nenhum dos dois → a linha não aparece
22. WHEN a ADM abre a linha THEN o Finny SHALL mostrar as compras em dois grupos, **Terminam em dezembro** e **Terminam em janeiro**, da maior para a menor, com nome e valor. A linha começa fechada.
23. O valor SHALL ser só a parte da pessoa na última parcela, nos cartões dela e nos de outras pessoas, já com os estornos da parcela descontados. IF o resultado é zero ou negativo, ou a parcela está oculta, THEN ela SHALL ficar fora.
   - última parcela de R$ 100,00 dividida ao meio → R$ 50,00; parcela toda estornada → fora
24. A última parcela calculada pelo Finny SHALL contar como a do banco, sem etiqueta (AD-059). O valor é informativo e não altera nenhum total.
25. WHILE a ADM marca só alguns cartões o valor SHALL considerar só esses. A busca e a categoria não mudam a linha.
26. WHILE todas as faturas do mês da tela estão fechadas a linha SHALL ficar escondida, como no canvas. Na **Geral**, ela não aparece.
27. A navegação, a etiqueta, o botão e a linha SHALL caber sem rolagem lateral em 1280 × 900 e 375 × 844.

## Slices

1. **Canvas.** Levar a navegação, a linha do banco fechado e **Últimas parcelas** ao canvas e conferir com o usuário antes do código.
2. **S1.** Servidor, coluna nova, contrato e tela, critérios 1 a 12. A edição fora do mês inicial fica desligada até a S2.
3. **S2.** Edição e Pix por mês, critérios 13 a 20.
4. **S3.** Últimas parcelas, critérios 21 a 27.

As três fatias saem juntas para a `main`. O reconhecimento dos pagamentos em qualquer banco já está [feito](../../../docs/entregas.md#pagamentos-de-fatura-reconhecidos-em-qualquer-banco).

## Verification

- **Servidor.** xUnit em `api/tests/Finny.Tests`. A regra principal é a virada: dois bancos no mesmo mês, um fecha, e o total, as abas e as edições continuam iguais, com a fatura e o `billId` chegando juntos e em cada uma das duas ordens. Cobrir também os exemplos dos critérios 3, 9, 16, 19 e 23.
- **Interface.** Playwright em `web/tests`, com dados fictícios, nos critérios 4 a 7, 12, 14, 18, 21, 22, 26 e 27.
- **Fatura real.** Em uma cópia do banco local, simular o fechamento de dezembro banco a banco. No fechamento de verdade, o usuário compara com as faturas.

## Out of scope

| Excluded | Why |
| --- | --- |
| Aviso de diferença com o valor oficial | O usuário não quer na tela. A comparação é feita por ele todo mês, e o que não bater se corrige no servidor. |
| Meses anteriores ao primeiro ciclo salvo | O usuário pediu para começar com os dados que o Finny já acompanha. |
| Limites por pessoa nos cards | Vira uma spec própria depois desta. |
| Marcar a fatura como paga | Não foi pedido. |
| Avisar sozinho quando um banco fecha | O estado muda na próxima atualização dos dados. |
| Histórico para contas compartilhadas | Specs 09 e 10. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Pix em cada mês | A tela mostra o Pix com data naquele mês | O total da aba soma o Pix (AD-080). Sem isso, dezembro aberto em janeiro somaria o Pix de janeiro | y |
| **Todas as parcelas** a partir de uma fatura fechada | Muda a escolhida e as abertas | Mantém as outras fechadas como foram pagas | y |
| O que a fatura fechada aceita | Tudo o que a aberta aceita | O usuário não quer bloqueio e assume o efeito no total | y |
| Pix recorrente mudado em um mês passado | **Este e os próximos** muda também os meses já criados, e **Compra do mês** os retira | O nome da opção promete os próximos, e a seleção em lote já age assim | y |
| Data no topo | **vence em janeiro** no topo e o dia em cada cartão | Os bancos vencem em dias diferentes: 02, 05 e 07 | y |

**Open questions:**

- blocks: o que nunca pode acontecer, com a tabela **Must never** como recomendação.

## Answers

- Mês pelo nome das compras: "Fatura de dezembro vence em janeiro nao [e?" - criterion 1 / AD-081.
- Voltar para pagar: "eu quero poder voltar pra janeiro a qualquer momento pra ver o historico, assim que virar o cartao ja vou ajeitando fevereiro e setano as compras com divisão e td mais, só que quero poder voltar no mes anterior pra pagar" - criteria 2, 4, 13 / AD-082.
- Meses oferecidos: "só os meses q temos dados ta, no caso começa com oq temos aq." - criterion 3 / Out of scope.
- Banco fechado: "a gente para de add valores naquela tabela para aquele mes e add esse botãozinho na linha do banco já para ir para a fatura atual caso queira" - criteria 7, 9 / AD-082.
- Pix: "o pix é outra parada, se eu lancei no mes é no mes q lancei, se coloquei recorrente eu vou pagar o pix sempre naquele dia, n tem pq tentar encaixar na mssm regra" - criterion 19.
- Escopo da spec: "o certo é fazer a 8 ja com esses pontos de virada de fatura q falamos * Parte 1 ok" - criteria 1 a 14 / AD-085.
- Divergência: "n achei legal e nao faz sentido essa divergencia, precisamos tratar no backend... Divergencia n podemos aceitar, mas vamos deixar isso pra quando acontecer, vou ir trazendo sempre as faturas pra compararmos todo mes" - criterion 9 / Out of scope / AD-083.
- Lugar das últimas parcelas: "Ultimas parcelas queria abaixo dos cards mas antes dos bancos" - criterion 21 / AD-084.
- Para que servem: "meu obj é saber quanto a fatura atual, proxima alivia" - criteria 21, 23.
- Visual: "gostei da B, monta uma spec 8 atualizada" - criteria 21, 22 / AD-084.

- Virada: "enquanto a fatura n fecha continuamos lançando em dezembro, quando fecha, rodamos alguma consolidação (n sei se ja tem) pra alterar as datas e as compras passarem pra janeiro" - criterion 9. A consolidação já existe: cada atualização dos dados refaz o mês das compras em `MesDaFatura.Decidir`.
- Todas as parcelas a partir da fechada: "Isso é obvio kkkk" - criterion 16.
- Fatura fechada: "N vamos bloquear nada, eu que me viro com as consequencias" - criterion 18 / AD-086.
- Pix recorrente em mês passado: "o 3 acho q é isos msm" - criterion 19.
- Nome do mês, setas, **Fechada** e **Últimas parcelas**, com **Dezembro · vence em janeiro**: "1 - OK 2 - OK 3 - OK 4 - OK" - criteria 1, 4, 7, 21.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Os meses com o nome do vencimento | O nome do mês das compras | y - AD-081 |
| Três meses lado a lado e um calendário | Duas setas, com o mês no meio | y - AD-082 |
| O mês inteiro é aberto, previsto ou fechado, e o previsto não aceita edição nem mostra a hora da leitura | O estado é de cada banco, e o mês seguinte aceita edição | y - AD-082 |
| Na fatura fechada, o valor oficial, os avisos de detalhamento e **Sem detalhamento** em **Totais** | A soma dos lançamentos, sem aviso | y - AD-083 |
| **Últimas parcelas** depois da faixa, com tabela aberta, coluna **Cartão** e só o próximo mês em que algo termina | Uma linha que abre, com os dois próximos meses, nome e valor | y - AD-084 |

## Sources

- ![Visual aprovado](captures/visual-aprovado.png) - binding - a linha de **Últimas parcelas** e o banco fechado, com dados fictícios. O usuário recusou o aviso de diferença que estava na mesma prévia, e ele não aparece aqui.
- [Fatura fechada](../../../design/finny-canvas/project/Finny-3d-Fatura-Fechada.dc.html), [Próxima fatura](../../../design/finny-canvas/project/Finny-3b-Proxima-Fatura.dc.html) e [Escolher mês](../../../design/finny-canvas/project/Finny-3-Escolher-Mes.dc.html) - binding - título e estados, menos o que está em **Differences from the source**.
- [AD-013, AD-053, AD-059, AD-065, AD-079 e AD-080](../../STATE.md#decisions) - binding - parcelas fechadas, mês do Pix, parcelas calculadas, soma da fatura fechada, aba que some e total da aba.
- Código para começar a leitura: [`FaturaAberta.cs`](../../../api/src/Finny.Application/FaturaAberta.cs), em `ConsultarFaturas.Projetar`, [`LeiturasFatura.cs`](../../../api/src/Finny.Infrastructure/LeiturasFatura.cs), em `GravarAsync`, e [`Geral.tsx`](../../../web/src/features/geral/Geral.tsx).
