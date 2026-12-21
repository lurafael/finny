# Importar a fatura em aberto

**Approved**: 2026-12-21 - user: "Pode dar sequencia nela"

## Problem Statement

A primeira entrega do Finny precisa levar as cobranças das conexões Pluggy já configuradas até a Geral. A pessoa precisa conferir o vencimento, o valor por cartão e quanto cabe a **Você**, com indicação do que o banco conseguiu entregar.

## Goals

- [ ] Abrir a Geral em ambiente local, importar a fatura em aberto e consultar os dados persistidos.
- [ ] Atualizar a leitura sem duplicar cobranças e distinguir fatura zerada, leitura parcial e falha de atualização.

## Out of Scope

| Feature | Reason |
| --- | --- |
| Cadastro ou manutenção de conexões, sincronização bancária forçada e webhooks | A entrega consulta os dados já coletados pela Pluggy para as conexões configuradas no servidor. |
| Login com Google, acesso compartilhado e disponibilização fora do ambiente local | O login é a segunda entrega e precede a disponibilização de dados reais fora do ambiente local. |
| Calendário, previsão, faturas fechadas, visões por pessoa e recorte de cartões | A Geral abre a fatura em aberto e inclui todos os cartões do recorte. |
| Busca, filtros, seleção, atribuição, divisão, Configurações, lançamento manual e Copiar resumo | A primeira entrega cobre importar e conferir. |

## Must never

| # | Must never | Criterion |
| --- | --- | --- |
| N1 | Uma cobrança ser contabilizada duas vezes por repetição, mudança de referência reconhecida ou disputa entre atualizações. | FAT-09, FAT-10, FAT-11, FAT-12, FAT-13, FAT-17 |
| N2 | Uma leitura parcial ou uma falha apagar dados persistidos. | FAT-14, FAT-19 |
| N3 | Uma falha de leitura aparecer como fatura zerada. | FAT-15, FAT-16, FAT-18, FAT-19 |

## External behavior

| Behavior relied on | Verified by | Evidence |
| --- | --- | --- |
| Uma chave de API autoriza as leituras das conexões da aplicação. O serviço aplica limites por endpoint e IP. | doc | [Autenticação](https://v2.docs.pluggy.ai/en/reference/authentication) · [Limites da API](https://v2.docs.pluggy.ai/en/reference/rate-limits) |
| As consultas retornam dados já coletados e paginados. Contas e faturas usam páginas numeradas. Transações usam cursor. | doc | [Contas](https://docs.pluggy.ai/en/reference/account/accounts-list) · [Faturas](https://v2.docs.pluggy.ai/en/reference/bill/bills-list) · [Transações](https://v2.docs.pluggy.ai/en/reference/transaction/transactions-list-by-cursor) |
| A origem pode fornecer a referência da fatura, o mês previsto de vencimento e o final do cartão. Alguns campos dependem do conector. O pagamento da fatura pode vir como uma transação de crédito. | doc | [Campos de transação](https://v2.docs.pluggy.ai/en/reference/transaction/transactions-retrieve) · [Campos por tipo de conexão](https://docs.pluggy.ai/en/docs/products/credit-card-statement-cycle) |
| O ID Pluggy pode mudar entre leituras. O identificador da instituição, quando disponível, é a referência estável para acompanhar a cobrança. | doc | [Ciclo de transações de cartão](https://docs.pluggy.ai/en/docs/products/credit-card-statement-cycle) |

## Assumptions & Open Questions

**Open questions:** none.

O piloto define o comportamento de referência para ler conexões existentes, interpretar valores e agrupar lançamentos. O teste com a origem real fica para a verificação da entrega em localhost. A especificação da integração usa a documentação da Pluggy e o código do piloto.

## Answers

- Q0 Referência de layout. "e usando o canva como base de layout. Tem um readme la explicando cada conjunto com link. Esta tudo em finny\design" — Sources, FAT-01, FAT-04, FAT-08, FAT-15, FAT-16, FAT-18, FAT-24.
- Q1 Recorte visual e funcional. “Sim, só a jornada de importar e conferir” — FAT-04, FAT-08, Out of Scope, [AD-001](../../STATE.md#ad-001).
- Q2 Cobrança com referência ambígua. “Guardar a nova leitura para conciliar depois e sinalizar subtotal parcial” — FAT-12, FAT-15.
- Q3 Falha total depois de leitura útil. “Mostrar os últimos valores com aviso de falha e data da última leitura útil” — FAT-19, [AD-002](../../STATE.md#ad-002).
- Q4 Resultados que precisam ser impedidos. “Esses três cobrem o principal” — FAT-09, FAT-10, FAT-11, FAT-12, FAT-13, FAT-14, FAT-16, FAT-17, FAT-18, FAT-19.

## User Stories

### P1 · Importar e conferir a fatura na Geral

Como operador local, quero abrir a Geral e conferir o que compõe o valor da fatura em aberto.

1. **FAT-01** WHEN a pessoa abre a Geral antes de qualquer tentativa concluída para a conta local THEN o Finny SHALL iniciar a primeira importação e apresentar [Primeira leitura](captures/Finny-3f-Primeira-Leitura.png) até receber o resultado.
2. **FAT-02** The Finny SHALL selecionar para a Geral o mês de vencimento aberto mais antigo identificado e reunir apenas os ciclos abertos desse mês. O vínculo com a fatura oficial prevalece sobre o mês previsto. A data da compra serve à exibição e à ordenação.
3. **FAT-03** IF uma cobrança vier sem evidência suficiente para determinar o ciclo THEN o Finny SHALL conservar a cobrança pendente fora dos valores da Geral e incluí-la uma única vez no ciclo correspondente quando uma leitura posterior resolver o vínculo.
4. **FAT-04** WHEN a consulta devolve a leitura completa do ciclo em aberto THEN a Geral SHALL mostrar o vencimento, a situação da leitura, **Totais** e os lançamentos por cartão na composição do quadro [Geral, fatura em aberto](captures/Finny-3-Geral.png), com as diferenças registradas nesta spec. Quando só o mês é conhecido, o vencimento aparece como mês, sem dia estimado.
5. **FAT-05** The Finny SHALL apresentar cada lançamento no cartão identificado dentro da sua conta de crédito. Para lançamentos cujo final a origem omitiu, a Geral mostra **Sem final** na respectiva conta de crédito. O cartão novo sem vínculo aparece como **Sem responsável** e suas compras entram em **Você**.
6. **FAT-06** The Finny SHALL calcular os subtotais por cartão, o valor em **Você** e o total da fatura sobre os mesmos lançamentos persistidos do recorte, em centavos. Compras e encargos somam, estornos descontam e pagamentos de fatura ficam fora da lista de gastos e da soma.
7. **FAT-07** WHEN a pessoa reabre a Geral com uma tentativa concluída THEN o Finny SHALL consultar a leitura persistida sem iniciar nova consulta à Pluggy.
8. **FAT-08** WHEN a pessoa aciona **Atualizar dados do banco** com uma leitura útil na Geral THEN a Geral SHALL manter os dados em tela, mostrar **Atualizando dados do banco…** e desabilitar a ação até a conclusão, conforme [Atualizando com dados na tela](captures/Finny-3g-Atualizando.png).
9. **FAT-24** WHILE a Geral está aberta em tela estreita a interface SHALL manter a página com rolagem vertical e empilhar os dados da lista e dos totais conforme os [estilos responsivos do canvas](../../../design/finny-canvas/project/finny.css).

**Independent Test** — Importar compras de dois cartões, incluindo uma compra de mês anterior no ciclo em aberto, uma cobrança de outro ciclo, um encargo, um estorno e um pagamento. Comparar os subtotais e **Você** com a lista, reiniciar a aplicação e consultar os mesmos dados persistidos.

### P1 · Atualizar sem duplicar nem corrigir por suposição

Como operador local, quero repetir a leitura e confiar que cada cobrança aparece uma vez.

1. **FAT-09** WHEN a importação recebe a mesma referência Pluggy no escopo da conexão THEN o Finny SHALL atualizar a ocorrência existente e manter seu identificador interno.
2. **FAT-10** WHEN uma referência Pluggy muda e o identificador da instituição aponta para uma única ocorrência daquela conta de crédito THEN o Finny SHALL associar a nova referência à ocorrência existente.
3. **FAT-11** WHEN uma referência Pluggy muda sem identificador estável THEN o Finny SHALL reutilizar a ocorrência somente se houver correspondência única nos dois sentidos por conta de crédito, cartão identificado, data da transação, descrição normalizada e valor em centavos, com parcela compatível quando informada e com ausência confirmada da referência antiga na leitura completa daquela conta. Uma referência antiga ainda presente na origem mantém sua própria ocorrência.
4. **FAT-12** IF a leitura trouxer uma possível substituição sem evidência suficiente para conciliá-la THEN o Finny SHALL persistir a nova referência como pendente no escopo da conexão, conservar os lançamentos existentes e manter a nova cobrança fora dos valores até a identificação inequívoca.
5. **FAT-13** WHEN duas solicitações de atualização se sobrepõem para a mesma conta Finny THEN o Finny SHALL executar somente uma importação para a conta e disponibilizar seu resultado a ambas.

**Independent Test** — Reimportar a mesma página, substituir um ID com correspondência inequívoca e simular dois lançamentos de mesmo valor, descrição e data como candidatos. Conferir a identidade interna, os valores e a pendência. Disparar duas atualizações simultâneas e verificar uma única leitura.

### P1 · Entender a cobertura e recuperar uma falha

Como operador local, quero distinguir o que foi recebido, o que ficou pendente e o que está guardado de uma tentativa anterior.

1. **FAT-14** IF uma leitura terminar com cobertura incompleta THEN o Finny SHALL gravar os resultados válidos e a cobertura da tentativa preservando valores e vínculos já salvos que a origem omitiu. Falha numa página, resposta inválida, indisponibilidade e limite da API contam como leitura incompleta no escopo afetado.
2. **FAT-15** WHILE houver valores úteis e a leitura do recorte tiver origens incompletas ou cobranças pendentes de ciclo ou conciliação que possam afetá-lo a Geral SHALL apresentar **Subtotal parcial** e indicar o motivo e as origens afetadas quando identificáveis, conforme [Leitura parcial](captures/Finny-3-Geral-Incompleta.png).
3. **FAT-16** WHEN uma leitura completa confirma um ciclo aberto com zero lançamentos de gastos THEN a Geral SHALL exibir **R$ 0,00** e a lista vazia conforme [Fatura zerada](captures/Finny-3h-Sem-Lancamentos.png).
4. **FAT-17** IF a gravação da tentativa falhar THEN o Finny SHALL conservar o estado persistido anterior integralmente, incluindo o instante da última leitura útil.
5. **FAT-18** IF a tentativa terminar sem valor disponível para o recorte e sem leitura útil persistida THEN a Geral SHALL exibir **Total indisponível** e oferecer **Tentar de novo**, conforme [Total indisponível](captures/Finny-3e-Indisponivel.png).
6. **FAT-19** IF uma atualização falhar por completo e houver leitura útil persistida THEN a Geral SHALL manter a lista e os valores da última leitura útil e exibir o aviso de falha com a data dessa leitura e a ação **Tentar de novo**.
7. **FAT-20** WHEN a pessoa aciona **Tentar de novo** após falha ou leitura parcial THEN o Finny SHALL iniciar nova importação e substituir o aviso pelo estado da nova tentativa quando ela terminar.

**Independent Test** — Importar uma fatura, simular falha em uma das contas, depois falha total e recuperar pelo botão. Repetir a falha em um banco vazio e comparar com uma leitura completa de um ciclo conhecido sem lançamentos.

### P1 · Operar no ambiente local

Como operador, quero consultar a fatura local sem expor as credenciais nem misturar contas no armazenamento.

1. **FAT-21** WHILE a primeira entrega estiver em uso o Finny SHALL servir a jornada em localhost, obtendo a conta e as conexões no servidor. A consulta e a importação operam no escopo da conta em uso e as credenciais ficam no servidor.
2. **FAT-22** WHEN o frontend consulta `GET /api/faturas/aberta` THEN a API SHALL responder `200` com a situação da leitura, o vencimento quando conhecido, o instante da última leitura útil quando disponível, a cobertura, os cartões, os lançamentos agrupados e os totais disponíveis. Na ausência de valor, o total é ausente, distinto de zero. A API fornece valores monetários como texto decimal de duas casas e texto formatado em português do Brasil.
3. **FAT-23** WHEN o frontend chama `POST /api/pluggy/atualizacoes` THEN a API SHALL responder `200` com o resultado da tentativa ao concluir seu tratamento, incluindo falhas de origem previstas. Uma falha interna que impede gravar o resultado responde `500` com Problem Details e identificador de correlação, sem credenciais nem dados financeiros no diagnóstico.

**Independent Test** — Validar a jornada com origem simulada e SQLite temporário, com dados de duas contas. Conferir os contratos HTTP e os estados na interface. Ao verificar a entrega, repetir uma leitura real em localhost.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Calendário, visões por pessoa, seleção de cartões, busca, filtros, edição, Configurações, Copiar resumo, lançamento manual e valores fora do cartão. | A composição do vencimento, da cobertura, de **Totais** e da lista por cartão. Só os controles de atualização e nova tentativa ficam ativos neste recorte. A lista é de consulta e as compras entram em **Você**. | y - AD-001 |
| O quadro de falha total apresenta **Total indisponível**. | Esse quadro vale na ausência de leitura útil. Quando há leitura útil persistida, a Geral mantém os valores e a lista com aviso de falha, data da última leitura útil e nova tentativa. | y - AD-002 |

## Sources

- [Geral e vencimentos no canvas](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-g) · [Índice de design e cópia local](../../../design/README.md) · [Folha de estilo](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-folha). Os quadros a seguir foram renderizados da cópia local nas dimensões de `canvas.json`.
- ![Geral, fatura em aberto](captures/Finny-3-Geral.png) - binding - composição de vencimento, **Totais** e lançamentos agrupados por cartão.
- ![Leitura parcial](captures/Finny-3-Geral-Incompleta.png) - binding - aviso de cobertura e subtotal parcial.
- ![Total indisponível](captures/Finny-3e-Indisponivel.png) - binding - falha sem leitura útil e nova tentativa.
- ![Primeira leitura](captures/Finny-3f-Primeira-Leitura.png) - binding - carregamento inicial sem valores.
- ![Atualizando com dados na tela](captures/Finny-3g-Atualizando.png) - binding - atualização com a leitura anterior visível.
- ![Fatura zerada](captures/Finny-3h-Sem-Lancamentos.png) - binding - zero confirmado e lista vazia.
- [Arquitetura](../../../docs/arquitetura.md) · [Dados](../../../docs/dados.md) · [Domínio](../../../docs/dominio.md) - contratos, persistência, ciclo e totalização.
- [Importação no piloto](../../../../piloto-pluggy/conferir.ts) · [Normalização no piloto](../../../../piloto-pluggy/fatura.ts) - leitura das conexões, paginação, vencimento e interpretação dos lançamentos.
