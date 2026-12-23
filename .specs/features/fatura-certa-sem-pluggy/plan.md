# Spec 07.3 · Fatura certa quando a Pluggy falha

[Índice do Finny](../../../README.md) · [Estado do projeto](../../STATE.md#handoff) · [Roteiro](../../../docs/entregas.md#fatura-certa-quando-a-pluggy-falha)

**Approved**: 2026-12-22 - user: "Aprovo o plano"
**Settled mid-build:** none
**Review:** sent at 29bcdfa - reenviada ao retomar a sessão, pois a primeira revisão foi interrompida antes do parecer. [Revisão independente](review.md).
**Fix pass:** done - conserva as calculadas quando a conexão tem leitura parcial ou há uma fatura oficial pendente. Retira as calculadas da Geral quando sai a última conexão.
**Break the plan:** round 1 - critical: 4, high: 4 - Parcela calculada podia prender a **Geral** em um mês que nunca fecha: ela deixa de segurar o mês (criterion 15). A trava por conta podia deixar o Santander vazio e não protegia os outros bancos: a regra passa a ser por compra (criterion 9). `billId` desconhecido e compra de mês já fechado sumiam sem aviso (criteria 1 e 4). `Desfecho` escondia a cobrança real que chegasse depois (door 2, criterion 11). Uma soma que não bate mantinha a parcela errada para sempre: a conferência testa uma parcela por vez, e duas faturas sem confirmação encerram a série (criteria 16 e 17). A regra passava por cima da resposta da pessoa (criterion 2). **Todas as parcelas** alcançava só a primeira: as demais nascem junto com a compra e herdam a revisão (criteria 8 e 13).

## Problem

O Finny depende de a Pluggy dizer em qual fatura cada compra entra e de enviar todas as parcelas. Quando ela falha, a fatura fica errada ou incompleta, e a tela pergunta à pessoa algo que os dados já respondem. Casos conferidos em 22/12/2026:

- **Janeiro vazio no Santander.** O banco só envia as parcelas quando a fatura fecha. Faltam 27 parcelas que continuam em janeiro, R$ 3.105,56.
- **Pergunta sem sentido.** A Loja Everest 11/12 é de fevereiro de 2026, já fechada, e o painel pergunta se ela é de janeiro de 2027.
- **Mês errado.** O Finny lê `billForecastDate` como o mês da fatura. No Santander e no Neon, a fatura real vem um ou dois meses depois.
- **Parcelas separadas no Itaú.** O nome vem grudado no número (`RAF01/12`), e cada parcela vira uma compra diferente. Isso deve impedir **Todas as parcelas** nesses casos.

Ao concluir a 07.3, a **Geral** mostra a fatura em aberto com as parcelas que continuam, cada compra no mês certo, sem etiqueta nem aviso novo. O painel de compras sem vencimento só aparece quando não há dado para decidir.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Somar a parcela calculada e a do banco. | A parcela do banco assume a mesma linha (door 2), e o banco de dados aceita uma só calculada por compra e número. | criterion 11, criterion 12 |
| Perder o responsável, a divisão ou o tipo quando a parcela do banco chega. | A linha conserva o ID, e as edições apontam para ele (door 2). | criterion 13 |
| Trocar a fatura que o banco informou, ou a resposta da pessoa, por uma decisão do Finny. | `billId` e resposta são os primeiros passos de `MesDaFatura`. | criterion 1, criterion 2 |
| Continuar somando uma parcela que o banco deixou de cobrar. | A conferência com o total oficial descarta a parcela. Sem confirmação em duas faturas seguidas, a série termina. | criterion 16, criterion 17 |
| Criar parcela de compra estornada. | `ParcelasCalculadas` recusa a compra com estorno parcelado ou número repetido. | criterion 9 |
| Prender a **Geral** em um mês por causa de uma parcela calculada. | Depois do vencimento estimado, ou sem a conexão, a calculada deixa de contar e de abrir ciclo. | criterion 15 |
| Deixar uma compra fora do total sem ninguém saber. | Sem dado para decidir, a compra continua no painel ou no aviso de leitura parcial. | criterion 1, criterion 6 |
| Apagar ou mudar dados salvos porque uma leitura veio incompleta. | Conta com leitura parcial conserva meses e parcelas calculadas. | criterion 7, criterion 14 |

## External behavior

As linhas `production` vêm de consultas só de leitura às cinco conexões do usuário em 22/12/2026.

| Behavior relied on | Verified by | Evidence |
| --- | --- | --- |
| `/bills` traz `billClosingDate` nas faturas recentes. | production | 2026-12-22: todas as faturas de Inter, Nubank, Neon e Itaú. No Santander, as 7 últimas de 23. |
| `balanceCloseDate` não serve: vem sempre nulo no Open Finance. | doc | [Accounts](https://docs.pluggy.ai/en/docs/products/accounts.md). Nulo também nas cinco contas. |
| `billPostDate` é o dia em que o banco lançou a compra na fatura e pode faltar. | doc | [Transactions](https://v2.docs.pluggy.ai/en/reference/transaction/transactions-retrieve): “never adjusted by Pluggy”. |
| Compra lançada antes do fechamento é daquela fatura. No dia do fechamento ou depois, é da próxima. | production | 2026-12-22: 508 de 515 compras à vista. Erros: 4 encargos do Neon no dia do fechamento e 3 cobranças no Itaú na véspera. |
| O fechamento seguinte pode ser estimado no mesmo dia do mês seguinte. | production | 2026-12-22: 504 de 515 certas. No Santander, 309 de 309. |
| `billForecastDate` é o mês da fatura em alguns bancos e não em outros. | production | 2026-12-22: igual em 80 de 80 no Inter, 142 de 142 no Nubank e 169 de 169 no Itaú. Diferente em 189 de 189 no Santander e em 24 de 24 no Neon. |
| Uma compra lançada na véspera do fechamento pode ficar fora da fatura fechada e vir na seguinte. | production | 2026-12-22: três cobranças do Itaú. |
| Há bancos que enviam todas as parcelas na compra e outros que enviam uma por fatura. | doc | [Installments](https://docs.pluggy.ai/en/docs/products/credit-card-installments), padrões A e B. No Santander, 37 lançamentos chegaram em 01/12, depois do fechamento de 30/11. |
| Não há identificador que reúna as parcelas de uma compra. | doc | [Installments](https://docs.pluggy.ai/en/docs/products/credit-card-installments), “absence of a group ID”. |
| Dia da compra, cartão, total de parcelas e nome sem o número reúnem as parcelas. A hora muda entre parcelas no Santander. | production | 2026-12-22: com o dia, 500 de 503 compras seguintes no Santander. Com a hora, 83 não foram encontradas. |
| A parcela seguinte cai na fatura do mês seguinte. | production | 2026-12-22, sem anuidade: 557 de 563 no mês certo, 5 cobradas pelo banco e omitidas pela Pluggy, 1 um mês depois, no Inter. |
| As parcelas que continuam, mais as compras à vista, reproduzem a fatura em aberto do banco. | production | 2026-12-22: o usuário informou R$ 3.205,30 na fatura aberta do Santander. A regra dá R$ 3.205,56: 27 parcelas, R$ 3.105,56, e a ELDORADO, R$ 100,00. Os R$ 0,26 não foram explicados. |
| O cálculo por compra não cria parcela em banco que já envia as futuras. | production | 2026-12-22: nada em Inter, Nubank, Neon e Itaú. No Santander, 27 em janeiro e 108 até novembro de 2027. Uma compra estornada no Itaú seria calculada sem a recusa do criterion 9. |
| A Pluggy pode listar o `billId` na transação antes de listar a fatura. | doc | [Installments](https://docs.pluggy.ai/en/docs/products/credit-card-installments): faturas e transações vêm de consultas diferentes. O criterion 1 trata os dois casos. |
| A anuidade parcelada muda a data da compra a cada mês e pode parar de ser cobrada. | production | 2026-12-22: no Santander, a 8/12 de abril de 2026 não veio, e a fatura bate sem ela. |
| `totalAmount` é o total da fatura e serve para achar parcela que falta. | doc | [Installments](https://docs.pluggy.ai/en/docs/products/credit-card-installments) recomenda a comparação. Conferido em 2026: faltavam R$ 111,36 em fevereiro e março, a 11/12 e a 12/12 da Everest. |
| No Santander, um crédito lançado até o vencimento anterior pode abater a fatura anterior, mesmo com o `billId` da seguinte. | production | 2026-12-22: explica as três faturas recentes que tinham esses créditos, 09, 10 e 12/2026. Itaú e Nubank não seguem essa regra. |
| A Pluggy pode apagar e recriar uma transação com outro ID. | doc | [Statement cycle](https://docs.pluggy.ai/en/docs/products/credit-card-statement-cycle). |

## Shape

Reutiliza a conciliação, a série de parcelas, os ciclos e a linha de `lancamentos`, com as edições que já apontam para ela. As regras de mês, série, cálculo e conferência ficam em `Finny.Application`, sem banco nem HTTP, onde os testes do servidor alcançam.

1. `PluggyOrigem` (exists) lê contas, faturas e transações como hoje e entrega os dados novos: fechamento e total das faturas, dia do lançamento e mês previsto. Deixa de decidir o mês.
2. `LeiturasFatura` (exists) concilia as transações com o que está salvo. Uma parcela do banco reconhece a calculada da mesma compra e número e assume a linha (door 2).
3. `MesDaFatura` (new) decide o mês de cada cobrança, na ordem dos criteria 1 a 6. “Mês fechado” é o mês da última fatura do banco naquela conta, ou qualquer mês anterior.
4. `ParcelasCalculadas` (new) cria, ajusta ou encerra as parcelas que o banco ainda não enviou (door 2).
5. `ConferenciaDaFatura` (new) compara cada fatura fechada com o total do banco (door 1) e confirma ou descarta parcelas.
6. `LeiturasFatura` (exists) abre os ciclos dos meses com cobrança e grava tudo na mesma transação.
7. `ConsultarFaturas` (exists) monta a **Geral** como hoje.

```mermaid
flowchart TD
    A[1. PluggyOrigem] --> B[2. LeiturasFatura: conciliar]
    B --> C[3. MesDaFatura]
    C --> D[4. ParcelasCalculadas]
    D --> E[5. ConferenciaDaFatura]
    E --> F[6. LeiturasFatura: ciclos e gravação]
    F --> G[7. ConsultarFaturas]
```

**A ordem que decide o mês**

```mermaid
flowchart TD
    A{Tem billId?} -- fatura conhecida --> R1[Mês dessa fatura]
    A -- fatura desconhecida --> R0[Fora do total, leitura parcial]
    A -- não --> P{A pessoa respondeu neste vencimento?}
    P -- sim --> RP[Vale a resposta]
    P -- não --> B{Previsão confiável, de mês não fechado?}
    B -- sim --> R2[Mês previsto]
    B -- não --> C{Há parcela anterior da compra com mês?}
    C -- sim --> R3[Mês da última anterior mais a diferença]
    C -- não --> D{Há lançamento e fechamento?}
    D -- sim --> R4[Mês pelo fechamento, nunca um já fechado]
    D -- não --> R5[Painel]
```

**Changes underneath**

| Front | What changes |
| --- | --- |
| domain | `Mes` sem `FaturaOficial` significava “previsto pela Pluggy”. Passa a significar “decidido pelo Finny”. Quem decide por ele: `ConsultarFaturas.LancamentosDoRecorte`, `SerieDeParcelas.Situar`, `ComprasSemVencimento.AceitaResposta` e `GravarCobrancasAsync` (criteria 1 a 6). |
| domain | Um mês fechado pode ter cobrança sem `FaturaOficial`, como a Everest 11/12. Ela não entra na fatura em aberto e não aceita edição (criterion 3). |
| stored data | Colunas novas em `lancamentos` e a tabela `faturas_fechadas`. Nada é recalculado na migração. A primeira leitura completa corrige os meses e cria as parcelas. Cópia local do banco antes de migrar, como manda [Dados](../../../docs/dados.md#tipos-e-convenções). |
| readers | **Geral**, abas, **Totais**, busca, filtro de cartões e Configurações passam a ver as parcelas calculadas e os cartões do Santander em janeiro, sem mudança na tela (criterion 8). |
| shared code | `PluggyOrigem.Normalizar` deixa de escolher `Mes`, e `LerContaAsync` deixa de abrir ciclos a partir dele. A abertura passa para depois de `MesDaFatura`. O ciclo que vem de `balanceCloseDate` continua. Testes de `PluggyOrigemTests` e `FaturaApiTests` que fixam o mês mudam com o criterion que provam. |
| shared code | `EstornosParcelados.Loja` passa a separar o número grudado. Chamadores: `EstornosParcelados.Identificar`, `Sugerir` e `SerieDeParcelas.Identificar`, usada por `PlanoDeParcelas` (criterion 10). |
| shared code | `ConciliarCobrancas.Resolver` reconhece a parcela calculada antes de criar uma linha nova. Chamador: `GravarCobrancasAsync` (criterion 11). |
| shared code | `LeiturasFatura.LerAsync` só lê linhas com `Desfecho` nulo. A parcela descartada some das telas por aí. A confirmada não usa `Desfecho`, e a do banco limpa o campo ao assumir a linha (criterion 11). |
| shared code | `ConsultarFaturas.MesAberto` usa o ciclo aberto mais antigo de todos os bancos. Chamadores: `CartoesConfigurados`, `ComprasSemVencimento`, `LeiturasFatura.ResponderVencimentoAsync` e o próprio `ConsultarFaturas`. Passa a ignorar o ciclo sustentado só por calculadas vencidas (criterion 15). |
| shared code | A cobrança que o banco deixou de enviar conserva o mês salvo (AD-062). Todo ciclo da conta até o mês da última fatura fechada é fechado. Quem depende: `GravarAsync` e `ConsultarFaturas.MesAberto`. |
| shared code | `CobrancaPersistida.ParaDominio` só considera a resposta enquanto há `MotivoPendente`. Passa a considerá-la antes das regras do Finny (criterion 2). |
| shared code | `SerieDeParcelas.Resolver` separa pelo horário as compras iguais do mesmo dia, com a mesma regra de `ComprasParceladas`. Quem depende: **Todas as parcelas**, em `PlanoDeParcelas` (criterion 10, AD-064). |
| shared code | `LeiturasFatura` passa a receber a `ConfiguracaoPluggy`, para saber quais conexões continuam configuradas (criterion 15). |
| shared code | `CoberturaDaFatura`, `CobrancasPendentes.DoVencimento` e `VinculosDeCartao` continuam decidindo por `MotivoPendente`, que passa a existir só nos criteria 1 e 6. |

```mermaid
erDiagram
    CONTA ||--o{ LANCAMENTO : "possui"
    CONTA ||--o{ FATURA_FECHADA : "possui"
    CONTA ||--o{ CICLO : "possui"
    FATURA_FECHADA ||--o{ LANCAMENTO : "reúne"
    LANCAMENTO ||--o| ATRIBUICAO : "cabe a"
    ATRIBUICAO ||--o| DIVISAO : "reparte"
```

New: a fatura fechada (door 1) e a parcela calculada, na mesma entidade do lançamento (door 2). One-way constraints: uma fatura por conta de crédito e referência (door 1), uma calculada por compra e número (door 2).

```mermaid
stateDiagram-v2
    [*] --> Calculada : a compra continua e o banco não enviou
    [*] --> DoBanco : o banco enviou
    Calculada --> DoBanco : a parcela do banco chega
    Calculada --> Confirmada : a fatura fechada só bate com ela
    Calculada --> Descartada : a fatura fechada bate sem ela, ou duas seguidas não confirmam
    Calculada --> ForaDaConta : passou o vencimento estimado ou a conexão saiu
    ForaDaConta --> DoBanco : a parcela do banco chega
    Confirmada --> DoBanco : a parcela do banco chega
    Descartada --> DoBanco : a parcela do banco chega
```

## Surface

None - nenhuma rota nova nem campo novo. `GET /api/faturas/aberta` e `POST /api/pluggy/atualizacoes` conservam o contrato. O usuário decidiu que a tela não mostra a origem da parcela.

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| 1 · Fatura fechada do banco | Tabela `faturas_fechadas`: `ContaId`, `Conexao`, `Credito`, `Referencia` (o `billId`), `Vencimento`, `Fechamento` e `TotalCentavos` (nulos quando o banco não informa). Chave `(ContaId, Conexao, Referencia)`. | Guardar em `ciclos_cartao`. O ciclo é por cartão, e a fatura é da conta de crédito inteira. |
| 2 · Parcela calculada | Linha em `lancamentos` com `Calculada INTEGER NOT NULL DEFAULT 0` e `CompraChave TEXT NULL`, com índice único `(ContaId, CompraChave, Parcela)` onde `Calculada = 1`. `Referencia = 'calculada:{id}'`. Ao receber a do banco, a linha conserva o ID, troca a `Referencia` e zera `Calculada`. `Desfecho = 'descartada'` a tira das telas, e a chegada da do banco limpa `Desfecho`. A confirmada recebe o `billId` em `FaturaOficial` e continua com `Desfecho` nulo. | Calcular a cada consulta, sem gravar. Atribuição, divisão e tipo têm chave estrangeira para `lancamentos`, e a edição não teria onde ficar nem passaria para a parcela do banco. |
| 3 · Dados que decidem o mês | `lancamentos` ganha `Lancamento` (data do `billPostDate`) e `MesPrevisto` (`AAAA-MM`), ambos nulos quando o banco não informa. | Só usar os dados na leitura. Uma cobrança que sai da janela da Pluggy não poderia ser decidida de novo. |
| 4 · Horário da compra (S2) | `lancamentos` ganha `HoraCompra TEXT NULL`, a hora de `purchaseDate` ou, sem ela, a de `transactionDateTime`. Meia-noite em ponto fica nula, porque é uma data sem hora. | Guardar a data inteira em `DataCompra`. O dia já faz parte da chave da compra e de outras regras. |
| 5 · Calculada suspensa (S2) | `Desfecho = 'suspensa'` na calculada cuja compra deixou de permitir o cálculo. O Finny limpa o campo se a compra voltar a permitir. | Apagar a linha, que perderia as edições, ou usar `descartada`, que a S3 reserva para a decisão pelo total do banco. |

- Nothing else in this change is hard to reverse

## Criteria

### S1: Pôr cada compra na fatura certa (P1)

A Everest sai do painel, e a ELDORADO aparece em janeiro.

**Acceptance Criteria**

1. WHEN a cobrança traz o `billId` de uma fatura conhecida THEN o Finny SHALL usar o mês do vencimento dessa fatura, acima de qualquer outra regra. IF a fatura do `billId` ainda não veio na lista THEN SHALL manter a cobrança fora do total e a leitura como parcial, como hoje.
   - parcela que estava em janeiro e chega com a fatura de fevereiro → fevereiro
2. WHEN não há `billId` THEN o Finny SHALL seguir a resposta da pessoa para aquele vencimento e, sem resposta, a previsão da conta, se ela for confiável e o mês não estiver fechado. A previsão deixa de ser confiável quando, nas cobranças da conta que têm `billId` e previsão, os meses diferentes são mais que os iguais.
   - a pessoa respondeu **É de outra** em janeiro → continua fora de janeiro, mesmo que o fechamento aponte janeiro
   - 80 iguais e nenhum diferente → usa a previsão
   - 189 diferentes → ignora a previsão
   - conta nova, sem nenhuma para comparar → usa a previsão, como hoje
3. WHEN os criteria 1 e 2 não decidem e há parcela anterior da mesma compra com mês THEN o Finny SHALL somar a diferença entre os números ao mês da maior parcela anterior. IF o resultado é um mês fechado THEN a parcela SHALL ficar nele, fora da fatura em aberto e do painel.
   - Everest: 10/12 em janeiro de 2026 → 11/12 em fevereiro de 2026, sem pergunta
   - Inter: 10/12 em dezembro, previsão da 11/12 em dezembro, já fechado → 11/12 em janeiro de 2027
4. WHEN os criteria 1 a 3 não decidem e há `billPostDate` e um fechamento conhecido THEN o Finny SHALL usar a primeira fatura ainda não fechada cujo fechamento é posterior ao dia do lançamento. Depois do último fechamento conhecido, SHALL estimar os seguintes no mesmo dia de cada mês, ou no último dia quando o mês é mais curto.
   - último fechamento em 30/11, vencimento em 07/12 → lançada em 30/11 ou 03/12 entra em janeiro
   - lançada em 29/12 → janeiro; lançada em 30/12 → fevereiro
   - lançada em 29/11 e ausente da fatura de dezembro → janeiro, a primeira ainda aberta
   - último fechamento em 31/01 → o próximo estimado é 28/02
5. WHEN o banco informa depois um mês diferente do decidido THEN o Finny SHALL mover a mesma linha, com responsável, divisão e tipo.
6. IF nenhuma regra decide THEN o Finny SHALL manter a compra no painel **É desta fatura**, fora do total, como hoje. Isso acontece com a compra sem `billPostDate` ou sem fechamento conhecido, sem previsão utilizável e sem parcela anterior, ou com número de parcela repetido na compra.
7. IF a leitura das faturas ou das transações da conta vem incompleta THEN o Finny SHALL conservar os meses já salvos dessa conta e não decidir pelas regras dos criteria 2 a 4 nessa leitura.

### S2: Completar as parcelas que o banco ainda não enviou (P1)

O Santander aparece em janeiro com as parcelas que continuam.

**Acceptance Criteria**

8. WHEN uma compra parcelada tem parcela com mês conhecido THEN o Finny SHALL criar as que faltam depois dela, em meses não fechados, uma por mês até a última, já na leitura em que a compra chega. A calculada SHALL ter o cartão, o nome, a data da compra e o valor da anterior conhecida, contar em total, **Totais**, abas, busca e filtros e aceitar responsável, divisão, tipo e **Todas as parcelas** como qualquer outra, sem etiqueta nem aviso.
   - 9/12 em dezembro → 10/12 em janeiro, 11/12 em fevereiro e 12/12 em março
   - 1/10 em janeiro, ainda aberta → 2/10 a 10/10 de fevereiro a outubro, e **Todas as parcelas** alcança as dez
   - 4/10 e 6/10 enviadas, sem a 5/10 → cria a 5/10 entre elas
   - 12/12 em dezembro → nada
   - cartão sem nenhuma cobrança do banco em janeiro → aparece na lista com as calculadas
   - conferência com os dados reais de 22/12/2026: janeiro do Santander em R$ 3.205,56, contra R$ 3.205,30 no banco
9. IF a cobrança é um encargo, a compra tem estorno parcelado ou há número repetido THEN o Finny SHALL não criar parcela.
   - ITAUSHOP 1/4 e 2/4 com estornos → a 3/4 e a 4/4 não são criadas
   - anuidade 3/12 → nada é criado
10. The Finny SHALL reunir as parcelas por conta de crédito, final do cartão, dia da compra, total de parcelas e nome da loja, sem acento, sem diferença de maiúsculas e sem o número da parcela, mesmo grudado. IF um número se repete THEN SHALL separar as compras pelo horário. IF ainda se repete THEN SHALL tratá-las como não identificadas.
    - `JIM.COM* LUCAS RAF01/12` e `JIM.COM* LUCAS RAF02/12` do mesmo dia → a mesma compra
    - `EST PCJ ITAUSHOP -01/04` duas vezes no dia, às 15:30:55 e às 15:34:28 → duas compras
    - mesma compra com horas diferentes e números diferentes → uma compra
11. WHEN a parcela do banco chega para uma calculada, mesmo descartada ou confirmada, THEN o Finny SHALL usar a mesma linha, com o valor, a data e o mês do banco, e voltar a mostrá-la. O total SHALL contar a parcela uma vez.
    - calculada de R$ 111,36 e a do banco de R$ 111,38 → total com R$ 111,38
    - o banco antecipa a 11/12 e a 12/12 para janeiro → as duas saem de fevereiro e março e contam em janeiro
    - 12/12 descartada, e o banco a envia na fatura em aberto → conta no total
12. WHEN duas atualizações terminam ao mesmo tempo ou a mesma leitura se repete THEN o Finny SHALL manter uma linha por compra e número.
13. WHEN uma calculada é criada THEN ela SHALL herdar o responsável, a divisão e o tipo da parcela anterior. WHEN a parcela do banco assume a calculada THEN os três SHALL continuar. IF o valor é outro THEN a divisão SHALL conservar a proporção, e as duas partes SHALL somar o valor novo.
    - 9/12 de dezembro da Gabi → 10/12 a 12/12 nascem com a Gabi
    - R$ 100,00 divididos em R$ 60,00 e R$ 40,00, e o banco envia R$ 100,01 → R$ 60,01 e R$ 40,00
14. IF a leitura da conta vem incompleta THEN o Finny SHALL conservar as parcelas calculadas sem criar nem encerrar nenhuma.
15. WHEN passam 10 dias do vencimento estimado sem o banco enviar a fatura, ou a conexão deixa de fazer parte da configuração, THEN as calculadas daquele mês, ou de toda a conexão, SHALL deixar de contar e de manter o mês aberto. Elas voltam se a fatura ou a conexão voltar.
    - janeiro só com calculadas, vencimento em 07/01 → em 18/01 a **Geral** segue para o próximo mês em aberto
    - Santander reconectado com outra identificação → as calculadas da conexão antiga não somam com as da nova
    - janeiro com cobrança enviada pelo banco → continua aberto, como hoje

### S3: Conferir com o total do banco (P1)

Quando a fatura fecha, o total oficial confirma ou descarta o que o Finny calculou.

**Acceptance Criteria**

16. WHEN uma fatura fecha com leitura completa THEN o Finny SHALL comparar, em centavos, o total do banco com compras e encargos menos créditos, sem os pagamentos, nesta ordem: sem nenhuma calculada, com todas, com todas menos uma e com uma só. A primeira que bate de um único jeito SHALL decidir: as calculadas dentro da soma são confirmadas, e as de fora são descartadas com as seguintes das mesmas compras.
    - a Pluggy omite a 12/12 de R$ 13,90 e faltam R$ 13,90 → confirmada
    - duas omitidas e uma terceira cancelada → bate com todas menos uma, e só a cancelada sai
    - duas calculadas do mesmo valor, e falta uma → dois jeitos possíveis, nada é decidido
    - uma parcela do banco chega depois para a mesma compra → o cálculo recomeça a partir dela
17. IF nenhuma soma decide THEN o Finny SHALL conservar as calculadas fora da fatura em aberto e registrar no log o vencimento e a diferença, sem nome de loja nem dado de acesso. IF a mesma compra fica sem confirmação em duas faturas fechadas seguidas THEN SHALL descartar as seguintes.
18. WHEN a conta tem créditos lançados até o vencimento da fatura anterior THEN a conferência SHALL aceitar também a soma sem esses créditos.
    - Santander de 07/12/2026: R$ 4.428,87 do banco e R$ 4.428,87 sem os créditos lançados até 07/11 → bate

### Resultado da S1

Implementada em 22/12/2026, no commit `feat(finny): põe cada compra na fatura certa (Spec 07.3 S1)`. Conferida pelo usuário com a fatura real no mesmo dia, “Bateram, seguir S2”. O painel ficou vazio, e gravar a mesma leitura duas vezes não mudou o total.

- **Números repetidos.** A S1 reúne a compra pela mesma chave de **Todas as parcelas** e não usa a sequência quando um número se repete. O nome grudado no número e a separação pelo horário são do criterion 10, na S2.
- **Leitura incompleta.** Pelo criterion 7, uma compra que chega pela primeira vez em uma leitura incompleta fica fora do total até a próxima leitura completa. Antes, a previsão do banco já a colocava na fatura. O teste FAT-14 passou a ter uma leitura completa antes da incompleta.
- **Resposta e previsão.** A resposta da pessoa vale mais que a previsão que chega depois (criterion 2). O teste VEN-04, que dizia o contrário, passou a usar a fatura informada pelo banco.
- **Total ausente.** `TotalCentavos` aceita nulo, para uma fatura sem total em reais não virar R$ 0,00 na conferência da S3.
- **Dia do lançamento.** A documentação não deixa claro se `billPostDate` fica em `creditCardMetadata` ou na transação. O Finny lê dos dois lugares. Na leitura real, o dia chegou nos cinco bancos, mas não em todas as cobranças.

### Resultado da S2

Implementada em 22/12/2026, no commit `feat(finny): completa as parcelas que o banco não enviou (Spec 07.3 S2)`. Conferida pelo usuário com a fatura real no mesmo dia, “ja validei ta certo”. Depois da leitura, o banco tinha as mesmas 108 parcelas calculadas do ensaio.

- **Ensaio.** Uma cópia do banco real recebeu de novo as cobranças que já estavam salvas, sem consultar a Pluggy. O número de parcelas e o total de janeiro foram os que o criterion 8 espera, sem parcela nova nos outros bancos. Gravar a mesma leitura outra vez não mudou nada. A cópia foi apagada.
- **Horário.** Quando um número se repete, dois horários só provam duas compras se elas tiverem um número em comum. Sem isso, a parcela com um terceiro horário poderia ser de qualquer uma, e o cálculo somaria em dobro. O Finny trata essas compras como não identificadas (AD-064). O horário passou a ser salvo na leitura real, mas não chega em todas as cobranças. A separação de duas compras iguais ainda não foi verificada com dados reais.
- **Nome.** A calculada leva o próprio número no nome, como `10/12`, no formato que o banco usa.
- **Compra que deixa de permitir o cálculo.** Se chega um estorno parcelado ou uma compra que não dá para separar, as calculadas ficam suspensas com as edições e saem do total.
- **Mês vazio.** Se a parcela do banco muda de mês e deixa um vencimento sem nenhuma cobrança, esse vencimento sai da lista de abertos. Do contrário, a **Geral** pararia nele.
- **Vencimento estimado.** É o mesmo dia da última fatura da conta. Sem fatura conhecida, é o último dia do mês.
- **Divisão.** A parcela de menos de R$ 0,02 não comporta duas partes e volta inteira para o responsável.
- **Teste alterado.** VEN-04 usava a parcela 11/12, que agora continua com a 12/12. Passou a usar a última parcela. Os testes não leem mais as conexões do `.env` da máquina.

### Resultado da S3

Implementada em 22/12/2026, no commit `feat(finny): confere a fatura fechada com o total do banco (Spec 07.3 S3)`. Não criou migração. Em 22/12/2026, o usuário aprovou a spec e liberou o início da 07.4: "Eu aprovo. Pode começar a outra". O aceite não incluiu um relato da conferência da S3 com a fatura real.

- **Quando confere.** A cada leitura completa, o Finny confere as faturas fechadas que ainda têm calculada sem decisão, da mais antiga para a mais nova. Uma fatura sem calculadas não é conferida nem registrada no log, porque não há o que decidir. Mostrar a diferença dela é da Spec 08.
- **O que entra na soma.** As cobranças com o `billId` da fatura, os ajustes manuais do cartão e as calculadas já confirmadas. Uma cobrança sem `billId` só entra se o banco ainda a envia (AD-065). Se alguma cobrança da fatura pode ser cópia de outra, nada é decidido.
- **Recomeço.** As parcelas seguintes de meses abertos são decididas de novo a cada leitura. Por isso, voltam com as edições quando o banco envia outra parcela da compra.
- **Fatura sem total em reais.** Não confirma nem descarta. Conta como fatura sem confirmação no criterion 17.
- **Créditos do criterion 18.** Só saem da soma os créditos com o dia do lançamento informado pelo banco. Com a data da transação no lugar dele, faturas que batem deixariam de bater.
- **Confirmada depois do prazo.** O prazo do criterion 15 vale para a fatura que não chegou. A calculada confirmada continua na leitura depois dele.
- **Ensaio.** Em uma cópia do banco real, sem consultar a Pluggy, gravar as mesmas cobranças não mudou nada. Com o fechamento de janeiro simulado, o Finny confirmou as 27 calculadas, descartou só a cancelada ou não decidiu, conforme o total. Nas faturas já fechadas desde agosto de 2026, 222 parcelas reais foram escondidas, uma por vez: o total confirmou 215, deixou 7 sem decisão e não descartou nenhuma. A cópia foi apagada.
- **Revisão da Spec 07.3.** A falha ao listar as contas da conexão passa a contar como leitura incompleta. Uma cobrança com `billId` de fatura ainda desconhecida adia a criação de calculadas e a conferência pelo total até chegar a fatura. Ao retirar a última conexão, saem do total as calculadas e deixam de abrir a Geral os ciclos sustentados só por elas. As três correções têm testes de regressão com dados fictícios. [Achados](review.md)

## Out of scope

| Excluded | Why |
| --- | --- |
| Etiqueta, aviso ou botão para a parcela calculada | O usuário decidiu não expor a falha da Pluggy. |
| Mostrar a fatura fechada e a diferença | Spec 08. Esta spec só guarda os dados. |
| Completar parcela que já faltava em fatura fechada antes desta spec, como a Everest 12/12 de março de 2026 | Não muda a fatura em aberto. A Spec 08 decide, com o total que a door 1 guarda. |
| Calcular anuidade e outros encargos parcelados | A data muda a cada mês, e a cobrança pode parar. Entram quando o banco envia. |
| Recuperar compra à vista que a Pluggy não enviou | Não há dado de onde calcular. |
| Compra recriada ou cancelada pela Pluggy que fica salva em dobro | O usuário decidiu acompanhar no dia a dia. |
| Prever compra recorrente, como assinatura | A AD-045 continua valendo fora das parcelas. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Compra lançada perto do fechamento | Entra pelo fechamento estimado e se corrige quando o banco informa. | O usuário respondeu “OK” ao risco. | y |
| Previsão do Inter para a 12/12 | A previsão confiável vence a sequência, então a 11/12 e a 12/12 ficam em janeiro. | O usuário respondeu “OK”. | y |
| Revisão das parcelas calculadas | Herdar responsável, divisão e tipo da parcela anterior. | Sem isso, as 27 de janeiro entrariam todas como **Você**. | y |
| Prazos do criterion 15 e do 17 | 10 dias depois do vencimento e duas faturas sem confirmação. | Dão tempo para a Pluggy atrasar sem deixar o erro para sempre. | y |
| Divisão quando o valor do banco difere em centavos | Conservar a proporção, com o ajuste do centavo. | Desfazer a divisão por um centavo apagaria uma escolha da pessoa. | y |
| Créditos do Santander que abatem a fatura anterior | Aceitar só na conferência. Na fatura em aberto, o crédito continua descontando. | A regra foi vista em três faturas de um banco. Aplicá-la ao total em aberto pode errar nos outros. | y |

**Open questions:** none

## Answers

- Q1 · Mostrar ou não a parcela calculada: "Prevista não precisa. O banco pode lidar sem ficar expondo as falhas do pluggy. Não precisa criar nada só quero tornar resiliente o backend pra ele entregar info de qualidade" - criterion 8 / Out of scope / AD-059.
- Q2 · O painel de compras sem vencimento: "A ideia é não ter mais esse painel, salvo caso muito especifico" - criterion 6 / AD-060.
- Q3 · Decidir só com dados: "n vai ter IA na aplicação, ou seja, ela é "burra". Então assunção sua vai quebrar a aplicação." - criteria 1, 2, 3, 4, 6.
- Q4 · Usar a data de fechamento da Pluggy: "Sim, adotar" - criterion 4 / AD-060.
- Q5 · Projetar as parcelas: "Ao receber uma compra parcelada, não daria pra gente já projetar esses caras em alguma tabela [...] E assim que tiver algum BO da pluggy, a gente mantém o nosso [...] A não ser que haja uma antecipação" - criteria 8, 11, 16 / AD-059.
- Q6 · Compra em dobro por ID recriado: "Sobre o risco a testar, podemos ir vendo no dia-a-dia." - Out of scope.
- Q7 · Compra perto do fechamento e previsão do Inter: "3 - OK 4 - OK" - criteria 2, 4 / Assumptions.
- Q8 · A divisão conserva a proporção quando o valor do banco difere em centavos: "Aceito as quatro" - criterion 13 / Assumptions.
- Q9 · Cashback do Santander continua descontando da fatura em aberto: "Aceito as quatro" - criterion 18 / Assumptions.
- Q10 · A calculada herda responsável, divisão e tipo da anterior: "Aceito as quatro" - criterion 13 / Assumptions.
- Q11 · Prazos de 10 dias depois do vencimento e de duas faturas sem confirmação: "Aceito as quatro" - criteria 15, 17 / Assumptions.

## Differences from the source

None - nenhuma tela muda

## Sources

- Consultas de leitura à Pluggy em 22/12/2026, pelas cinco conexões do usuário - binding - números de **External behavior**.
- [Parcelas](https://docs.pluggy.ai/en/docs/products/credit-card-installments), [ciclo da fatura](https://docs.pluggy.ai/en/docs/products/credit-card-statement-cycle), [faturas](https://docs.pluggy.ai/en/reference/bill/bills-list) e [transações](https://v2.docs.pluggy.ai/en/reference/transaction/transactions-retrieve) na documentação da Pluggy - binding - significado dos campos.
- [Confirmar compras sem vencimento](../confirmar-sem-vencimento/plan.md) - binding - painel que esta spec reduz.
