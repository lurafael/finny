# Domínio

[Índice do Finny](../README.md)

| Conceito | Significado |
| --- | --- |
| Cartão | Origem de um lançamento. O vínculo com o responsável determina o recorte em que ele aparece. |
| Fatura | Ciclo de cobrança por vencimento. O vínculo bancário determina o ciclo da cobrança. |
| Lançamento | Ocorrência bancária com identidade estável, valor, data, cartão e vínculo com a fatura quando conhecido. |
| Responsável do cartão | Pessoa vinculada ao cartão em Configurações. Um cartão novo pode aguardar esse vínculo. |
| Atribuição do lançamento | Pessoa responsável pelo valor inteiro ou duas partes associadas à mesma ocorrência. A atribuição inicial de uma compra é **Você**. |
| Tipo da compra | **Compra do mês** ou **Recorrente**, escolhido pela ADM para uma compra avulsa. Vale para uma ocorrência e não altera o dado do banco. |
| Responsável | Pessoa ou grupo usado para atribuir valores. Pode existir no Finny antes de receber acesso. |
| Usuário e permissão | Identidade que acessa o Finny e concessão de leitura ou edição por responsável, gerida pela conta ADM. |

## Regras

- A divisão guarda duas partes positivas, em centavos, para responsáveis distintos. A soma é igual ao valor original.
- Editar a atribuição muda a distribuição do valor. A cobrança mantém sua identidade, cartão e vínculo com a fatura. A importação pode atualizar os dados bancários do mesmo lançamento.
- Cada parcela tem identidade e atribuição próprias. Na revisão de uma compra parcelada, a pessoa escolhe se a atribuição ou a divisão ao meio vale só para a parcela selecionada ou para todas as parcelas da mesma compra. Desfazer a divisão volta as parcelas que foram divididas juntas. Editar os valores de uma divisão vale só para a parcela aberta. Cada divisão precisa somar o valor da respectiva parcela.
- A data da compra e o vencimento são independentes. Estornos reduzem o total, encargos o aumentam e pagamentos de fatura ficam fora do cálculo de gastos.
