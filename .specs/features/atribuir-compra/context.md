# Spec 03 · Context

[Especificação](spec.md) · [Design](design.md) · [Plano de implementação](tasks.md)

## Feature Boundary

A ADM revisa uma ocorrência na Geral e confere o efeito em **Totais**. O responsável financeiro pode ser cadastrado durante a atribuição. O login e o vínculo de cartão seguem as regras das respectivas entregas.

## Decisions

- **Q1 · Responsáveis.** Começar com **Você** e cadastrar outras opções por nome no menu. Evita escolher nomes reais para a conta a partir dos exemplos do canvas. ATR-08, ATR-09 e ATR-11..13.
- **Q2 · Alcance.** Compras à vista, recorrentes e parcelas podem ser editadas individualmente. Em um grupo expandido, a ADM escolhe a linha da parcela. ATR-14 e ATR-15.
- **Q3 · Estornos.** O crédito segue a parcela só com correspondência inequívoca. Créditos avulsos ou ambíguos ficam em **Você**. ATR-16 e ATR-17.
- **Q4 · Interação.** A escolha de um responsável existente salva na hora. Para voltar, escolha **Você**. O cadastro por nome pede confirmação. ATR-09..11 e ATR-18.
- **Q5 · Integridade.** O quadro **Totais** precisa refletir a última gravação confirmada. Os invariantes e suas provas estão em [Must never](spec.md#must-never).

## Specific References

O [guia de telas](../../../docs/guia-de-telas.md) usa a Geral e o menu de responsável do canvas como referências. Os quadros existentes combinam interações de várias entregas. A proposta da Spec 03 usa a coluna **Responsável** e os estilos do menu, com os controles definidos na spec. O aceite visual usa o quadro atual como referência para composição e o design da feature para os estados novos.
