# Finny

O Finny reúne a fatura de cartão, os totais por responsável e a revisão dos lançamentos na tela inicial. A Pluggy abastece os lançamentos. O resumo reflete o que está salvo no Finny.

A fatura em aberto, o login com Google, a atribuição de compras, a busca, a divisão de um lançamento e a edição de todas as parcelas estão integrados à `main`. A busca, a divisão e a edição em série foram conferidas com a fatura real. A **Spec 07 · S1, vincular e conferir a fatura**, foi aprovada e integrada à `main` pelo [PR #9](https://github.com/lurafael/finny/pull/9). A **S2a, filtrar os cartões**, e a **S2b, detalhar o resumo da pessoa**, foram testadas, aprovadas pelo usuário e integradas à `main` pelo [PR #10](https://github.com/lurafael/finny/pull/10). [S2a](docs/entregas.md#s2a--filtrar-os-cartões) · [S2b](docs/entregas.md#s2b--detalhar-o-resumo-da-pessoa). A **S3, trocar e remover vínculos**, foi aprovada pelo usuário e integrada à `main` pelo [PR #11](https://github.com/lurafael/finny/pull/11). [S3](docs/entregas.md#s3--trocar-e-remover-vínculos). A **Spec 07.1 · Organizar e classificar a fatura** foi aprovada pelo usuário e integrada à `main` pelo [PR #12](https://github.com/lurafael/finny/pull/12), com a [lista por banco](docs/entregas.md#s1b--lista-por-banco), a [troca de tipo](docs/entregas.md#s2--editar-o-tipo-da-compra) e o [visual novo do canvas](docs/entregas.md#s3--visual-novo-do-canvas). A **Spec 07.1.1 · Confirmar compras sem vencimento** está [pronta](docs/entregas.md#confirmar-compras-sem-vencimento), com os [bancos no mesmo formato e a criação de responsável ao digitar](docs/entregas.md#ajuste--bancos-iguais-e-criar-ao-digitar-no-app), e foi integrada à `main` pelo [PR #13](https://github.com/lurafael/finny/pull/13). Depois vem a **Spec 07.2 · Lançamentos manuais e Pix e outros**, com [plano](.specs/features/lancamentos-manuais/plan.md) aprovado, implementada e [revisada](docs/entregas.md#revisão-da-spec-072), à espera do teste do usuário, e a **Spec 07.3 · Fatura certa quando a Pluggy falha**, com [plano](.specs/features/fatura-certa-sem-pluggy/plan.md) aprovado, antes da Spec 08 de faturas fechadas. [Andamento e repasse](.specs/STATE.md#handoff) · [Sequência da Spec 07](docs/entregas.md#sequência-da-spec-07)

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
| [Ver a fatura por pessoa](.specs/features/fatura-por-responsavel/plan.md) | Spec 07. Plano do vínculo em Configurações, das abas por responsável e do filtro de cartões na Geral. |
| [Organizar e classificar a fatura](.specs/features/organizar-e-classificar-fatura/plan.md) | Spec 07.1. Plano, resultado e [revisão](.specs/features/organizar-e-classificar-fatura/review.md) da lista por banco, da edição do tipo da compra e do visual novo. |
| [Confirmar compras sem vencimento](.specs/features/confirmar-sem-vencimento/plan.md) | Spec 07.1.1. Plano, critérios e resultado da pergunta sobre compras que o banco envia sem dizer a fatura. |
| [Lançamentos manuais e Pix e outros](.specs/features/lancamentos-manuais/plan.md) | Spec 07.2. Plano do cadastro de gastos fora do cartão, da repetição na mesma data e da conferência por pessoa. Implementada e [revisada](.specs/features/lancamentos-manuais/review.md), à espera do teste do usuário. |
| [Fatura certa quando a Pluggy falha](.specs/features/fatura-certa-sem-pluggy/plan.md) | Spec 07.3. Plano para pôr cada compra na fatura certa, completar as parcelas que o banco não enviou e conferir com o total oficial. Aprovado, começa depois da 07.2. |
