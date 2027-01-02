# Spec 07.2 · Lançamentos manuais e Pix e outros

[Índice do Finny](../../../README.md) · [Estado do projeto](../../STATE.md#handoff) · [Roteiro](../../../docs/entregas.md#lançamentos-manuais-e-pix-e-outros)

**Approved**: 2026-12-22 - user: "Aprovo o plano em .specs/features/lancamentos-manuais/plan.md, incluindo as linhas de Assumptions como recomendadas."
**Settled mid-build:** S3 - o **Desfazer** do aviso depois de **Este e os próximos** (criterion 21) precisava do estado anterior do gasto e dos próximos. Entraram a tabela `edicoes_recorrencia` (door 4) e a rota `alcance/desfazer`. S5 - o que é editado com a repetição parada vale para os próximos se ela voltar no mesmo mês. Uma repetição anual que volta continua anual, porque o **Desfazer** usa a mesma troca (criterion 27). S4 - `POST /api/responsaveis` também responde `404` antes da primeira leitura. O nome repetido é comparado sem acento nem maiúsculas, e **Você** conta como nome usado (criterion 24).
**Review:** sent at f7ff39c
**Fix pass:** done - **Desfazer divisão** devolve aos próximos o responsável ou a divisão que tinham, mesmo quando o mês é de outra pessoa (criterion 21). A tela segue os quadros 3, 4c a 4h no ícone do erro, no texto de **Tipo** e da dica, no giro, na linha recém-adicionada e na largura de **Novo**.
**Break the plan:** round 1 - critical: 1, high: 3 - resposta perdida ainda duplicava o gasto: o ID passa a ser conferido antes do vencimento, e a janela trava os campos até confirmar (criteria 4 e 13). Fatura zerada ou indisponível escondia o Pix: as condições da tela e do servidor entraram em **Changes underneath** (criterion 7). Gasto cadastrado na aba de outra pessoa sumia: a tela volta para a Geral, como no canvas (criterion 2). Remover prometia detectar mudança em outra aba sem ter como: deixa de depender de versão, porque conserva tudo e pode ser desfeito (criteria 10 e 11). Depois da rodada, as respostas do usuário tiraram o vínculo entre Pix e vencimento e incluíram a repetição (criteria 2, 5, 11 e 17 a 20). Essa parte não passou por outra rodada, porque a skill prevê uma só.

## Problem

O Finny só conhece o que os bancos enviam dos cartões. Um gasto pago por Pix, dinheiro ou boleto não aparece em lugar nenhum, então quem divide as contas pelo Finny precisa somar esses gastos à parte e lembrar de quem é cada um. O pedido não traz números sobre a frequência disso.

Ao concluir a 07.2, a ADM cadastra um gasto fora do cartão, uma vez ou repetido na mesma data, e vê quanto dos gastos do mês cabe a cada pessoa. O total da fatura não muda.

**Pix e outros** segue o mês da data do gasto. A fatura segue o vencimento dos cartões. Em 22/12/2026, com a fatura de janeiro aberta, a **Geral** mostra a fatura de janeiro e os gastos de dezembro, cada um com o seu mês escrito.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Somar um gasto de **Pix e outros** no total da fatura, no subtotal de um cartão, na distribuição dos cartões ou na contagem de lançamentos dos cartões. | `LancamentosDoRecorte` só aceita ocorrências de um cartão aberto, e o gasto não tem cartão nem vencimento (door 1). **Pix e outros** vem de uma consulta própria e sai em campos próprios. | criterion 6 |
| Cadastrar o mesmo gasto duas vezes por clique repetido ou por uma resposta que se perdeu. | A tela cria o ID ao abrir a janela, e o servidor o confere antes de qualquer outra regra (door 2). Sem resposta, a janela só permite repetir o mesmo pedido ou fechar relendo a fatura. | criterion 4, criterion 13 |
| Repetir um recorrente duas vezes no mesmo mês, ou trazer de volta o mês que a ADM removeu. | Um registro por recorrência e mês, garantido pelo banco (door 3). O mês removido conserva o registro. | criterion 18, criterion 20 |
| Perder ou alterar um gasto cadastrado ao atualizar os dados do banco. | A conciliação e a troca de ajuste por crédito ignoram ocorrências fora do cartão. | criterion 8 |
| Apagar de vez um gasto, com o responsável ou a divisão dele, por um toque errado. | Remover marca o desfecho da linha e conserva o registro. **Desfazer** o traz de volta como estava. | criterion 10, criterion 19 |
| Confundir um gasto com um ajuste de estorno e removê-lo ou confirmá-lo pela rota do estorno. | As rotas de estorno exigem um ajuste de estorno, e não só a marca **Manual**. | criterion 12 |
| Gravar sem a sessão da ADM ou em outra conta. | Sessão e antifalsificação existentes. A conta é conferida na mesma transação da gravação. | criterion 11 |

## External behavior

None - O gasto nasce e fica no SQLite do Finny. Nenhuma chamada nova à Pluggy, e a leitura dos bancos continua igual.

## Shape

Reutiliza a tabela de lançamentos, a atribuição, a divisão, a busca e a linha da lista. O mês exibido, o total de **Pix e outros**, as datas da repetição, a elegibilidade, a busca, as contagens e a ordem ficam em `Finny.Application`, onde os testes do servidor alcançam. O dia de hoje vem do relógio do servidor, no horário de São Paulo.

1. `Geral` (exists) abre a janela `AdicionarLancamento` (new), que envia ID, tipo, descrição, valor, data, frequência e responsável a `FaturaController` (exists).
2. `FaturaController` valida com `PixEOutros` (new) e chama `LeiturasFatura` (exists), que grava o gasto (door 1) e, no recorrente, a repetição (door 3).
3. `ConsultarFaturas` (exists) pede a `PixEOutros` os recorrentes que faltam até dezembro do ano atual, e `LeiturasFatura` os grava uma vez. Depois lê a conta, monta a fatura como hoje e acrescenta o total, a parte de cada pessoa e a lista do mês.
4. `RevisaoDaFatura` (exists) aplica busca, categoria e origem aos cartões e a **Pix e outros**, com subtotais separados.
5. `Geral` mostra o card ou a faixa, a coluna em **Totais** e o grupo no fim da lista. Atribuir, dividir e trocar o tipo usam as rotas atuais.

```mermaid
sequenceDiagram
    participant W as Geral
    participant J as AdicionarLancamento
    participant API as FaturaController
    participant P as PixEOutros
    participant L as LeiturasFatura
    participant Q as ConsultarFaturas
    participant R as RevisaoDaFatura
    W->>J: 1. Novo, Adicionar lançamento
    J->>API: 1. ID e gasto
    API->>P: 2. Validar os campos
    API->>L: 2. Conferir o ID e gravar
    API->>Q: 3. Consultar
    Q->>P: 3. Recorrentes que faltam até dezembro
    Q->>L: 3. Gravar os que faltam e ler a conta
    Q->>R: 4. Busca, categoria e origem
    API-->>W: 5. Fatura com pixEOutros
```

**Changes underneath**

| Front | What changes |
| --- | --- |
| domain | **Manual** significava só ajuste de estorno. Passa a incluir o gasto fora do cartão. Quem decide por ele hoje: `AtribuirCompra.Aceita`, `ComprasSemVencimento.AceitaResposta`, `SerieDeParcelas`, `EstornosParcelados.Sugerir`, `ConfirmarEstornoAsync`, `DesfazerEstornoAsync`, `GravarCobrancasAsync`, `SubstituirEstornosManuais` e o botão **Desfazer** da linha em `CartaoDaFatura.tsx`. |
| stored data | Colunas novas em `lancamentos`, sem efeito nas linhas atuais, e uma tabela nova de recorrências. Nada é recalculado. Cópia local do banco antes de migrar, como manda [Dados](../../../docs/dados.md#tipos-e-convenções). |
| readers | Card na **Geral**, faixa da pessoa, **Totais**, lista, contagens das categorias e busca. Configurações continua só com cartões (criterion 6). |
| shared code | `AtribuirCompra.Aceita` e `EstaNoRecorte` passam a aceitar o gasto do mês exibido. Chamadores: `DividirLancamento.PodeGravar`, `LeiturasFatura.AtribuirAsync` e `ConsultarFaturas.ExibirLancamento` (criterion 15), `ClassificarCompra.Aceita` e `Encontrar` (criterion 27), e `PlanoDeParcelas` e `SerieDeParcelas.Situar`, que continuam recusando (criterion 16). |
| shared code | `encontrar` em `useAtribuicoes.ts`, usado também por `useTipos.ts` e `Geral.tsx`, e `lancamentosDe` em `ListaDeLancamentos.tsx` procuram só dentro dos cartões. Passam a procurar também em **Pix e outros** (criterion 15). |
| shared code | `faturaSemLancamentos` em `ResumoFatura.tsx`, usado por `Geral.tsx`, decide pela contagem de **Todos**, que passa a incluir **Pix e outros**. O estilo de fatura zerada passa a olhar só os cartões. A tabela **Totais** só dá lugar à frase quando também não há **Pix e outros** (criterion 7). |
| shared code | Sem total da fatura, `ConsultarFaturas.Projetar` devolve **Totais** vazio, e `Geral.tsx` troca a tabela por uma frase e não monta `ListaDeLancamentos`. A lista passa a aparecer mesmo assim, com **Novo**, e **Totais** mostra só a coluna **Pix e outros** (criterion 7). |

```mermaid
erDiagram
    CONTA ||--o{ LANCAMENTO : "possui"
    CONTA ||--o{ RECORRENCIA : "possui"
    RECORRENCIA ||--o{ LANCAMENTO : "gera um por mês"
    LANCAMENTO ||--o| ATRIBUICAO : "cabe a"
    ATRIBUICAO ||--o| DIVISAO : "reparte"
    LANCAMENTO ||--o| TIPO : "classifica"
    RESPONSAVEL ||--o{ ATRIBUICAO : "recebe"
    RESPONSAVEL ||--o{ RECORRENCIA : "recebe"
```

New: o lançamento fora do cartão, na mesma entidade (door 1), e a recorrência (door 3). One-way constraints: ID único na conta (door 2), um lançamento por recorrência e mês (door 3).

```mermaid
stateDiagram-v2
    [*] --> Salvo : Adicionar, ou o mês do recorrente chegou
    Salvo --> Salvo : atribuir, dividir ou trocar o tipo
    Salvo --> Removido : Remover, ou Desfazer no aviso
    Removido --> Salvo : Desfazer a remoção
```

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `POST /api/pix-e-outros` | `id`, `tipo`, `descricao`, `valorCentavos`, `data`, `frequencia`, `responsavelId` | `FaturaAberta` | `200`, `400`, `401`, `403`, `404`, `409` | ADM com sessão. Sem sessão `401`, sem antifalsificação válida como nas escritas atuais. |
| `POST /api/pix-e-outros/{id}/remover` | `alcance`: `este` ou `este-e-proximos` | `FaturaAberta` | `200`, `400`, `401`, `403`, `404` | ADM com sessão, como acima. |
| `POST /api/pix-e-outros/{id}/alcance/desfazer` | `versao` | `FaturaAberta` | `200`, `400`, `401`, `403`, `404`, `409` | ADM com sessão, como acima. |
| `POST /api/pix-e-outros/{id}/restaurar` | nada | `FaturaAberta` | `200`, `401`, `403`, `404` | ADM com sessão, como acima. |
| `POST /api/faturas/aberta/lancamentos/{id}/atribuicao` e `/divisao` | acrescentam `alcance`, obrigatório só no gasto que se repete: `este` ou `este-e-proximos` | como hoje | `200`, `400`, `401`, `403`, `404`, `409` | ADM com sessão, como acima. |
| `GET /api/faturas/aberta` | acrescenta `origem`: `tudo`, `cartoes` ou `pix-e-outros` | acrescenta `pixEOutros`, com o mês, e a parte de cada pessoa em **Totais** | `200`, `400`, `401`, `404` | ADM com sessão. |
| `POST /api/responsaveis` | `nome` | `Responsavel` | `200`, `400`, `401`, `403`, `404`, `409` | ADM com sessão, como acima. |

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| 1 · Onde o gasto fica | `lancamentos.ForaDoCartao INTEGER NOT NULL DEFAULT 0`. O gasto grava `ForaDoCartao = 1`, `Manual = 1`, `Conexao = ''`, `Credito = ''`, `Final = NULL`, `Mes = NULL`, `Referencia = 'manual:{id}'` e `Natureza = Compra`. O mês vem de `Data`. | Tabela própria. Atribuição e divisão têm chave estrangeira para `lancamentos`, e seria preciso duplicá-las. Gravar o vencimento ligaria o Pix à fatura, o que o usuário recusou. |
| 2 · Identidade do cadastro | A tela envia `id` (UUID). Mesmo ID com o mesmo conteúdo devolve `200` sem gravar de novo. Com outro conteúdo, `409`. | ID criado no servidor. Depois de uma resposta perdida, tentar de novo criaria outro gasto. |
| 3 · Repetição | Tabela `recorrencias` com descrição, valor, primeira data, frequência (`mes` ou `ano`), responsável, divisão opcional em duas partes e último mês, vazio enquanto repete. Responsável e divisão são os que valem para os próximos meses. `lancamentos` ganha `RecorrenciaId` e `RecorrenciaMes` (`AAAA-MM`), com índice único `(ContaId, RecorrenciaId, RecorrenciaMes)`. | Calcular a repetição a cada leitura, sem gravar. O mês não teria registro próprio para receber responsável, divisão ou remoção. |
| 4 · Volta de **Este e os próximos** | Tabela `edicoes_recorrencia`, com chave `(ContaId, LancamentoId)`: a versão que a edição gravou, o responsável anterior do gasto e o responsável e a divisão que valiam para os próximos. Guarda só a última edição de cada gasto. | Enviar o estado anterior pela tela. O servidor aceitaria um estado que nunca existiu. |

- Nothing else in this change is hard to reverse

## Criteria

### S1: Cadastrar um gasto e conferir na Geral (P1)

A ADM cadastra um Pix, vê o valor ao lado da fatura e em **Totais**, e pode remover.

**Acceptance Criteria**

1. WHEN a ADM usa **Novo** e **Adicionar lançamento** THEN o Finny SHALL abrir a janela do [quadro 4c](../../../design/finny-canvas/project/Finny-4c-Lancamento-Pix.dc.html), sem **Onde foi**, com o foco em **Descrição**, a data de hoje e **Você** como responsável.
2. WHEN a ADM usa **Adicionar** THEN o Finny SHALL gravar o gasto na data informada, fechar a janela, limpar os filtros, abrir o grupo **Pix e outros**, levar o foco ao gasto e avisar **Presente de aniversário adicionado em Pix e outros**, com **Desfazer**. IF o gasto não aparece na aba aberta THEN SHALL mostrar a **Geral**. IF a data é de outro mês THEN o aviso SHALL dizer o mês, e a tela fica onde está.
   - hoje é 22/12/2026, a fatura aberta é a de janeiro e o gasto é de 22/12 → aparece em **Pix e outros** de dezembro
   - gasto de 05/02/2027 → fica gravado e aparece em fevereiro
   - cadastro para Você na aba da Gabi → abre a **Geral** com o gasto em foco
3. IF a descrição está vazia ou passa de 100 caracteres, o valor não está entre R$ 0,01 e R$ 999.999,99 ou a data não existe ou está a mais de um ano de hoje THEN o Finny SHALL indicar o erro no campo e recusar a gravação com `400`.
   - R$ 0,00 → recusado com **Informe um valor maior que zero.**; R$ 0,01 → aceito
   - 22/12/2027 → aceito; 23/12/2027 → recusado
4. WHEN o mesmo ID chega de novo com o mesmo conteúdo THEN o Finny SHALL responder `200` e manter um gasto só. IF o conteúdo é outro ou o gasto já foi removido THEN SHALL responder `409`.
5. WHILE o mês atual é o do gasto, a **Geral** e as abas SHALL mostrá-lo, qualquer que seja o vencimento aberto. **Pix e outros** SHALL dizer de qual mês é.
   - a fatura aberta passa de janeiro para fevereiro no meio do mês → **Pix e outros** não muda
   - 31/12 às 23:30 em São Paulo → dezembro; 01/01 às 00:00 → janeiro, e os gastos de dezembro continuam gravados
6. WHEN existe gasto em **Pix e outros** THEN o Finny SHALL manter iguais o total da fatura, os subtotais dos cartões, a distribuição da aba, a contagem de lançamentos dos cartões e Configurações.
   - fatura de R$ 1.793,97 e Pix de R$ 90,00 → a fatura continua R$ 1.793,97 e **Pix e outros** mostra R$ 90,00
7. WHILE há gasto no mês atual, a **Geral** SHALL mostrar o card ao lado da fatura, a coluna **Pix e outros** em **Totais** e o grupo no fim da lista, como no [quadro da Geral](../../../design/finny-canvas/project/Finny-3-Geral.dc.html). Sem gasto, os três não aparecem.
   - fatura zerada com um Pix → **Totais** mostra a pessoa com R$ 0,00 na fatura e o valor do Pix
   - fatura indisponível com um Pix → o card, a coluna e o grupo aparecem, e a fatura continua indisponível
   - pessoa só com Pix, sem compra em cartão → tem linha em **Totais**
8. WHEN os dados do banco são atualizados THEN o Finny SHALL manter o gasto com o mesmo valor, data, responsável e divisão.
9. WHEN a ADM usa **Ver** no card THEN o Finny SHALL abrir o grupo, rolar até ele e levar o foco para lá. Se um filtro o esconde, o filtro é limpo.
10. WHEN a ADM usa **Remover** na linha de um gasto que não se repete THEN o Finny SHALL tirá-lo da lista e dos valores, sem perguntar, e avisar com **Desfazer**, que o devolve com o mesmo responsável e divisão.
11. IF o gasto é de outra conta ou desconhecido THEN remover e restaurar SHALL responder `404`. Repetir a mesma ação responde `200` sem efeito novo.
12. IF o ID de um gasto chega às rotas de estorno THEN o Finny SHALL responder `409` sem alterar o gasto.
13. IF a rede falha ou o servidor responde `5xx` THEN a janela SHALL avisar **Não deu para confirmar se foi salvo.**, travar os campos e oferecer **Tentar de novo**, que repete o mesmo pedido. **Cancelar** SHALL fechar e reler a fatura, para o gasto aparecer se tiver sido gravado. Depois de uma recusa `400`, os campos continuam editáveis. Enquanto salva, os botões ficam bloqueados, como no [quadro 4f](../../../design/finny-canvas/project/Finny-4f-Salvando.dc.html).

### S2: Conferir por pessoa e dividir o gasto (P1)

Cada aba mostra quanto de **Pix e outros** é da pessoa, e o gasto pode ser atribuído e dividido.

**Acceptance Criteria**

14. WHILE há gasto no mês atual, a aba de uma pessoa SHALL mostrar **Pix e outros** como terceira coluna da faixa, com a parte dela, e na lista só os gastos em que ela tem parte, como na [visão da Gabi](../../../design/finny-canvas/project/Finny-3-Sem-Limite.dc.html).
    - Pix de R$ 100,00 dividido em R$ 60,00 para Você e R$ 40,00 para Gabi → a faixa da Gabi mostra R$ 40,00 e a linha mostra R$ 100,00
    - Mãe sem gasto → R$ 0,00, sem **Ver**, como na [visão da Mãe](../../../design/finny-canvas/project/Finny-3-Mae.dc.html)
    - o filtro de cartões não muda **Pix e outros**
15. WHEN a ADM atribui, cria responsável ao digitar, divide, edita ou desfaz a divisão de um gasto THEN o Finny SHALL gravar como em uma compra de cartão e atualizar só **Pix e outros**.
16. IF um pedido de **Todas as parcelas** chega para um gasto THEN o Finny SHALL recusar com `409` sem gravar.

### S3: Repetir um gasto na mesma data (P1)

A ADM cadastra uma vez, e o gasto aparece todo mês ou todo ano até ela parar.

**Acceptance Criteria**

17. WHEN a ADM escolhe **Recorrente** THEN a janela SHALL mostrar **Valor de cada vez**, **Próxima data** e **Frequência**, como no [quadro 4d](../../../design/finny-canvas/project/Finny-4d-Lancamento-Recorrente.dc.html). IF a data é anterior ao mês passado THEN SHALL recusar com `400` (AD-114).
18. WHEN a **Geral** é consultada em um mês da repetição THEN o Finny SHALL mostrar um gasto naquele mês, no mesmo dia, com o valor do cadastro e o responsável ou a divisão que valem para os próximos (criterion 21), mesmo que o Finny tenha ficado meses sem abrir ou receba duas consultas ao mesmo tempo.
    - os meses até **Dezembro** do ano atual já aparecem (AD-115): em 02/01/2027, todo mês a partir de 07/01/2027 → 07/01 a 07/12
    - todo mês a partir de 27/12/2026 → 27/12, 27/01, 27/02
    - todo mês a partir de 31/01/2027 → 31/01, 28/02, 31/03
    - todo ano a partir de 27/12/2026 → 27/12/2026 e 27/12/2027
    - hoje é 22/12 e a data é 27/12 → já aparece em dezembro e conta no total
19. WHEN a ADM usa **Remover** em um gasto que se repete THEN o Finny SHALL perguntar **Só este**, **Este e os próximos** ou **Cancelar**. **Este e os próximos** encerra a repetição e não muda os meses anteriores. **Desfazer** devolve o gasto e, se for o caso, a repetição.
20. IF a ADM removeu **Só este** THEN o Finny SHALL manter o mês sem o gasto nas próximas consultas e trazê-lo de novo no mês seguinte.
21. WHEN a ADM atribui ou usa **Dividir com** em um gasto que se repete THEN o Finny SHALL perguntar **Só este**, **Este e os próximos** ou **Cancelar**, na mesma janela dos parcelados, e gravar na hora. Os meses anteriores não mudam. **Desfazer** no aviso volta tudo o que a escolha mudou.
    - aluguel de R$ 1.000,00 dividido com Gabi em janeiro, **Este e os próximos** → fevereiro já vem com R$ 500,00 para cada
    - a mesma divisão com **Só este** → fevereiro vem inteiro com o responsável do cadastro
    - **Editar divisão** vale só para o mês aberto, e **Desfazer divisão** volta também os próximos quando eles foram divididos junto, sem perguntar, como nos parcelados

### S4: Encontrar o gasto e criar responsável (P2)

A busca e os filtros incluem **Pix e outros**, e **Novo** também cadastra uma pessoa.

**Acceptance Criteria**

22. WHEN há busca ou categoria ativa THEN o Finny SHALL incluir **Pix e outros** nos resultados e nas contagens e mostrar separados o subtotal visível na fatura e o de **Pix e outros**.
    - 16 lançamentos em cartões e 2 em **Pix e outros** → **Todos** mostra 18
23. WHILE há gasto na visão, a lista SHALL oferecer **Tudo**, **Cartões** e **Pix e outros**, e a escolha SHALL mostrar só a origem marcada. Um valor de origem desconhecido responde `400`.
24. WHEN a ADM usa **Novo** e **Adicionar responsável** e salva um nome THEN o Finny SHALL cadastrar a pessoa e oferecê-la nos menus de responsável, sem recarregar a página. IF o nome já existe THEN SHALL avisar **Já existe um responsável com esse nome.** e não cadastrar.
25. The Finny SHALL mostrar o menu **Novo**, as janelas, o card, a faixa e o grupo sem rolagem lateral em 1280 × 900 e 375 × 844.
26. WHILE a primeira leitura não terminou, a **Geral** SHALL esconder **Novo**.

### S5: Trocar o tipo do gasto (P1)

O gasto usa o mesmo menu **Tipo** das compras de cartão. Entra depois da S3, de quem depende.

**Acceptance Criteria**

27. WHEN a ADM troca o tipo de um gasto pelo menu THEN o Finny SHALL gravar na hora e avisar com **Desfazer**, como em uma compra de cartão. **Recorrente** SHALL repetir o gasto todo mês na mesma data, e **Compra do mês** SHALL parar a repetição. O gasto do mês aberto e os meses anteriores continuam como estão.
    - Pix de 22/12/2026 trocado para **Recorrente** → aparece em 22/01/2027
    - trocado de volta para **Compra do mês** em janeiro → janeiro continua e fevereiro não vem

## Out of scope

| Excluded | Why |
| --- | --- |
| Lançamento manual em um cartão, à vista ou parcelado | AD-052. A compra costuma chegar do banco depois, e somar as duas mudaria o total da fatura. Precisa de uma regra própria. |
| Editar descrição, valor ou data de um gasto | AD-055. Remover e cadastrar de novo resolve. |
| Ver **Pix e outros** de outros meses | A navegação entre meses é da Spec 08, que decide como o mês do Pix acompanha a fatura escolhida. O gasto fica gravado. |
| Seleção em lote e **Ocultar do total** (AD-047 e AD-048), **Copiar resumo**, limites e **Últimas parcelas** | Têm lugar próprio no roteiro ou aguardam plano. |
| Renomear ou excluir responsável | O canvas ainda pergunta o que fazer com as compras na exclusão. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Qual mês de **Pix e outros** a tela mostra | O mês atual, com o nome dele no card e no grupo. | O usuário separou o Pix da fatura, e a tela ainda não navega entre meses. | y |
| Tipo do gasto | O mesmo menu das compras, com **Compra do mês** e **Recorrente**. | O usuário não quer regra diferente para o Pix. | y |
| O que a troca de tipo faz com a repetição | **Recorrente** repete todo mês na mesma data, e **Compra do mês** para. | Assim o tipo diz sempre o que o gasto faz, como no cadastro. | y |
| Responsável e divisão nos próximos meses | Perguntar **Só este** ou **Este e os próximos**. | O usuário pediu o mesmo comportamento dos parcelados. | y |
| **Adicionar responsável** | Pede só o nome. | Os limites de gasto não existem no app e não mudam nesta spec (AD-017). | y |
| Limites dos campos | Até 100 caracteres, até R$ 999.999,99 e até um ano antes ou depois de hoje. | Pegam erro de digitação. | y |

**Open questions:** none

## Answers

- Q1 · O que a 07.2 cadastra: "Só Pix e outros (Recommended)" - Out of scope / AD-052.
- Q2 · Em qual fatura o Pix aparece: "o dia que o cara definir na hora de cadastrar manualmente." - criteria 2, 5 / AD-053.
- Q3 · O que **Recorrente** faz: "acho q seguir a data uai sempre igual nao vejo complexidade, me diga vc" - criteria 17, 18 / AD-054.
- Q4 · Como corrigir um Pix errado: "Remover na linha (Recommended)" - criterion 10 / AD-055.
- Q5 · Gasto de um mês que já passou com outra fatura aberta: "Uma coisa é fatura de cartao, outra é dia de pix, n tem relacao uma coisa com a outra, faz sentido?" - criteria 2, 5 / AD-053.
- Q6 · Ao remover um recorrente: "Perguntar na hora (Recommended)" - criteria 19, 20 / AD-054.
- Q7 · Divisão de um mês do recorrente: "se eu divido um mes precisa perguntar igual faz com parcelados po" - criterion 21 / AD-056.
- Q8 · Tipo do Pix: "nao cara, é compra do mes ou recorrente, n muda nada, pra q regra diferente? ja reaproveita os lançamentos certos" - criterion 27 / AD-057.
- Q9 · Limites no cadastro de responsável: "nao é pra mudar nada em limite em" - criterion 24 / Assumptions.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| **Onde foi**, com **Cartão** e **Pix e outros**, e os quadros 4 e 4b. | Só o cadastro de **Pix e outros**. | y - AD-052 |
| **Pix e outros** no mês do vencimento da tela, sem dizer o mês. | O mês da data do gasto, escrito no card e no grupo. | y - AD-053 |
| Nenhuma forma de remover depois que o aviso some. | **Remover** na linha e, no recorrente, a pergunta sobre os próximos. | y - AD-054, AD-055 |
| O menu do tipo diz **Vale só para este lançamento.** | No gasto, o texto diz que **Recorrente** repete todo mês na mesma data. | y - AD-058 |
| O cadastro de responsável traz os limites de gasto. | Só o nome. | y - AD-058 |
| O quadro 2q pergunta **Só esta parcela** ou **Todas as parcelas**. | No gasto que se repete, a mesma janela pergunta **Só este** ou **Este e os próximos**. | y - AD-054, AD-056 |
| Nenhum quadro para a resposta que não chegou no cadastro. | **Não deu para confirmar se foi salvo.**, com os campos travados e **Tentar de novo**. | y - AD-058 |
| O subtítulo diz **Para o que ainda não chegou do banco ou foi pago sem cartão.** | **Para o que foi pago sem cartão.**, porque o cadastro em cartão está fora. | decorre da AD-052 |
| **Editar divisão** diz **A compra continua no cartão em que foi cobrada.** e só tem quadro para compras de cartão | Em um gasto, diz **O gasto continua à parte da fatura.**, e as partes entram em **Pix e outros** | decorre do criterion 15 |
| Nenhum quadro para o aviso depois de cadastrar um responsável. | **Gabi adicionado**, sem **Desfazer**. | decorre de excluir responsável estar fora do escopo |

## Sources

- [Novo, lançamento ou responsável](../../../design/finny-canvas/project/Finny-4h-Novo.dc.html) - binding - menu **Novo**.
- [Pix e outros, gasto por Pix](../../../design/finny-canvas/project/Finny-4c-Lancamento-Pix.dc.html) - binding - janela de cadastro.
- [Pix e outros, recorrente](../../../design/finny-canvas/project/Finny-4d-Lancamento-Recorrente.dc.html) - binding - **Recorrente**, **Próxima data** e **Frequência**.
- [Valor inválido](../../../design/finny-canvas/project/Finny-4e-Lancamento-Invalido.dc.html), [Salvando](../../../design/finny-canvas/project/Finny-4f-Salvando.dc.html) e [Adicionado](../../../design/finny-canvas/project/Finny-4g-Adicionado.dc.html) - binding - estados da janela e aviso com **Desfazer**.
- [Geral](../../../design/finny-canvas/project/Finny-3-Geral.dc.html), [Gabi](../../../design/finny-canvas/project/Finny-3-Sem-Limite.dc.html) e [Mãe](../../../design/finny-canvas/project/Finny-3-Mae.dc.html) - binding - card, faixa, coluna e grupo.
- [Lançamento em cartão](../../../design/finny-canvas/project/Finny-4-Lancamento-Cartao.dc.html) e [parcelado](../../../design/finny-canvas/project/Finny-4b-Lancamento-Parcelado.dc.html) - binding - fora desta spec, pela AD-052.
- [Editar responsável](../../../design/finny-canvas/project/Finny-1b-Responsavel.dc.html) - binding - campo **Nome** do cadastro.
