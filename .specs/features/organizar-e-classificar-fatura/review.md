# Revisão da Spec 07.1

**Resultado** · A revisão independente leu o código da S1b e da S2 e conferiu os critérios 1 a 24, sem executar testes. Nenhum defeito grave. Os cinco achados, todos na interface, foram corrigidos e cada correção foi verificada antes do fechamento.

## Achados corrigidos

| Critério | Achado | Correção |
| --- | --- | --- |
| TIPO-08 | O foco se perdia ao usar os botões do aviso de tipo. | O foco vai para a compra ou, se ela não está na lista, para a categoria ativa. |
| ORG-13 | Repetir uma busca trazia de volta um banco fechado na vez anterior. | Cada filtro começa do zero. |
| ORG-15 | Um estorno a confirmar na outra parte do cartão aberto não era apontado. | O botão da parte recebe o mesmo sinal do cartão. |
| ORG-12 | Abrir outro banco recolhia a lista completa do primeiro. | A lista só recolhe ao trocar de cartão ou de parte. |
| TIPO-08, TIPO-09 | Um conflito seguido de falha na releitura deixava dados antigos sem saída. | O aviso oferece **Recarregar lista**. |

## Conferido sem achados

- Os totais de banco, cartão e parte fecham com o subtotal da revisão, e cada linha está em uma só parte.
- A troca de tipo alimenta a lista, **Totais**, a faixa pessoal e a categoria da divisão pela mesma regra.
- A versão é comparada na mesma transação da gravação, e o tipo tem versão própria.
- A migração só acrescenta a tabela, e a importação não apaga cobranças com tipo gravado.

## Defeitos achados pelos testes

- **Mostrar lançamento** não abria o banco fechado da compra.
- No celular, o aviso de gravação cobria a última linha da lista.

## Ajuste do layout (AD-033)

A revisão independente do ajuste foi interrompida pelo limite de uso. A revisão foi concluída por quem retomou a entrega, com a leitura do código, os critérios 9 e 19 a 24 e a comparação da tela com as capturas em 1280 e 375 px. Nenhum defeito encontrado. O menu **Compras** / **Parcelas**, citado nos achados ORG-12 e ORG-15 acima, saiu da tela.

## Falta conferir

A fatura real e um celular.
