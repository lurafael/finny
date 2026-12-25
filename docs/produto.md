# Produto

[Índice do Finny](../README.md)

## Geral

A tela inicial abre na fatura em aberto. O topo apresenta o vencimento, a situação da leitura e **Totais**, que soma quanto cabe a cada responsável. Abaixo de **Totais** fica a lista completa de lançamentos agrupados por cartão, com busca, filtro por tipo e ações de revisão. **Parcelados e recorrentes** e **Compras do mês** ficam acima dos cartões. A posição final dos controles será validada com o novo quadro.

O Finny calcula os totais sobre os lançamentos do vencimento e as edições salvas no banco. A Pluggy abastece essa base com cobranças, estornos e dados de fatura. Uma leitura parcial sinaliza a cobertura e preserva as informações já salvas.

## Fatura por responsável

A [Spec 07](../.specs/features/fatura-por-responsavel/plan.md) entrega a consulta de cartões por responsável para a conta ADM. Em **Visão dos cartões**, cada pessoa com pelo menos um cartão vinculado na fatura em aberto tem uma aba. **Todos os cartões** mostra os cartões da aba e permite refinar a seleção. O resumo, **Totais** e a lista usam os cartões selecionados. A entrega começa pelo vínculo e pela conferência da fatura. [Sequência da Spec 07](entregas.md#sequência-da-spec-07)

O vínculo em **Configurações** determina em qual aba o cartão aparece. A coluna **Responsável** determina quanto cabe a cada pessoa. Se uma compra de R$ 100 em um cartão de Você foi dividida e R$ 40 ficaram com Gabi, a compra continua no cartão de Você e os R$ 40 entram na linha da Gabi em **Totais** na Geral com todos os cartões. Mover o cartão mantém as partes da compra.

A [Spec 07.5](../.specs/features/outros-cartoes-e-pix/plan.md) leva essa parte para a aba da pessoa. Os R$ 40 da Gabi aparecem na aba dela, em **Outros cartões e Pix**, e entram no total da aba (AD-080). Na aba, **Somente meus lançamentos**, ou **Somente de Gabi**, deixa na lista só o que tem parte da pessoa, com o valor dessa parte.

## Atribuição e divisão

- Uma compra começa atribuída a **Você**, inclusive em um cartão novo. O selo **Sem responsável** aparece no cabeçalho do cartão até o vínculo ser configurado.
- Uma compra de R$ 100 pode ser dividida em R$ 60 para Você e R$ 40 para Gabi. **Totais** recebe esses valores, e a fatura contabiliza a compra uma vez por R$ 100.
- Ao atribuir um responsável ou usar **Dividir com** em uma compra parcelada, a pessoa escolhe **Só esta parcela** ou **Todas as parcelas**. **Editar divisão** vale só para a parcela aberta. A edição de uma compra recorrente vale para a ocorrência escolhida.
- Desfazer a divisão devolve o valor inteiro ao responsável anterior, sem perguntar. As parcelas divididas juntas voltam juntas. A [Spec 06](../.specs/features/editar-todas-as-parcelas/plan.md#criteria) define o alcance da operação em série e a reversão da edição confirmada.
- Uma nova leitura da mesma cobrança com o mesmo valor preserva a edição local. O tratamento de uma mudança bancária no valor de uma compra já dividida será especificado quando houver um caso concreto.

## Configurações e compartilhamento

A proposta usa os quadros de cartões do canvas como base para **Configurações**. Ali o administrador vincula um responsável ao cartão. Na etapa compartilhada, é também onde ele define quem pode acessá-lo.

No acesso compartilhado, só a conta ADM concede e revoga permissões. A concessão é por responsável. Na Spec 09, a pessoa autorizada pode consultar os cartões vinculados ao responsável e conferir os valores que lhe foram atribuídos em outros cartões. A consulta desse segundo recorte expõe descrição, data e valor da parte atribuída. Também identifica o cartão de origem pelo nome, final mascarado e responsável conhecido. A fatura completa e as demais compras do cartão continuam no escopo de quem tem acesso a ele.

O responsável financeiro pode existir antes de receber uma conta de acesso. A forma de convite, o efeito de mover um cartão entre responsáveis e as ações de edição delegada serão definidos nas specs de compartilhamento.
