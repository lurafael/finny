# Produto

[Índice do Finny](../README.md)

## Geral

A tela inicial abre na fatura em aberto. O topo apresenta o vencimento, a situação da leitura e **Totais**, que soma quanto cabe a cada responsável. Abaixo de **Totais** fica a lista completa de lançamentos agrupados por cartão, com busca, filtro por tipo e ações de revisão. **Parcelados e recorrentes** e **Compras do mês** ficam acima dos cartões. A posição final dos controles será validada com o novo quadro.

O Finny calcula os totais sobre os lançamentos do vencimento e as edições salvas no banco. A Pluggy abastece essa base com cobranças, estornos e dados de fatura. Uma leitura parcial sinaliza a cobertura e preserva as informações já salvas.

## Fatura por responsável

As visões **Você**, **Gabi** e **Mãe**, por exemplo, reutilizam a área de totais e lançamentos com os cartões vinculados à pessoa na fatura em aberto. O responsável do cartão determina quais cartões aparecem nesse recorte. A atribuição de cada lançamento determina quem recebe seu valor nos totais.

## Atribuição e divisão

- Uma compra começa atribuída a **Você**, inclusive em um cartão novo. O selo **Sem responsável** aparece no cabeçalho do cartão até o vínculo ser configurado.
- Uma compra de R$ 100 pode ser dividida em R$ 60 para Você e R$ 40 para Gabi. **Totais** recebe esses valores, e a fatura contabiliza a compra uma vez por R$ 100.
- Desfazer a divisão devolve o valor inteiro ao responsável anterior. Cada divisão vale para a ocorrência editada, inclusive se a compra for parcelada ou recorrente.
- Uma nova leitura da mesma cobrança com o mesmo valor preserva a edição local. O tratamento de uma mudança bancária no valor de uma compra já dividida será especificado quando houver um caso concreto.

## Configurações e compartilhamento

A proposta usa os quadros de cartões do canvas como base para **Configurações**. Ali o administrador vincula um responsável ao cartão. Na etapa compartilhada, é também onde ele define quem pode acessá-lo.

No acesso compartilhado, a permissão é por cartão. Uma pessoa com permissão de edição pode revisar e ajustar os lançamentos dos cartões liberados para ela. Uma pessoa com permissão de leitura pode consultar os cartões liberados nesse modo. O responsável financeiro pode existir antes de receber uma conta de acesso. A forma de convite e as ações disponíveis para edição delegada serão decididas na spec de compartilhamento.
