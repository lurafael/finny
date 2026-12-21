# Dados

[Índice do Finny](../README.md)

## O que o Finny guarda

A importação registra a conexão de origem, a identidade das cobranças, os cartões, os ciclos de fatura e a situação da leitura. A edição de um lançamento guarda a atribuição financeira ou as partes da divisão. Configurações guarda os vínculos dos cartões e, na entrega de compartilhamento, as permissões por usuário.

## Como os dados se combinam

| Operação | Regra |
| --- | --- |
| Importar ou atualizar uma cobrança | Identificar a ocorrência pela referência bancária no escopo da conexão. A confirmação pode mudar o ciclo preservando a identidade do lançamento. |
| Reimportar a mesma cobrança com o mesmo valor | Atualizar os dados bancários e conservar a atribuição salva. |
| Calcular o valor da fatura | Somar cada lançamento do recorte uma vez. A cobertura da leitura indica quando o valor é parcial ou indisponível. |
| Calcular os totais por responsável | Usar a atribuição salva dos lançamentos no mesmo recorte de vencimento e cartões. Em uma compra de R$ 100 dividida em R$ 60 e R$ 40, as partes contribuem para as respectivas linhas de **Totais**. |
| Consultar um cartão compartilhado | Aplicar as permissões do usuário ao conjunto de cartões antes de devolver lançamentos e totais. |

Guardar valores monetários em centavos inteiros. O esquema e as migrações serão definidos nas specs que introduzirem a persistência. O [piloto](../../piloto-pluggy) é a referência de comportamento da integração. Exemplos, testes e evidências usam dados fictícios ou mascarados.
