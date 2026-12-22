# Spec 03 · Atribuir uma compra

**Status** — Aprovada para implementação.

**Approved**: 2026-12-21 - user: "Segue a TLC mais adequada para implementar a spec 3. [...] Pode iniciar."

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

| # | Must never | Critério |
| --- | --- | --- |
| N1 | A atribuição muda o total da fatura ou duplica a ocorrência. | ATR-02 |
| N2 | Uma atualização da Pluggy apaga a atribuição de uma compra reconhecida como a mesma ocorrência. | ATR-03 |
| N3 | Uma requisição fora da sessão ADM, do escopo da conta ou das proteções de escrita grava uma atribuição. | ATR-04, ATR-05, ATR-20, ATR-21 |
| N4 | Uma aba desatualizada sobrescreve silenciosamente uma atribuição mais recente. | ATR-06 |
| N5 | Uma falha de gravação deixa a atribuição pela metade. | ATR-07 |

## External behavior

None - a atribuição opera sobre lançamentos já importados. A verificação de reimportação usa o transporte Pluggy fictício da Spec 01 para exercitar a conciliação local.

## Assumptions & Open Questions

**Open questions:** none.

O autor fechou Q1 a Q5 para entregar um plano completo. O aceite da spec registra a aprovação dessas decisões.

## Answers

- Q1–Q5 · Responsáveis, compras elegíveis, estornos, menu e proteções. "é vc quem faz, pedi pra fazer toda a doc, um agente mais barato ira so implementar" — delegação de preparo e decisões propostas em ATR-01..21 e no [contexto](context.md).

## User Stories

### P1 · Atribuir uma compra inteira

Como ADM, quero atribuir uma compra da fatura em aberto a outro responsável para conferir a distribuição do valor em **Totais**.

1. **ATR-01** WHEN a ADM salva a atribuição de uma compra de R$ 100,00 de **Você** para outra pessoa THEN o Finny SHALL mostrar essa pessoa na linha e transferir R$ 100,00 entre os dois responsáveis em **Totais**.
2. **ATR-02** WHEN uma atribuição é salva THEN o Finny SHALL manter a mesma ocorrência no mesmo cartão e contabilizar seu valor uma única vez. Para o mesmo conjunto de ocorrências bancárias, a edição mantém o total da fatura. A consulta pode refletir uma importação confirmada em paralelo.
3. **ATR-03** WHEN a conciliação reconhece a mesma ocorrência em outra importação THEN o Finny SHALL manter o responsável salvo para ela após atualizar os dados do banco e recarregar a Geral.
4. **ATR-04** IF uma requisição passa pela verificação de origem e chega sem sessão ADM válida THEN a API SHALL responder HTTP 401 e manter a atribuição persistida.
5. **ATR-05** IF o lançamento ou responsável informado pertence a outra conta ou inexiste THEN a API SHALL responder HTTP 404 sem mudar dados.
6. **ATR-06** IF a atribuição usa uma versão anterior da edição do responsável THEN a API SHALL responder HTTP 409 sem sobrescrever a edição. A Geral deverá recarregar a fatura e avisar a ADM para revisar a compra antes de tentar de novo.
7. **ATR-07** IF a gravação falha antes de confirmar THEN o Finny SHALL manter a última atribuição persistida, desfazer qualquer cadastro feito naquela gravação e exibir a falha na linha. Se o resultado do envio ficar indeterminado, a Geral deverá consultar o estado confirmado antes de mostrar a atribuição.
8. **ATR-08** WHILE uma compra da fatura em aberto permanece sem atribuição própria THEN o Finny SHALL exibir **Você** como responsável e contabilizar seu valor nesse responsável.
9. **ATR-09** WHEN a ADM abre **Responsável** em uma compra elegível THEN a Geral SHALL mostrar **Você**, os responsáveis já cadastrados na conta com a escolha atual identificada e a ação **Adicionar responsável**.
10. **ATR-10** WHEN a ADM escolhe um responsável diferente no menu THEN a Geral SHALL salvar a escolha sem confirmação adicional. Escolher **Você** em uma compra atribuída devolve seu valor a **Você**. Escolher o responsável atual apenas fecha o menu.
11. **ATR-11** WHEN a ADM confirma **Adicionar responsável** com um nome novo válido THEN o Finny SHALL cadastrar o responsável e atribuir a compra na mesma gravação, disponibilizando o nome nas próximas aberturas do menu.
12. **ATR-12** IF o nome está em branco, contém caracteres de controle, ultrapassa 60 unidades UTF-16 após normalizar e aparar as pontas ou equivale a **Você** THEN o Finny SHALL informar o erro no campo e preservar os dados. A API responde HTTP 400.
13. **ATR-13** WHEN a ADM envia um nome que gera a mesma chave de um responsável da conta após NFC, trim e maiúsculas invariantes THEN o Finny SHALL reutilizar o responsável existente, inclusive em gravações concorrentes em compras diferentes.
14. **ATR-14** WHEN a ADM atribui uma compra recorrente ou uma parcela elegível THEN o Finny SHALL alterar somente a ocorrência selecionada, mantendo as atribuições das demais ocorrências.
15. **ATR-15** IF a ADM tenta atribuir encargo, pagamento, estorno, sugestão atual, item pendente, compra sem valor positivo ou compra fora da fatura em aberto THEN o Finny SHALL manter a linha sem ação de atribuição e recusar a alteração direta de um ID conhecido da conta com HTTP 409. Em grupo parcelado, a ação fica na linha da parcela elegível, dentro do grupo.
16. **ATR-16** WHEN a consulta encontra exatamente uma compra e um crédito contabilizado com a mesma chave de agrupamento da Spec 01.1 e o mesmo número de parcela THEN o Finny SHALL incluir o crédito em **Totais** no responsável dessa parcela. A troca do ajuste manual pelo crédito bancário conserva essa distribuição quando o vínculo continua único.
17. **ATR-17** WHILE um estorno contabilizado está avulso ou seu vínculo não é único THEN o Finny SHALL contabilizar o crédito em **Você**. Sugestões e ajustes fora do total permanecem fora de **Totais**.
18. **ATR-18** WHILE a gravação daquela compra está em andamento THEN a Geral SHALL anunciar **Salvando…** só ao leitor de tela, sem carregamento visível na linha, bloquear reenvio pela linha e exibir o último estado confirmado. Ao cancelar o menu ou cadastro antes do envio, a Geral fecha a interação sem alterar dados e devolve o foco ao controle da linha.
19. **ATR-19** The Geral SHALL mostrar em **Totais** uma linha por responsável, com o valor de cada categoria exibida e o subtotal da pessoa, além da linha totalizadora da fatura. Com valor conhecido, a soma das linhas dos responsáveis coincide com a linha totalizadora em cada coluna.
20. **ATR-20** IF uma requisição de alteração apresenta uma origem diferente da própria aplicação THEN a API SHALL responder HTTP 403 sem alterar dados.
21. **ATR-21** IF a requisição passa pela verificação de origem e pela sessão ADM, e o token antifalsificação está ausente ou é inválido THEN a API SHALL responder HTTP 400 sem alterar dados.

**Independent Test** — Abrir uma fatura fictícia com R$ 150,00 em compras de **Você**, atribuir uma compra de R$ 100,00 a outro responsável e confirmar R$ 50,00 e R$ 100,00 em **Totais**. Recarregar a Geral e atualizar os dados com a mesma ocorrência no transporte simulado. A linha e os subtotais mantêm a atribuição.

## Sources

- [Sequência de entregas](../../../docs/entregas.md) · Jornada da Spec 03.
- [Produto](../../../docs/produto.md) · Distinção entre o responsável da compra e o vínculo do cartão.
- [Modelo de dados](../../../docs/dados.md#vínculos-e-edições-das-próximas-entregas) · Identidade interna do lançamento e escopo do responsável.
- [Arquitetura](../../../docs/arquitetura.md#persistência-erros-e-concorrência) · Concorrência, persistência e resposta a falhas.
- [Guia de telas](../../../docs/guia-de-telas.md) · [Menu de responsável](../../../design/finny-canvas/project/Finny-2f-Menu-Pessoa.dc.html) e [Geral](../../../design/finny-canvas/project/Finny-3-Geral.dc.html) para a proposta de quadro da Spec 03.
