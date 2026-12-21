# Guia de telas

[Índice do Finny](../README.md) · [Canvas atual](../design/finny-canvas/project/canvas.json)

O canvas é a referência visual das telas entregues e das propostas do roteiro.

| Quadro | Composição | Referências |
| --- | --- | --- |
| Geral | A lista de lançamentos por cartão fica abaixo de **Totais**. A Spec 04 entrega a busca por nome ou valor, as categorias com contagens, a indicação de subtotal visível e o estado sem resultados. Os estados e as diferenças aprovadas estão no [plano da Spec 04](../.specs/features/encontrar-compra/plan.md#differences-from-the-source). | [Geral](../design/finny-canvas/project/Finny-3-Geral.dc.html) · [Revisão](../design/finny-canvas/project/Finny-2-Revisao.dc.html) · [Busca por valor](../design/finny-canvas/project/Finny-2i-Busca-Por-Valor.dc.html) · [Busca sem resultado](../design/finny-canvas/project/Finny-2m-Busca-Vazia.dc.html) |
| Fatura de um responsável | Preservar a consulta dos cartões vinculados e acrescentar a conferência dos valores atribuídos à pessoa em qualquer cartão. | [Visão da Gabi](../design/finny-canvas/project/Finny-3-Sem-Limite.dc.html) |
| Configurações | Usar a seleção de cartões e a atribuição de responsáveis como base para configurar vínculos. Na etapa compartilhada, mostrar o usuário associado e a permissão concedida. | [Cartões](../design/finny-canvas/project/Finny-1-Cartoes.dc.html) · [Responsável](../design/finny-canvas/project/Finny-1b-Responsavel.dc.html) |

O menu de atribuição, o selo **Sem responsável** no cabeçalho de um cartão novo e os estados de divisão seguem as referências de [menu](../design/finny-canvas/project/Finny-2f-Menu-Pessoa.dc.html), [divisão](../design/finny-canvas/project/Finny-2b-Dividir.dc.html) e [compra dividida](../design/finny-canvas/project/Finny-2g-Menu-Dividida.dc.html). A aprovação dos quadros acontece antes da implementação dos respectivos fluxos.

Na revisão de uma compra parcelada, atribuir e **Dividir com** abrem um modal com **Só esta parcela**, **Todas as parcelas** e **Cancelar**. **Editar divisão** vale só para a parcela aberta, e **Desfazer divisão** volta o que foi dividido junto, sem perguntar.

A [Spec 03](../.specs/features/atribuir-compra/spec.md) entrega a atribuição individual. A ADM abre o menu **Responsável** na própria ocorrência. A escolha de alcance para uma série entra na Spec 06. O [design da Spec 03](../.specs/features/atribuir-compra/design.md#geral) documenta as interações do menu e os estados que precisam de conferência.

O [plano da Spec 05](../.specs/features/dividir-lancamento/plan.md#sources) reúne as referências para dividir uma ocorrência na Geral, conferir as duas partes, editar e desfazer a divisão. O plano também relaciona os estados de valor inválido, confirmação e falha de gravação.

As animações e transições das telas entregues estão previstas na Spec 11. A referência é a folha de estilo do canvas, incluindo o comportamento com a preferência de redução de movimento. [Roteiro](entregas.md#sequência-de-specs) · [Folha de estilo](../design/finny-canvas/project/finny.css)

## Proposta para a visão por pessoa

Na Spec 07, gerar as abas ao lado de **Geral** conforme a [regra de fatura por responsável](produto.md#fatura-por-responsável). Dentro da visão da pessoa, a proposta é abrir **A pagar** por padrão e oferecer **Meus cartões** ao lado. Em **A pagar**, agrupar os lançamentos atribuídos pelo cartão de origem e identificar o responsável do cartão quando for outra pessoa. Exemplo de identificação **Itaú •• 2345 · Cartão do Rafael**. Usar **Fora do cartão** para gastos sem cartão de origem cadastrado e manter o subtotal separado.

O quadro a aprovar deve mostrar a aba de uma pessoa sem cartão vinculado que recebeu parte de uma compra em outro cartão. A parte deve aparecer em **A pagar** e bater com **Totais** na Geral. O quadro também deve mostrar um cartão próprio em **Meus cartões** para um responsável com cartão vinculado. Na Spec 09, conferir como a compra dividida aparece no login de quem recebeu a atribuição. Os nomes, a posição dos controles e o uso de selo para identificar a origem fazem parte da revisão do quadro.
