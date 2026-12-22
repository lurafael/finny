# Spec 07.1 · Organizar e classificar a fatura

**Approved**: 2026-12-22 - user: "Aprovo, pode começar" (plano completo, com início pela S1)
**Settled mid-build:** ordem dos bancos por total e dos cartões por subtotal, com os vazios no fim do banco (AD-030). Lista por banco, com um cartão por vez e a data em destaque (AD-031).
**Review:** 2026-12-22, sem defeito grave. [Revisão](review.md)
**Fix pass:** 2026-12-22, cinco achados corrigidos.
**Break the plan:** round 1 - critical: 0 - high: 3. A revisão independente corrigiu o contrato de proteção da escrita e delimitou a elegibilidade de compras 1/1 e de cobranças bancárias pendentes já contabilizadas no ciclo aberto.

## Problem

Na fatura em aberto, quem revisa as compras percorre lançamentos de dias diferentes sem cabeçalhos para localizar uma cobrança. O Finny ainda classifica as compras avulsas na mesma categoria, mesmo quando a ADM sabe que uma delas é recorrente.

Ao concluir a 07.1, a ADM consegue localizar lançamentos por cartão e dia e corrigir a classificação de uma compra avulsa durante a revisão da fatura. A implementação começa após o fechamento de S1, S2a, S2b e S3 da Spec 07, antes da Spec 08 de faturas fechadas.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Somar a mesma cobrança ou estorno mais de uma vez, esconder lançamento persistido por falta de data ou misturar cartões de outro recorte. | Projetar as linhas já filtradas no servidor, a partir das ocorrências contabilizadas pela revisão. Cada linha de primeiro nível pertence a exatamente um grupo. | criterion 1, criterion 3, criterion 4, criterion 5, criterion 6, criterion 7 |
| Alterar valor, atribuição, divisão, natureza bancária ou outra cobrança ao trocar o tipo. | Gravar classificação local por conta e ID persistido, em operação separada da conciliação e das edições financeiras. | criterion 10, criterion 12, criterion 13, criterion 15 |
| Expor dados ou aceitar gravação sem autoridade, em outro ciclo ou em lançamento inelegível. | Aplicar a sessão ADM e antifalsificação existentes. Resolver alvo e elegibilidade na conta e na fatura aberta antes de escrever, na mesma transação. | criterion 13, criterion 14 |
| Mostrar como salva uma troca recusada, perder edição mais recente ou vazar dados em logs e evidências. | Comparar versão no SQLite, refazer a consulta ativa e registrar só dados operacionais sem descrição, identificadores bancários, valores ou credenciais. | criterion 14, criterion 16, criterion 17 |

## External behavior

None - A classificação usa os registros locais e a ordenação cobre as ocorrências já persistidas. O contrato da Pluggy exige `date` e documenta `creditCardMetadata.purchaseDate` como a data original da compra parcelada, sem exigência de presença. O Finny descarta antes de persistir transações cujo `date` está ausente ou é inválido. Se faltar `DataCompra`, `ConsultarFaturas.ExibirLancamento` já apresenta a data da transação. Em 2026-12-22, uma leitura do banco local encontrou `DataCompra` nas 1.020 parcelas importadas, entre compras e estornos. Nas 201 compras em primeira parcela, ela era igual à data da transação. Conferido em `PluggyOrigem.Normalizar`, `DataCivil` e na [referência de transações da Pluggy](https://docs.pluggy.ai/en/reference/transaction/transactions-retrieve).

## Shape

Reutilizar a visão e o recorte da Spec 07, a busca, os agrupamentos e a distribuição por responsável. Ordenação, grupos, subtotal, elegibilidade e classificação efetiva ficam no servidor em código alcançado pelos testes. O React apresenta a projeção e controla menu, foco e requisições.

1. `Geral` / `useRevisao` (exists) envia visão, cartões, busca e categoria a `FaturaController` (exists).
2. `FaturaController` consulta `ConsultarFaturas` (exists), que lê `LeiturasFatura` (exists), aplica o recorte e monta as linhas e os totais.
3. `ConsultarFaturas` chama `RevisaoDaFatura` (exists), que preserva o resultado da busca e da categoria e projeta os grupos de cada cartão. A resposta retorna para `Geral`, `ListaDeLancamentos` e `ResumoFatura` (exists).
4. `Geral` envia o tipo desejado e a versão observada a `FaturaController`, que usa a regra de classificação (new) e `LeiturasFatura` para validar e gravar a classificação local (door 1).
5. `Geral` recebe a confirmação e consulta novamente a seleção ativa por 1–3. Os dados anteriores ao comando não substituem a nova projeção.

```mermaid
sequenceDiagram
    participant W as Geral / useRevisao
    participant API as FaturaController
    participant Q as ConsultarFaturas
    participant R as RevisaoDaFatura
    participant L as LeiturasFatura
    W->>API: 1. Visão, cartões, busca e categoria
    API->>Q: 2. Consultar a fatura aberta
    Q->>L: 2. Ler ocorrências e classificações locais
    Q->>R: 3. Projetar a revisão da seleção
    R-->>Q: 3. Linhas, grupos e subtotais
    API-->>W: 3. Projeção para ListaDeLancamentos e ResumoFatura
    W->>API: 4. Tipo pretendido e versão observada
    API->>L: 4. Validar e gravar a classificação
    API-->>W: 5. Confirmar a gravação
    W->>API: 5. Consultar a seleção ativa
```

**Changes underneath**

| Front | What changes |
| --- | --- |
| domain | `Natureza.Compra` continua sendo o dado bancário. A classificação efetiva da compra avulsa passa a alimentar `CategoriaDaFatura.De` e o rótulo da lista. TIPO-02 a TIPO-05. |
| stored data | Migração aditiva sem backfill. Compras avulsas de bases anteriores abrem em **Compra do mês**. TIPO-04. |
| readers | `FaturaController` (consulta e respostas de estorno, atribuição, divisão, desfazimento e parcelas), `ImportarCobrancas`, API web `fatura.ts`/OpenAPI e fixtures consomem `FaturaAberta`. `Geral`, `useRevisao`, `ListaDeLancamentos` e `ResumoFatura` exibem as linhas e os valores nas abas. ORG-03 a ORG-08, TIPO-03 a TIPO-09. |
| shared code | `CategoriaDaFatura.De` é usado por `LinhaDaRevisao`, `ConsultarFaturas.TotalizarPorResponsavel` e pela categoria da divisão em `ConsultarFaturas.ExibirLancamento`. `RevisaoDaFatura.Projetar` refina as linhas produzidas por `ConsultarFaturas`. `OrdenarCiclos` e `OrdenarLancamentos` também servem a catálogo/recorte e estornos sugeridos. Introduzir a ordem na projeção da lista, preservando a ordem e os critérios desses consumidores. ORG-01, ORG-07, ORG-08 e TIPO-03. |

```mermaid
erDiagram
    CONTA ||--o{ CARTAO : possui
    CARTAO ||--o{ LANCAMENTO : apresenta
    RESPONSAVEL o|--o{ CARTAO : vincula
    LANCAMENTO ||--o{ PARTE : distribui
    LANCAMENTO ||--o| CLASSIFICACAO_LOCAL : recebe
```

New: classificação local opcional e exclusiva por `(ContaId, LancamentoId)`, com referência ao lançamento da mesma conta (door 1).

```mermaid
stateDiagram-v2
    [*] --> CompraDoMes: sem classificação local
    CompraDoMes --> Recorrente: gravação confirmada
    Recorrente --> CompraDoMes: gravação confirmada
    CompraDoMes --> CompraDoMes: falha ou repetição
    Recorrente --> Recorrente: falha ou repetição
    CompraDoMes --> Inelegivel: fechamento ou correção bancária
    Recorrente --> Inelegivel: fechamento ou correção bancária
    Inelegivel --> CompraDoMes: volta a ser elegível sem classificação gravada
    Inelegivel --> Recorrente: volta a ser elegível com recorrente gravado
```

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/faturas/aberta` | Consulta atual da Spec 07. | Campos aditivos de agrupamento nos cartões e versão de tipo em linha editável, conforme Landing. | `200`, `400`, `401`, `404` conforme contrato atual. | ADM autenticada. |
| `POST /api/faturas/aberta/lancamentos/{id}/tipo` | `tipo` (`compra-do-mes` ou `recorrente`) e `versaoEsperada` inteira não negativa. O cliente usa `escrever` com o token vigente. | `tipo` e `versao` confirmados. Detalhes de erro no formato existente. | `200` salvo, `400` entrada ou token antifalsificação inválido/ausente, `401` sem sessão, `403` origem externa recusada, `404` alvo fora da conta ou inexistente, `409` versão divergente ou alvo inelegível, `500` falha inesperada. | ADM autenticada e identificada pelo servidor. |

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| 1. Classificação local | `tipos_lancamento` com PK e FK composta `(ContaId, LancamentoId)` sobre `lancamentos(ContaId, Id)`, tipo restrito a `compra-do-mes` e `recorrente`, versão positiva. Sem linha equivale a **Compra do mês**, versão `0`. Voltar para **Compra do mês** preserva a linha e o avanço da versão. Sem backfill. | Gravar em `Natureza` faria a classificação local disputar propriedade com o importador. Excluir a linha ao reverter faria uma versão `0` antiga voltar a ser válida. |
| 2. Contrato da lista | `cartoes[]` traz `banco`, `final`, `dono` e `partes`, com `tipo` (`compras`, `parcelas`), `quantidade`, `totalVisivel` e `lancamentoIds` em ordem de exibição. `bancos[]` traz `nome`, `total`, `totalVisivel` e `cartaoIds` na ordem da tela. Cada lançamento traz `dia`, a data em destaque, e `versaoTipo`, presente só na linha elegível. `tipo` exibido ganha o rótulo **Recorrente**. O comando de escrita devolve confirmação mínima. Na S1b, `partes`, `bancos` e `dia` substituíram `cartoes[].grupos`. | Substituir a lista plana quebraria consumidores existentes. Responder à gravação com uma fatura não recortada poderia substituir a visão selecionada pela Geral. |

## Criteria

### S1: Organizar a lista (P1)

Na Geral e nas abas pessoais, conferir os cartões do recorte e encontrar as cobranças pelos cabeçalhos.

**Acceptance Criteria**

1. WHEN a ADM abrir a **Geral**, uma aba pessoal ou selecionar cartões THEN o Finny SHALL mostrar apenas os cartões da visão selecionada, agrupados por banco, com o maior total integral da visão primeiro e a ordem `pt-BR` no empate. Em cada banco, o maior subtotal integral vem primeiro. O responsável vinculado desempata (**Você**, demais, **Sem responsável**), seguido da identidade canônica. Os cartões sem lançamentos ficam no fim do próprio banco. O cartão que o banco não entregou vem antes deles. A busca e a categoria preservam essa ordem (AD-030). Atribuir ou dividir uma compra em outro nome preserva a posição do cartão. Ver [Geral](captures/geral.png) e [visão pessoal](captures/visao-pessoal.png). **ORG-01**
2. WHEN houver lançamentos datados no mesmo cartão THEN o Finny SHALL mostrar a data civil e o dia da semana em `pt-BR`, datas mais recentes primeiro e valor exibido com sinal do maior para o menor em cada dia, com empate pelo ID persistido. Exemplo no mesmo dia, R$ 100, R$ 20 e −R$ 50 nessa ordem. Uma data de dezembro aparece antes de uma de janeiro do mesmo ano e depois de uma de janeiro do ano seguinte. Ver [folha da lista](captures/folha-lista.png) e [Geral a 375 px](captures/geral-375.png). **ORG-02**
3. WHEN a primeira parcela isolada tiver data de compra utilizável THEN o Finny SHALL mostrá-la no dia da compra. Da segunda em diante, e para os grupos expansíveis de parcelas e estornos, mostrar **Parcelas** / **de compras anteriores** no fim do cartão, com a data da compra nas linhas que a tenham. Abrir ou fechar o grupo preserva a posição e seu total. Ver [compra agrupada](captures/compra-agrupada.png). **ORG-03**
4. IF faltar `purchaseDate` na primeira parcela isolada THEN o Finny SHALL agrupá-la pela data civil da transação, que já sustenta a exibição atual (Q2). Usar a data civil da transação também para as compras comuns. Uma transação de cartão recebida sem `date` válido continua fora da importação e dos subtotais. Uma parcela posterior ou grupo expansível permanece em **Parcelas** mesmo quando não há `purchaseDate`. **ORG-04**
5. WHEN a ADM buscar por descrição ou valor ou escolher uma categoria THEN o Finny SHALL conservar as correspondências e as contagens atuais, exibir somente grupos com linhas visíveis e somar no cabeçalho o valor visível produzido pela revisão para cada linha. Se a busca encontrar apenas um estorno de −R$ 20 dentro de um grupo com participação líquida de R$ 80 sem filtro, o grupo expandível conserva o contexto e contribui −R$ 20 ao subtotal visível, uma vez. Ver [busca por valor](captures/lista-filtrada.png). **ORG-05**
6. WHEN a ADM limpar a busca ou a categoria THEN o Finny SHALL restaurar as linhas e os subtotais sem filtro no mesmo recorte de cartões. Quando não houver correspondências, mostrar o estado vazio atual sem cabeçalhos vazios. O subtotal visível da lista concilia com os subtotais visíveis dos cartões e dos grupos. **ORG-06**
7. WHILE houver cartão vazio, cobertura parcial ou estorno sugerido pendente, o Finny SHALL preservar os estados existentes, sem transformar indisponibilidade em zero. Os detalhes de uma compra agrupada não são somados novamente. Ao usar **Confirmar** ou **Desfazer** no ajuste de estorno existente, o Finny inclui ou remove o crédito uma vez e recalcula o subtotal do grupo, do cartão e da fatura. Conferir [estorno a confirmar](captures/compra-agrupada.png) e [ajuste confirmado](captures/estorno-confirmado.png). **ORG-07**
8. WHEN a ADM usar as ações existentes de atribuição, divisão, edição em série ou confirmação/desfazimento de estorno THEN o Finny SHALL manter o fluxo e reaplicar na lista o recorte, a busca e a categoria ativos. Os totais financeiros e a faixa de gastos conservam as regras da Spec 07, inclusive com respostas antigas em trânsito. **ORG-08**

### S1b: Lista por banco (P1)

Nova apresentação da lista da S1, aprovada no chat em 2026-12-22 (AD-031). Substitui a tabela e os cabeçalhos por dia descritos em ORG-02, ORG-03 e ORG-05. A ordem, a separação entre dias e parcelas, a busca e os valores da S1 continuam valendo. Os critérios têm números próprios para preservar as referências anteriores.

**Acceptance Criteria**

18. WHEN a ADM abrir a lista THEN o Finny SHALL mostrar um painel por banco, com nome e total, que abre e fecha por clique, toque ou teclado. O primeiro banco começa aberto, no cartão de maior subtotal, e os demais começam fechados. **ORG-09**
19. WHEN um banco estiver aberto THEN o Finny SHALL mostrar a lista de um só cartão por vez. Com um cartão visível, o final fica ao lado do nome do banco e não há seletor. Com dois ou mais, cada cartão é uma aba clara com o final e o subtotal, e a escolhida tem um traço dourado. O cartão sem lançamentos fica fora da lista, e o banco só com cartões assim também. O cartão que o banco não entregou continua visível como **Não chegou**, clicável e com o aviso no lugar da lista (AD-033). **ORG-10**
20. WHEN um cartão estiver selecionado THEN o Finny SHALL mostrar uma lista única, com as compras primeiro e as parcelas no fim, sem o menu **Compras** / **Parcelas**. O dia e o mês ficam em destaque à esquerda, uma vez por dia nas compras. As parcelas mostram ali a data da compra, quando houver. O total do dia sai da tela (AD-033). **ORG-11**
21. WHEN o cartão selecionado tiver mais de 8 lançamentos THEN o Finny SHALL mostrar os 8 primeiros e um botão com a quantidade restante, como **Mostrar mais 11**. **Mostrar menos** recolhe a lista. Trocar de cartão volta aos 8 primeiros. Uma compra agrupada conta como um lançamento, aberta ou fechada. **ORG-12**
22. WHEN a ADM buscar ou escolher uma categoria THEN o Finny SHALL abrir os bancos com resultado, selecionar um cartão que tenha resultado e mostrar todos eles, sem o corte de 8. Limpar a busca restaura o que estava aberto antes. **ORG-13**
23. WHILE a lista aberta passar da altura da tela, o Finny SHALL manter o banco e seus cartões presos no alto, para trocar de cartão ou fechar sem voltar ao começo. **ORG-14**
24. IF houver um estorno a confirmar, um aviso de gravação ou uma falha em um cartão fechado ou depois dos 8 primeiros THEN o Finny SHALL sinalizar no banco e no cartão e mostrar o lançamento ao abri-lo. **ORG-15**

### S2: Editar o tipo da compra (P1)

A ADM alterna a classificação da compra avulsa selecionada e confere seus efeitos na mesma visão.

**Acceptance Criteria**

9. WHEN a ADM abrir o seletor **Tipo** de uma compra editável, um botão em coluna própria entre o valor e o responsável, por clique, toque ou teclado THEN o Finny SHALL mostrar **Compra do mês** e **Recorrente**, com a seleção atual marcada, conforme [menu 2s](captures/menu-tipo.png) ([estrutura ARIA](captures/menu-tipo.aria.yml)). O menu informa **Vale só para esta compra.**, conforme AD-026. **Escape** fecha o menu e devolve o foco. **TIPO-01**
10. WHEN a ADM escolher o outro tipo THEN o Finny SHALL gravar imediatamente só a ocorrência selecionada, fechar o menu e confirmar a escolha após a gravação. O aviso oferece **Desfazer**, que solicita o tipo anterior com a versão recém-confirmada. Se a linha sumir do filtro ativo, o foco segue para o controle de categoria ativa ou para o aviso, com acesso por teclado ao **Desfazer**. Escolher o tipo atual fecha o menu sem gravação. **TIPO-02**
11. WHEN uma compra dividida de R$ 100, com R$ 60 para Você e R$ 40 para Gabi, passar a **Recorrente** THEN o Finny SHALL mover uma contagem de **Compras do mês** para **Parcelados e recorrentes**, refinar a lista e seus subtotais conforme o filtro ativo, mover R$ 60 e R$ 40 nas respectivas categorias de **Totais** na Geral e usar apenas a parte da pessoa na faixa da aba pessoal, limitada aos cartões selecionados. A troca inversa ou **Desfazer** devolve os mesmos valores às categorias iniciais. Busca e categoria refinam a lista, e os valores da faixa e **Totais** continuam derivados de todos os lançamentos do recorte de cartões. **TIPO-03**
12. WHEN a ADM recarregar, reiniciar o servidor ou atualizar o banco com a mesma ocorrência conciliada THEN o Finny SHALL conservar a escolha vinculada ao ID persistido. Uma base anterior à migração abre sem perder atribuições, divisões ou totais. Compras da mesma descrição no mesmo cartão ou em outro cartão mantêm o tipo próprio, inclusive cobranças importadas depois. **TIPO-04**
13. IF o alvo for parcela, estorno, encargo, agrupamento, pendência de conciliação ou ajuste em conferência, pagamento ou pertencer a ciclo fechado THEN o Finny SHALL manter o tipo existente sem seletor e recusar a gravação direta em alvo conhecido inelegível com `409`. A compra avulsa contabilizada no ciclo aberto é elegível inclusive com metadados `1/1` ou status bancário `PENDING`. Um número de parcela sem total mantém a proteção de parcela. A elegibilidade usa o domínio e o recorte persistido vigente. Se uma correção bancária tornar uma ocorrência já editada inelegível, a projeção prioriza a natureza e os metadados vigentes, oculta o seletor e preserva a classificação local armazenada. **TIPO-05**
14. IF a escrita tiver origem externa, sessão ausente, entrada ou token antifalsificação inválido, ou ID de outra conta ou inexistente THEN a API SHALL responder conforme a ordem das proteções vigentes, respectivamente `403`, `401`, `400` e `404`, sem modificar estado e sem dados do lançamento. Evidências de teste usam dados fictícios ou mascarados e logs excluem credenciais e descrições bancárias. **TIPO-06**
15. WHEN a troca ou o desfazimento for confirmado THEN o Finny SHALL conservar valor, natureza, responsável, partes, versões das atribuições e divisões, vínculo do cartão, saldo da fatura e total líquido de cada pessoa. **TIPO-07**
16. IF duas edições concorrentes ou um **Desfazer** usarem versão superada THEN o Finny SHALL rejeitar com `409`, consultar o estado vigente e mostrar aviso. Uma falha sem gravação conserva o tipo anterior. Se a resposta se perder depois da gravação e a categoria ativa esconder a linha, consultar em segundo plano a fatura aberta sem os filtros de revisão para confirmar o tipo e a versão pelo ID da ocorrência. Essa leitura serve à confirmação, e somente a consulta da seleção ativa alimenta a tela. Se a ocorrência já estiver fora da fatura aberta ou a consulta também falhar, avisar que a edição não pôde ser confirmada. Repetir a mesma versão e o mesmo tipo já confirmado pode resultar em conflito e leitura de confirmação, sem duplicar linhas ou avançar a versão novamente. **TIPO-08**
17. WHEN a gravação coincidir com troca de aba, cartão, busca ou categoria THEN o Finny SHALL atualizar a seleção ativa e descartar respostas obsoletas da consulta. Se a gravação for confirmada e a consulta falhar, informar que o recorte precisa ser recarregado e oferecer nova consulta da seleção ativa. Conferir as jornadas em 1280 × 900 e 375 × 844, inclusive as falhas. **TIPO-09**

## Out of scope

| Excluded | Why |
| --- | --- |
| Faturas fechadas ou previstas, calendário, **Últimas parcelas**, **Copiar resumo**, limites, **Pix e outros**, lançamentos manuais, importação de dados fictícios na conta e edição em lote. | Jornadas próprias no roteiro. A 07.1 atua nos controles do canvas que correspondem à fatura em aberto do Finny. AD-017 e AD-023 delimitam as jornadas anteriores. |
| Compartilhamento e edição delegada. | Specs 09 e 10 definem o acesso delegado. A 07.1 aplica a sessão ADM vigente. |
| Classificação automática de outras cobranças da mesma loja. | A troca de tipo vale para a compra selecionada, conforme AD-026. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Alcance da escolha (Q1) | Só a ocorrência selecionada. O menu informa **Vale só para esta compra.** | AD-026 registra a mudança em relação à versão publicada. | y |
| Primeira parcela sem data original (Q2) | Usar o dia da transação se faltar a data original da compra, sem criar grupo **Sem data**. | O contrato da Pluggy exige a data da transação, e a importação só persiste transações com essa data utilizável. O fallback coincide com a data que o Finny já exibe. Na conferência do banco local, nenhuma parcela veio sem a data original. | y - AD-028 |
| Proteções e dados de conferência (Q3) | Aplicar as proteções de **Must never**. Usar fixtures fictícias nos testes e manter a conta com seus próprios dados. | Preserva a fatura da ADM e permite testar ausência de data, recortes e escrita concorrente. | y |

**Open questions:** none.

## Answers

- Q1 · Alcance da troca de tipo: "1- é isso msm, pode fazer assim" - criteria 9, 10, 12 / AD-026 / Out of scope.
- Q2 · Diferença em relação ao pedido de ordenação: "2 - QUal a diferença do que eu falei?" - esclarecimento solicitado / criteria 1 a 4.
- Q2 · Evidência de compras sem data na integração: "Mas pq teria uma compra sem data? Tem isso no retorno do pluggy?" - criterion 4 / External behavior.
- Q2 · Registro da data da transação como proteção, sem grupo **Sem data**, após a conferência do banco local: "Pode registrar" - criterion 4 / AD-028.
- Q3 · Proteções da edição e dados fictícios: "3 - Ok." - criteria 7, 12, 14, 15, 16 e 17 / Must never.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| **Vale também para as próximas cobranças desta loja neste cartão.** e confirmação que menciona as próximas cobranças. | **Vale só para esta compra.** O aviso confirma a edição da cobrança selecionada. | y - AD-026 |
| Outros controles e estados de jornadas futuras nos quadros da Geral e da aba pessoal. | Aplicam-se os recortes já aprovados e o roteiro de entregas. | y - AD-017, AD-023 |

| **Seu cartão** ou **Cartão de Gabi** abaixo do nome do cartão também na Geral. | Igual ao canvas, embaixo do nome do banco e com o vencimento. | y - AD-031, AD-033 |
| Bancos em ordem alfabética e cartões por responsável e final. | Banco com maior total primeiro, maior subtotal em cada banco, responsável no empate e vazios fora da lista. | y - AD-030, AD-033 |
| Lista com todos os cartões empilhados em tabela e um cabeçalho por dia com o total. | Painel por banco, um cartão por vez, lista única com as parcelas no fim e data em destaque. O canvas recebeu essa mudança em 2026-12-22. | y - AD-031, AD-033 |
| Valor e responsável à direita da linha a 375 px, com o tipo abaixo do nome. | Nome e valor em cima, tipo e responsável lado a lado embaixo. O canvas recebeu essa mudança em 2026-12-22. | y - AD-033 |

Q2 está resolvida pela AD-028: a primeira parcela isolada sem a data original da compra usa a data da transação.

## Resultado da S1

ORG-01 a ORG-08 implementados. Aguarda o teste do usuário. [Entrega e verificação](../../../docs/entregas.md#s1--organizar-a-lista)

- O contrato ganhou `cartoes[].grupos`, e `cartoes[].lancamentos` passou a vir na mesma ordem dos grupos.
- A ordem por total do banco e subtotal vale para os cartões da lista. O filtro de cartões e Configurações continuam por banco e final.
- Em **Parcelas**, o maior valor também vem primeiro, como no canvas.
- O estorno de uma compra parcelada fica em **Parcelas** mesmo quando é o 1º, porque a data da compra não é a do crédito.

## Resultado da S1b

ORG-09 a ORG-15 implementados, com o canvas atualizado antes. [Entrega e verificação](../../../docs/entregas.md#s1b--lista-por-banco)

- Um lançamento sinalizado escolhe a parte que abre primeiro e aparece mesmo depois do 8º. Ele continua à vista depois de resolvido, para a ADM ver o resultado.
- **Mostrar lançamento** abre o banco, o cartão e a parte da compra que o filtro escondia.
- A data mostra o ano quando a compra tem um ano ou mais.

## Resultado da S2

TIPO-01 a TIPO-09 implementados. [Entrega e verificação](../../../docs/entregas.md#s2--editar-o-tipo-da-compra)

- O menu fica abaixo do nome da compra, como no quadro 2s.
- Sem resposta do servidor, a tela lê a fatura aberta sem filtros. Se ainda não der para saber, oferece **Conferir tipo** e **Repetir troca**.

## Correções no teste do usuário

- **Cartão vazio mostrado como “Não chegou” (ORG-10), 2026-12-22.** Na Geral, uma cobrança pendente de um cartão tirava o zero confirmado dos outros cartões da mesma conta de crédito. Agora cada cartão considera só as pendências que o afetam, como já ocorria nas abas. Uma pendência sem final continua afetando a conta inteira. [Correção e verificação](../../../docs/entregas.md#correção--cartão-vazio-na-geral)
- **Pendente de decisão.** Quando uma cobrança pendente antiga deixa de contar. As de meses anteriores ainda deixam a Geral parcial.
- **Layout ajustado da lista (AD-033), aprovado em 2026-12-22 e levado ao canvas. Falta implementar.** Os critérios 9 e 19 a 22 descrevem o resultado esperado, e as capturas já mostram a versão nova.
  - Linha em 1280 px: data, nome, valor, **Tipo** e **Responsável**. A compra editável tem botão no tipo. Parcela, estorno e encargo têm só etiqueta.
  - Linha em 375 px: nome e valor em cima, tipo e responsável lado a lado embaixo.
  - O dono e o vencimento do cartão ficam embaixo do nome do banco e acompanham a aba escolhida.
  - O cartão vazio continua no filtro de cartões e em **Configurações**. Se nenhum cartão tiver lançamentos, vale o estado vazio do quadro 3h.
  - No código, a mudança começa em `ListaPorBanco.tsx`, `CartaoDaFatura.tsx` e `MenuDoTipo.tsx`. A ordem continua em `ListaPorBanco.cs`. Revisar os testes de `organizar-lista.spec.ts` e `classificar-compra.spec.ts`.

## Sources

- Pedido da Spec 07.1 - binding - duas fatias, preservação do design e documentação antes da implementação.
- [Canvas publicado do Finny](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5) - binding - versão de 2026-12-22, observada no Claude. Capturas abaixo renderizadas da cópia `design/finny-canvas/project` do commit `5cefcbf`, com dados fictícios.
- ![Geral por cartão e dia](captures/geral.png) - binding - ordem e grupos da lista. [ARIA](captures/geral.aria.yml)
- ![Geral a 375 px](captures/geral-375.png) - binding - composição em largura estreita. [ARIA](captures/geral-375.aria.yml)
- ![Visão pessoal](captures/visao-pessoal.png) - binding - faixa e lista por cartão. [ARIA](captures/visao-pessoal.aria.yml)
- ![Lista filtrada](captures/lista-filtrada.png) - binding - busca e subtotal visível. [ARIA](captures/lista-filtrada.aria.yml)
- ![Compra agrupada aberta, estorno a confirmar](captures/compra-agrupada.png) - binding - parcelas, estornos e crédito em conferência. [ARIA](captures/compra-agrupada.aria.yml)
- ![Ajuste de estorno confirmado](captures/estorno-confirmado.png) - binding - crédito contabilizado e **Desfazer**. [ARIA](captures/estorno-confirmado.aria.yml)
- ![Menu de tipo aberto](captures/menu-tipo.png) - binding - opções e alcance publicado. [ARIA](captures/menu-tipo.aria.yml)
- ![Cartão com muitos lançamentos](captures/lista-longa.png) - binding - corte em 8 e **Mostrar mais**. [ARIA](captures/lista-longa.aria.yml)
- ![Folha de estilo da lista](captures/folha-lista.png) - binding - variações de cabeçalho, cartão e tipo. [ARIA](captures/folha-lista.aria.yml)
- [Plano da Spec 07](../fatura-por-responsavel/plan.md) e [roteiro de entregas](../../../docs/entregas.md#sequência-da-spec-07) - binding - dependência da S3 e projeção da S2b.

## Handoff

Começar pela projeção da lista em `ConsultarFaturas` e `RevisaoDaFatura`, com os testes dos critérios ORG. Renderizar o resultado em `ListaDeLancamentos`. Na segunda fatia, percorrer o comando de tipo até `LeiturasFatura` e verificar a confirmação na lista e nas categorias de `ResumoFatura`. Os comandos existentes permanecem com suas verificações de integração.

Na implementação, executar os testes da API em SQLite temporário, incluindo abertura de uma base da Spec 07, gravação concorrente e reimportação simulada. Conferir o build e as jornadas Playwright. Identificar cenários pelos IDs ORG e TIPO. Comparar as duas larguras com as capturas e fazer uma revisão independente da implementação após as duas fatias.

```powershell
dotnet test api/Finny.slnx
npm.cmd --prefix web run build
node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list
```
