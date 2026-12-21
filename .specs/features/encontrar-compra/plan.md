# Encontrar uma compra

**Approved**: Pendente de aprovação do plano.

**Settled mid-build:** none

**Review:** Pendente de implementação.

**Fix pass:** Pendente de revisão.

**Break the plan:** round 1 - critical: 1, high: 4 - recorrência sem representação virou Q6. O plano abre o grupo quando a correspondência está nos detalhes, combina categoria e texto sobre o mesmo item, usa um exemplo que o agrupador existente produz e exige que as consultas coexistam com gravações.

## Problem

A ADM percorre as listas de todos os cartões da fatura em aberto para achar uma cobrança pelo nome ou pelo valor. A lista mistura compras do mês, parcelas, recorrências, estornos e encargos. A entrega permite encontrar e revisar o lançamento na Geral, com os totais da fatura como referência.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Exibir lançamentos ou contagens de outra conta ou outro vencimento | A projeção parte da leitura persistida da conta autorizada e do recorte que `ConsultarFaturas` já resolve. | 3 |
| Mudar o total da fatura, o saldo dos responsáveis ou o subtotal integral de um cartão ao filtrar | A consulta calcula os valores integrais antes de projetar a lista e devolve os valores visíveis em campos próprios. | 4, 11 |
| Consultar o banco de origem ou gravar dados ao digitar, selecionar categoria ou limpar | O caminho de consulta lê o SQLite. A atualização da Pluggy e os comandos de edição continuam com suas ações explícitas. | 3 |
| Exibir uma resposta antiga como se fosse da busca ou filtro atual | A interface cancela ou descarta respostas de critérios superados, inclusive quando uma atualização ou edição termina durante a consulta. | 8, 9 |
| Somar a sugestão de estorno ou contar a mesma cobrança duas vezes | O cálculo em centavos usa as ocorrências efetivas de cada linha agrupada uma única vez e trata sugestões e créditos em conferência conforme a consulta atual. | 4, 10, 11 |
| Disparar uma fila de consultas concorrentes a cada tecla ou bloquear gravações com a reserva de escrita de uma pesquisa | A Geral agrupa digitação em rajada e limita as consultas de busca em andamento. A leitura de fatura usa uma transação de leitura consistente, com reserva de escrita adiada. | 13 |

## External behavior

None - a pesquisa utiliza a leitura já persistida. A ADM pode acionar a atualização bancária existente, que fica fora do caminho da busca.

## Shape

A consulta reutiliza o vencimento, a autorização, a classificação financeira e a projeção por cartão de `ConsultarFaturas`. Correspondência, filtros, contagens e subtotais visíveis ficam na aplicação C#, exercitados pela suíte xUnit. A interface lida com controles, foco e estados da requisição.

1. `Geral` (exists) envia a busca e a categoria selecionadas pelo cliente tipado `consultarFatura` (exists).
2. `FaturaController` (exists) valida os parâmetros da consulta autenticada e encaminha os critérios e a conta a `ConsultarFaturas` (exists).
3. `ConsultarFaturas` lê `LeiturasFatura` (exists), resolve o vencimento e gera a fatura integral.
4. A projeção de revisão em `ConsultarFaturas` (exists) entrega a lista visível, as contagens e os subtotais separados dos valores integrais.

```mermaid
sequenceDiagram
    participant G as Geral e consultarFatura
    participant C as FaturaController
    participant F as ConsultarFaturas
    participant L as LeiturasFatura
    G->>C: 1. Busca e categoria
    C->>F: 2. Conta e critérios validados
    F->>L: 3. Leitura persistida da conta
    L-->>F: 3. Dados para compor a fatura integral
    F-->>G: 4. Fatura integral em valores e lista visível, via FaturaController
```

**Changes underneath**

| Front | What changes |
| --- | --- |
| Domain | A categoria da revisão parte da classificação de cobranças existente. Grupos com créditos efetivos e o recorte de recorrências dependem de Q2 e Q6. |
| Stored data | A consulta usa os mesmos registros de ciclos, cobranças, responsáveis e atribuições. |
| Readers | A Geral lê resultados e metadados de revisão. O contrato OpenAPI e os tipos gerados passam a descrever os campos opcionais. |
| Shared code | `ConsultarFaturas.ExecutarAsync` atende a consulta da Geral, confirmação e desfazimento de estorno, atribuição e `ImportarCobrancas`. As operações de escrita retornam a fatura integral. A recuperação de atribuição em `useAtribuicoes` continua conferindo a compra na consulta integral, mesmo que a lista filtrada a oculte. Critérios 2, 3 e 9. |
| Shared code | `LeiturasFatura.ConsultarAsync` atende `ConsultarFaturas`, inclusive quando é invocado depois de uma escrita. A leitura continua em um único snapshot e deixa de reservar a trava de escrita no início. As transações de atribuição, importação e estorno conservam a estratégia atual de escrita. Critério 13. |

```mermaid
erDiagram
    CARTAO ||--o{ CICLO : possui
    CICLO ||--o{ COBRANCA : inclui
    COBRANCA ||--o| ATRIBUICAO : recebe
    RESPONSAVEL ||--o{ ATRIBUICAO : assume
```

New: nothing - read only.

```mermaid
stateDiagram-v2
    [*] --> Integral
    Integral --> Consultando : Digitar ou escolher categoria
    ComResultados --> Consultando : Alterar os critérios
    SemResultados --> Consultando : Alterar os critérios
    Consultando --> Consultando : Substituir consulta em andamento
    Consultando --> ComResultados : Resposta atual com correspondências
    Consultando --> SemResultados : Resposta atual sem correspondências
    Consultando --> Falha : Erro da consulta atual
    Falha --> Consultando : Tentar de novo ou alterar critérios
    Consultando --> Integral : Limpar
    ComResultados --> Integral : Limpar
    SemResultados --> Integral : Limpar
    Falha --> Integral : Limpar
    Consultando --> Entrada : Sessão recusada
```

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/faturas/aberta` | Parâmetros opcionais `busca` e `categoria`. `categoria` aceita `todos`, `parcelados-e-recorrentes`, `compras-do-mes` e, se Q1 confirmar, `estornos-e-encargos`. | `FaturaAberta` com os valores integrais e a lista do filtro. Metadados opcionais `revisao` com contagem integral e visível, contagens por categoria e subtotal visível. Cada cartão visível traz contagem integral e subtotal visível próprios. | `200`, `400` com Validation Problem Details para categoria inválida e `401` sem sessão. | ADM autenticada. |

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| Contrato de consulta consumido pela web | Acrescentar `busca` e `categoria` opcionais a `GET /api/faturas/aberta`. Preservar a semântica integral de `total`, `totaisPorResponsavel` e `subtotal` dos cartões. A projeção inclui `revisao` e metadados explícitos do que está visível. | Filtrar a fatura apenas na interface duplicaria classificação e contagem fora do servidor. Sobrescrever os campos financeiros com o recorte faria o mesmo campo ter duas interpretações. |

## Criteria

### S1: Encontrar pelo nome na Geral (P1)

**Acceptance Criteria**

1. WHEN a ADM abre a Geral com uma fatura disponível THEN a interface SHALL exibir **Buscar por valor ou lançamento** acima dos cartões, abaixo de **Totais**, conforme o quadro inicial `captures/geral.png` (`captures/geral.aria.yml`), com os controles do recorte aprovado.
2. WHEN a ADM digita um trecho da descrição THEN a lista SHALL mostrar apenas as linhas correspondentes, na ordem e no cartão de origem. A busca ignora caixa, acentos e espaços nas pontas. Exemplo: `  farmacia  ` → `Farmácia Popular` e `Compra na Farmácia`; `farmacía` → mesmos resultados; `Padaria` → outra descrição.
3. WHEN a ADM consulta a lista THEN o servidor SHALL pesquisar somente o vencimento em aberto e os cartões da conta autorizada, sem gravar dados e sem acionar a Pluggy. A mesma consulta sem sessão retorna `401`, inclusive com parâmetros. Uma cobrança idêntica de outro ciclo fica fora das linhas e contagens.
4. WHILE houver filtro ativo THEN a Geral SHALL exibir os valores integrais da fatura e de **Totais**, inclusive quando a lista estiver vazia. O rótulo **Subtotal visível** identifica a soma do recorte da lista, com o subtotal integral como referência quando os valores diferirem.
5. IF a consulta ativa não encontrar correspondências THEN a Geral SHALL exibir **Nenhum lançamento encontrado** e **Limpar filtros**, conforme `captures/vazio.png` (`captures/vazio.aria.yml`), com a descrição da consulta. O estado vazio da própria fatura e os avisos de leitura indisponível continuam distintos.
6. WHEN a ADM usa **Limpar filtros** THEN a Geral SHALL limpar o campo, selecionar **Todos** e restaurar a lista integral. O controle funciona com mouse e teclado, e o foco volta à busca.

### S2: Encontrar pelo valor e restringir por categoria (P1)

**Acceptance Criteria**

7. WHEN a ADM busca um valor THEN a lista SHALL considerar o início do valor em reais. `64`, `64,5`, `64.5` e `R$ 64,50` encontram R$ 64,50; `4,50` não o encontra. Um crédito de magnitude R$ 64,50 pode ser encontrado com ou sem sinal. O resultado segue `captures/valor.png` (`captures/valor.aria.yml`).
8. IF a consulta atual ainda estiver pendente ou tiver falhado THEN a Geral SHALL informar o estado, preservar os critérios e oferecer nova tentativa na falha. Resposta anterior não substitui a consulta atual. Exemplo: completar `pada` depois de `mercado` mantém o resultado de `mercado`. `401` volta à entrada pelo fluxo existente.
9. WHEN a ADM atualiza a fatura ou conclui uma ação existente em um lançamento com filtro ativo THEN a Geral SHALL reaplicar os critérios aos dados atualizados. A recuperação de uma atribuição confere a fatura integral e a lista continua no recorte escolhido.
10. WHEN a ADM seleciona **Parcelados e recorrentes**, **Compras do mês**, **Todos** ou uma categoria confirmada em Q1 THEN a lista SHALL combinar a categoria com a busca atual. **Compras do mês** usa a classificação da cobrança na fatura em aberto, inclusive se a data de compra cair no mês anterior. O tratamento de recorrências depende de Q6. **Todos** remove somente a restrição de categoria. O filtro ativo segue `captures/recorte.png` (`captures/recorte.aria.yml`).
11. WHILE houver correspondências THEN a interface SHALL apresentar as contagens integrais das categorias e, com filtro ativo, a contagem e o subtotal visíveis. Na proposta de Q2, um grupo com parcela de R$ 64,50 e estorno integral de −R$ 64,50 aparece uma vez por resultado. Ao buscar `64,50` em **Estornos e encargos**, o grupo já abre com o crédito visível e o subtotal do recorte é −R$ 64,50. Em **Todos**, ao achar o mesmo grupo pela descrição, o subtotal é R$ 0,00. Em um grupo pendente, a sugestão fica fora da correspondência em valor e do subtotal. Cartões sem correspondência ficam fora da lista filtrada.
12. IF uma categoria inválida for enviada diretamente à API THEN ela SHALL retornar `400` com o erro de validação em `categoria`. Uma busca vazia ou composta apenas por espaços equivale a nenhuma restrição de texto.
13. WHEN a ADM digita várias teclas em intervalos menores que 300 ms THEN a Geral SHALL enviar uma consulta para o termo final após 300 ms sem digitação, com no máximo uma consulta de busca em andamento por aba. Duas consultas simultâneas a partir de abas diferentes usam snapshots consistentes. Um teste de integração mantém aberta uma transação de escrita sem commit, consulta a fatura em outra conexão e recebe os valores já confirmados, sem disputar a reserva de escrita.

### Verificação prevista

Cobrir as regras em xUnit com SQLite temporário e origem fictícia. Exercitar em Playwright a busca por descrição e valor, a composição dos filtros, respostas recebidas fora de ordem, edição com filtro ativo, restauração e estado vazio. Usar os tamanhos das referências e validar a largura estreita já usada na Spec 03 (375 × 844). Conferir no React Profiler a digitação e a troca de categoria com fatura fictícia representativa. Executar `dotnet test api/Finny.slnx`, `npm --prefix web run build` e a suíte Playwright existente. Após a implementação, usar o revisor independente do TLC Lean.

## Out of scope

| Excluded | Why |
| --- | --- |
| Seleção em lote, adição ou divisão de lançamento, edição de tipo, filtros de origem e fluxos fora do cartão | O roadmap da Spec 04 se concentra em localizar na lista da fatura em aberto. O contraste com o canvas aguarda Q1. |
| Navegação por vencimento, faturas fechadas, futuras ou por responsável, vínculos de cartões e copiar resumo | São jornadas distintas da busca na Geral. O contraste com o canvas aguarda Q1. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Q1 · Recorte visual e categorias | **Todos**, **Parcelados e recorrentes**, **Compras do mês** e **Estornos e encargos**, com busca, contagens e limpeza. Preservar as ações que já existem na Geral. | Reaproveita as categorias do canvas e da fatura atual, com foco em consulta. | n |
| Q2 · Grupos com parcelas e estornos | Buscar pelo grupo ou por ocorrências efetivas. Se o resultado vier de um item interno, já abrir o grupo. Caso haja categoria ativa, contar e somar só ocorrências da categoria que corresponderam. Com **Todos**, uma correspondência pelo grupo inteiro soma o grupo. | Um crédito efetivo continua encontrável em **Estornos e encargos** e a pessoa vê o item que encontrou, com o contexto da compra. | n |
| Q3 · Estado dos critérios | Manter os critérios durante atualizações e edições na Geral. Ao recarregar ou reabrir a página, começar em **Todos** com campo vazio. | A consulta corrente acompanha o trabalho sem persistir histórico de busca. | n |
| Q4 · Dados da referência e largura estreita | Usar os dados fictícios do canvas para testes e conferência visual, e validar as mesmas ações em 375 × 844. | O canvas usa dados ilustrativos e a largura estreita já foi conferida na entrega anterior. | n |
| Q5 · O que deve ser impossível | Confirmar as garantias em **Must never** e registrar eventuais casos adicionais. | As regras protegem dinheiro, escopo autorizado e estado da consulta. | n |
| Q6 · Identificação de recorrência | Manter o nome **Parcelados e recorrentes** do canvas e incluir as parcelas identificadas nesta entrega. Definir o reconhecimento de cobranças recorrentes numa etapa própria. | `CobrancaBancaria` tem informações de parcelas. O modelo e a importação atuais classificam cobranças únicas e recorrências da mesma forma, como compra. | n |

**Open questions:** Q1 a Q6 bloqueiam a aprovação.

## Answers

None - respostas pendentes.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Seletor de origem, fora do cartão, seleção, inclusão, edição de tipo, divisão, configurações, copiar resumo, seletor de vencimento e visões de cartões/pessoas | Controles de consulta aprovados para a fatura em aberto e ações já entregues da Geral. | n - Q1 |
| Dados fictícios do canvas | Fixture para verificação. A Geral usa os dados persistidos da conta em uso. | n - Q4 |
| Linhas com tipo **Recorrente** no filtro **Parcelados e recorrentes** | Proposta de usar apenas as parcelas que já podem ser identificadas pelo Finny nesta entrega. | n - Q6 |

## Sources

- [Roadmap](../../../docs/entregas.md) - binding - escopo de busca e recortes.
- [Guia de telas](../../../docs/guia-de-telas.md) - binding - composição da Geral com o fluxo de revisão.
- ![Geral sem filtro](captures/geral.png) - binding - [quadro Geral](../../../design/finny-canvas/project/Finny-3-Geral.dc.html), 1280 × 3412.
- ![Categoria Parcelados e recorrentes](captures/recorte.png) - binding - [quadro Revisão](../../../design/finny-canvas/project/Finny-2-Revisao.dc.html), 1280 × 2445.
- ![Busca por valor](captures/valor.png) - binding - [quadro Busca por valor](../../../design/finny-canvas/project/Finny-2i-Busca-Por-Valor.dc.html), 1280 × 1489.
- ![Busca sem resultado](captures/vazio.png) - binding - [quadro Busca sem resultado](../../../design/finny-canvas/project/Finny-2m-Busca-Vazia.dc.html), 1280 × 1225.
