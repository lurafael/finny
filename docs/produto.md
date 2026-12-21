# Produto

[Índice do Finny](../README.md)

## Geral

A tela inicial abre na fatura em aberto. O topo apresenta o vencimento, a situação da leitura e **Totais**, que soma quanto cabe a cada responsável. Abaixo de **Totais** fica a lista completa de lançamentos agrupados por cartão, com busca, filtro por tipo e ações de revisão. **Parcelados e recorrentes** e **Compras do mês** ficam acima dos cartões. A posição final dos controles será validada com o novo quadro.

O Finny calcula os totais sobre os lançamentos do vencimento e as edições salvas no banco. A Pluggy abastece essa base com cobranças, estornos e dados de fatura. Uma leitura parcial sinaliza a cobertura e preserva as informações já salvas.

## Fatura por responsável

Cada responsável precisa poder conferir duas coisas no mesmo vencimento. A [Spec 07](entregas.md#sequência-de-specs) entrega essa consulta para a conta ADM.

Na Geral, as abas por responsável são geradas automaticamente. Cada responsável aparece uma vez se tiver um cartão vinculado ou pelo menos um lançamento ou parte de uma divisão atribuído a ele no vencimento exibido.

- **Cartões vinculados.** O vínculo em **Configurações** determina quais cartões aparecem e quais faturas a pessoa pode conferir nesse recorte.
- **Valor a pagar.** A coluna **Responsável** determina o valor atribuído à pessoa, inclusive em cartão vinculado a outra pessoa. A lista mostra descrição, data, cartão de origem com final mascarado, responsável do cartão quando conhecido e valor atribuído. A soma das partes da pessoa nos cartões deve bater com a linha dela em **Totais** na Geral para o mesmo vencimento e a mesma cobertura.

Por exemplo, se uma compra de R$ 100 no cartão do Rafael foi dividida e R$ 40 ficaram com a Gabi, o recorte do valor a pagar da Gabi mostra R$ 40 e identifica o cartão de origem. Se houver gastos **Fora do cartão**, o subtotal deles é exibido à parte do subtotal das faturas.

## Atribuição e divisão

- Uma compra começa atribuída a **Você**, inclusive em um cartão novo. O selo **Sem responsável** aparece no cabeçalho do cartão até o vínculo ser configurado.
- Uma compra de R$ 100 pode ser dividida em R$ 60 para Você e R$ 40 para Gabi. **Totais** recebe esses valores, e a fatura contabiliza a compra uma vez por R$ 100.
- Ao atribuir um responsável ou usar **Dividir com** em uma compra parcelada, a pessoa escolhe **Só esta parcela** ou **Todas as parcelas**. **Editar divisão** vale só para a parcela aberta. A edição de uma compra recorrente vale para a ocorrência escolhida.
- Desfazer a divisão devolve o valor inteiro ao responsável anterior, sem perguntar. As parcelas divididas juntas voltam juntas. A [Spec 06](../.specs/features/editar-todas-as-parcelas/plan.md#criteria) define o alcance da operação em série e a reversão da edição confirmada.
- Uma nova leitura da mesma cobrança com o mesmo valor preserva a edição local. O tratamento de uma mudança bancária no valor de uma compra já dividida será especificado quando houver um caso concreto.

## Configurações e compartilhamento

A proposta usa os quadros de cartões do canvas como base para **Configurações**. Ali o administrador vincula um responsável ao cartão. Na etapa compartilhada, é também onde ele define quem pode acessá-lo.

No acesso compartilhado, só a conta ADM concede e revoga permissões. A concessão é por responsável. Na Spec 09, a pessoa autorizada pode consultar os cartões vinculados ao responsável e conferir os valores que lhe foram atribuídos em outros cartões. Nesse segundo caso, a consulta expõe apenas os dados da sua parte descritos acima. A fatura completa e as demais compras do cartão continuam no escopo de quem tem acesso a ele.

O responsável financeiro pode existir antes de receber uma conta de acesso. A forma de convite, o efeito de mover um cartão entre responsáveis e as ações de edição delegada serão definidos nas specs de compartilhamento.
