# Spec 07.1 · Organizar e classificar a fatura

**Approved**: 2026-12-22 - user: "Aprovo, pode começar" (plano completo, com início pela S1). S3 em 2026-12-22 - user: "pode fazer oq vc achar bom"
**Settled mid-build:** ordem dos bancos por total e dos cartões por subtotal, com os vazios no fim do banco (AD-030). Lista por banco, com um cartão por vez e a data em destaque (AD-031).
**Review:** 2026-12-22, sem defeito grave. [Revisão](review.md) S3 revisada no commit `3b9c837`, sem defeito alto ou médio. [Revisão da S3](review.md#revisão-da-s3)
**Fix pass:** 2026-12-22, cinco achados corrigidos. S3: done - bolinha em nome ambíguo e medidas do canvas. Restam o botão de fechar e o foco inicial, no [resultado](#resultado-da-s3).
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

1. WHEN a ADM abrir a **Geral**, uma aba pessoal ou selecionar cartões THEN o Finny SHALL mostrar apenas os cartões da visão selecionada, agrupados por banco, com o maior total integral da visão primeiro e a ordem `pt-BR` no empate. Em cada banco, os cartões ficam juntos por responsável, a partir de quem tem o cartão de maior subtotal integral, e do maior para o menor em cada pessoa (AD-039). No empate, **Você** vem primeiro e **Sem responsável**, por último, seguido da identidade canônica. Os cartões sem lançamentos ficam no fim do próprio banco. O cartão que o banco não entregou vem antes deles. A busca e a categoria preservam essa ordem (AD-030). Atribuir ou dividir uma compra em outro nome preserva a posição do cartão. Ver [Geral](captures/geral.png) e [visão pessoal](captures/visao-pessoal.png). **ORG-01**
2. WHEN houver lançamentos datados no mesmo cartão THEN o Finny SHALL mostrar a data civil e o dia da semana em `pt-BR`, datas mais recentes primeiro e valor exibido com sinal do maior para o menor em cada dia, com empate pelo ID persistido. Exemplo no mesmo dia, R$ 100, R$ 20 e −R$ 50 nessa ordem. Uma data de dezembro aparece antes de uma de janeiro do mesmo ano e depois de uma de janeiro do ano seguinte. Ver [folha da lista](captures/folha-lista.png) e [Geral a 375 px](captures/geral-375.png). **ORG-02**
3. WHEN a primeira parcela isolada tiver data de compra utilizável THEN o Finny SHALL mostrá-la no dia da compra. Da segunda em diante, e para os grupos expansíveis de parcelas e estornos, mostrar **Parcelas** / **de compras anteriores** no fim do cartão, com a data da compra nas linhas que a tenham, da mais recente para a mais antiga e, na mesma data, do maior valor para o menor (AD-043). Abrir ou fechar o grupo preserva a posição e seu total. Ver [compra agrupada](captures/compra-agrupada.png). **ORG-03**
4. IF faltar `purchaseDate` na primeira parcela isolada THEN o Finny SHALL agrupá-la pela data civil da transação, que já sustenta a exibição atual (Q2). Usar a data civil da transação também para as compras comuns. Uma transação de cartão recebida sem `date` válido continua fora da importação e dos subtotais. Uma parcela posterior ou grupo expansível permanece em **Parcelas** mesmo quando não há `purchaseDate`. **ORG-04**
5. WHEN a ADM buscar por descrição ou valor ou escolher uma categoria THEN o Finny SHALL conservar as correspondências e as contagens atuais, exibir somente grupos com linhas visíveis e somar no cabeçalho o valor visível produzido pela revisão para cada linha. Se a busca encontrar apenas um estorno de −R$ 20 dentro de um grupo com participação líquida de R$ 80 sem filtro, o grupo expandível conserva o contexto e contribui −R$ 20 ao subtotal visível, uma vez. Ver [busca por valor](captures/lista-filtrada.png). **ORG-05**
6. WHEN a ADM limpar a busca ou a categoria THEN o Finny SHALL restaurar as linhas e os subtotais sem filtro no mesmo recorte de cartões. Quando não houver correspondências, mostrar o estado vazio atual sem cabeçalhos vazios. O subtotal visível da lista concilia com os subtotais visíveis dos cartões e dos grupos. **ORG-06**
7. WHILE houver cartão vazio, cobertura parcial ou estorno sugerido pendente, o Finny SHALL preservar os estados existentes, sem transformar indisponibilidade em zero. Os detalhes de uma compra agrupada não são somados novamente. Ao usar **Confirmar** ou **Desfazer** no ajuste de estorno existente, o Finny inclui ou remove o crédito uma vez e recalcula o subtotal do grupo, do cartão e da fatura. Conferir [estorno a confirmar](captures/compra-agrupada.png) e [ajuste confirmado](captures/estorno-confirmado.png). **ORG-07**
8. WHEN a ADM usar as ações existentes de atribuição, divisão, edição em série ou confirmação/desfazimento de estorno THEN o Finny SHALL manter o fluxo e reaplicar na lista o recorte, a busca e a categoria ativos. Os totais financeiros e a faixa de gastos conservam as regras da Spec 07, inclusive com respostas antigas em trânsito. **ORG-08**

### S1b: Lista por banco (P1)

Nova apresentação da lista da S1, aprovada no chat em 2026-12-22 (AD-031). Substitui a tabela e os cabeçalhos por dia descritos em ORG-02, ORG-03 e ORG-05. A ordem, a separação entre dias e parcelas, a busca e os valores da S1 continuam valendo. Os critérios têm números próprios para preservar as referências anteriores.

**Acceptance Criteria**

18. WHEN a ADM abrir a lista THEN o Finny SHALL mostrar um painel por banco, com nome e total, que abre e fecha por clique, toque ou teclado. Todos os bancos começam fechados (AD-036). Ao abrir, o primeiro cartão do banco já vem aberto (AD-038). **ORG-09**
19. WHEN um banco estiver aberto THEN o Finny SHALL mostrar todos os cartões dele com lançamentos. Com dois ou mais, cada cartão é um bloco com o final, o dono, o vencimento e o subtotal, que abre e fecha sem mexer nos outros, e o painel mostra quantos são, como **6 cartões** (AD-038). Com um só, a lista aparece direto e o final fica ao lado do nome do banco. O cartão sem lançamentos fica fora da lista, e o banco só com cartões assim também. O cartão que o banco não entregou continua visível como **Não chegou**, com o aviso no lugar da lista (AD-033). **ORG-10**
20. WHEN um cartão estiver aberto THEN o Finny SHALL mostrar uma lista única, com as compras primeiro e as parcelas no fim, sem o menu **Compras** / **Parcelas**. Acima dela ficam os títulos **Data**, **Compra**, **Valor**, **Tipo** e **Responsável**, que somem até 700 px (AD-038). O dia e o mês ficam em destaque à esquerda, uma vez por dia nas compras. As parcelas mostram ali a data da compra, quando houver. O total do dia sai da tela (AD-033). A divisória aparece só na troca de dia (AD-037). **ORG-11**
21. WHEN um cartão tiver mais de 10 lançamentos THEN o Finny SHALL mostrar os 10 primeiros e um botão com a quantidade restante, como **Mostrar mais 9** (AD-038). **Mostrar menos** recolhe a lista. Fechar o cartão volta aos 10 primeiros. Uma compra agrupada conta como um lançamento, aberta ou fechada. **ORG-12**
22. WHEN a ADM buscar ou escolher uma categoria THEN o Finny SHALL abrir os bancos e os cartões com resultado e mostrar todos eles, sem o corte de 10. Limpar a busca restaura o que estava aberto antes. **ORG-13**
23. WHILE a lista de um cartão passar da altura da tela, o Finny SHALL manter o topo do cartão preso no alto, para fechar sem voltar ao começo. No banco com um só cartão, quem fica preso é o topo do banco. **ORG-14**
24. IF houver um estorno a confirmar, um aviso de gravação ou uma falha em um cartão fechado ou depois dos 10 primeiros THEN o Finny SHALL sinalizar no banco e no cartão e mostrar o lançamento ao abri-lo. **ORG-15**
25. WHEN o Finny mostrar um banco ou um cartão THEN ele SHALL usar o nome curto do banco conhecido, como **Itaú**, **Inter** ou **Nubank**, e o final por extenso, como **Final 0088**, na Geral, nos filtros, nos avisos e em Configurações. Um banco desconhecido mantém o nome da origem. **ORG-16**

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

### S3: Visual novo do canvas (P1)

**Aprovada e implementada em 2026-12-22.** [Resultado](#resultado-da-s3). Leva ao app as cores, os cabeçalhos e as bolinhas da AD-040. Só a aparência muda. O contrato da API, a ordem, os valores e as ações continuam como estão.

A leitura parte de `web/src/app/style.css`, que recebe as cores do canvas como variáveis. `configuracoes.css` e `login.css` usam as mesmas variáveis. `Banco.tsx` dá a cor do banco, e um componente novo em `web/src/shared/ui`, `Pessoa`, dá a inicial e a cor de cada responsável. Eles atendem `ListaPorBanco`, `CartaoDaFatura`, `MenuDoTipo`, `MenuDoResponsavel`, `JanelaDaDivisao`, `FiltroDeCartoes`, `Totais`, em `Geral.tsx`, `Configuracoes` e `FaixaDoCartao`. A regra da inicial e da cor só existe na tela, por isso o teste fica na interface.

**Acceptance Criteria**

26. The Finny SHALL usar na Geral, nas abas pessoais, em Configurações, nas janelas e na entrada as cores de texto, linha, fundo e situação de [finny.css](../../../design/finny-canvas/project/finny.css), como `#2B2B31` em valores e títulos, `#4A4A53` no nome da compra e `#F2F2F7` no fundo da página. Ver [Geral](captures/geral.png) e [Geral a 375 px](captures/geral-375.png). **VIS-01**
27. WHEN a lista mostrar um banco THEN o Finny SHALL usar no topo o fundo claro, o nome em tom médio e a amostra em degradê desse banco, e no bloco do cartão o final na mesma cor. O C6 e os bancos desconhecidos usam o cinza de **Outro banco**. A cor cheia fica só nas faixas de Configurações e na entrada. Ver [lista longa](captures/lista-longa.png). **VIS-02**
28. WHEN a lista mostrar o tipo de um lançamento THEN o Finny SHALL usar a mesma cor no botão e na etiqueta: azul em **Compra do mês**, roxo em **Recorrente**, vinho em parcela, verde em estorno e cinza em encargo. O texto continua visível em todos. Ver [menu de tipo](captures/menu-tipo.png) e [compra agrupada](captures/compra-agrupada.png). **VIS-03**
29. WHEN o Finny mostrar um responsável na lista, no dono do bloco do cartão, nos menus de responsável e **Mover para**, em **Totais** ou em Configurações THEN ele SHALL mostrar ao lado do nome uma bolinha com a inicial e a cor da pessoa. A compra dividida mostra as duas. **Vários responsáveis** e **Sem responsável** ficam sem bolinha. A bolinha fica fora do nome lido pelo leitor de tela. **VIS-04**
30. The Finny SHALL dar as seis cores na ordem dos responsáveis, com **Você** primeiro, e repetir a partir da sétima pessoa. A mesma pessoa tem a mesma cor na Geral, nas abas e em Configurações. IF duas pessoas tiverem a mesma inicial, sem contar acento e maiúscula, THEN cada uma SHALL mostrar duas letras, como **Ad** e **An**. **VIS-05**
31. The Finny SHALL usar o mesmo estilo de título de coluna em **Totais** e na lista: 40 px de altura, 12 px, peso 600 e fundo `#F4F4F8`. Banco, cartão e seção seguem as medidas de [Cabeçalhos](../../../design/finny-canvas/project/Main.dc.html). **VIS-06**
32. The Finny SHALL manter os textos, as colunas, as linhas e os valores de **Totais**, inclusive `R$ 0,00` onde o canvas mostra um traço. Os demais textos do app também ficam iguais. **VIS-07**
33. WHILE a tela tiver 375 px, o Finny SHALL mostrar tipo e responsável lado a lado, com 44 px de altura e sem rolagem lateral da página. Foco, menus, janelas, arraste e topo preso continuam funcionando nas duas larguras. **VIS-08**

**Verificação.** Testes novos para VIS-02 a VIS-05 e VIS-07, a suíte completa da interface e o build. Conferência no navegador em 1280 × 900 e 375 × 844, ao lado das capturas e dos quadros [1](../../../design/finny-canvas/project/Finny-1-Cartoes.dc.html), [2b](../../../design/finny-canvas/project/Finny-2b-Dividir.dc.html), [2f](../../../design/finny-canvas/project/Finny-2f-Menu-Pessoa.dc.html), [2o](../../../design/finny-canvas/project/Finny-2o-Divisao-Aplicada.dc.html), [2q](../../../design/finny-canvas/project/Finny-2q-Escolher-Parcelas.dc.html) e [6](../../../design/finny-canvas/project/Finny-6-Entrar.dc.html). Depois, uma revisão independente e uma rodada de correções. O servidor não muda.

**Break the plan da S3:** dispensado. A fatia não grava dados, não chama terceiros e não muda o contrato.

**Decisões da S3** (AD-042)

- O destaque dourado do responsável que não é o dono do cartão sai. A bolinha mostra de quem é a compra. O teste do destaque passa a conferir a bolinha.
- A 375 px, a compra dividida continua com **Você e Gabi**, mesmo que o nome apareça cortado ao lado das duas bolinhas.
- A cor segue a ordem alfabética dos responsáveis. Cadastrar uma pessoa pode mudar a cor de outra.
- Os ajustes da AD-035 à AD-041 e este plano entram em um commit próprio, antes do commit da S3.

## Out of scope

| Excluded | Why |
| --- | --- |
| Faturas fechadas ou previstas, calendário, **Últimas parcelas**, **Copiar resumo**, limites, **Pix e outros**, lançamentos manuais, importação de dados fictícios na conta e edição em lote. | Jornadas próprias no roteiro. A 07.1 atua nos controles do canvas que correspondem à fatura em aberto do Finny. AD-017 e AD-023 delimitam as jornadas anteriores. |
| Compartilhamento e edição delegada. | Specs 09 e 10 definem o acesso delegado. A 07.1 aplica a sessão ADM vigente. |
| Na S3: meses e calendário, **Copiar resumo**, **Pix e outros**, **Adicionar lançamento**, seleção em lote, detalhe da compra, **Última parcela**, sugestões e lembretes, limites, **Quem acessa**, **Novo responsável** e o botão de configurar pessoa. | Estão no canvas e ainda não existem no app. A S3 muda só a aparência. |
| Figurinhas para cada pessoa escolher no lugar da bolinha. | Ideia do usuário para o futuro, ainda sem spec (AD-042). |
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
- S3 · Destaque dourado, compra dividida a 375 px, cor das pessoas e separação dos commits, com as recomendações apresentadas: "pode fazer oq vc achar bom, essas bolinhas no futuro iremos disponibilizar figurinhas pras pessoas esoclherem" - criteria 29, 30, 32 / AD-042 / Out of scope.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| **Vale também para as próximas cobranças desta loja neste cartão.** e confirmação que menciona as próximas cobranças. | **Vale só para esta compra.** O aviso confirma a edição da cobrança selecionada. | y - AD-026 |
| Outros controles e estados de jornadas futuras nos quadros da Geral e da aba pessoal. | Aplicam-se os recortes já aprovados e o roteiro de entregas. | y - AD-017, AD-023 |

| **Seu cartão** ou **Cartão de Gabi** abaixo do nome do cartão também na Geral. | Igual ao canvas, no bloco do cartão e com o vencimento. Com um só cartão, embaixo do nome do banco. | y - AD-031, AD-038 |
| Bancos em ordem alfabética e cartões por responsável e final. | Banco com maior total primeiro. Em cada banco, cartões juntos por responsável, a partir do cartão de maior valor, e vazios fora da lista. O canvas recebeu essa mudança em 2026-12-22. | y - AD-030, AD-033, AD-039 |
| Lista com todos os cartões empilhados em tabela e um cabeçalho por dia com o total. | Painel por banco, um bloco por cartão, lista única com as parcelas no fim e data em destaque. O canvas recebeu essa mudança em 2026-12-22. | y - AD-031, AD-033, AD-038 |
| Divisória entre todas as linhas. | Divisória só na troca de dia. O canvas recebeu essa mudança em 2026-12-22. | y - AD-037 |
| Primeiro banco aberto ao entrar. | Todos os bancos fechados. O canvas recebeu essa mudança em 2026-12-22. | y - AD-036 |
| **•• 2345** e nome do banco sublinhado ao passar o mouse. | **Final 2345** e nome sem sublinhado. O canvas recebeu essa mudança em 2026-12-22. | y - AD-035 |
| Valor e responsável à direita da linha a 375 px, com o tipo abaixo do nome. | Nome e valor em cima, tipo e responsável lado a lado embaixo. O canvas recebeu essa mudança em 2026-12-22. | y - AD-033 |
| **Dividida** na compra dividida a 375 px. | **Você e Gabi**, com as duas bolinhas. | y - AD-042 |
| Traço no valor zerado de **Totais**, que some a 375 px. | `R$ 0,00`, como hoje, nas duas larguras. | y - AD-042 |

Q2 está resolvida pela AD-028: a primeira parcela isolada sem a data original da compra usa a data da transação.

Em 22/12/2026, depois dos ajustes no app, o canvas recebeu novas cores, cabeçalhos padronizados e uma limpeza (AD-040 e AD-041). A S3 levou essas cores ao app. As capturas deste plano mostram o canvas atual. [Detalhes](../../../docs/entregas.md#ajuste--cores-e-limpeza-do-canvas)

## Resultado da S1

ORG-01 a ORG-08 implementados. Aprovados pelo usuário em 2026-12-22, “ja validei esta certo”. [Entrega e verificação](../../../docs/entregas.md#s1--organizar-a-lista)

- O contrato ganhou `cartoes[].grupos`, e `cartoes[].lancamentos` passou a vir na mesma ordem dos grupos.
- A ordem por total do banco e subtotal vale para os cartões da lista. O filtro de cartões e Configurações continuam por banco e final.
- Em **Parcelas**, o maior valor também vinha primeiro, como no canvas. A AD-043 trocou essa ordem pela data da compra.
- O estorno de uma compra parcelada fica em **Parcelas** mesmo quando é o 1º, porque a data da compra não é a do crédito.

## Resultado da S1b

ORG-09 a ORG-15 implementados, com o canvas atualizado antes. [Entrega e verificação](../../../docs/entregas.md#s1b--lista-por-banco)

- Um lançamento sinalizado aparece mesmo depois do 10º. Ele continua à vista depois de resolvido, para a ADM ver o resultado.
- **Mostrar lançamento** abre o banco e o cartão da compra que o filtro escondia.
- A data mostra o ano quando a compra tem um ano ou mais.

## Resultado da S2

TIPO-01 a TIPO-09 implementados. [Entrega e verificação](../../../docs/entregas.md#s2--editar-o-tipo-da-compra)

- O menu fica em coluna própria, antes do responsável. Em 375 px, os dois ficam lado a lado embaixo do nome (AD-033).
- Sem resposta do servidor, a tela lê a fatura aberta sem filtros. Se ainda não der para saber, oferece **Conferir tipo** e **Repetir troca**.

## Resultado da S3

Os critérios 26 a 33 estão no app. O servidor não mudou.

- As cores, as medidas e os cabeçalhos do canvas são variáveis e regras de `style.css`, usadas também por `configuracoes.css` e `login.css`.
- `Pessoa.tsx` decide a inicial e a cor. A letra da bolinha é desenhada pelo CSS e fica fora do texto da página e do leitor de tela.
- O bloco do cartão mostra a bolinha do dono. O topo do banco com um só cartão mostra só o texto, como no canvas.
- O teste do destaque dourado (ORG-11) passou a conferir a bolinha, como combinado. Nenhuma outra expectativa antiga mudou.

**Correções da revisão.**

- Um nome que serve para uma pessoa e para uma divisão, como **Ana e Gabi**, fica sem bolinha. Antes podia mostrar a pessoa errada.
- A janela **Só esta parcela** / **Todas as parcelas** tem a largura, os ícones e o rodapé do canvas.
- Em 375 px, as categorias ficam em uma linha que rola para o lado, e o valor da fatura tem o tamanho do canvas.
- As cores da busca e da contagem, os algarismos dos totais, o espaço entre letras, as setas, as bandeiras e as alturas do menu do tipo e da janela de divisão seguem o canvas.

**Diferenças em relação ao canvas.**

- A janela das parcelas não tem o botão de fechar do quadro `2q`. Seria um controle novo, e a AD-016 define três opções. O usuário aprovou a entrega sem ele.
- **Editar divisão** abre com o foco no valor, como antes. No quadro `2b`, o foco está no botão de fechar.

**Verificação.** Passaram 179 testes da interface com dados fictícios e o build da web, que inclui a checagem TypeScript. Os 291 testes do servidor passaram antes da S3 e o servidor não mudou depois. A tela foi conferida em 1280 × 900 e 375 × 844. Falta conferir com a fatura real e em um celular.

## Correções no teste do usuário

- **Cartão vazio mostrado como “Não chegou” (ORG-10), 2026-12-22.** Na Geral, uma cobrança pendente de um cartão tirava o zero confirmado dos outros cartões da mesma conta de crédito. Agora cada cartão considera só as pendências que o afetam, como já ocorria nas abas. Uma pendência sem final continua afetando a conta inteira. [Correção e verificação](../../../docs/entregas.md#correção--cartão-vazio-na-geral)
- **Pendente de decisão.** Quando uma cobrança pendente antiga deixa de contar. As de meses anteriores ainda deixam a Geral parcial.
- **Layout ajustado da lista (AD-033), aprovado em 2026-12-22 e levado ao canvas. Implementado.** Os critérios 9 e 19 a 22 descrevem o resultado, e as capturas mostram o canvas. [Entrega e verificação](../../../docs/entregas.md#ajuste--layout-da-lista-por-banco)
  - Linha em 1280 px: data, nome, valor, **Tipo** e **Responsável**. A compra editável tem botão no tipo. Parcela, estorno e encargo têm só etiqueta.
  - Linha em 375 px: nome e valor em cima, tipo e responsável lado a lado embaixo.
  - O dono e o vencimento do cartão ficavam embaixo do nome do banco e acompanhavam a aba escolhida. A AD-038 os levou ao bloco do cartão.
  - O cartão vazio continua no filtro de cartões e em **Configurações**. Se nenhum cartão tiver lançamentos, vale o estado vazio do quadro 3h.
  - O responsável fica em destaque quando a compra inteira é de alguém que não é o dono do cartão. A S3 troca esse destaque pela bolinha (AD-042).

- **Blocos por cartão e ordem por responsável (AD-035 a AD-039), aprovados em 2026-12-22 e levados ao canvas. Implementados.** Os critérios 1, 18 a 25 e as capturas descrevem o resultado. [Entrega e verificação](../../../docs/entregas.md#ajuste--blocos-por-cartão)

## Sources

- Pedido da Spec 07.1 - binding - duas fatias, preservação do design e documentação antes da implementação.
- [Canvas publicado do Finny](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5) - binding - versão de 2026-12-22, observada no Claude. Capturas abaixo renderizadas da cópia `design/finny-canvas/project` após a AD-041, com dados fictícios.
- ![Geral por cartão e dia](captures/geral.png) - binding - ordem e grupos da lista. [ARIA](captures/geral.aria.yml)
- ![Geral a 375 px](captures/geral-375.png) - binding - composição em largura estreita. [ARIA](captures/geral-375.aria.yml)
- ![Visão pessoal](captures/visao-pessoal.png) - binding - faixa e lista por cartão. [ARIA](captures/visao-pessoal.aria.yml)
- ![Lista filtrada](captures/lista-filtrada.png) - binding - busca e subtotal visível. [ARIA](captures/lista-filtrada.aria.yml)
- ![Compra agrupada aberta, estorno a confirmar](captures/compra-agrupada.png) - binding - parcelas, estornos e crédito em conferência. [ARIA](captures/compra-agrupada.aria.yml)
- ![Ajuste de estorno confirmado](captures/estorno-confirmado.png) - binding - crédito contabilizado e **Desfazer**. [ARIA](captures/estorno-confirmado.aria.yml)
- ![Menu de tipo aberto](captures/menu-tipo.png) - binding - opções e alcance publicado. [ARIA](captures/menu-tipo.aria.yml)
- ![Cartão com muitos lançamentos](captures/lista-longa.png) - binding - corte em 10 e **Mostrar mais**. [ARIA](captures/lista-longa.aria.yml)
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
