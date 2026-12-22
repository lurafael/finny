# Encontrar uma compra

**Integração** · PR #6 incorporado à `main` no commit `366d44b`. Em 22/12/2026, o usuário confirmou que já conferiu a busca com a fatura real. [PR #6](https://github.com/lurafael/finny/pull/6)

**Approved**: 2026-12-21 - user: "aprovo"

**Settled mid-build:**

- Com filtro ativo, o cabeçalho do cartão conta cada grupo uma vez, como no critério 11. Sem filtro, ele continua contando as ocorrências, como nas entregas anteriores.
- Em **Todos**, buscar pelo resultado exibido de um grupo encontra o grupo inteiro. Nas demais categorias, só vale o valor de cada ocorrência.
- O crédito em conferência pode ser encontrado em **Todos** e fica fora do subtotal e das categorias. A sugestão pode ser encontrada só pela descrição.
- Enquanto a consulta espera, a lista anterior fica esmaecida com **Buscando lançamentos…**. Na falha, a lista sai da tela.

**Review:** 2026-12-21, revisor independente sobre o commit `57e0833`. Nenhum bloqueio, 2 achados importantes e 6 menores.

**Fix pass:** done - os oito achados foram corrigidos em `8883562`.

- **Limpar filtros** relê a fatura integral quando a busca trouxe uma leitura mais nova.
- A falha de uma alteração escondida pelo filtro aparece acima da lista, com **Mostrar lançamento**.
- As contagens das categorias acompanham a fatura atualizada mesmo quando a busca falha.
- **Tentar de novo** devolve o foco à busca.
- Uma leitura integral que chega durante a digitação respeita a pausa de 300 ms.
- Novas provas cobrem a leitura consistente durante uma gravação, o estorno com filtro ativo e a jornada por toque.

**Verificação** · Na abertura do PR #6, passaram 146 testes em `dotnet test api/Finny.slnx` com saída de build isolada, 68 testes Playwright e o build da web. Na revisão com 150 lançamentos fictícios, digitar e trocar de categoria renderizaram apenas os controles. Os cartões renderizaram quando a resposta chegou. A medição usou os commits do React no modo de desenvolvimento, sem a extensão React Profiler. As telas foram comparadas com as capturas em 1280 px e conferidas em 375 px. A conferência com dados reais está pendente. [PR #6](https://github.com/lurafael/finny/pull/6)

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
| Domain | A revisão usa a classificação das cobranças existentes e permite encontrar créditos efetivos dentro de grupos de compra. A categoria **Parcelados e recorrentes** inclui as parcelas identificadas, conforme AD-008. |
| Stored data | A consulta usa os mesmos registros de ciclos, cobranças, responsáveis e atribuições. |
| Readers | A Geral lê resultados e metadados de revisão. O contrato OpenAPI e os tipos gerados passam a descrever os campos de consulta conforme AD-009. |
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
| `GET /api/faturas/aberta` | Parâmetros opcionais `busca` e `categoria`. `categoria` aceita `todos`, `parcelados-e-recorrentes`, `compras-do-mes` e `estornos-e-encargos`. A categoria omitida equivale a `todos`. | `FaturaAberta` com valores integrais, lista correspondente aos critérios e metadados `revisao` com contagem integral e visível, contagens por categoria e subtotal visível. Cada cartão da lista traz a contagem integral e o subtotal visível. | `200`, `400` com Validation Problem Details para categoria inválida e `401` sem sessão. | ADM autenticada. |

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| Contrato de consulta consumido pela web | Acrescentar `busca` e `categoria` opcionais a `GET /api/faturas/aberta`. Preservar a semântica integral de `total`, `totaisPorResponsavel` e `subtotal` dos cartões. A projeção inclui `revisao` e metadados explícitos do que está visível. | Filtrar a fatura apenas na interface duplicaria classificação e contagem fora do servidor. Sobrescrever os campos financeiros com o recorte faria o mesmo campo ter duas interpretações. |

## Criteria

### S1: Encontrar pelo nome na Geral (P1)

**Acceptance Criteria**

1. WHEN a ADM abre ou recarrega a Geral com uma fatura disponível THEN a interface SHALL exibir **Buscar por valor ou lançamento** com o campo vazio e **Todos** selecionado, acima dos cartões e abaixo de **Totais**, conforme `captures/geral.png` (`captures/geral.aria.yml`) e AD-006.
2. WHEN a ADM digita um trecho da descrição THEN a lista SHALL mostrar apenas as linhas correspondentes, na ordem e no cartão de origem. A busca ignora caixa, acentos e espaços nas pontas. As consultas `  farmacia  ` e `farmacía` encontram `Farmácia Popular` e `Compra na Farmácia`. A consulta `Padaria` encontra as descrições que contêm esse termo.
3. WHEN a ADM consulta a lista THEN o servidor SHALL pesquisar somente o vencimento em aberto e os cartões da conta autorizada, sem gravar dados e sem acionar a Pluggy. A mesma consulta sem sessão retorna `401`, inclusive com parâmetros. Uma cobrança idêntica de outro ciclo fica fora das linhas e contagens.
4. WHILE houver filtro ativo THEN a Geral SHALL exibir os valores integrais da fatura e de **Totais**, inclusive quando a lista estiver vazia. O rótulo **Subtotal visível** identifica a soma do recorte da lista, com o subtotal integral como referência quando os valores diferirem.
5. IF a consulta ativa não encontrar correspondências THEN a Geral SHALL exibir **Nenhum lançamento encontrado** e **Limpar filtros**, conforme `captures/vazio.png` (`captures/vazio.aria.yml`), com a descrição da consulta. O estado vazio da própria fatura e os avisos de leitura indisponível continuam distintos.
6. WHEN a ADM usa **Limpar filtros** THEN a Geral SHALL limpar o campo, selecionar **Todos** e restaurar a lista integral. O controle funciona com mouse e teclado, e o foco volta à busca.

### S2: Encontrar pelo valor e restringir por categoria (P1)

**Acceptance Criteria**

7. WHEN a ADM busca um valor THEN a lista SHALL considerar o início do valor em reais. `64`, `64,5`, `64.5` e `R$ 64,50` encontram R$ 64,50; `4,50` não o encontra. Um crédito de magnitude R$ 64,50 pode ser encontrado com ou sem sinal. O resultado segue `captures/valor.png` (`captures/valor.aria.yml`).
8. IF a consulta atual ainda estiver pendente ou tiver falhado THEN a Geral SHALL informar o estado, preservar os critérios e oferecer nova tentativa na falha. Resposta anterior não substitui a consulta atual. Exemplo: completar `pada` depois de `mercado` mantém o resultado de `mercado`. `401` volta à entrada pelo fluxo existente.
9. WHEN a ADM atualiza a fatura ou conclui uma ação existente em um lançamento com filtro ativo THEN a Geral SHALL reaplicar os critérios aos dados atualizados. A recuperação de uma atribuição confere a fatura integral e a lista continua no recorte escolhido.
10. WHEN a ADM seleciona **Parcelados e recorrentes**, **Compras do mês**, **Estornos e encargos** ou **Todos** THEN a lista SHALL aplicar a categoria à busca atual. **Parcelados e recorrentes** inclui as parcelas identificadas. **Compras do mês** inclui compras classificadas como avulsas na fatura em aberto, inclusive quando a data da compra cai no mês anterior. **Estornos e encargos** inclui os créditos efetivos, mesmo quando agrupados, e os encargos. **Todos** remove somente a restrição de categoria. O filtro ativo segue `captures/recorte.png` (`captures/recorte.aria.yml`).
11. WHILE houver correspondências THEN a interface SHALL mostrar as contagens das categorias para a fatura integral e, com filtro ativo, a contagem e o subtotal do resultado. Conta-se cada grupo uma vez por categoria em que tem ocorrências elegíveis, e uma vez em **Todos**. Quando só um item interno corresponde, o grupo aparece aberto e o subtotal soma as ocorrências efetivas que correspondem. Ao buscar `64,50` em **Estornos e encargos**, um grupo com uma parcela de R$ 64,50 e um crédito de −R$ 64,50 abre com o crédito visível e contribui com −R$ 64,50 para o subtotal. Em **Todos**, buscar pela descrição do grupo faz as duas ocorrências contribuírem com R$ 0,00. Sugestões ficam fora da correspondência em valor e do subtotal. Cartões sem correspondência ficam fora da lista filtrada.
12. IF uma categoria inválida for enviada diretamente à API THEN ela SHALL retornar `400` com o erro de validação em `categoria`. Uma busca vazia ou composta apenas por espaços equivale a nenhuma restrição de texto.
13. WHEN a ADM digita várias teclas em intervalos menores que 300 ms THEN a Geral SHALL enviar uma consulta para o termo final após 300 ms sem digitação, com no máximo uma consulta de busca em andamento por aba. Duas consultas simultâneas a partir de abas diferentes usam snapshots consistentes. Um teste de integração mantém aberta uma transação de escrita sem commit, consulta a fatura em outra conexão e recebe os valores já confirmados, sem disputar a reserva de escrita.
14. WHILE a Geral estiver aberta a 375 × 844 THEN a ADM SHALL conseguir usar a busca, escolher qualquer categoria, limpar os filtros e abrir um lançamento com mouse, toque ou teclado, com os controles acessíveis na largura da janela.
15. WHEN a ADM abre a Geral fora do ambiente de verificação THEN a lista SHALL usar os dados persistidos da sua conta. Os dados fictícios do canvas ficam nas fixtures de teste e de conferência visual, conforme AD-007.

### Verificação prevista

Cobrir as regras em xUnit com SQLite temporário e origem fictícia. Exercitar em Playwright a busca por descrição e valor, a composição dos filtros, respostas recebidas fora de ordem, edição com filtro ativo, restauração e estado vazio. Usar os tamanhos das referências e validar a largura estreita já usada na Spec 03 (375 × 844). Conferir no React Profiler a digitação e a troca de categoria com fatura fictícia representativa. Executar `dotnet test api/Finny.slnx`, `npm --prefix web run build` e a suíte Playwright existente. Após a implementação, usar o revisor independente do TLC Lean.

## Out of scope

| Excluded | Why |
| --- | --- |
| Seleção em lote, adição ou divisão de lançamento, edição de tipo, filtros de origem e fluxos fora do cartão | O recorte aprovado concentra-se na consulta da fatura em aberto, conforme AD-006. |
| Navegação por vencimento, faturas fechadas, futuras ou por responsável, vínculos de cartões e copiar resumo | Essas jornadas têm fluxos próprios, conforme AD-006. |
| Reconhecer cobranças recorrentes | A classificação atual das cobranças é a base da consulta nesta entrega. Reconhecer recorrências fica para uma etapa própria, conforme AD-008. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Q1 · Recorte visual e categorias | Aplicar AD-006. | A Spec 04 entrega os controles de consulta. | y |
| Q2 · Grupos com parcelas e estornos | Aplicar o critério 11. | Um crédito efetivo continua encontrável em **Estornos e encargos** e a pessoa vê o item que encontrou no contexto da compra. | y |
| Q3 · Estado dos critérios | Aplicar os critérios 1 e 9. | A consulta corrente acompanha o trabalho sem persistir histórico de busca. | y |
| Q4 · Dados da referência e largura estreita | Aplicar os critérios 14 e 15. | O canvas usa dados ilustrativos e a largura estreita já foi conferida na entrega anterior. | y |
| Q5 · O que deve ser impossível | Aplicar as garantias em **Must never**. | As regras protegem os valores, o escopo autorizado e o estado da consulta. | y |
| Q6 · Identificação de recorrência | Aplicar AD-008. | `CobrancaBancaria` tem informações de parcelas. O modelo e a importação atuais classificam cobranças únicas e recorrências como compra. | y |

**Open questions:** none - as seis decisões de produto estão registradas.

## Answers

- Q1 Controles e categorias: "confirmo" - criteria 1, 2, 6, 7, 9, 10, 11 / AD-006 / Out of scope
- Q2 Grupos de parcelas e estornos: "confirmo" - criteria 7, 10, 11
- Q3 Estado dos filtros: "confirmo" - criteria 1, 9
- Q4 Dados fictícios e largura estreita: "confirmo" - criteria 14, 15 / AD-007
- Q5 Garantias da consulta: "confirmo" - criteria 3, 4, 8, 9, 11, 13
- Q6 Recorrências na categoria: "confirmo" - criteria 10 / AD-008 / Out of scope

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Seletor de origem, fora do cartão, seleção, inclusão, edição de tipo, divisão, configurações, copiar resumo, seletor de vencimento e visões de cartões/pessoas | Controles de consulta da fatura em aberto e ações já entregues da Geral. | y - AD-006 |
| Dados fictícios do canvas | Fixture para verificação. A Geral usa os dados persistidos da conta em uso. | y - AD-007 |
| Linhas com tipo **Recorrente** no filtro **Parcelados e recorrentes** | A categoria inclui as parcelas que o Finny identifica nesta entrega. | y - AD-008 |

## Sources

- [Roadmap](../../../docs/entregas.md) - binding - escopo de busca e recortes.
- [Guia de telas](../../../docs/guia-de-telas.md) - binding - composição da Geral com o fluxo de revisão.
- ![Geral sem filtro](captures/geral.png) - binding - [quadro Geral](../../../design/finny-canvas/project/Finny-3-Geral.dc.html), 1280 × 3412.
- ![Categoria Parcelados e recorrentes](captures/recorte.png) - binding - [quadro Revisão](../../../design/finny-canvas/project/Finny-2-Revisao.dc.html), 1280 × 2445.
- ![Busca por valor](captures/valor.png) - binding - [quadro Busca por valor](../../../design/finny-canvas/project/Finny-2i-Busca-Por-Valor.dc.html), 1280 × 1489.
- ![Busca sem resultado](captures/vazio.png) - binding - [quadro Busca sem resultado](../../../design/finny-canvas/project/Finny-2m-Busca-Vazia.dc.html), 1280 × 1225.
