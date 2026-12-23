# Spec 07.5 · Outros cartões e Pix na aba da pessoa

[Índice do Finny](../../../README.md) · [Estado do projeto](../../STATE.md#handoff) · [Roteiro](../../../docs/entregas.md#outros-cartões-e-pix-na-aba-da-pessoa)

**Visual approved**: 2026-12-23 - user: "Achei otimo, segue a tlc e cria a documentação"
**Approved**: 2026-12-23 - user: "Aprovo o plano, mas siga meticulosamente a tlc"
**Settled mid-build:** none
**Review:** sent at fd4592c
**Fix pass:** done - o Pix oculto não faz mais a coluna afirmar R$ 0,00 com um cartão sem leitura (achado 1), e as linhas de outros cartões seguem o recuo, a altura e **Dividida** das capturas (2.1 a 2.4). As diferenças 2.5 a 2.10 já existiam em telas compartilhadas e foram levadas ao usuário.
**Break the plan:** round 1 - critical: 0 - high: 3. (1) A coluna pode mostrar um valor menor sem aviso quando falha a leitura do cartão de outra pessoa: o usuário escolheu não avisar (AD-078). (2) A lista e o grupo ficariam escondidos sem Pix no mês ou sem a leitura do cartão da própria pessoa: critério 18 e `ListaPorBanco.tsx` em Changes underneath. (3) A aba some quando a fatura do cartão da pessoa fecha antes das outras: o usuário escolheu tratar depois (AD-079). A rodada foi feita depois da aprovação, em 2026-12-23, porque tinha ficado pendente.

## Problem

A ADM dividiu com Mãe algumas compras feitas nos cartões de Você. Na **Geral**, a linha da Mãe em **Totais** mostra R$ 109,85. Na aba **Mãe**, **Parcelados e recorrentes** e **Compras do mês** mostram R$ 0,00, e as compras divididas não aparecem na lista.

A aba soma só o que está nos cartões vinculados à pessoa, como a [Spec 07](../fatura-por-responsavel/plan.md#criteria) combinou em RESP-20 a RESP-23. O caso da parte que está no cartão de outra pessoa ficou de fora. A **Geral** está certa e não muda.

Com esta entrega, a aba de cada pessoa mostra também o que é dela em cartões de outras pessoas, junto de **Pix e outros**, em **Outros cartões e Pix**.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Somar a mesma parte duas vezes | O grupo novo usa só os cartões que não estão vinculados à pessoa da aba. A faixa de categorias continua só com os cartões dela | 2, 8 |
| Mudar o valor da fatura no cartão preto ou os números da **Geral** | A parte em outros cartões tem um campo próprio na resposta e não entra em `Total`, `TotalDaVisao` nem `TotaisPorResponsavel` | 7, 9 |
| Mostrar na aba compras de outros cartões em que a pessoa não tem parte | O servidor escolhe as linhas pelas partes da pessoa antes de montar a resposta | 3 |
| Mostrar R$ 0,00 quando a leitura de um cartão de outra pessoa falhou | Sem valor conhecido e com leitura incompleta, o servidor devolve o total nulo | 6 |
| Editar pela aba uma compra do cartão de outra pessoa | As linhas não trazem estado de edição nem de seleção e ficam fora de `lancamentosDe` | 12, 13 |

## External behavior

None - a entrega só lê o que já está salvo no SQLite do Finny. A leitura da Pluggy não muda.

## Shape

O servidor calcula as partes e entrega a lista pronta. A interface troca o nome da coluna e do grupo nas abas e mostra dois blocos dentro dele.

1. `ConsultarFaturas.Projetar` (exists) já monta a `DistribuicaoPorResponsavel` com a fatura inteira, então as partes não dependem do recorte da aba.
2. `OutrosCartoes` (door 1, em `Finny.Application`) recebe os cartões abertos que não são da pessoa, escolhe as linhas em que ela tem parte e soma essas partes com `PartesNoTotal`.
3. `RevisaoDaFatura` (exists) aplica busca, categoria e origem às linhas novas e as inclui nas contagens.
4. `GastosDaPessoa` (exists) mostra a coluna, e `GrupoForaDaFatura` (o antigo `GrupoDePixEOutros`) mostra o grupo. Nas abas, `BlocosForaDaFatura` monta os dois blocos.

```mermaid
flowchart LR
    F["Fatura em aberto inteira (exists)"] --> C["1. ConsultarFaturas.Projetar e DistribuicaoPorResponsavel (exists)"]
    C -->|cartões da pessoa| R["3. RevisaoDaFatura (exists)"]
    C -->|cartões de outras pessoas ou sem responsável| O["2. OutrosCartoes com PartesNoTotal (door 1)"]
    X["Pix e outros do mês atual (exists)"] --> R
    O --> R
    R --> G["4. GastosDaPessoa (exists), GrupoForaDaFatura e BlocosForaDaFatura"]
```

```mermaid
erDiagram
    CICLO ||--o{ COBRANCA : "reúne"
    CICLO ||--o| VINCULO : "tem dono em"
    COBRANCA ||--o| ATRIBUICAO : "inteira de"
    COBRANCA ||--o| DIVISAO : "partes em"
    RESPONSAVEL ||--o{ VINCULO : "possui"
    RESPONSAVEL ||--o{ ATRIBUICAO : "recebe"
    RESPONSAVEL ||--o{ DIVISAO : "recebe parte"
```

New: nothing - read only.

States: none - a entrega só lê, e nenhum registro muda de estado.

**Changes underneath**

| Front | What changes |
| --- | --- |
| domain | Nada. As partes, a divisão e o vínculo já existem. |
| stored data | Nada. Sem migração. |
| contract | `FaturaAberta` ganha `OutrosCartoes`, preenchido só na aba de uma pessoa. O esquema da web é gerado de novo. |
| readers | `RevisaoDaFatura`, `ResumoPessoal.tsx`, `PixEOutros.tsx`, `ListaPorBanco.tsx`, `ListaDeLancamentos.tsx`, `useRevisao.ts`, `ResumoFatura.tsx` e `gastos.ts`. |
| shared code | `RevisaoDaFatura.Projetar` recebe as linhas novas - chamada só por `ConsultarFaturas.Projetar`, em `FaturaAberta.cs`. `FaturaAberta` ganha um campo - lida também por `SelecionarLancamentos.cs`, que segue sem as linhas novas (critérios 12 e 13), e montada pelos testes. `lancamentosDe` não muda - usada por `ListaDeLancamentos.tsx` e `useAtribuicoes.ts`. `ListaComDatas` sai de `CartaoDaFatura`, e `Total`, de `ListaPorBanco` - usadas pelos bancos e pelos blocos novos. A etiqueta do tipo pode quebrar a linha dentro da coluna, em `style.css`. |

`ResumoFatura.tsx` descobre se a fatura está vazia ao comparar a quantidade total com a de **Pix e outros**. As linhas de outros cartões também precisam sair dessa conta.

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/faturas/aberta` | Os parâmetros atuais. A origem `pix-e-outros` passa a incluir as partes em outros cartões quando há uma aba de pessoa | `FaturaAberta` com `OutrosCartoes` na aba e nulo na **Geral** | 200, 400, 401, 404 | Sessão com acesso à fatura |

As rotas de edição não mudam. A tela já consulta de novo a visão ativa depois de gravar.

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| 1 · Contrato da resposta | `OutrosCartoes`: total e total visível das partes, total e total visível já somados com **Pix e outros**, quantidades, mês da fatura por extenso, divisão entre compras e parcelas e linhas. Cada linha traz ID, data, descrição, tipo, valor da parte, valor da compra quando ele é diferente da parte, nomes dos responsáveis e nome do cartão com o final | Pôr as partes em `PixEOutros` misturaria a fatura, que segue o vencimento, com os gastos, que seguem o mês da data (AD-053). Somar na interface repetiria uma regra do servidor. |

Os nomes dos campos podem mudar na implementação. O que cada um informa fica como está na tabela.

## Criteria

### S1: Ver na aba o que é da pessoa em outros cartões (P1)

A ADM abre a aba da Mãe e encontra o valor e a lista das partes dela que estão em cartões de outras pessoas.

**Acceptance Criteria**

1. WHILE a ADM está na aba de uma pessoa o Finny SHALL mostrar **Outros cartões e Pix** como terceira coluna da faixa, mesmo sem Pix no mês, com a soma das partes dela em outros cartões e da parte dela em **Pix e outros**, conforme [Aba da Mãe](captures/aba-da-mae.png) ([estrutura](captures/aba-da-mae.aria.yml)).
    - R$ 109,85 em outros cartões e um Pix de R$ 50,00 → R$ 159,85
    - sem Pix no mês → R$ 109,85, conforme [Aba da Mãe sem Pix](captures/aba-da-mae-sem-pix.png) ([estrutura](captures/aba-da-mae-sem-pix.aria.yml))
    - nada nos dois → R$ 0,00, sem **Ver** e sem o grupo na lista
2. O Finny SHALL considerar como outros cartões todos os da fatura em aberto que não estão vinculados à pessoa da aba, inclusive os sem responsável.
3. O Finny SHALL incluir as compras divididas em que a pessoa tem parte, as compras inteiras atribuídas a ela e os estornos e encargos que cabem a ela. Uma compra sem parte dela não aparece nem é contada.
    - compra de R$ 120,00 dividida ao meio entre Você e Mãe, no Nubank de Você → R$ 60,00 na aba da Mãe
    - compra inteira de R$ 30,00 da Gabi no Itaú dela → não aparece na aba da Mãe
    - estorno de R$ 20,00 ligado a uma compra dividida ao meio → R$ 10,00 a menos na aba da Mãe (AD-011)
4. WHEN a ADM abre o grupo **Outros cartões e Pix** THEN o Finny SHALL mostrar o subtítulo **À parte da fatura** e até dois blocos, cada um com o próprio subtotal: **Em outros cartões**, com o mês da fatura em aberto, e **Pix e outros**, com o mês atual dos gastos. Um bloco sem linhas não aparece. **Ver** leva ao grupo como hoje.
5. O Finny SHALL mostrar em cada linha de **Em outros cartões** a data, o nome, **Compra de R$ X** com o valor em destaque, o cartão com o final, o tipo, os responsáveis e, na coluna **Valor**, só a parte da pessoa. IF a compra é inteira da pessoa THEN a linha SHALL omitir **Compra de R$ X**, porque o valor já está na coluna.
    - dividida → **Mercado do Bairro**, Compra de **R$ 120,00**, Nubank · Final 5530, e R$ 60,00 em **Valor**
    - inteira de R$ 48,70 → nome, Nubank · Final 5530, e R$ 48,70 em **Valor**
6. IF a leitura de algum cartão de outra pessoa está incompleta e não há valor conhecido da pessoa em outros cartões nem em **Pix e outros** THEN a coluna SHALL mostrar **Indisponível**. Com algum valor conhecido, SHALL mostrar a soma conhecida, sem etiqueta (AD-061) e sem aviso na aba (AD-078).
7. (Cartão preto e distribuição revistos pela AD-080, que soma **Outros cartões e Pix**.) O cartão preto, a distribuição dentro dele, **Parcelados e recorrentes**, **Compras do mês** e os bancos da lista SHALL continuar só com os cartões vinculados à pessoa.
8. WHILE a aba mostra todos os cartões da pessoa e a leitura está completa, a parte dela nos próprios cartões, somada à parte em outros cartões, SHALL ser igual ao valor das faturas na linha dela em **Totais** da **Geral**. A conta inclui estornos e encargos, que não têm coluna na faixa.
    - Mãe: R$ 0,00 nos próprios cartões + R$ 109,85 em outros = R$ 109,85 na **Geral**
9. Na **Geral**, o nome continua **Pix e outros**, e a coluna, o grupo, a origem e **Totais** SHALL ficar como estão.
10. O filtro de cartões da aba SHALL manter o valor e as linhas de **Outros cartões e Pix**.
11. A coluna, o grupo e as linhas SHALL caber sem rolagem lateral em 1280 × 900 e 375 × 844, conforme [Aba da Mãe no celular](captures/aba-da-mae-celular.png) ([estrutura](captures/aba-da-mae-celular.aria.yml)), só com os estilos que já existem na [folha de estilo](../../../design/finny-canvas/project/finny.css).
18. WHILE há linhas em outros cartões o Finny SHALL mostrar a lista, a busca, o grupo e **Ver**, mesmo sem Pix no mês de ninguém e mesmo sem o total dos cartões da própria pessoa.
    - cartão da Mãe sem leitura, sem Pix e R$ 60,00 no Nubank de Você → coluna com R$ 60,00, e **Ver** abre o grupo com a compra

### S2: Encontrar e conferir sem editar (P1)

As linhas novas participam da busca e dos filtros. A edição continua na **Geral** ou na aba de quem tem o cartão.

**Acceptance Criteria**

12. As linhas de **Em outros cartões** SHALL mostrar tipo e responsável sem menu e sem caixa de seleção. O bloco **Pix e outros** mantém as ações de hoje.
13. WHEN a ADM usa **Selecionar todos** ou a caixa do grupo THEN o Finny SHALL marcar só o que pode ser editado. A caixa do grupo aparece apenas quando há gasto de **Pix e outros** para marcar.
14. WHEN a ADM busca por nome ou valor, ou escolhe uma categoria, THEN o Finny SHALL aplicar o filtro também às linhas de outros cartões e incluí-las nas contagens. A busca por valor encontra a parte e o valor da compra. O valor da coluna na faixa não muda.
    - na aba da Mãe, buscar «60» ou «120» encontra o Mercado do Bairro
15. WHILE há linhas em **Outros cartões e Pix** a lista SHALL oferecer a origem **Outros cartões e Pix** no lugar de **Pix e outros** na aba da pessoa, mesmo sem Pix no mês. O subtotal visível do grupo fica separado do subtotal da fatura.
16. WHILE uma compra de outro cartão está oculta do total ela SHALL ficar fora do valor, das linhas e das contagens da aba. **Mostrar todos** e o filtro **Ocultos** da aba não alcançam essa compra. Ela volta a aparecer quando a ADM a mostra na **Geral** ou na aba de quem tem o cartão.
17. WHEN a ADM muda na **Geral** a atribuição ou a divisão de uma compra, ou troca o vínculo do cartão em **Configurações**, THEN a aba SHALL refletir a mudança na consulta seguinte.
    - vincular à Mãe o Nubank de Você → a compra passa para os bancos da aba dela e sai de **Em outros cartões**

## Slices

1. **Canvas.** Comparar o canvas online com a cópia local, levar o visual aprovado para `finny.js` e `dados.cjs`, gerar os quadros e conferir com o usuário. A [estrutura usada na prévia](#prévia-usada-na-aprovação) está descrita abaixo.
2. **S1.** Servidor, contrato e tela, critérios 1 a 11 e 18.
3. **S2.** Busca, origem, seleção e ocultos, critérios 12 a 17.

As duas fatias saem juntas para a `main`. A S1 sozinha deixaria as linhas novas fora da busca.

## Verification

- **Servidor.** xUnit em `api/tests/Finny.Tests`, com os casos dos critérios 2, 3, 5, 6, 8, 10 e 14 a 17. O critério 8 é a regra principal e precisa de um caso com divisão, compra inteira, estorno proporcional, encargo e item oculto.
- **Interface.** Playwright em `web/tests`, com dados fictícios, nos critérios 1, 4, 5, 7, 9 e 11 a 15.
- **Fatura real.** O usuário confere se a aba **Mãe** mostra o valor da linha dela na **Geral**.

## Out of scope

| Excluded | Why |
| --- | --- |
| Editar, atribuir, ocultar ou selecionar pela aba uma compra do cartão de outra pessoa | A edição já existe na **Geral** e na aba de quem tem o cartão. |
| Aba para quem não tem cartão vinculado | As abas seguem os cartões vinculados (Spec 07). Quem não tem cartão aparece em **Totais** da **Geral**. |
| Manter a aba quando a fatura do cartão da pessoa fecha antes das outras | Continua a regra da Spec 07 (RESP-05). A correção fica para uma entrega própria antes da Spec 09 (AD-079). |
| Atribuir automaticamente as compras do cartão à pessoa vinculada | O vínculo é separado da atribuição (AD-019). |
| Acesso de outra conta a esses valores | Spec 09. Esta entrega prepara a lista que ela vai compartilhar. |
| **Copiar resumo** e **Últimas parcelas** no app | Aparecem nas capturas porque fazem parte do canvas. No canvas, o texto de ajuda de **Copiar resumo** precisa usar o nome novo. |

## Assumptions

O usuário confirmou estes pontos ao aprovar o plano em 2026-12-23. Eles foram apresentados no chat antes da aprovação:

- Em outros cartões, a compra só pode ser consultada na aba. Quem quiser editar vai à **Geral** ou à aba de quem tem o cartão (critério 12).
- A compra de outro cartão que está oculta não aparece na aba, para **Mostrar todos** não alterar algo que ali é só consulta (critério 16).
- A compra com estornos aparece em uma linha só, com a parte líquida da pessoa e sem abrir os detalhes. **Compra de** usa o valor líquido.
- Créditos sugeridos e ajustes em conferência ficam fora, porque ainda não contam em **Totais**.
- Em **Pix e outros**, a linha continua com o valor inteiro do gasto, e o subtotal, com a parte da pessoa, como na [Spec 07.2](../lancamentos-manuais/plan.md#criteria).

**Efeito esperado nas outras abas.** Uma compra começa em **Você**, mesmo no cartão vinculado a outra pessoa. Por isso, a aba **Você** também vai mostrar as compras dos cartões da Mãe e da Gabi que ainda não foram atribuídas a elas. O valor confere com a **Geral**. Se essas compras são de quem usa o cartão, a ADM as passa com **Atribuir a**.

**Open questions:** none - all resolved or logged above.

## Answers

- Q1 · Avisar na aba quando a leitura do cartão de outra pessoa falhou - "Não avisar" - criterion 6 / AD-078.
- Q2 · Aba que some quando a fatura do cartão da pessoa fecha antes das outras - "Tratar depois (Recommended)" - Out of scope / AD-079.
- Problema - "na visao dela fica zerado os valores. Gostaria de uma ideia para q ela visse as divisoes de outros cartões. A visao geral esta certa." - criteria 1, 3, 8, 9.
- Reaproveitar o grupo - "ja temos o pix e outros, n da pra usar dele e colocar como pix e outros cartoes?" - criteria 1, 4 / AD-075.
- Estilo - "entao mas ai vc saiu da folha de estilos ne" - criterion 11.
- Descrição da linha - "Compra de 120,00 | Sua parte R$ 60,00 já está otimo.", depois "· Cartão de Você / Tira isso da ultima linha" e "tira o | Sua parte R$ 49,85 / é literalmente a colna valor ne kkk" - criterion 5 / AD-076.
- Aprovação do plano, depois de ver no chat os cinco pontos de Assumptions e o efeito na aba **Você** - "Aprovo o plano, mas siga meticulosamente a tlc" - criteria 5, 12, 13, 16 / Assumptions.
- Visual final e documentação - "Achei otimo, segue a tlc e cria a documentação, segue a partir da main e faz toda a parte de doc, sem implementar." - criteria 1, 4, 5, 11.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| O canvas usa **Pix e outros** na faixa e no grupo das abas | **Outros cartões e Pix** nas abas, com dois blocos. **Pix e outros** continua na **Geral** | y - AD-075 |
| O [documento de produto](../../../docs/produto.md#configurações-e-compartilhamento), para a Spec 09, prevê mostrar o responsável do cartão de origem | A linha mostra só o nome do cartão e o final | y - AD-076 |
| Na Spec 07.2, a coluna some quando não há Pix no mês | Na aba da pessoa, a coluna fica sempre visível | y - AD-075 |
| A captura mostra a caixa do grupo com um Pix editável | A caixa marca só o Pix | y - AD-077 |

## Prévia usada na aprovação

As capturas usam dados fictícios e vêm de uma prévia montada com `finny.js` e `finny.css` reais, sem estilo novo. O canvas ainda não foi alterado, nem comparado com a versão online. Para levar o visual ao canvas em `design/finny-canvas/project/finny.js`:

- `deFora` inclui, nas abas, as compras de cartões cujo dono não é a pessoa da visão. Cada uma leva o valor da parte, o valor da compra, o nome do cartão e a marca de que é só para consulta. `editavel` recusa essas linhas.
- O nome do grupo depende da visão e é usado na coluna, na origem, em **Ver** e no painel.
- Os dois blocos reaproveitam `cartao-bloco` e `cartao-topo`. O texto de apoio usa um único `span` por linha, porque `lancamento-info` é flexível e separaria as palavras.
- O valor em destaque usa peso 600 e `var(--cor-forte)`.
- Na prévia, o texto **Gastos de dezembro** é fixo. No canvas, ele precisa seguir o mês dos dados.
- Os quadros afetados são as abas em `Finny-3-Mae`, `Finny-3-Sem-Limite`, `Finny-3-Um-Limite`, `Finny-3-Dois-Limites` e `Finny-3-Mais-Pessoas`.

## Sources

- [AD-011, AD-019, AD-053, AD-061, AD-075 e AD-076](../../STATE.md#decisions) - binding - divisão do estorno, vínculo, mês do Pix, total sem etiqueta e as decisões desta spec.
- ![Aba da Mãe](captures/aba-da-mae.png) - binding - coluna, grupo, blocos e linhas.
- ![Aba da Mãe sem Pix](captures/aba-da-mae-sem-pix.png) - binding - grupo sem o bloco **Pix e outros** e sem caixa.
- ![Aba da Mãe no celular](captures/aba-da-mae-celular.png) - binding - largura de 375 px.
- [Visão da Mãe no canvas](../../../design/finny-canvas/project/Finny-3-Mae.dc.html) - referência anterior a esta spec.
- Código para começar a leitura: [`FaturaAberta.cs`](../../../api/src/Finny.Application/FaturaAberta.cs), em `ConsultarFaturas.Projetar`, [`DistribuicaoPorResponsavel.cs`](../../../api/src/Finny.Application/DistribuicaoPorResponsavel.cs), [`PixEOutros.cs`](../../../api/src/Finny.Application/PixEOutros.cs) e [`RevisaoDaFatura.cs`](../../../api/src/Finny.Application/RevisaoDaFatura.cs). Na interface, [`ResumoPessoal.tsx`](../../../web/src/features/geral/ResumoPessoal.tsx) e [`PixEOutros.tsx`](../../../web/src/features/geral/PixEOutros.tsx).
