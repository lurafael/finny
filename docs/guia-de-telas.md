# Guia de telas

[Índice do Finny](../README.md) · [Canvas atual](../design/finny-canvas/project/canvas.json)

O canvas é a referência visual das telas entregues e das propostas do roteiro.

| Quadro | Composição | Referências |
| --- | --- | --- |
| Geral | **Pix e outros** fica em um card ao lado da fatura, com **Ver** (AD-034). Ele entra no app na Spec 07.2. A lista de lançamentos por cartão fica abaixo de **Totais**. A Spec 04 entrega a busca por nome ou valor, as categorias com contagens, a indicação de subtotal visível e o estado sem resultados. Os estados e as diferenças aprovadas estão no [plano da Spec 04](../.specs/features/encontrar-compra/plan.md#differences-from-the-source). | [Geral](../design/finny-canvas/project/Finny-3-Geral.dc.html) · [Revisão](../design/finny-canvas/project/Finny-2-Revisao.dc.html) · [Busca por valor](../design/finny-canvas/project/Finny-2i-Busca-Por-Valor.dc.html) · [Busca sem resultado](../design/finny-canvas/project/Finny-2m-Busca-Vazia.dc.html) |
| Lista por dia e tipo | Spec 07.1. Um painel por banco, um bloco por cartão com o primeiro aberto, parcelas no fim da lista, data em destaque e coluna **Tipo** com **Compra do mês** ou **Recorrente**. [Regras](entregas.md#organizar-a-lista-e-definir-o-tipo) | [Geral](../design/finny-canvas/project/Finny-3-Geral.dc.html) · [Menu do tipo](../design/finny-canvas/project/Finny-2s-Menu-Tipo.dc.html) · [Cartão com muitos lançamentos](../design/finny-canvas/project/Finny-2t-Lista-Longa.dc.html) · [Folha da lista](../design/finny-canvas/project/Finny-DS-Lista.dc.html) |
| Fatura de um responsável | Em **Visão dos cartões**, abrir uma aba por responsável e refinar o conjunto pelo filtro **Todos os cartões**. O cartão da fatura mostra o valor e quanto é de cada um. Uma faixa mostra **Parcelados e recorrentes**, **Compras do mês** e **Pix e outros**. Barra, alerta e valor disponível só entram na categoria com limite. **Ver** rola até **Pix e outros** na lista. Abaixo fica **Últimas parcelas**, com o próximo vencimento em que alguma parcela termina. | [Visão da Gabi](../design/finny-canvas/project/Finny-3-Sem-Limite.dc.html) · [Você, dois limites](../design/finny-canvas/project/Finny-3-Dois-Limites.dc.html) · [Seis pessoas](../design/finny-canvas/project/Finny-3-Mais-Pessoas.dc.html) · [Mãe](../design/finny-canvas/project/Finny-3-Mae.dc.html) |
| Outros cartões e Pix | Spec 07.5, com visual aprovado e a cópia local do canvas atualizada em 23/12/2026. O envio ao canvas online aguarda o usuário. Na aba da pessoa, a terceira coluna e o último grupo da lista reúnem a parte dela em outros cartões e **Pix e outros**. [Critérios](../.specs/features/outros-cartoes-e-pix/plan.md#criteria) | [Aba da Mãe](../.specs/features/outros-cartoes-e-pix/captures/aba-da-mae.png) · [Sem Pix](../.specs/features/outros-cartoes-e-pix/captures/aba-da-mae-sem-pix.png) · [Celular](../.specs/features/outros-cartoes-e-pix/captures/aba-da-mae-celular.png) |
| Configurações | Mostrar cartões por responsável, com menu **Mover para** e arraste entre colunas. Os controles de acesso entram na etapa compartilhada. | [Cartões](../design/finny-canvas/project/Finny-1-Cartoes.dc.html) |

O menu de atribuição, o selo **Sem responsável** no cabeçalho de um cartão novo e os estados de divisão seguem as referências de [menu](../design/finny-canvas/project/Finny-2f-Menu-Pessoa.dc.html), [divisão](../design/finny-canvas/project/Finny-2b-Dividir.dc.html) e [compra dividida](../design/finny-canvas/project/Finny-2g-Menu-Dividida.dc.html). A aprovação dos quadros acontece antes da implementação dos respectivos fluxos.

Na revisão de uma compra parcelada, atribuir e **Dividir com** abrem um modal com **Só esta parcela**, **Todas as parcelas** e **Cancelar**. **Editar divisão** vale só para a parcela aberta, e **Desfazer divisão** volta o que foi dividido junto, sem perguntar.

A [Spec 03](../.specs/features/atribuir-compra/spec.md) entrega a atribuição individual. A ADM abre o menu **Responsável** na própria ocorrência. A escolha de alcance para uma série entra na Spec 06. O [design da Spec 03](../.specs/features/atribuir-compra/design.md#geral) documenta as interações do menu e os estados que precisam de conferência.

O [plano da Spec 05](../.specs/features/dividir-lancamento/plan.md#sources) reúne as referências para dividir uma ocorrência na Geral, conferir as duas partes, editar e desfazer a divisão. O plano também relaciona os estados de valor inválido, confirmação e falha de gravação.

As animações e transições das telas entregues estão previstas na Spec 11. A referência é a folha de estilo do canvas, incluindo o comportamento com a preferência de redução de movimento. [Roteiro](entregas.md#sequência-de-specs) · [Folha de estilo](../design/finny-canvas/project/finny.css)

## Visão por pessoa na Spec 07

Na Geral, **Visão dos cartões** reúne as abas. **Todos os cartões** oferece os cartões da aba ativa. Marcar ou desmarcar cartões ajusta o resumo, **Totais**, a faixa de gastos e a lista. Na aba de uma pessoa, **Totais** fica dentro do cartão da fatura. Até quatro pessoas aparecem direto. Com cinco ou mais, **Mais N** soma o resto e abre um balão. A tabela **Totais** fica na **Geral**, onde aparecem também valores atribuídos em cartões de outras pessoas quando todos os cartões estão marcados.

Na Spec 07, a faixa de gastos mostra **Parcelados e recorrentes** e **Compras do mês** para a pessoa da aba. As barras de limite e **Pix e outros** ficam para suas jornadas. A projeção de **Últimas parcelas** volta ao planejamento de vencimentos. [Roteiro de Últimas parcelas](entregas.md#virada-da-fatura-e-últimas-parcelas)

O canvas aprovado mais recente é a referência da interface dentro de cada rodada. Para a S1, conferir o menu **Mover para** no quadro de **Configurações** e a navegação por responsável no quadro da Gabi. O filtro e os demais estados entram nas rodadas indicadas no roteiro. As capturas registram estados de teste do canvas. [Sequência da Spec 07](entregas.md#sequência-da-spec-07) · [Referências e capturas](../.specs/features/fatura-por-responsavel/plan.md#sources)
