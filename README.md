# Finny

O Finny reúne a fatura de cartão, os totais por responsável e a revisão dos lançamentos na tela inicial. A Pluggy abastece os lançamentos. O resumo reflete o que está salvo no Finny.

A fatura em aberto, o login com Google, a atribuição de compras, a busca e a divisão de um lançamento estão integrados à `main`. A divisão foi conferida com a fatura real. A conferência da busca com a fatura real segue pendente. A edição de todas as parcelas está pronta na branch da Spec 06, conferida com a fatura real. [Divisão · PR #7](https://github.com/lurafael/finny/pull/7) · [Andamento](.specs/STATE.md#handoff)

| Documento | Conteúdo |
| --- | --- |
| [Produto](docs/produto.md) | Tela inicial, visões por responsável, Configurações e regras de uso. |
| [Domínio](docs/dominio.md) | Cartão, lançamento, responsável e acesso. |
| [Dados](docs/dados.md) | Importação, edições locais e composição dos totais. |
| [Arquitetura](docs/arquitetura.md) | Responsabilidades da aplicação e fronteiras do acesso compartilhado. |
| [Guia de telas](docs/guia-de-telas.md) | Referências do canvas e proposta para os próximos quadros. |
| [Design](design/README.md) | Links do canvas, folha de estilo e como gerar os quadros. |
| [Entregas](docs/entregas.md) | Roteiro e resultado de cada spec, incluindo a Spec 11 de animações do canvas. |
| [Importar a fatura em aberto](.specs/features/importar-fatura-aberta/spec.md) | Primeira leitura, conciliação e conferência da fatura na Geral. |
| [Ajustar um estorno parcelado](.specs/features/ajuste-estorno-parcelado/spec.md) | Correção da Spec 01: compra agrupada, ajuste manual e troca pelo crédito do banco. |
| [Login com Google](.specs/features/login-google/spec.md) | Entrada da conta ADM, sessão e proteção dos dados. |
| [Atribuir uma compra](.specs/features/atribuir-compra/spec.md) | Spec 03. Requisitos, [design](.specs/features/atribuir-compra/design.md) e [plano de implementação](.specs/features/atribuir-compra/tasks.md). |
| [Encontrar uma compra](.specs/features/encontrar-compra/plan.md) | Spec 04. Plano aprovado e verificação da busca por nome ou valor, categorias com contagem e subtotal visível. |
| [Dividir um lançamento](.specs/features/dividir-lancamento/plan.md) | Spec 05. Plano, decisões e verificação da divisão entre duas pessoas, com edição, desfazimento e conferência em **Totais**. |
| [Editar todas as parcelas](.specs/features/editar-todas-as-parcelas/plan.md) | Spec 06. Plano, revisão e critérios do modal que aplica a edição a uma ou a todas as parcelas e do desfazimento. |
