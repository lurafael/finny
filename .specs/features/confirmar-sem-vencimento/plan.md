# Confirmar compras sem vencimento

[Índice do Finny](../../../README.md) · [Estado do projeto](../../STATE.md#handoff) · [Entrega](../../../docs/entregas.md#confirmar-compras-sem-vencimento)

**Spec 07.1.1.** Entra depois da 07.1 e antes da 07.2.

## Problema

O banco pode enviar uma compra sem dizer em qual fatura ela entra. O Finny a deixava fora do total e mostrava a leitura como parcial, sem saída para a pessoa. A data não resolve: uma parcela traz a data da compra original, de meses antes.

## Jornada

1. A Geral mostra, entre **Totais** e a lista, as compras sem vencimento, com data, cartão, parcela e valor.
2. **É desta fatura** soma a compra e a leva para a lista. **É de outra** a mantém fora do total.
3. **Desfazer** volta à pergunta, na linha da lista ou no próprio painel.

## Critérios

| ID | Critério | Onde é provado |
| --- | --- | --- |
| VEN-01 | A compra sem vencimento fica fora do total e aparece para confirmar. | Servidor |
| VEN-02 | Confirmar soma a compra uma vez e completa a fatura, inclusive depois de nova leitura. Confirmada, ela aceita responsável. Desfazer volta atrás. | Servidor |
| VEN-03 | **É de outra** retira o aviso só neste vencimento. No próximo, a pergunta volta. | Servidor |
| VEN-04 | O vencimento informado pelo banco prevalece sobre a resposta, sem duplicar. | Servidor |
| VEN-05 | A confirmação abre na lista o cartão que não tinha fatura em aberto, e ele aceita vínculo. | Servidor |
| VEN-06 | A resposta é recusada para outro vencimento, compra desconhecida ou compra que já tem vencimento. | Servidor |
| VEN-07 | Estorno e compra sem cartão identificado continuam só no aviso de leitura parcial. | Servidor |
| VEN-08 | Responder e desfazer mantêm o foco na tela. O aviso de leitura parcial não aparece quando só faltam respostas. | Interface |
| VEN-09 | A compra confirmada pode sair da fatura pela lista. | Interface |
| VEN-10 | A falha ao salvar é avisada na linha, e a tela não rola de lado em 375 px. | Interface |

## Decisões

- A resposta fica gravada na compra, com o mês perguntado. O mês do banco não é alterado (AD-044).
- O cartão sem ciclo aberto aparece só na consulta. Nenhum ciclo que o banco não informou é gravado.
- Estorno fica de fora para não descontar em dobro com o [ajuste manual](../ajuste-estorno-parcelado/spec.md).

## Limites conhecidos

- Se todas as compras da fatura estiverem sem vencimento, o total continua indisponível até a primeira confirmação.

## Interface

[Quadro 3k](../../../design/finny-canvas/project/Finny-3k-Sem-Vencimento.dc.html)
