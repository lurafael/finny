# Spec 07 · Context

Discussão em 21/12/2026. [Respostas e critérios](spec.md#answers).

## Feature Boundary

Consulta da fatura aberta por responsável para a ADM e configuração do vínculo dos cartões. O escopo está em [Spec 07](spec.md#goals).

## Implementation Decisions

As proteções da Q4 foram confirmadas. A discussão das escolhas de produto continua nas Q1, Q2 e Q3.

### Trocar o vínculo do cartão

O [canvas de Configurações](../../../design/finny-canvas/project/Finny-1-Cartoes.dc.html) oferece **Mover para**. No protótipo, a ação muda o responsável do cartão e mantém as atribuições dos lançamentos. A jornada da Spec 07 precisa decidir como aplicar essa separação no produto.

Um cartão Itaú passa de **Você** para **Gabi**. Uma compra de R$ 100,00 nele já foi dividida em R$ 60,00 para Você e R$ 40,00 para Gabi. Com a proposta de preservar as atribuições, o Itaú aparece em **Meus cartões** da Gabi com a compra inteira de R$ 100,00. Em **A pagar**, a Gabi continua com R$ 40,00 e Você com R$ 60,00. A proteção aprovada cobre esses valores. O destino padrão de compras futuras é uma decisão distinta. O produto atual inicia compras em **Você**.

### Referência da aba pessoal

O [quadro da Gabi](../../../design/finny-canvas/project/Finny-3-Sem-Limite.dc.html) já mostra a aba da pessoa e os cartões dela. A [proposta no guia](../../../docs/guia-de-telas.md#proposta-para-a-visão-por-pessoa) acrescenta duas formas de conferência dentro da aba. O quadro novo segue para aprovação visual depois que a separação for decidida.

### Navegar entre abas

Na proposta, abrir a página inicial seleciona **Geral**. Recarregar enquanto se vê **Gabi → Meus cartões** restaura essa seleção se a aba continuar elegível. Se Gabi ficar sem vínculo e sem valor atribuído no vencimento, a aba desaparece e a seleção volta à **Geral**. Se Gabi perder o último cartão mas ainda tiver uma parte atribuída, a aba continua acessível e **Meus cartões** fica vazio.

## Specific References

- [Canvas do Finny, página Geral e vencimentos](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-g).
- [Guia de telas](../../../docs/guia-de-telas.md#proposta-para-a-visão-por-pessoa).
