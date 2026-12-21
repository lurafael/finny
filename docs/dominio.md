# Domínio

[Índice do Finny](../README.md)

| Conceito | Significado |
| --- | --- |
| Cartão | Origem de um lançamento e unidade do recorte por responsável e da permissão de acesso. |
| Fatura | Ciclo de cobrança por vencimento. O vínculo bancário determina o ciclo da cobrança. |
| Lançamento | Ocorrência bancária com identidade estável, valor, data, cartão e vínculo com a fatura quando conhecido. |
| Responsável do cartão | Pessoa vinculada ao cartão em Configurações. Um cartão novo pode aguardar esse vínculo. |
| Atribuição do lançamento | Pessoa responsável pelo valor inteiro ou duas partes associadas à mesma ocorrência. A atribuição inicial de uma compra é **Você**. |
| Responsável | Pessoa ou grupo usado para atribuir valores. Pode existir no Finny antes de receber acesso. |
| Usuário e permissão | Identidade que acessa o Finny e concessão de leitura ou edição por cartão. |

## Regras

- A divisão guarda duas partes positivas, em centavos, para responsáveis distintos. A soma é igual ao valor original.
- Editar a atribuição muda a distribuição do valor. A cobrança mantém sua identidade, cartão e vínculo com a fatura. A importação pode atualizar os dados bancários do mesmo lançamento.
- Uma atribuição pertence à ocorrência escolhida. A parcela seguinte tem identidade e atribuição próprias.
- A data da compra e o vencimento são independentes. Estornos reduzem o total, encargos o aumentam e pagamentos de fatura ficam fora do cálculo de gastos.
