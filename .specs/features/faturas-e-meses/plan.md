# Spec 08 · Virada da fatura, últimas parcelas e limites

[Índice do Finny](../../../README.md) · [Estado do projeto](../../STATE.md#handoff) · [Roteiro](../../../docs/entregas.md#virada-da-fatura-e-últimas-parcelas)

**Approved**: 2026-12-23 - user: "mas ai a gnt vai ajustando, n quero ficar criando regra, termina a spec ai", em resposta a "Posso simplificar o plano assim e já registrar como aprovado?" Vale para a S1, a S2 e a S3.
**S4:** acrescentada em 2026-12-24, a pedido do usuário (AD-088). As três primeiras perguntas foram respondidas em 2026-12-24 (AD-089). **Approved**: 2026-12-24 - user: "A S4 está aprovada, com estas respostas às perguntas do plano" (AD-091).
**S5:** acrescentada em 2026-12-24, a pedido do usuário (AD-090). **Approved**: 2026-12-25 - user: "Aceito as duas recomendações e aprovo a S5. Mostre o quadro do canvas antes" (AD-092). Quadro aceito no mesmo dia: "Aprovo o quadro do filtro e pode implementar. Outros cartões segue só consulta" (AD-094).
**Settled mid-build:** S4, 2026-12-25 - todo estorno desconta do gasto e do limite, na categoria dele (critério 48, AD-096). Antes, só contava no limite o estorno ligado a uma compra. Com o filtro de cartões ligado, as barras não aparecem, porque a coluna mostra só uma parte do gasto. Os limites de quem perde o último cartão ficam guardados e voltam com o próximo (critério 33). S3, 2026-12-24 - `UltimasParcelas` vem nulo quando a linha não aparece. O estorno desconta da parcela quando traz a mesma compra e o mesmo número, também se for parcial. Duas compras iguais no mesmo dia, com estorno, viram uma linha com o valor líquido, porque o banco não diz de qual ele é (critério 23). O nome sai sem o número da parcela, como no canvas (critério 22). S2, 2026-12-24 - a tela envia sempre o mês que mostra, também no inicial, para continuar nele quando a atualização o fecha (critério 14). O estado anterior dos recorrentes já criados fica em `OperacoesDeLancamentos`, sem migração (critério 19). O aviso da compra que não está mais no mês passa a dizer **A compra saiu desta fatura.**, porque a fatura pode estar fechada. S1, 2026-12-23
- `Mes` leva também o nome com o ano, se é o mês inicial e se todas as faturas fecharam. `VencimentoExibicao` saiu do topo da resposta, porque o nome vem de `Mes`. `Fechada` é um objeto com a data, que pode ser nula: assim, fechada sem data não se confunde com aberta.
- Quando os cartões de um banco fecham em dias diferentes, a linha do banco diz só **Fechada**, e cada cartão mostra o dia dele.
- **Faturas fechadas** considera todos os bancos do mês, também na aba de uma pessoa.
- **Pix e outros** aparece só no mês inicial até a S2, que o separa por mês (criterion 19).
- `CartoesDoMes` já reúne o cartão aberto por resposta em qualquer mês. `AbrirCartoesConfirmados` ficou como estava.
**Review:** sent at caed6e3
**Fix pass:** done - o estorno confirmado fica com o dono do cartão (critério 45); o estorno sugerido não traz a compra de outra pessoa para o filtro (critério 39); o valor inteiro sob o filtrado passou de 10 px para 12 px. As outras diferenças de tela da [revisão](review.md) são anteriores a esta entrega e ficaram como estão, para o usuário decidir.
**Break the plan:** round 1 - critical: 2 - a fatura que chega antes do `billId` levava as compras para janeiro: elas ficam no mês salvo (criterion 9); compras idênticas recriadas pela Pluggy sumiam do banco fechado: a regra que tirava da soma o que o banco parou de enviar saiu do plano, a pedido do usuário (criterion 9, AD-087). High: 5, todas incorporadas - `billId` antes da fatura (criterion 9), resposta das edições no mês da tela (criterion 14), Pix recorrente mudado em um mês passado (criterion 19), conexão recriada e cartão aberto por resposta (criterion 8). S4 e S5, round 1 em 2026-12-24 - critical: 0. High: 5 - editar a compra dividida com o filtro ativo falhava, porque `Valor` viraria a parte: ele continua inteiro, e a parte vem em campo próprio (criterion 40); o filtro se desligava após uma edição (criterion 42); cartão sem nada da pessoa ficava na tela com aviso falso (criterion 39); limite de quem não tem cartão nunca aparecia: só quem tem cartão vinculado tem limite (criterion 33); compra estornada continuava gastando o limite: o estorno devolve o valor (criterion 28)

## Problem

O Finny mostra um mês só: o mais antigo que ainda tem uma fatura aberta. Cada banco fecha em um dia, entre 23 e 31. Quando o primeiro fecha, os cartões dele somem da tela e do total, e a aba de uma pessoa some se só ela tinha cartões naquele banco (AD-079). Quando o último fecha, a tela passa para o mês seguinte e não há como voltar.

Quem paga é a ADM. A fatura fecha no fim do mês e vence entre os dias 02 e 09 do mês seguinte. No dia de pagar, o detalhe já não está na tela. O nome também confunde: a fatura com as compras de dezembro aparece como **Janeiro**, o mês em que vence.

Além disso, nada na tela diz quanto a próxima fatura vai aliviar quando as parcelas terminam. Também não há como combinar um limite de gasto por pessoa e ver quanto ainda resta dele: a ADM faz essa conta fora do Finny. E, na aba de uma pessoa, a lista mistura o que é dela com compras que outras pessoas fizeram nos cartões dela. O filtro **Tudo**, **Cartões** e **Outros cartões e Pix** separa por origem e não ajuda nisso.

Com esta entrega, a ADM vê o mês pelo nome das compras, acompanha cada banco fechar sem perder valores, volta ao mês anterior para pagar, já arruma o mês seguinte e vê quanto as próximas duas faturas aliviam. Com a S4, também define limites por pessoa e vê quanto resta de cada um. Com a S5, vê na aba só o que é da pessoa.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Um banco que fechou sumir do mês ou do total enquanto a ADM ainda precisa pagar | `CartoesDoMes` reúne os ciclos abertos e os fechados do mês, e o cartão aberto por resposta da ADM | 7, 8 |
| As compras de um banco mudarem de mês porque a fatura e o `billId` chegaram em leituras diferentes | `MesDaFatura.Decidir` mantém o mês salvo até as duas informações baterem | 9 |
| Somar a mesma cobrança em dois meses | Cada cobrança tem um só `Mes`. Conexão fora da configuração não entra | 8, 9 |
| Perder o responsável ou a divisão quando a fatura fecha | A cobrança mantém o ID interno, e a edição está ligada a ele. O fechamento só muda o ciclo e a referência da fatura | 11 |
| Editar um mês e cair em outro, ou gravar na compra errada | A gravação usa o ID da compra. As respostas das edições vêm no mês da tela, e a prévia do lote confere o mês pedido | 14, 15 |
| Mudar uma fatura fechada ao editar **Todas as parcelas** de um mês aberto | `PlanoDeParcelas` inclui parcela fechada só quando ela é a escolhida | 16 |
| Pix de um mês entrar no valor de outro | `PixEOutros.DoMes` recebe o mês da tela | 19 |
| O limite mudar um total, uma atribuição ou impedir uma ação | O limite só entra em `ResumoPessoal`, depois da soma | 36 |
| Perder ou trocar um limite sem a ADM perceber | A gravação leva a versão lida, e a diferente é recusada com 409 | 35 |

## External behavior

| Behavior relied on | Verified by | Evidence |
| --- | --- | --- |
| A fatura em aberto não aparece em `/bills`. Ela entra na lista depois que fecha. | production | 2026-12-23: das 65 faturas salvas de cinco bancos, a mais nova vence em 07/12/2026. Nenhuma é a de janeiro, ainda aberta. |
| Os cinco bancos vencem no mês seguinte ao do fechamento. | production | 2026-12-23: nenhuma das 49 faturas com data de fechamento vence no mesmo mês em que fechou. |
| A data de fechamento pode faltar. | production | 2026-12-23: falta em 16 das 65 faturas, todas do Santander. |
| Uma cobrança pode chegar depois do fechamento da fatura dela. | production | 2026-12-22, na [Spec 07.3](../fatura-certa-sem-pluggy/plan.md#external-behavior): 37 lançamentos do Santander chegaram em 01/12, com o fechamento em 30/11. |
| Perto do fechamento, a Pluggy pode apagar uma transação e recriá-la com outro ID. | doc | [Statement cycle](https://docs.pluggy.ai/en/docs/products/credit-card-statement-cycle), consultada em 2026-12-23. |
| Enquanto a fatura está aberta, as cobranças vêm sem `billId`. | production | 2026-12-23: nenhuma cobrança salva da fatura de janeiro tem `billId`, e as da fatura fechada de dezembro têm. |
| Faturas e transações vêm de consultas diferentes, então uma pode chegar antes da outra. O critério 9 trata as duas ordens. | doc | [Installments](https://docs.pluggy.ai/en/docs/products/credit-card-installments). |

Nenhum fechamento aconteceu ainda com o Finny em uso. A demora entre o banco fechar e a Pluggy avisar não é conhecida, e o plano não depende dela: **Fechada** só aparece quando a fatura chega.

## Shape

Reaproveita a projeção da fatura, os ciclos e a tabela `faturas_fechadas`. Hoje cada consumidor pergunta qual é o mês aberto, e passa a receber o mês pedido. As regras ficam em `Finny.Application`, onde o xUnit alcança, e a web só mostra o que o servidor decide.

1. `GET /api/faturas/aberta?mes=` -> `FaturaController` (exists) valida o formato e entrega o mês.
2. `MesesDaFatura` (new) diz quais meses podem ser abertos, qual é o inicial, o nome de cada um e os vizinhos.
3. `ConsultarFaturas.Projetar` (exists) reúne os cartões do mês, abertos e fechados, e soma cada um.
4. `UltimasParcelas` (new) calcula o que termina no mês da tela e no seguinte para a pessoa da aba.
5. out: `FaturaAberta` com o mês, os bancos fechados e as últimas parcelas (door 1). `Geral.tsx` (exists) guarda o mês no endereço.
6. `LeiturasFatura.GravarAsync` (exists) mantém o mês das compras durante a virada.
7. S4: `Configuracoes.tsx` (exists) grava os limites por `ConfiguracoesController` (exists) em `limites_do_responsavel` (door 2). `ResumoPessoal.Projetar` (exists) os lê, soma as partes de `OutrosCartoes.Linhas` (exists) por categoria e devolve a situação de cada uma.
8. S5: `ListaDeLancamentos.tsx` (exists) envia a origem `da-pessoa`, e `RevisaoDaFatura` (exists) deixa só as linhas em que a pessoa tem parte e soma a parte dela.

```mermaid
flowchart LR
    W["5. Geral.tsx (exists), mês no endereço"] -->|"1. mes"| C["1. FaturaController (exists)"]
    C --> M["2. MesesDaFatura (new)"]
    M --> P["3. ConsultarFaturas.Projetar (exists)"]
    P --> U["4. UltimasParcelas (new)"]
    U -->|"5. FaturaAberta (door 1)"| W
    B["6. LeiturasFatura.GravarAsync (exists)"] -->|"ciclo e mês de cada compra"| P
    G["7. Configuracoes.tsx (exists)"] --> H["7. ConfiguracoesController (exists)"]
    H --> L["7. limites_do_responsavel (door 2)"]
    L --> R["7. ResumoPessoal.Projetar (exists)"]
    O["7. OutrosCartoes.Linhas (exists)"] --> R
    T["8. ListaDeLancamentos.tsx (exists)"] -->|"8. origem da-pessoa"| C
    P --> V["8. RevisaoDaFatura (exists)"]
    V --> W
    P --> R
    R --> W
```

```mermaid
erDiagram
    CONTA_DE_CREDITO ||--o{ CICLO : "tem um por cartão e mês"
    CONTA_DE_CREDITO ||--o{ FATURA_FECHADA : "recebe do banco"
    CICLO ||--o{ COBRANCA : "reúne"
    FATURA_FECHADA ||--o{ COBRANCA : "identifica"
    COBRANCA ||--o| ATRIBUICAO : "é de"
    COBRANCA ||--o| DIVISAO : "tem partes em"
    RESPONSAVEL ||--o| LIMITES : "tem até um valor por categoria"
```

New: nas S1 a S3, nenhuma entidade e nenhuma coluna. Na S4, `LIMITES`, com uma linha por conta e responsável (door 2).

```mermaid
stateDiagram-v2
    [*] --> Aberta : chega a primeira cobrança do mês
    Aberta --> Virando : chega só a fatura ou só o billId
    Virando --> Fechada : a fatura e o billId batem
    Aberta --> Fechada : a leitura traz a fatura daquele mês ou de um posterior
    Fechada --> Fechada : chega uma cobrança atrasada com o billId dela
    Fechada --> [*]
```

O estado é de cada conta de crédito. Em **Virando**, os valores ficam no mês salvo. Se a fatura já chegou, a tela mostra **Fechada**. Se só o `billId` chegou, o banco continua aberto. O mês fica misto enquanto só uma parte dos bancos fechou.

**Changes underneath**

| Front | What changes |
| --- | --- |
| domain | O **mês** da tela passa a ser o das compras, um antes do vencimento. O identificador salvo continua o do vencimento: `2027-01` é **Dezembro de 2026** |
| stored data | S1 a S3: nada muda no banco local, e não há migração. S4: uma tabela nova, que começa vazia. Nada do que está salvo muda |
| readers | Navegação, título da fatura, lista por banco, abas, **Totais**, **Outros cartões e Pix**, a pergunta das compras sem vencimento, os avisos de leitura e **Configurações** |
| shared code | `MesAberto` - chamada em `CartoesConfigurados.cs`, `ComprasSemVencimento.cs`, `FaturaAberta.cs`, `OutrosCartoes.cs`, `LeiturasFatura.cs`. Continua sendo o mês inicial e o das perguntas sem vencimento |
| shared code | `CiclosAbertos` - chamada em `CartoesConfigurados.cs`, `ComprasSemVencimento.cs`, `FaturaAberta.cs`, `OutrosCartoes.cs`. Os leitores de tela passam a usar `CartoesDoMes`. As perguntas continuam só com os abertos |
| shared code | `LancamentosDoRecorte` - chamada em `AtribuirCompra.cs`, `CartoesConfigurados.cs`, `ClassificarCompra.cs`, `FaturaAberta.cs`, `LotesDaFatura.cs`. Recebe o mês (critérios 9, 12 e 15) |
| shared code | `PixEOutros.DoMes` - chamada em `AtribuirCompra.cs`, `ClassificarCompra.cs`, `FaturaAberta.cs`, `LotesDaFatura.cs`, `PixEOutros.cs` (critério 19) |
| shared code | `SerieDeParcelas.Situar` - chamada em `PlanoDeParcelas.cs`, `LotesDaFatura.cs`, `SerieDeParcelas.cs` (critérios 16 e 17) |
| shared code | `MesDaFatura.Decidir` e `AtualizarCobranca` - chamadas em `LeiturasFatura.cs`. O mês salvo deixa de ser apagado quando chega um `billId` desconhecido, e `CalculadasPersistidas` continua sem confirmar parcelas enquanto a fatura não é conhecida (critério 9) |
| shared code | `AbrirCartoesConfirmados` - chamada em `LeiturasFatura.cs`. Não muda: `CartoesDoMes` reúne o cartão aberto por resposta no mês da tela (critério 8) |
| shared code | `ComprasSemVencimento.AceitaResposta`, `VinculosDeCartao` e `ParcelasCalculadas` - passam a reconhecer o cartão de fatura fechada (critérios 8 e 9) |
| shared code | `EditarProximosAsync` - chamada em `LeiturasFatura.cs`, em atribuir, dividir e desfazer (critério 19) |
| shared code | `consultarFatura` - chamada em `Geral.tsx`, `useAtribuicoes.ts`, `useRevisao.ts`, `useTipos.ts`. Todas passam o mês da tela (critério 14) |
| shared code | `CoberturaDaFatura.Integral` e `DosCartoes` - chamadas em `FaturaAberta.cs`, `OutrosCartoes.cs`, `CartoesConfigurados.cs` (critério 10) |
| shared code | `ResumoPessoal.Projetar` - chamada em `FaturaAberta.cs`. `GastoDaPessoa` ganha o limite (critérios 28 a 32) |
| shared code | `CartoesDoResponsavel` - criado em `CartoesConfigurados.cs` e lido em **Configurações**. Ganha os limites e a versão (critérios 33 e 35) |
| shared code | `CriteriosDaRevisao` e `LinhaDaRevisao.Correspondentes` - chamados em `FaturaController.cs`, `FaturaAberta.cs`, `OutrosCartoes.cs`, `PixEOutros.cs`, `SelecionarLancamentos.cs`. Ganham a origem `da-pessoa` (critérios 38 a 43) |
| shared code | `CriteriosDaRevisao.Ativos` - hoje a origem não esconde cartão vazio. `da-pessoa` passa a esconder (critério 39) |
| shared code | `temGastos` - em `ListaDeLancamentos.tsx` mostra o controle, e em `useRevisao.ts` volta o filtro para **Tudo**. Na aba, nenhum dos dois depende mais dele (critérios 38 e 42) |
| shared code | `compra.valor` - lido em `JanelaDaDivisao.tsx` e `useAtribuicoes.ts` para dividir e desfazer. Continua inteiro (critério 40) |

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/faturas/aberta` | Os parâmetros atuais e `mes`, no formato `2027-01`. Sem ele, vale o mês inicial | `FaturaAberta` com os campos da door 1 | 200, 400 `mes` malformado, 401, 404 mês ou aba indisponível | Sessão da ADM |
| `POST /api/faturas/aberta/lancamentos/lote/previa` | Os filtros ganham `mes` | Sem mudança | 200, 400, 401, 404, 409 | Sessão da ADM |
| Rotas de edição, desfazimento, **Pix e outros** e atualização que devolvem a fatura | `mes` opcional na consulta. A gravação continua pelo ID | A fatura do mês pedido. Sem `mes`, a do inicial | Os atuais (401, 404 e 409 incluídos), e 400 `mes` malformado | Sessão da ADM |
| `GET /api/configuracoes/cartoes` (S4) | Sem mudança | Cada responsável com cartão vinculado ganha os limites e a versão deles. Sem cartão, eles vêm nulos | 200, 401, como hoje | Sessão da ADM |
| `POST /api/configuracoes/responsaveis/{id}/limites` (S4) | Um valor em centavos ou nulo por categoria, e a versão lida | Os limites gravados e a versão nova | 200, 400 valor inválido, 401, 403, 404 responsável desconhecido, 409 versão diferente ou pessoa sem cartão vinculado | Sessão da ADM |
| `GET /api/faturas/aberta` e `POST /api/faturas/aberta/lancamentos/lote/previa` (S5) | `origem` aceita também `da-pessoa`, só com `responsavelId` | Cada lançamento ganha `ParteDaPessoa` com essa origem. `Valor` não muda | 200, 400 origem desconhecida ou `da-pessoa` sem pessoa, 401, 404 | Sessão da ADM |

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| 1 · Contrato da resposta | `Mes`: identificador, nome por extenso, mês do vencimento, anterior e próximo, com identificador e nome. Cada item de `Bancos` e de `Cartoes`: `Fechada`, com a data ou nula. `UltimasParcelas`: até dois grupos, com mês em que terminam, mês que alivia, total e linhas | Uma rota própria para o histórico duplicaria o contrato inteiro e as regras de aba, filtro e busca |
| 2 · Tabela dos limites (S4) | `limites_do_responsavel`: chave `conta_id` + `responsavel_id`, `parcelados_centavos` e `compras_do_mes_centavos` nulos quando não há limite, e `versao`. **Você** usa o identificador fixo `Responsavel.Voce.Id` | Colunas em `responsaveis`: **Você** não tem linha nessa tabela |
| 3 · Limite na resposta da fatura (S4) | Cada item de `ResumoPessoal.Gastos` ganha `Limite`, nulo quando não há barra: `Situacao` (`dentro`, `quase` ou `estourou`), `Porcentagem`, `Diferenca` (quanto resta ou passou, sempre positivo), `Valor` do limite e `OutrosCartoes`, nulo quando é zero | A tela calcular a barra: a regra ficaria fora dos testes do servidor |

- Nothing else in this change is hard to reverse

## Criteria

### S1: Acompanhar a virada e voltar para pagar (P1)

A ADM abre o mês, vê quais bancos fecharam, vai ao mês seguinte e volta sem perder nada.

**Acceptance Criteria**

1. O Finny SHALL dar ao mês o nome do mês anterior ao vencimento, em todos os textos que hoje usam o mês do vencimento.
   - vencimento `2027-01` → **Dezembro**, com **vence em janeiro**, no topo; `2027-02` → **Janeiro**. Onde o texto já leva o ano, **Dezembro de 2026**
   - o cartão continua com **vence em** e o dia dele, quando o banco informa
2. WHEN a ADM abre a **Geral** sem mês no endereço THEN o Finny SHALL mostrar o mês mais antigo com alguma fatura aberta. IF nenhuma está aberta THEN SHALL mostrar o mês mais novo que fechou.
   - Nubank fechou dezembro e Itaú não → abre em dezembro; todos fecharam dezembro → abre em janeiro
3. O Finny SHALL permitir abrir do primeiro mês com ciclo salvo até **Dezembro** do ano atual (AD-113). O mês seguinte ao inicial e o primeiro mês aberto de cada conta também abrem, mesmo no ano seguinte.
   - em 02/01/2027, com dezembro de 2026 em aberto → até dezembro de 2027; em 23/12/2026 → até janeiro de 2027
   - mês sem nenhum cartão → abre, e o total fica **Indisponível**
4. WHEN a ADM usa a seta **Mês anterior** ou **Próximo mês** THEN o Finny SHALL mostrar o mês escolhido, guardá-lo no endereço, manter a aba da pessoa, voltar a todos os cartões e limpar busca e seleção. A seta sem mês disponível fica desabilitada.
5. IF a pessoa da aba não tem cartão no mês escolhido THEN o Finny SHALL abrir a **Geral** daquele mês. IF o mês do endereço não está disponível THEN SHALL abrir o mês inicial.
6. WHILE uma gravação ou atualização está em andamento as setas SHALL ficar bloqueadas, como as abas hoje. IF a consulta do mês falha THEN o Finny SHALL mostrar o aviso atual, com **Tentar de novo**, sem mostrar valores de outro mês.
7. WHEN a leitura traz a fatura fechada de um banco THEN a linha dele SHALL mostrar **Fechada em 30/12**, ou só **Fechada** quando o banco não informa a data, e o botão **Ver janeiro**, com o nome do mês seguinte, conforme [Dezembro com banco fechado](captures/dezembro-com-banco-fechado.png) e, no mês seguinte, [Janeiro](captures/janeiro.png). O banco continua na lista e no total.
   - banco com duas contas e só uma fechada → **Fechada** no cartão, e não no banco
   - o mês seguinte não pode ser aberto → sem botão
8. O Finny SHALL oferecer a aba de quem tem cartão no mês, mesmo com a fatura fechada, e contar os mesmos cartões em **Configurações**. Um cartão que só tem cobrança na fatura fechada também entra.
   - cartão aberto porque a ADM respondeu **É desta fatura** → continua naquele mês depois da virada
   - conexão que saiu da configuração → os cartões dela não entram no mês nem decidem o mês inicial
   - o único cartão da Mãe fechou, e o Itaú de Você não → a aba **Mãe** continua, com o mesmo valor
9. No banco fechado, a soma SHALL reunir todas as cobranças daquele mês, os ajustes manuais e as parcelas calculadas ainda válidas, como na fatura aberta. Nada sai da soma sozinho (AD-087). O total do mês SHALL ser a soma dos lançamentos, sem comparar com o valor oficial na tela.
   - a fatura chega, e nenhuma cobrança da conta traz ainda o `billId` dela → todas ficam em dezembro, e o valor não cai
   - as cobranças trazem o `billId`, e a fatura não chegou ou a consulta dela falhou → ficam em dezembro, com o banco ainda aberto
   - a primeira cobrança traz o `billId` da fatura conhecida → as que vêm sem ele são reavaliadas, como hoje, e podem ir para janeiro
   - o banco deixa de enviar uma compra → ela continua na soma, e a ADM pode usar **Ocultar do total**
   - pagamento da fatura → não entra
10. WHILE a fatura está fechada, a falta dela em uma leitura nova SHALL NOT marcar o cartão como incompleto nem mostrar aviso de dados anteriores.
11. WHEN a fatura fecha THEN o responsável, a divisão, o tipo e o que está oculto SHALL continuar iguais em cada compra que o Finny reconhece.
   - a Pluggy recria duas compras idênticas com outros IDs → as antigas continuam na soma com as edições, e as novas ficam pendentes, sem contar em dobro, como hoje
12. Com todos os bancos do mês fechados, o título SHALL ser **Faturas fechadas**, e o texto **Os valores podem mudar até o fechamento.** some. Com algum aberto, o título continua **Faturas em aberto**.

### S2: Arrumar cada mês (P1)

A ADM divide e atribui compras no mês que está vendo, seja o fechado, seja o próximo.

**Acceptance Criteria**

13. WHEN a ADM atribui, divide, desfaz a divisão ou troca o tipo de uma compra em um mês que pode ser aberto THEN o Finny SHALL gravar como hoje, com a fatura aberta ou fechada.
   - compra de um mês que não pode ser aberto → 404, como hoje
14. WHEN a edição, o desfazimento ou **Atualizar dados do banco** termina THEN a tela SHALL continuar no mesmo mês e na mesma aba, com os valores novos, o aviso de confirmação e **Desfazer**.
   - a gravação falha em um mês que não é o inicial → a tela confere a compra naquele mês e não diz que ela saiu da fatura
15. WHEN a ADM usa **Atribuir a** em vários lançamentos THEN a prévia SHALL considerar o mês da tela, e **Aplicar só neste mês** SHALL alcançar só os selecionados. IF o lançamento não está no mês pedido THEN a resposta SHALL ser 409.
16. WHEN a ADM escolhe **Todas as parcelas** em uma compra de fatura fechada THEN o Finny SHALL mudar a parcela escolhida e as que estão em faturas abertas. Em uma compra de fatura aberta, as parcelas de faturas fechadas SHALL ficar como estão (AD-013).
   - parcela 3/5 fechada, 4/5 e 5/5 abertas, 2/5 fechada antes → muda 3, 4 e 5
17. WHEN a ADM desfaz uma edição depois que a fatura fechou THEN o Finny SHALL restaurar o estado anterior, se a compra não mudou e o mês ainda pode ser aberto.
18. WHILE a fatura do lançamento está fechada o Finny SHALL aceitar as mesmas ações da aberta, incluindo **Ocultar do total**, **Mostrar**, confirmar estorno e desfazê-lo, sem bloqueio nem aviso extra (AD-086). As perguntas das compras sem vencimento aparecem só no mês inicial.
   - compra de R$ 50,00 ocultada em dezembro já fechado → o total de dezembro cai R$ 50,00
19. **Pix e outros** SHALL mostrar e somar os gastos com data no mês da tela. O dia da fatura não muda o mês do gasto (AD-053).
   - Pix de 28/12 → na tela **Dezembro**, mesmo em janeiro; Pix de 02/01 → na tela **Janeiro**, mesmo com faturas de dezembro abertas
   - recorrente todo dia 10 → em dezembro, o de 10/12; em janeiro, o de 10/01, criado quando janeiro chega, como hoje
   - em dezembro, **Este e os próximos** com o gasto de janeiro já criado → janeiro muda também, como na seleção em lote, e **Desfazer** devolve os dois
   - em dezembro, trocar para **Compra do mês** com o de janeiro já criado → janeiro sai, e **Desfazer** traz de volta
20. **+ Novo** SHALL ficar disponível em todos os meses. WHEN o gasto tem data em outro mês THEN o aviso SHALL dizer o mês, como hoje.

### S3: Saber quanto as próximas faturas aliviam (P1)

Na aba da pessoa, uma linha diz quanto deixa de vir nas próximas duas faturas.

**Acceptance Criteria**

21. WHILE a aba de uma pessoa tem parcelas dela que terminam no mês da tela ou no seguinte o Finny SHALL mostrar **Últimas parcelas** entre a faixa de gastos e a lista por banco, conforme [Últimas parcelas](captures/ultimas-parcelas.png).
   - R$ 200,00 terminam em dezembro e R$ 120,00 em janeiro → **janeiro alivia R$ 200,00, fevereiro mais R$ 120,00**
   - só em janeiro → **fevereiro alivia R$ 120,00**; em nenhum dos dois → a linha não aparece
22. WHEN a ADM abre a linha THEN o Finny SHALL mostrar as compras em dois grupos, **Terminam em dezembro** e **Terminam em janeiro**, da maior para a menor, com nome e valor. A linha começa fechada.
23. O valor SHALL ser só a parte da pessoa na última parcela, nos cartões dela e nos de outras pessoas, já com os estornos da parcela descontados. IF o resultado é zero ou negativo, ou a parcela está oculta, THEN ela SHALL ficar fora.
   - última parcela de R$ 100,00 dividida ao meio → R$ 50,00; parcela toda estornada → fora
24. A última parcela calculada pelo Finny SHALL contar como a do banco, sem etiqueta (AD-059). O valor é informativo e não altera nenhum total.
25. WHILE a ADM marca só alguns cartões o valor SHALL considerar só esses. A busca e a categoria não mudam a linha.
26. WHILE todas as faturas do mês da tela estão fechadas a linha SHALL ficar escondida, como no canvas. Na **Geral**, ela não aparece.
27. A navegação, a etiqueta, o botão e a linha SHALL caber sem rolagem lateral em 1280 × 900 e 375 × 844, conforme [Banco fechado no celular](captures/dezembro-com-banco-fechado-celular.png) e [Últimas parcelas no celular](captures/ultimas-parcelas-celular.png).

### S4: Combinar limites por pessoa e ver quanto resta (P1)

A ADM define os limites de uma pessoa em **Configurações** e vê na aba dela quanto ainda pode gastar.

**Acceptance Criteria**

28. WHILE a pessoa da aba tem limite em **Parcelados e recorrentes** ou em **Compras do mês** a coluna SHALL mostrar a barra, o valor **disponível** e **de** com o limite, conforme [Você, dois limites](../../../design/finny-canvas/project/Finny-3-Dois-Limites.dc.html). O gasto comparado SHALL ser o da categoria nos cartões da pessoa mais a parte dela na mesma categoria em cartões de outras pessoas ou sem responsável, e a coluna SHALL mostrar esse mesmo valor (AD-112). **Pix e outros** fica fora do limite.
   - R$ 636,90 nos cartões da pessoa e R$ 60,00 em outros, com limite de R$ 1.600,00 → a coluna mostra **R$ 696,90** e **R$ 903,10 disponível**
   - gasto de R$ 619,80 com limite de R$ 1.600,00 → **R$ 980,20 disponível de R$ 1.600,00**
   - o mesmo gasto e mais R$ 60,00 de **Compras do mês** em cartão de outra pessoa → **Parcelados e recorrentes** não muda, e **Compras do mês** desconta os R$ 60,00
   - parte em outros cartões ou estorno → o valor **disponível** ou **acima** abre um balão, conforme [Você, conta do limite](../../../design/finny-canvas/project/Finny-3-Conta-Do-Limite.dc.html): **Compras**, **Estornos**, **Em outros cartões** e **Conta no limite**. A linha com valor zero não aparece. Sem outros cartões e sem estorno, não há balão (AD-095)
   - o balão abre com o mouse por cima, clique, toque ou teclado, fecha com Esc ou clique fora e não muda a altura da coluna
   - compra oculta do total, em qualquer cartão → fora do limite, junto com o estorno dela; encargos → fora
   - o estorno desconta da coluna e do limite, na parte de quem ficou com ele (critério 48). Compra de R$ 100,00 em 2x, com a parcela de R$ 50,00 estornada → **Parcelados e recorrentes** mostra R$ 0,00
29. WHEN o gasto chega a 90% do limite THEN a coluna SHALL mostrar **Quase no limite**. IF ele passa do limite THEN SHALL mostrar **Estourou**, a barra cheia e o valor **acima**, conforme a [folha da Geral](../../../design/finny-canvas/project/Finny-DS-Geral.dc.html). A porcentagem é arredondada para o inteiro mais próximo.
   - limite de R$ 100,00: R$ 89,00 → sem etiqueta; R$ 90,00 → **Quase no limite**; R$ 100,00 → **Quase no limite** e **R$ 0,00 disponível**; R$ 100,01 → **Estourou** e **R$ 0,01 acima**
30. IF a categoria não tem limite THEN a coluna SHALL ficar como hoje, conforme [Gabi, um limite](../../../design/finny-canvas/project/Finny-3-Um-Limite.dc.html). IF o valor da coluna está **Indisponível** THEN a barra e a etiqueta SHALL NOT aparecer. IF falta a leitura de um cartão de outra pessoa THEN vale a soma conhecida, sem aviso, como em **Outros cartões e Pix** (AD-061 e AD-078). **Outros cartões e Pix** não tem limite.
31. O Finny SHALL aplicar o limite atual a todos os meses, abertos ou fechados, comparando com o gasto de cada mês.
   - mudar o limite de R$ 500,00 para R$ 600,00 em janeiro → dezembro também passa a comparar com R$ 600,00
32. WHILE a ADM marca só alguns cartões a barra, a etiqueta e o valor disponível SHALL ficar escondidos, porque a coluna mostra só uma parte do gasto. A busca e a categoria da lista não mudam a faixa.
33. O Finny SHALL mostrar em **Configurações**, na coluna de cada pessoa com cartão vinculado, inclusive **Você**, os dois limites ou **Sem limite**, conforme [Cartões](../../../design/finny-canvas/project/Finny-1-Cartoes.dc.html). WHEN a ADM usa a engrenagem THEN SHALL abrir a gaveta **Editar responsável**, conforme [Responsável](../../../design/finny-canvas/project/Finny-1b-Responsavel.dc.html), com o nome só para leitura e os limites preenchidos. IF a pessoa não tem cartão vinculado THEN a coluna SHALL NOT ter a engrenagem nem os limites, e ela continua sem aba.
   - o último cartão da Gabi vai para Você → os limites dela somem da coluna, continuam salvos e voltam com o próximo cartão
34. WHEN a ADM usa **Salvar** THEN o Finny SHALL gravar os dois limites, fechar a gaveta, mostrar os valores na coluna e avisar **Gabi atualizado**, com o nome da pessoa. O campo em branco tira o limite. IF o valor não é válido THEN o campo SHALL mostrar **Use o formato 1.600,00.**, e **Salvar** fica desabilitado.
   - `1.600,00` e `1600` → aceitos; `2,0,0`, `0` e `-10` → recusados; acima de R$ 999.999,99 → **Informe um valor de até R$ 999.999,99.**
   - **Cancelar**, **Fechar** e Esc → nada é gravado
35. IF a gravação falha THEN a gaveta SHALL continuar aberta, com o que foi digitado e a opção de tentar de novo. IF os limites mudaram em outra janela THEN a resposta SHALL ser 409, sem gravar, e a tela mostra os valores atuais.
   - repetir o mesmo **Salvar** depois de perder a resposta → 200, como no vínculo do cartão
36. O limite SHALL NOT mudar totais, atribuições ou divisões, nem impedir ação alguma. Na **Geral**, ele não aparece.
   - a compra que estoura o limite → pode ser atribuída como hoje
37. A faixa com barra e a gaveta SHALL caber sem rolagem lateral em 1280 × 900 e 375 × 844.

### S5: Ver só o que é da pessoa (P1)

Na aba, a ADM esconde o que é só de outras pessoas e confere os lançamentos de que a pessoa participa.

**Acceptance Criteria**

38. WHILE a ADM está na aba de uma pessoa a lista SHALL oferecer **Tudo** e **Somente meus lançamentos** no lugar de **Tudo**, **Cartões** e **Outros cartões e Pix**. A lista começa em **Tudo**, conforme [Somente meus lançamentos](captures/somente-meus.png) e [Somente de Gabi](captures/somente-de-gabi.png).
   - na aba de outra pessoa, o nome é **Somente de Gabi**
   - o controle aparece mesmo sem nada em **Outros cartões e Pix**
39. WHEN a ADM escolhe **Somente meus lançamentos** THEN a lista SHALL mostrar só os lançamentos em que a pessoa tem parte, inteiros ou divididos, nos cartões dela, em outros cartões e em **Pix e outros**. Cartão e banco sem nenhum lançamento dela SHALL sair da lista.
   - compra inteira da Gabi no cartão de Você → some da aba **Você**; dividida entre os dois → fica
   - estorno ou encargo que cabe à pessoa → fica
40. WHILE o filtro está ativo a coluna **Valor** e os subtotais dos bancos SHALL mostrar só a parte da pessoa. A compra dividida mostra também **Compra de R$ 120,00**, como em **Em outros cartões**. O campo `Valor` da resposta continua com a compra inteira, e a parte vem em `ParteDaPessoa`, também na compra agrupada com estornos.
   - com o filtro ativo, **Editar divisão** e **Desfazer divisão** na compra de R$ 120,00 → usam R$ 120,00
   - compra de R$ 120,00 ao meio e outra de R$ 30,00 só dela → banco com R$ 90,00
   - compra oculta do total → aparece como em **Tudo**, sem somar
41. O filtro SHALL valer junto com a busca, a categoria e os cartões marcados. O cartão preto, a faixa, os limites e as contagens das categorias SHALL ficar como estão. IF nada corresponde THEN a lista SHALL mostrar o estado vazio atual, com **Limpar**.
   - buscar `60` ou `120` → encontra a compra de R$ 120,00 dividida ao meio
42. WHILE o filtro está ativo as edições e a seleção SHALL funcionar como hoje e alcançar a compra inteira, não só a parte. WHEN a ADM passa uma compra inteira para outra pessoa THEN a linha SHALL sair da lista, com o aviso e **Desfazer**. O filtro SHALL continuar ativo depois de uma edição, de **Desfazer** e de **Atualizar dados do banco**, mesmo sem nada em **Outros cartões e Pix**.
43. WHEN a ADM vai para a **Geral** THEN a lista SHALL voltar a **Tudo**. A **Geral** continua com **Tudo**, **Cartões** e **Pix e outros**.
44. O controle SHALL caber sem rolagem lateral em 1280 × 900 e 375 × 844, conforme [celular](captures/somente-meus-celular.png).

### S6: Receber cada lançamento com o dono do cartão (P1)

Pedida pelo usuário em 25/12/2026 (AD-093). A compra nova no cartão da Gabi já chega com a Gabi, e a ADM só muda as exceções.

**Acceptance Criteria**

45. WHEN o banco envia um lançamento novo, compra, encargo ou estorno, THEN o Finny SHALL deixá-lo com o responsável do cartão naquele momento. Em cartão sem responsável, ele fica com **Você**. O estorno ligado a uma compra continua com quem tem a compra.
   - estorno sugerido que a ADM confirma → fica com o dono do cartão, salvo quando ela escolheu outra pessoa para os outros estornos da compra
46. O que já chegou e o que a ADM escolheu SHALL NOT mudar, nem em outra atualização, nem ao trocar o dono do cartão. O novo dono vale para os próximos lançamentos.
47. WHEN o Finny completa uma parcela que o banco ainda não enviou THEN ela SHALL seguir a atribuição da parcela anterior e, sem atribuição nela, o responsável do cartão.
48. O estorno SHALL descontar do gasto em todos os valores por categoria: a tabela **Totais** da **Geral**, as colunas da aba da pessoa e o limite. O parcelado desconta de **Parcelados e recorrentes**, e o à vista, de **Compras do mês**, mesmo quando a compra dele não está na fatura (AD-096).
   - R$ 1.676,97 de parcelados e R$ 89,20 em estornos → **R$ 1.587,77** na coluna, no limite e em **Totais**
   - a tabela **Totais** troca **Estornos e encargos** por **Encargos**. As colunas somadas são o **Total das faturas**, em cada linha e no rodapé
   - nenhum total de fatura muda, porque ele já descontava os estornos
   - o filtro **Estornos e encargos** da lista continua, para encontrar o estorno

## Slices

1. **Canvas.** Feito em 23/12/2026 na cópia local: [banco fechado](captures/dezembro-com-banco-fechado.png), [janeiro](captures/janeiro.png) e [Últimas parcelas](captures/ultimas-parcelas.png).
2. **S1.** Servidor, contrato e tela, critérios 1 a 12. A edição fora do mês inicial fica desligada até a S2.
3. **S2.** Edição e Pix por mês, critérios 13 a 20.
4. **S3.** Últimas parcelas, critérios 21 a 27.
5. **S4.** Limites por pessoa, critérios 28 a 37. Entra depois da S3 e antes da revisão independente, que cobre a spec inteira. Aprovada em 24/12/2026.
6. **S5.** Filtro da pessoa, critérios 38 a 44, depois da S4 e antes da revisão. O quadro do canvas é atualizado antes do código, com a aprovação do usuário.
7. **S6.** Responsável na chegada, critérios 45 a 47. Só no servidor, sem migração. Feita antes da S5, porque não depende dela.

Em 24/12/2026, o usuário aprovou a S1 e pediu o PR dela antes das outras: "ja fiz a etapa 1, pode aprovar e fazer o pr". No mesmo dia, aprovou a S2 e liberou a S3: "pode finalizar qdo puder e ir para a s3, a s2 esta show". Depois de conferir a S3 com a fatura real, também a aprovou: "Bateu, aprovo". O reconhecimento dos pagamentos em qualquer banco já está [feito](../../../docs/entregas.md#pagamentos-de-fatura-reconhecidos-em-qualquer-banco).

## Verification

- **Servidor.** xUnit em `api/tests/Finny.Tests`. A regra principal é a virada: dois bancos no mesmo mês, um fecha, e o total, as abas e as edições continuam iguais, com a fatura e o `billId` chegando juntos e em cada uma das duas ordens. Cobrir também os exemplos dos critérios 3, 9, 16, 19 e 23. Na S4, os dos critérios 28 a 36. Na S5, os dos critérios 39 a 43. Na S6, 45 a 47.
- **Interface.** Playwright em `web/tests`, com dados fictícios, nos critérios 4 a 7, 12, 14, 18, 21, 22, 26 e 27. Na S4, 28 a 30, 32 a 35 e 37. Na S5, 38 a 44.
- **Fatura real.** Em uma cópia do banco local, simular o fechamento de dezembro banco a banco. No fechamento de verdade, o usuário compara com as faturas.

## Out of scope

| Excluded | Why |
| --- | --- |
| Aviso de diferença com o valor oficial | O usuário não quer na tela. A comparação é feita por ele todo mês, e o que não bater se corrige no servidor. |
| Meses anteriores ao primeiro ciclo salvo | O usuário pediu para começar com os dados que o Finny já acompanha. |
| Tirar da soma a compra que o banco parou de enviar | O usuário não quer criar regra antes de precisar. O total pode ficar maior que o do banco, e a comparação mensal mostra. |
| Limite total por pessoa, limite de **Outros cartões e Pix** e histórico dos limites | O canvas desenha um valor por categoria, só nas duas categorias dos cartões. |
| Renomear, criar ou excluir responsável em **Configurações** | O canvas ainda não decidiu o que acontece com as compras de quem é excluído. O usuário aceitou deixar para outra jornada (AD-089). |
| Mudar o filtro da **Geral** | O usuário disse que pode ficar como está. |
| Aviso fora da aba quando um limite estoura | Não foi pedido. |
| Marcar a fatura como paga | Não foi pedido. |
| Avisar sozinho quando um banco fecha | O estado muda na próxima atualização dos dados. |
| Histórico para contas compartilhadas | Specs 09 e 10. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Pix em cada mês | A tela mostra o Pix com data naquele mês | O total da aba soma o Pix (AD-080). Sem isso, dezembro aberto em janeiro somaria o Pix de janeiro | y |
| **Todas as parcelas** a partir de uma fatura fechada | Muda a escolhida e as abertas | Mantém as outras fechadas como foram pagas | y |
| O que a fatura fechada aceita | Tudo o que a aberta aceita | O usuário não quer bloqueio e assume o efeito no total | y |
| Pix recorrente mudado em um mês passado | **Este e os próximos** muda também os meses já criados, e **Compra do mês** os retira | O nome da opção promete os próximos, e a seleção em lote já age assim | y |
| Data no topo | **vence em janeiro** no topo e o dia em cada cartão | Os bancos vencem em dias diferentes: 02, 05 e 07 | y |
| S4 · O que conta no limite | Os cartões da pessoa e a parte dela em cartões de outras pessoas, por categoria. **Pix e outros** não conta | O usuário escolheu. Assim o limite alcança quem gasta mais em cartões de outras pessoas, como a Mãe | y |
| S4 · Explicar a soma | Balão com a conta, aberto pelo valor **disponível** ou **acima**. Substitui a linha **Inclui R$ X em outros cartões** | O valor da coluna continua só com os cartões da pessoa, e a tela não ganha texto fixo | y - AD-095 |
| S5 · Nome nas outras abas | **Somente de Gabi**, com o nome da pessoa | «Meus» só faz sentido na aba **Você** | y |
| S5 · Valor da compra dividida | A parte da pessoa, com **Compra de R$ X** abaixo do nome | Assim o subtotal do banco diz quanto é dela | y |
| S4 · Pessoa com limite e sem cartão | Limite é só para quem tem cartão vinculado. Sem cartão, não há aba nem opção de limite | O usuário escolheu. Sem aba, o limite nunca apareceria | y |
| S4 · Estorno | O estorno desconta da coluna, do limite e de **Totais**: o parcelado em **Parcelados e recorrentes** e o à vista em **Compras do mês** | Ele diminui a fatura, então diminui o gasto | y - AD-096 |
| S4 · Limite em cada mês | Um valor só, igual em todos os meses | A ADM não precisa cadastrar de novo a cada virada. O mês antigo passa a comparar com o limite novo | y |
| S4 · Gaveta **Editar responsável** | Só os limites. O nome fica só para leitura, e **Excluir** não aparece | Renomear e excluir são outra jornada | y |

**Open questions:** none. As perguntas 1, 4 e 5, da S4, foram respondidas em 24/12/2026 (AD-091), e as 2 e 3, da S5, em 25/12/2026 (AD-092).

## Answers

- Mês pelo nome das compras: "Fatura de dezembro vence em janeiro nao [e?" - criterion 1 / AD-081.
- Voltar para pagar: "eu quero poder voltar pra janeiro a qualquer momento pra ver o historico, assim que virar o cartao ja vou ajeitando fevereiro e setano as compras com divisão e td mais, só que quero poder voltar no mes anterior pra pagar" - criteria 2, 4, 13 / AD-082.
- Meses oferecidos: "só os meses q temos dados ta, no caso começa com oq temos aq." - criterion 3 / Out of scope.
- Banco fechado: "a gente para de add valores naquela tabela para aquele mes e add esse botãozinho na linha do banco já para ir para a fatura atual caso queira" - criteria 7, 9 / AD-082.
- Pix: "o pix é outra parada, se eu lancei no mes é no mes q lancei, se coloquei recorrente eu vou pagar o pix sempre naquele dia, n tem pq tentar encaixar na mssm regra" - criterion 19.
- Escopo da spec: "o certo é fazer a 8 ja com esses pontos de virada de fatura q falamos * Parte 1 ok" - criteria 1 a 14 / AD-085.
- Divergência: "n achei legal e nao faz sentido essa divergencia, precisamos tratar no backend... Divergencia n podemos aceitar, mas vamos deixar isso pra quando acontecer, vou ir trazendo sempre as faturas pra compararmos todo mes" - criterion 9 / Out of scope / AD-083.
- Lugar das últimas parcelas: "Ultimas parcelas queria abaixo dos cards mas antes dos bancos" - criterion 21 / AD-084.
- Para que servem: "meu obj é saber quanto a fatura atual, proxima alivia" - criteria 21, 23.
- Visual: "gostei da B, monta uma spec 8 atualizada" - criteria 21, 22 / AD-084.

- Virada: "enquanto a fatura n fecha continuamos lançando em dezembro, quando fecha, rodamos alguma consolidação (n sei se ja tem) pra alterar as datas e as compras passarem pra janeiro" - criterion 9. A consolidação já existe: cada atualização dos dados refaz o mês das compras em `MesDaFatura.Decidir`.
- Todas as parcelas a partir da fechada: "Isso é obvio kkkk" - criterion 16.
- Fatura fechada: "N vamos bloquear nada, eu que me viro com as consequencias" - criterion 18 / AD-086.
- Menos regras: "mas ai a gnt vai ajustando, n quero ficar criando regra" - criteria 9, 11 / AD-087.
- Pix recorrente em mês passado: "o 3 acho q é isos msm" - criterion 19.
- Nome do mês, setas, **Fechada** e **Últimas parcelas**, com **Dezembro · vence em janeiro**: "1 - OK 2 - OK 3 - OK 4 - OK" - criteria 1, 4, 7, 21.
- Limites nesta spec: "ajusta essa s3 ai pra contemplar ou cria uma s4 por gentileza. Não altere codigo só ajuste a doc" - criteria 28 a 37 / AD-088.
- O que conta no limite, com o mesmo limite em todos os meses e a gaveta só com limites: "Contar outros cartões. O limite soma também a parte em cartões de outras pessoas; o resto igual" - criteria 28, 31, 33 / AD-089.
- Filtro da aba, com a imagem do controle atual: "Esse cara q eu fiz um quadrado é meio inutil do jeito q ta mas seria mto util trocar para "Tudo", "Somente meus lançamentos" que viria só oq estou fazendo parte, seja dividido ou só eu entende? No geral pode deixar como esta ou sugerrir algo" e "Gostaria q fosse incluido junto dessa s4 se possivel ou ter uma s5." - criteria 38 a 44 / AD-090.

- Pergunta 1, a linha que explica a soma: "sim, mostrar "Inclui R$ X em outros cartões"" - criterion 28 / AD-091.
- Pergunta 4, limite de quem não tem cartão: "não. Limite é só para quem tem cartão vinculado. Quem não tem não ganha aba nem opção de limite em Configurações." - criterion 33 / AD-091.
- Pergunta 5, estorno: "sim, o estorno de uma compra devolve o valor ao limite." - criterion 28 / AD-091.
- Perguntas 2 e 3, o nome **Somente de Gabi** e a parte da pessoa na compra dividida: "Aceito as duas recomendações e aprovo a S5. Mostre o quadro do canvas antes" - criteria 38, 40 / AD-092.
- Responsável na chegada: "Cada lançamento vem com o responsavel do seu cartão pq senao quando qualquer um gasta eu que fico sempre recebendo" - criteria 45 a 47 / AD-093.
- Quadro da S5: "Aprovo o quadro do filtro e pode implementar. Outros cartões segue só consulta" - criteria 38 a 44 / AD-094.
- Conta do limite, depois de comparar três desenhos: "A, implementa e ja commita, deixa essa feature 100%" - criterion 28 / AD-095.
- Estorno no gasto: "parcelados e recorrentes precisa contar o calculo do q eu gastei - estorno" e "sim tem q ser mas toma cuidado pra considerar em todo lugar pq n faz sentido nao considerar estorno sendo q vai diminuir na fatura" - criterion 48 / AD-096.

## Differences from the source

None - the product matches the source, nas S1 a S3. Na S4:

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Gaveta com nome editável e **Excluir** | Nome só para leitura, sem **Excluir** | y - AD-089 |
| Limite comparado só com o valor da coluna | Limite que soma também a parte em outros cartões | y - AD-089 |
| Nenhuma explicação da soma | Balão com a conta do limite, no canvas local desde 25/12/2026 | y - AD-095 |
| Tabela **Totais** com **Estornos e encargos** | **Encargos**, com o estorno descontado nas outras colunas, no canvas local desde 25/12/2026 | y - AD-096 |
| Engrenagem e limites em todas as colunas | Só na coluna de quem tem cartão vinculado | y - AD-091 |
| Na aba, **Tudo**, **Cartões** e **Outros cartões e Pix** | S5: **Tudo** e **Somente meus lançamentos** | y - AD-090 |

Os quadros anteriores do canvas mostravam outra navegação e outra fatura fechada. Eles foram atualizados com o que o usuário decidiu (AD-081 a AD-084). A [revisão](review.md) listou diferenças de tela entre o canvas e o app que são anteriores a esta entrega.

## Sources

- ![Dezembro com banco fechado](captures/dezembro-com-banco-fechado.png) - binding - setas do mês, banco fechado e botão para janeiro. [Quadro](../../../design/finny-canvas/project/Finny-3d-Fatura-Fechada.dc.html) · [Celular](captures/dezembro-com-banco-fechado-celular.png)
- ![Janeiro](captures/janeiro.png) - binding - o mês seguinte, com edição. [Quadro](../../../design/finny-canvas/project/Finny-3b-Proxima-Fatura.dc.html)
- ![Últimas parcelas](captures/ultimas-parcelas.png) - binding - a linha aberta na aba da pessoa. [Quadro](../../../design/finny-canvas/project/Finny-3-Ultimas-Parcelas.dc.html) · [Celular](captures/ultimas-parcelas-celular.png)
- [Tudo fechado](../../../design/finny-canvas/project/Finny-3c-Tudo-Fechado.dc.html) - binding - o mês quando todos os bancos fecharam.
- S4: [Você, dois limites](../../../design/finny-canvas/project/Finny-3-Dois-Limites.dc.html), [Gabi, um limite](../../../design/finny-canvas/project/Finny-3-Um-Limite.dc.html) e [folha da Geral](../../../design/finny-canvas/project/Finny-DS-Geral.dc.html) - binding - barra, valor disponível e etiquetas.
- S4: [Cartões](../../../design/finny-canvas/project/Finny-1-Cartoes.dc.html) e [Responsável](../../../design/finny-canvas/project/Finny-1b-Responsavel.dc.html) - binding - limites na coluna e na gaveta. Os controles de acesso desses quadros são da Spec 09.
- ![Somente meus lançamentos](captures/somente-meus.png) - binding - S5, o filtro ativo na aba **Você**. [Quadro](../../../design/finny-canvas/project/Finny-3-Somente-Meus.dc.html) · [Celular](captures/somente-meus-celular.png)
- ![Somente de Gabi](captures/somente-de-gabi.png) - binding - S5, o filtro ativo na aba de outra pessoa. [Quadro](../../../design/finny-canvas/project/Finny-3-Somente-Da-Gabi.dc.html)
- S5: imagem enviada pelo usuário em 24/12/2026, com o controle marcado - binding - qual controle muda. Não foi versionada porque mostra valores reais.
- [AD-013, AD-053, AD-059, AD-065, AD-079 e AD-080](../../STATE.md#decisions) - binding - parcelas fechadas, mês do Pix, parcelas calculadas, soma da fatura fechada, aba que some e total da aba.
- Código para começar a leitura: [`FaturaAberta.cs`](../../../api/src/Finny.Application/FaturaAberta.cs), em `ConsultarFaturas.Projetar`, [`LeiturasFatura.cs`](../../../api/src/Finny.Infrastructure/LeiturasFatura.cs), em `GravarAsync`, e [`Geral.tsx`](../../../web/src/features/geral/Geral.tsx).
