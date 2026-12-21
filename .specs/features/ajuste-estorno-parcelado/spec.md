# Ajustar um estorno parcelado que o banco não enviou

**Approved**: 2026-12-21 - user: "Pode fazer a documentação e toda a lógica."

Spec de correção da [Spec 01](../importar-fatura-aberta/spec.md).

## Problem Statement

O Itaú antecipou as parcelas restantes de um estorno e mostrou quatro créditos no mesmo vencimento. A Pluggy retornou três, e o total da Geral ficou acima do valor do banco. A pessoa precisa conferir o crédito que falta e incluí-lo sem risco de descontar duas vezes.

## Goals

- [ ] Sugerir o crédito que falta, confirmar pela Geral e ver o total corrigido.
- [ ] Trocar o ajuste pelo crédito do banco quando ele chegar e permitir desfazer uma confirmação errada.

## Out of Scope

| Feature | Reason |
| --- | --- |
| Lançamento manual livre | O ajuste nasce só de uma sugestão calculada pelo servidor. |
| Sugerir mais de um crédito ausente | Com duas ou mais lacunas, a sequência não basta como evidência. |
| Tela de histórico | O registro fica no banco de dados. Uma tela pode vir depois, se fizer falta. |
| Conferência da fatura fechada | Pertence à entrega 08. |

## Must never

| # | Must never | Criterion |
| --- | --- | --- |
| N1 | Um crédito sugerido mudar o total sem confirmação. | EST-03 |
| N2 | O mesmo crédito descontar duas vezes, por confirmação repetida ou pela chegada do crédito do banco. | EST-05, EST-07, EST-08 |
| N3 | Um ajuste confirmado sumir da tela ou do registro sem explicação. | EST-07, EST-08, EST-09 |
| N4 | Um ajuste passar para outro vencimento. | EST-10 |

## External behavior

| Behavior relied on | Verified by | Evidence |
| --- | --- | --- |
| A Pluggy pode omitir do vencimento um crédito que o banco mostra. | production | Consulta relatada pelo usuário em 2026-12-21: quatro créditos no Itaú, três na Pluggy e os mesmos três no piloto. |
| A compra parcelada traz data original, número e total de parcelas. Sem esses campos, não há agrupamento nem sugestão. | test | `PluggyOrigemTests` e `AgruparParcelasEEstornos` cobrem presença e ausência da data. |

O crédito omitido pode nunca chegar. Nenhum critério depende da chegada.

## Assumptions & Open Questions

**Open questions:** none.

Decisões tomadas na Q2:

- **Evidência.** A sequência incompleta basta para sugerir, porque a pessoa confere no banco antes de o valor contar.
- **Desfazer.** Existe enquanto o ajuste estiver ativo ou em conferência.
- **Histórico.** O registro é preservado com seu desfecho, sem tela própria.
- **Caso ambíguo.** A linha continua visível, fora do total e com explicação.
- **Fechamento.** O ajuste fica no vencimento em que foi confirmado.

## Answers

- Q1 Regra de agrupamento, sugestão, confirmação e substituição. "Regra implementada" — EST-01, EST-02, EST-03, EST-04, EST-05, EST-07, EST-08.
- Q2 Evidência, desfazer, histórico, caso ambíguo e fechamento. "Pontos para o TLC decidir" — EST-02, EST-06, EST-07, EST-08, EST-09, EST-10.
- Q3 Apresentação. "a badge de estorno quero q fique verdinha, além do manual ser na coluna do lançamenmto e nao em responsavel" — EST-11.
- Q4 Linha da sugestão. "Gostaria q ficasse tracejado sabe, algo nesse sentido pra evidenciar que nao é uma transação ainda" — EST-03.
- Q5 Compra agrupada. "ou ele ja vir aberto direto quando tiver pendencia, acho qprefiro essa" — EST-12.

## User Stories

### P1 · Conferir e confirmar o crédito que falta

Como responsável pela fatura, quero confirmar um crédito que vi no banco para o total da Geral bater.

1. **EST-01** The Finny SHALL agrupar débitos e estornos do mesmo cartão e vencimento quando coincidem descrição normalizada, data original da compra, total de parcelas e valor absoluto da parcela. IF houver duas linhas do mesmo tipo com o mesmo número de parcela THEN o Finny SHALL manter as linhas separadas e sem sugestão.
2. **EST-02** WHEN falta exatamente um crédito na sequência, um débito tem estorno com o mesmo número de parcela e o grupo não tem ajuste manual THEN o Finny SHALL sugerir o crédito ausente. Em qualquer outro caso, a sugestão não aparece.
3. **EST-03** WHILE a sugestão não foi confirmada o Finny SHALL mantê-la fora do total e da contagem de lançamentos e a Geral SHALL mostrá-la com contorno tracejado e o texto **O banco ainda não enviou este crédito. Se ele já aparece na sua fatura, confirme para descontar do total.**
4. **EST-04** WHEN a pessoa confirma a sugestão THEN o Finny SHALL recalculá-la no servidor, persistir o crédito como **Manual** e incluí-lo no total e na contagem. IF a sugestão não existir mais THEN o Finny SHALL recusar com conflito, sem gravar, e a Geral SHALL pedir para recarregar.
5. **EST-05** WHEN a mesma confirmação chega de novo, em sequência ou ao mesmo tempo, THEN o Finny SHALL responder com sucesso e manter um único ajuste.
6. **EST-06** WHEN a pessoa aciona **Desfazer** em um ajuste THEN o Finny SHALL retirá-lo do total, registrar o desfecho **desfeito** e voltar a sugeri-lo se EST-02 ainda valer. Uma nova confirmação reativa o mesmo ajuste.

**Independent Test** — Com três de quatro créditos de R$ 10,00 e total de R$ 50,00, confirmar e ver R$ 40,00, desfazer e voltar a R$ 50,00.

### P1 · Receber o crédito do banco depois do ajuste

Como responsável pela fatura, quero que o crédito real assuma o lugar do ajuste sem descontar duas vezes.

1. **EST-07** WHEN a atualização recebe um único crédito com a mesma compra, cartão, vencimento, parcela e valor THEN o Finny SHALL contar só o crédito do banco, tirar o ajuste da lista e preservar seu registro com o desfecho **substituído** e a referência ao crédito.
2. **EST-08** IF houver mais de um crédito correspondente THEN o Finny SHALL tirar o ajuste do total e a Geral SHALL manter a linha com o texto **Em conferência. O banco enviou mais de um crédito igual, por isso este ajuste está fora do total.** e a ação **Desfazer**.
3. **EST-09** WHEN uma atualização não traz o crédito ou falha THEN o Finny SHALL manter o ajuste e seu valor no total.
4. **EST-10** WHEN o vencimento fecha com um ajuste ativo ou em conferência THEN o Finny SHALL manter o ajuste naquele vencimento, fora do total da próxima fatura em aberto. Um crédito recebido em outro vencimento não o substitui.

**Independent Test** — Confirmar o ajuste e atualizar três vezes: sem crédito, com um crédito e com dois. Conferir total, linha e registro em cada caso.

### P1 · Reconhecer estornos e ajustes na lista

1. **EST-11** The Geral SHALL mostrar o tipo **Estorno** em etiqueta verde, com ou sem parcela, e a marca **Manual** na coluna **Lançamento**, junto da descrição. A coluna **Responsável** mostra só o responsável. Em tela estreita, descrição, marca e ações SHALL caber sem rolagem horizontal.
2. **EST-12** The Geral SHALL reunir cada grupo de EST-01 em uma linha com o nome da compra, a quantidade de parcelas e estornos e o resultado das linhas que entram no total. WHILE houver sugestão o grupo SHALL aparecer aberto. Sem sugestão, começa fechado. A pessoa pode abrir e fechar o grupo.

**Independent Test** — Abrir a Geral em 1.040 px e 375 px com estorno importado, sugestão, ajuste ativo e ajuste em conferência.

## Differences from the source

Nenhuma. Os quadros 3i e 3j do canvas foram feitos junto com esta spec.

## Sources

- [Spec 01](../importar-fatura-aberta/spec.md) · [Canvas, Geral e vencimentos](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-g)
- Protótipo: [regra](../../../api/src/Finny.Application/EstornosParcelados.cs) · [persistência](../../../api/src/Finny.Infrastructure/LeiturasFatura.cs) · [Geral](../../../web/src/features/geral/Geral.tsx)
