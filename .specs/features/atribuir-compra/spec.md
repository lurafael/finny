# Spec 03 · Atribuir uma compra

**Status** — Rascunho de trabalho para discussão. Os critérios abaixo registram a base conhecida e as proteções propostas. As respostas às perguntas fecham o recorte antes da aprovação.

## Problem Statement

A Geral apresenta as compras como **Você**. A ADM precisa atribuir uma compra inteira a outro responsável financeiro e conferir quanto cabe a cada pessoa na fatura em aberto.

## Goals

- Atribuir uma compra na Geral e verificar o responsável salvo na linha e em **Totais**.
- Preservar o valor da fatura e o vínculo entre a compra e o cartão durante a atribuição.

## Out of Scope

| Entrega | Onde está prevista |
| --- | --- |
| Busca e filtros | Spec 04 |
| Dividir o valor de um lançamento | Spec 05 |
| Aplicar uma edição a todas as parcelas | Spec 06 |
| Configurar o responsável do cartão e abrir a visão por pessoa | Spec 07 |
| Editar no histórico | A Spec 03 trata da fatura em aberto. A Spec 08 prevê a conferência de faturas fechadas. |
| Conceder acesso ou delegar revisão | Specs 09 e 10 |
| Seleção e atribuição em lote | Jornada separada da atribuição individual |

## Must never

| # | Proteção proposta para confirmação em Q5 | Critério |
| --- | --- | --- |
| N1 | A atribuição muda o total da fatura ou duplica a ocorrência. | ATR-02 |
| N2 | Uma atualização da Pluggy apaga a atribuição de uma compra reconhecida como a mesma ocorrência. | ATR-03 |
| N3 | Uma requisição fora da sessão ADM ou que cruza o escopo da conta grava uma atribuição. | ATR-04, ATR-05 |
| N4 | Uma aba desatualizada sobrescreve silenciosamente uma atribuição mais recente. | ATR-06 |
| N5 | Uma falha de gravação deixa a atribuição pela metade. | ATR-07 |

## External behavior

None - a atribuição opera sobre lançamentos já importados. A verificação de reimportação usa o transporte Pluggy fictício da Spec 01 para exercitar a conciliação local.

## Assumptions & Open Questions

| Decisão | Recomendação para avaliação | Justificativa | Confirmed? |
| --- | --- | --- | --- |
| Q1 · Origem dos responsáveis | Começar com **Você** e permitir cadastrar pelo nome no menu. | Permite usar a jornada desde a primeira compra. O quadro mostra nomes de exemplo. | n |
| Q2 · Compras elegíveis | Atribuir uma compra comum, a ocorrência de uma recorrente ou a parcela exibida. | Mantém o alcance em uma ocorrência. O tratamento da série está na Spec 06. | n |
| Q3 · Estornos | Fazer o crédito comprovadamente vinculado acompanhar o responsável da compra, inclusive na troca do ajuste manual pelo crédito do banco. Manter a regra atual para estornos avulsos. | A pessoa vê em **Totais** o custo líquido da compra que assumiu. | n |
| Q4 · Menu e confirmação | Usar a coluna **Responsável**, gravar ao selecionar e permitir voltar a **Você**. As ações de divisão entram na Spec 05. | Segue a referência de menu e mantém a edição individual na linha. | n |
| Q5 · Proteções de aceite | Confirmar N1 a N4 e registrar outros resultados que precisam ser impedidos. N5 segue a regra de gravação atômica da arquitetura. | Define o que os testes de manutenção da fatura, persistência e autorização precisam provar. | n |

**Open questions:** Q1, Q2, Q3, Q4 e Q5 aguardam resposta.

## Answers

Nenhuma resposta registrada.

## User Stories

### P1 · Atribuir uma compra inteira

Como ADM, quero atribuir uma compra da fatura em aberto a outro responsável para conferir a distribuição do valor em **Totais**.

1. **ATR-01** WHEN a ADM salva a atribuição de uma compra de R$ 100,00 de **Você** para outra pessoa THEN o Finny SHALL mostrar essa pessoa na linha e transferir R$ 100,00 entre os dois responsáveis em **Totais**.
2. **ATR-02** WHEN uma atribuição é salva THEN o Finny SHALL manter a mesma ocorrência no mesmo cartão da fatura em aberto, com seu valor contabilizado uma única vez e o total da fatura igual ao anterior à edição.
3. **ATR-03** WHEN a conciliação reconhece a mesma ocorrência em outra importação THEN o Finny SHALL manter o responsável salvo para ela após atualizar os dados do banco e recarregar a Geral.
4. **ATR-04** IF uma requisição de atribuição chega sem sessão ADM válida THEN a API SHALL responder HTTP 401 e manter a atribuição persistida.
5. **ATR-05** IF o lançamento ou responsável informado está fora da conta em uso THEN a aplicação SHALL recusar a atribuição sem alterar o estado de nenhuma conta.
6. **ATR-06** IF a atribuição usa uma versão anterior do lançamento THEN a API SHALL responder HTTP 409 e preservar a edição mais recente.
7. **ATR-07** IF a gravação da atribuição falha THEN o Finny SHALL manter a última atribuição persistida e informar à ADM que a alteração não foi salva.
8. **ATR-08** WHILE uma compra da fatura em aberto permanece sem atribuição própria THEN o Finny SHALL exibir **Você** como responsável e contabilizar seu valor nesse responsável.

**Independent Test** — Abrir uma fatura fictícia com R$ 150,00 em compras de **Você**, atribuir uma compra de R$ 100,00 a outro responsável e confirmar R$ 50,00 e R$ 100,00 em **Totais**. Recarregar a Geral e atualizar os dados com a mesma ocorrência no transporte simulado. A linha e os subtotais mantêm a atribuição.

## Sources

- [Sequência de entregas](../../../docs/entregas.md) · Jornada da Spec 03.
- [Produto](../../../docs/produto.md) · Distinção entre o responsável da compra e o vínculo do cartão.
- [Modelo de dados](../../../docs/dados.md#vínculos-e-edições-das-próximas-entregas) · Identidade interna do lançamento e escopo do responsável.
- [Arquitetura](../../../docs/arquitetura.md#persistência-erros-e-concorrência) · Concorrência, persistência e resposta a falhas.
- [Guia de telas](../../../docs/guia-de-telas.md) · [Menu de responsável](../../../design/finny-canvas/project/Finny-2f-Menu-Pessoa.dc.html) e [Geral](../../../design/finny-canvas/project/Finny-3-Geral.dc.html) para a proposta de quadro da Spec 03.
