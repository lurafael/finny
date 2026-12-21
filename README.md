# Finny

O Finny reúne a fatura de cartão, os totais por responsável e a revisão dos lançamentos na tela inicial. A Pluggy abastece os lançamentos. O resumo reflete o que está salvo no Finny.

A fatura em aberto e o login com Google estão integrados à `main`. A atribuição de compras a outro responsável está no [PR #5](https://github.com/lurafael/finny/pull/5). O plano da busca de compras está aprovado para desenvolvimento. Consulte a [sequência de entregas](docs/entregas.md) e o [andamento](.specs/STATE.md#handoff).

| Documento | Conteúdo |
| --- | --- |
| [Produto](docs/produto.md) | Tela inicial, visões por responsável, Configurações e regras de uso. |
| [Domínio](docs/dominio.md) | Cartão, lançamento, responsável e acesso. |
| [Dados](docs/dados.md) | Importação, edições locais e composição dos totais. |
| [Arquitetura](docs/arquitetura.md) | Responsabilidades da aplicação e fronteiras do acesso compartilhado. |
| [Guia de telas](docs/guia-de-telas.md) | Referências do canvas e proposta para os próximos quadros. |
| [Design](design/README.md) | Links do canvas, folha de estilo e como gerar os quadros. |
| [Entregas](docs/entregas.md) | Ordem de implementação e resultado verificável de cada spec. |
| [Importar a fatura em aberto](.specs/features/importar-fatura-aberta/spec.md) | Primeira leitura, conciliação e conferência da fatura na Geral. |
| [Ajustar um estorno parcelado](.specs/features/ajuste-estorno-parcelado/spec.md) | Correção da Spec 01: compra agrupada, ajuste manual e troca pelo crédito do banco. |
| [Login com Google](.specs/features/login-google/spec.md) | Entrada da conta ADM, sessão e proteção dos dados. |
| [Atribuir uma compra](.specs/features/atribuir-compra/spec.md) | Spec 03. Requisitos, [design](.specs/features/atribuir-compra/design.md) e [plano de implementação](.specs/features/atribuir-compra/tasks.md). |
| [Encontrar uma compra](.specs/features/encontrar-compra/plan.md) | Spec 04. Plano aprovado para busca por valor ou descrição e filtros de categoria na Geral. |
