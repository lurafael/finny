# Spec 07 · Ver a fatura por pessoa

**Status** · S1 implementada e verificada com dados fictícios em 2026-12-22. Aprovada pelo usuário em 2026-12-22. A S2a e a S2b estão implementadas, verificadas com dados fictícios, testadas e aprovadas pelo usuário em 2026-12-22. A S3 está implementada, verificada com dados fictícios e aprovada pelo usuário em 2026-12-22. [PR #9 da S1](https://github.com/lurafael/finny/pull/9), [PR #10 da S2](https://github.com/lurafael/finny/pull/10) e [PR #11 da S3](https://github.com/lurafael/finny/pull/11), integrados à `main` · [Resultado da S1](#resultado-da-s1) · [Resultado da S2a](#resultado-da-s2a) · [Resultado da S2b](#resultado-da-s2b) · [Resultado da S3](#resultado-da-s3)

**Approved**: 2026-12-22 - user: "Eu aprovo a S1." (somente S1)

**Approved**: 2026-12-22 - user: "Implemente a S2a da Spec 07 do Finny, seguindo a skill tlc-spec-lean." (somente S2a)

**Approved**: 2026-12-22 - user: "Continua a sequencia do finny, na doc aprovada por engileza" (libera a S2b, próxima rodada da sequência)

**Approved**: 2026-12-22 - user: "ok aprovo ja testei td" (aceite da S2a e da S2b entregues)

**Approved**: 2026-12-22 - user: "Implemente a S3 da Spec 07 do Finny (trocar e remover vínculos de cartão, RESP-15 a RESP-19), seguindo a skill tlc-spec-lean. Este pedido é minha aprovação para começar." (somente S3)

**Approved**: 2026-12-22 - user: "confirmo" (aceite da S3 entregue, depois do teste)

**Review:** sent at 0716fb9 - revisão independente do conjunto da Spec 07. A S1 teve uma revisão própria em d6d0340, sem mudanças na aplicação. [Revisão da S1](review-s1.md)

**Fix pass:** done - sem defeito de comportamento. Aparência da Geral e do cabeçalho alinhada às capturas: valor principal, rótulo **Vencimento**, posição do cartão preto, **Mostrar todos os cartões**, subtotal do Inter, altura do aviso do recorte e "Cartão de Gabi" no cabeçalho do cartão. [Revisão da Spec 07](review.md)

**Break the plan:** round 1 - critical: 0 - Quatro achados de alto impacto. Corrigidos data e cobertura de cartões omitidos, e integração da escrita com as proteções existentes. A quarta observação delimita o vínculo ao agrupamento identificável na fatura, com a limitação explícita em Landing.

## Problem

Na Geral, a ADM vê a fatura agrupada por cartão e a distribuição por responsável em **Totais**. Para conferir só os cartões de uma pessoa, precisa localizar cada cartão na lista. Também não há uma tela para registrar o vínculo entre cartão e responsável.

A ADM pode mover um cartão em **Configurações**, abrir a aba da pessoa em **Visão dos cartões** e escolher quais cartões entram na fatura exibida, como no canvas. **Totais** mostra a distribuição dos lançamentos do recorte ativo. Na **Geral**, aparece na tabela. Na aba de uma pessoa, aparece dentro do cartão da fatura, logo abaixo do valor. Por exemplo, uma parte atribuída à Gabi em um cartão de Você continua em **Totais** na **Geral** com todos os cartões selecionados.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Uma sessão ausente, expirada ou de outra conta lê dados ou grava um vínculo. | Proteção de sessão da área privada e consultas e validações com o ID da conta do servidor. | criterion 1, criterion 17 |
| Mover um cartão altera a atribuição, uma divisão, a versão do lançamento ou o valor da fatura integral. | Persistência de vínculo por cartão, em tabela separada. O cálculo usa as partes já registradas. | criterion 4, criterion 16 |
| **Totais**, o resumo e a lista usam conjuntos de cartões diferentes ou contam a mesma cobrança duas vezes. | Projeção do mesmo conjunto contabilizado na aplicação. Busca e categoria entram depois dessa projeção. | criterion 9, criterion 10, criterion 12 |
| Uma leitura indisponível aparece como R$ 0,00. | Cobertura e valor conhecido vêm da leitura persistida do recorte. | criterion 11 |
| Uma gravação desatualizada sobrescreve um vínculo confirmado. | Chave única do cartão, versão esperada e gravação atômica no SQLite. | criterion 18 |

## External behavior

None - O vínculo e o recorte usam SQLite. A autenticação e a atualização da Pluggy mantêm suas jornadas existentes. Mover cartões ou mudar o recorte usa somente a API local.

## Shape

Reusar **Geral**, a consulta da fatura aberta, a lista de revisão, a distribuição atual das partes e a proteção de sessão. A aplicação determina as abas, os cartões elegíveis, a cobertura, as contagens e todos os valores. React mantém apenas o recorte selecionado e os estados de interação e apresenta os dados preparados pela API.

1. A área privada em `main.tsx` (exists) abre a tela `Geral` (exists) ou **Configurações**. A ADM envia a escolha da aba e dos cartões pela Geral ou a mudança de vínculo por Configurações (new).
2. `FaturaController` (exists) recebe parâmetros opcionais do recorte. O controller de Configurações (new) recebe a consulta e a troca de vínculo na conta selecionada pelo servidor.
3. `ConsultarFaturas` (exists) determina o mesmo vencimento aberto da Geral e aplica o recorte de cartões antes de chamar `DistribuicaoPorResponsavel` (exists) e `RevisaoDaFatura` (exists). O caso de uso de vínculo (new) valida o cartão, o destino e a versão.
4. `LeiturasFatura` (exists) lê ciclos, cobranças, vínculos e cobertura em uma transação adiada. A importação marca a evidência recebida de cada ciclo de cartão. O armazenamento de Configurações (new) grava o vínculo no `BancoFinny` (exists) em transação.
5. A API devolve o catálogo de Configurações ou a fatura projetada. `Geral` (exists) e a tela de Configurações (new) mostram a leitura confirmada e descartam respostas superadas.

```mermaid
sequenceDiagram
    participant UI as main.tsx, Geral e Configurações
    participant API as FaturaController e controller de Configurações
    participant APP as ConsultarFaturas, DistribuicaoPorResponsavel e RevisaoDaFatura
    participant DB as LeiturasFatura e BancoFinny
    UI->>API: 1. Recorte ou vínculo escolhido
    API->>APP: 2. Entrada validada e conta da sessão
    APP->>APP: 3. Delimitar o recorte ou validar a mudança
    APP->>DB: 4. Ler retrato ou aplicar vínculo versionado
    DB-->>APP: 4. Dados confirmados
    APP-->>API: 5. Projeção da resposta
    API-->>UI: 5. Catálogo ou fatura
```

```mermaid
erDiagram
    CONTA ||--o{ CICLO_CARTAO : importa
    CONTA ||--o{ RESPONSAVEL : cadastra
    CONTA ||--o{ VINCULO_CARTAO : guarda
    VINCULO_CARTAO o|--o{ CICLO_CARTAO : "identifica o mesmo cartão em vários ciclos"
    RESPONSAVEL o|--o{ VINCULO_CARTAO : recebe
    CONTA ||--o{ LANCAMENTO : importa
    LANCAMENTO ||--o| ATRIBUICAO : distribui
    ATRIBUICAO ||--o| DIVISAO : "detalha as partes"
```

New: `VINCULO_CARTAO` identifica o cartão por conta, conexão, conta de crédito e final normalizado. A chave é independente do ciclo e aceita um único vínculo atual por cartão. **Você** é o responsável implícito e distinto de **Sem responsável**. [Persistência](#landing)

```mermaid
stateDiagram-v2
    state "Sem responsável" as Sem
    state "Vinculado" as Vinculado
    state "Gravando" as Gravando
    [*] --> Sem: cartão importado sem vínculo salvo
    Sem --> Gravando: escolher responsável
    Vinculado --> Gravando: trocar ou remover vínculo
    Gravando --> Vinculado: confirmar responsável no SQLite
    Gravando --> Sem: confirmar remoção no SQLite
    Gravando --> Sem: erro com vínculo anterior ausente
    Gravando --> Vinculado: erro com vínculo anterior existente
```

Na Geral, uma troca de aba recupera todos os cartões da nova visão. Um filtro enviado mantém a última visão confirmada enquanto carrega. Se a seleção perder validade por mudança confirmada de vínculos ou ciclos, recarregar a visão sem o recorte obsoleto. Se a aba deixar de existir, recuperar **Geral**.

**Changes underneath**

| Front | What changes |
| --- | --- |
| Domínio | Dono do cartão passa a ter estado persistido. `Responsavel`, `Atribuicao`, `Divisao` e a regra de estorno continuam com o significado atual. |
| Dados | A migração aditiva permite abrir um banco da Spec 06. Os cartões existentes começam em **Sem responsável**. Um novo ciclo usa o vínculo pela mesma chave do cartão. A cobertura de uma seleção usa a evidência registrada por ciclo de cartão depois da migração. |
| Leitores da fatura | `FaturaController` atende a consulta e retorna fatura integral após atualizar, atribuir, dividir, editar parcelas ou tratar um estorno. `Geral.tsx`, `useRevisao.ts` e `useAtribuicoes.ts` leem essas respostas. Manter as respostas antigas integrais e refazer a consulta do recorte ativo após uma edição confirmada. Nunca pintar o payload integral na aba de uma pessoa. |
| Shared code | `ConsultarFaturas.ExecutarAsync` é usado por `FaturaController`, `EditarParcelas` e `ImportarCobrancas`. A alteração de parâmetro é aditiva e o caminho padrão continua integral. `LancamentosDoRecorte` e `SugestoesDoRecorte` ainda sustentam a elegibilidade dos comandos de atribuição e ajuste em `AtribuirCompra` e `LeiturasFatura`. Filtrar a projeção de leitura sem mudar a elegibilidade dos comandos. |
| Busca e categorias | `RevisaoDaFatura` recebe só os cartões da visão selecionada. A busca e a categoria afetam lista, contagens pertinentes e subtotal visível, preservando o resumo financeiro e **Totais** da seleção de cartões. |
| Interface | `AreaPrivada` ganha a navegação para Configurações. A lista por cartão, edição em série, sessão e tratamento da cobertura reutilizam os componentes atuais ao abrir a Geral. |

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/configuracoes/cartoes` | Sem parâmetros. | Cartões conhecidos a partir dos ciclos persistidos da conta, catálogo de responsáveis, vínculo e versão por cartão. A resposta inclui nome com final mascarado e, quando conhecido, subtotal e contagem do vencimento aberto. | `200` com catálogo vazio ou preenchido. `401` sem sessão. `500` com Problem Details em falha inesperada. | ADM. |
| `POST /api/configuracoes/cartoes/vinculo` | `cartaoId`, `responsavelId` obrigatório no corpo, anulável para **Sem responsável**, e `versaoEsperada`. O cliente usa `escrever` com o token antifalsificação atual. | Vínculo confirmado e versão. A ADM pode recuperar o catálogo após uma falha de transporte para descobrir se a gravação foi confirmada. | `200` confirmação ou mesma escolha já confirmada. `400` corpo inválido ou token antifalsificação ausente ou inválido. `401` sem sessão. `403` origem externa recusada. `404` cartão ou destino desconhecido ou de outra conta. `409` visão desatualizada. `500` com Problem Details em falha inesperada. | ADM. O cliente não fornece o ID da conta. |
| `GET /api/faturas/aberta` | `busca` e `categoria` existentes. `responsavelId` opcional. Ausente indica **Geral**. `cartaoId` repetido opcional. Ausente usa todos os cartões da visão. | Resposta existente com o recorte projetado. Campos aditivos identificam a aba ativa, abas elegíveis e cartões selecionáveis e selecionados. `total` e `situacao` descrevem a seleção. `totalDaVisao` e `situacaoDaVisao` descrevem todos os cartões elegíveis da aba antes do filtro. **Totais** e lista usam a seleção. A S2b acrescenta à aba pessoal a projeção de **Totais** no cartão da fatura e as duas categorias da pessoa. | `200` em recorte válido. `400` para formato, categoria ou seleção inválida. `401` sem sessão. `404` se a aba não estiver disponível. `500` com Problem Details em falha inesperada. | ADM. |

Responsável **Você** usa o `Guid.Empty` já definido no domínio. `cartaoId` é o identificador opaco já exposto em `CartaoExibido.Id`. A API resolve o valor contra cartões da conta, sem confiar no nome, no final ou no ID enviados isoladamente. A busca, a categoria e os IDs passam pelo cliente tipado. Ao alterar o contrato, atualizar `web/openapi/finny.json` e regenerar os tipos com o comando já usado no build.

Os dois totais usam o mesmo retrato persistido, com a situação de cobertura de cada conjunto. A referência integral usa o formato monetário existente e pode ser nula. O resumo pessoal devolve os valores já ordenados para exibição. Quando houver **Mais N**, devolve a contagem, a soma e a lista das pessoas do balão. As duas categorias da faixa usam a distribuição salva da pessoa selecionada e a classificação de `CategoriaDaFatura`, com a cobertura do recorte.

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| Persistência do vínculo | `vinculos_cartao` com chave única `(conta_id, conexao, credito, final_normalizado)`. Normalizar `null` para texto vazio, como o agrupamento atual. A coluna de versão é inteira. Sem linha, a versão inicial é `0`. Preservar a versão ao remover o vínculo para proteger contra uma nova gravação baseada em dados antigos. Guardar `vinculado` e `responsavel_id` opcional. `vinculado = false` requer `responsavel_id = null`. `vinculado = true` com ID nulo indica **Você**. Um ID cadastrado tem referência composta à mesma conta. | Guardar por ciclo perderia o vínculo quando o vencimento muda. Gravar no lançamento mudaria a semântica da atribuição e duplicaria o estado. |
| Evidência de leitura para o recorte | Acrescentar a `ciclos_cartao` dois instantes UTC anuláveis em milissegundos, `ultima_leitura_util` e `ultima_leitura_confirmada`. A primeira coluna avança quando a tentativa recebe dados contabilizáveis ou confirma uma fatura vazia. A segunda avança somente se a tentativa trouxer aquele ciclo aberto e a leitura da origem estiver completa. Uma confirmação de fatura vazia requer o ciclo recebido, cobertura completa e ausência de pendência que afete o cartão. Comparar os instantes com a última tentativa da conta no mesmo retrato. A migração mantém os dois campos nulos nos ciclos legados. | Copiar a data global para todos os cartões daria uma data recente ao cartão omitido quando outra conta de crédito acabou de ser lida. |
| Compatibilidade HTTP | Rotas de Configurações privadas e parâmetros opcionais na consulta existente. Identificar o cartão com a chave já usada por `CartaoExibido.Id`, omitindo mês e vencimento. A resposta sem parâmetros preserva os campos e valores atuais. | Uma consulta paralela para a aba pessoal duplicaria a regra de cobertura, distribuição e revisão. Um identificador só com final confundiria origens e cartões adicionais. |

O catálogo usa a identidade do agrupamento que já aparece na fatura. Cartões com finais distintos podem ser vinculados separadamente. Quando o banco só identificou **Sem final**, vincular o agrupamento da conta de crédito. Quando dois cartões físicos compartilham a mesma chave normalizada, a origem persistida só permite mostrar um agrupamento e o vínculo vale para ele inteiro. O sistema não tenta separar esse grupo nem associá-lo a um novo identificador. Uma mudança de final produz outro agrupamento em **Sem responsável**.

Nos recortes por pessoa ou cartões, restringir a cobertura a conexões, contas de crédito e ciclos selecionados. Uma cobrança pendente com final conhecido afeta o cartão correspondente. Pendência sem final ou falha da conexão afeta os cartões potencialmente envolvidos. Um ciclo que a tentativa atual omitir fica sem confirmação nova. Mostrar seus dados anteriores, quando úteis, com a cobertura degradada. Um zero confirmado anteriormente só aparece como dado anterior se houver evidência datada do cartão. O legado sem data própria pode mostrar os lançamentos persistidos como parciais, sem atribuir a eles a data global. Em falha com dados úteis datados, mostrar a data do cartão selecionado. Com mais de um cartão, usar a data útil mais antiga entre as que sustentam o valor exibido. O caminho integral da Geral sem filtro de cartões mantém a semântica de cobertura e os contratos das specs anteriores.

## Criteria

### S1: Vincular e conferir a fatura (P1)

A ADM começa pela jornada completa, do menu **Mover para** à fatura do cartão na aba da pessoa. A S1 usa todos os cartões da aba selecionada e a apresentação vigente da fatura. Os controles de outras rodadas que aparecem nas capturas entram na sequência do plano.

**Acceptance Criteria**

1. IF a sessão ADM não estiver válida THEN o Finny SHALL devolver `401` para as leituras e gravações privadas da jornada e mostrar o fluxo de entrada existente. **RESP-01**

2. WHEN a ADM abrir **Configurações** e clicar ou usar o teclado no cartão THEN o Finny SHALL mostrar o menu **Mover para** com os responsáveis cadastrados, incluindo **Você**, conforme [Configurações](captures/configuracoes-mover-cartao.png) ([estrutura ARIA](captures/configuracoes-mover-cartao.aria.yml)). **RESP-02**

3. WHEN a ADM mover um cartão sem responsável para Gabi e voltar à **Geral** THEN o Finny SHALL mostrar uma aba **Gabi** com a fatura integral dos cartões vinculados a ela no vencimento aberto e restaurar o vínculo após reabrir Configurações ou reiniciar o servidor. **RESP-03**

4. WHEN a ADM vincular um cartão com uma compra de R$ 100,00 dividida em R$ 60,00 para Você e R$ 40,00 para Gabi THEN o Finny SHALL conservar a compra de R$ 100,00 e a distribuição de R$ 60,00 e R$ 40,00 em **Totais** na Geral com todos os cartões. Gravar o vínculo não cria atribuições nem altera as versões delas. **RESP-04**

5. WHILE a fatura aberta contiver cartões vinculados, o Finny SHALL mostrar **Geral** e uma aba por responsável com pelo menos um cartão desse vencimento, conforme a navegação na [visão por responsável](captures/filtro-gabi.png). O seletor aberto nessa captura pertence à S2. Um responsável com compra atribuída em cartão de outra pessoa, sem cartão vinculado no vencimento, aparece em **Totais** na Geral e não gera aba. **RESP-05**

6. IF a conta tiver banco da Spec 06 ou ainda não tiver cartão importado THEN o Finny SHALL abrir **Configurações** com os cartões existentes em **Sem responsável** ou o estado de catálogo vazio, conforme o caso. A abertura do catálogo não solicita nova importação. **RESP-06**

7. IF a leitura de Configurações demorar ou falhar THEN o Finny SHALL mostrar carregamento ou aviso com **Tentar de novo**, conforme o estado. Uma falha de leitura não remove da Geral os vínculos confirmados. **RESP-07**

### S2: Escolher os cartões exibidos (P1)

O seletor refina os cartões da aba ativa e aplica o mesmo recorte aos valores e à lista. A S2a entrega a seleção e sua projeção, com os critérios RESP-08 a RESP-14. A S2b entrega a apresentação pessoal de **Totais**, **Mais N** e da faixa de gastos, com os critérios RESP-20 a RESP-23. Cada rodada reutiliza a projeção conferida na anterior.

#### S2a · Filtrar os cartões da aba ativa

**Acceptance Criteria**

8. WHEN a ADM clicar em **Todos os cartões** THEN o Finny SHALL mostrar apenas os cartões da aba ativa, todos marcados inicialmente, conforme [Você](captures/filtro-voce.png) e [Gabi](captures/filtro-gabi.png). O controle fica indisponível com zero ou um cartão. **RESP-08**

9. WHEN a ADM desmarcar um cartão mantendo outro marcado THEN o Finny SHALL indicar `N de M cartões` e **Recorte de cartões**, recalcular o resumo e **Totais**, e listar somente os cartões marcados, conforme [Gabi com Inter selecionado](captures/filtro-gabi-inter.png). Na fixture do canvas, a passagem de dois cartões para o Inter muda o resumo de R$ 110,00 para R$ 30,00, e o resumo mantém R$ 110,00 como referência de todos os cartões da aba. O último cartão marcado não pode ser desmarcado. **RESP-09**

10. WHEN um recorte selecionar o cartão de uma compra dividida ou estornada THEN o Finny SHALL calcular as partes com a regra atual e contabilizar o valor da compra uma vez no total da fatura. Uma compra de R$ 100,00 dividida em R$ 60,00 e R$ 40,00 soma R$ 100,00 ao cartão e mostra as duas partes em **Totais** do recorte. **RESP-10**

11. IF o recorte estiver parcial ou sem leitura útil THEN o Finny SHALL exibir **Subtotal parcial** com os valores conhecidos ou o estado indisponível sem valor, respectivamente. Se só outro cartão foi lido hoje, a tela conserva os dados anteriores úteis com a data do cartão selecionado. Se um cartão antes vazio for omitido na nova leitura, o painel não mostra zero como confirmado hoje. Selecionar só um cartão indisponível continua sem valor mesmo com outro cartão conhecido fora do recorte. Uma pendência de um cartão identificado fora da seleção não degrada a cobertura da seleção. **RESP-11**

12. WHEN a ADM buscar por nome ou valor, ou trocar a categoria, dentro de um recorte de cartões THEN o Finny SHALL filtrar a lista e o **Subtotal visível** apenas dentro desse recorte sem recalcular o resumo financeiro ou **Totais** por causa da busca ou da categoria. **RESP-12**

13. WHEN a ADM clicar em **Mostrar todos os cartões** ou mudar de aba THEN o Finny SHALL selecionar todos os cartões da visão ativa. Alterações de filtro mantêm o menu acessível por teclado, e **Escape** fecha o menu com foco no controle de abertura. **RESP-13**

14. IF a aba, a seleção ou a consulta mudar com outra resposta em trânsito THEN o Finny SHALL mostrar só os dados da seleção mais recente. Ao mudar de aba, o recorte anterior não pode aparecer durante o carregamento. Ao editar uma cobrança, consultar de novo a seleção ativa. **RESP-14**

#### S2b · Apresentar o resumo pessoal

**Acceptance Criteria**

20. WHEN a ADM abrir uma aba pessoal com duas ou mais pessoas com saldo diferente de zero no recorte THEN o Finny SHALL mostrar a distribuição dentro do cartão preto da fatura, abaixo do valor. A pessoa da aba vem primeiro se tiver saldo, e as demais seguem por valor decrescente. Em empate, manter a ordem usada em **Totais**. Até quatro pessoas aparecem direto. A tabela **Totais** fica na **Geral**. **RESP-20**

21. IF o recorte da aba pessoal tiver menos de duas pessoas com saldo diferente de zero THEN o Finny SHALL omitir a distribuição no cartão da fatura, mantendo o valor principal e seu estado de cobertura. Um saldo líquido de zero não cria uma coluna. **RESP-21**

22. WHEN a ADM abrir o controle **Mais N** com ponteiro, clique, toque ou teclado THEN o Finny SHALL mostrar o balão escuro com os nomes e valores das pessoas restantes, conforme [seis pessoas, balão aberto](captures/resumo-mais-pessoas.png) ([estrutura ARIA](captures/resumo-mais-pessoas.aria.yml)). Com cinco ou mais pessoas, o cartão mostra as três primeiras e uma quarta coluna com o controle e a soma do restante. **Escape** fecha o balão e devolve o foco ao controle quando ele estiver ativo. Em 375 × 844, as quatro colunas ficam em duas por linha. Na fixture de seis pessoas, **Mais 3** soma R$ 133,70. **RESP-22**

23. WHEN a ADM abrir uma aba pessoal ou trocar os cartões marcados nela THEN o Finny SHALL mostrar a faixa com **Parcelados e recorrentes** e **Compras do mês**, usando o valor atribuído à pessoa da aba em cada categoria. Uma compra parcelada de R$ 100,00 com R$ 40,00 atribuídos a Gabi soma R$ 40,00 na primeira coluna de Gabi enquanto o cartão estiver marcado. Busca e categoria da lista preservam os valores da faixa. Com cobertura completa, categoria vazia apresenta R$ 0,00. Com cobertura parcial, os valores disponíveis são parciais e uma categoria sem evidência suficiente fica indisponível. O rótulo **Parcelados e recorrentes** usa a classificação atual de parcelas. **RESP-23**

### S3: Trocar e remover vínculos (P1)

A ADM move cartões entre responsáveis com o menu ou por arraste e consegue se recuperar de falhas.

**Acceptance Criteria**

15. WHEN a ADM escolher outro responsável em **Mover para** ou arrastar um cartão para outra coluna THEN o Finny SHALL aplicar o mesmo comando de vínculo nos dois gestos e mostrar o cartão na coluna do destino depois da confirmação. Durante o arraste, indicar o destino conforme a [captura](captures/configuracoes-arrastar-cartao.png) ([estrutura ARIA](captures/configuracoes-arrastar-cartao.aria.yml)). **Escape** cancela o arraste. Soltar na própria coluna preserva o vínculo e a ordem adotada pelo Finny. **RESP-15**

16. WHEN a ADM mover um cartão vinculado para **Sem responsável** THEN o Finny SHALL retirar o cartão da aba anterior, preservá-lo na Geral e manter as atribuições e divisões. A aba anterior desaparece quando perde o último cartão do vencimento, e a Geral é aberta se essa aba ainda estiver selecionada. **RESP-16**

17. IF o cartão ou o destino não pertencer à conta ou se o filtro pedir cartão fora da aba ativa THEN o Finny SHALL rejeitar a operação sem expor os dados do cartão nem alterar o vínculo. Dois cartões de conexões diferentes com o mesmo final podem ser vinculados separadamente. Uma chave normalizada já agrupada na fatura aparece uma vez em Configurações. Uma escrita com token inválido ou origem externa é recusada antes da gravação. **RESP-17**

18. IF duas telas tentarem gravar destinos diferentes a partir da mesma versão, ou a gravação falhar, THEN o Finny SHALL manter o estado confirmado e mostrar um aviso que permita recarregar. Se a resposta se perder depois da gravação, a nova consulta deve revelar o vínculo confirmado. Repetir o mesmo destino já confirmado não cria outra linha. **RESP-18**

19. WHEN a Pluggy fornecer o próximo ciclo para o mesmo cartão ou a leitura útil for repetida THEN o Finny SHALL conservar o vínculo salvo desse cartão. A aba do vencimento aberto usa o vínculo atual. A exibição de faturas fechadas fica na Spec 08. **RESP-19**

## Out of scope

| Excluded | Why |
| --- | --- |
| Subabas **A pagar** e **Meus cartões** | A navegação aprovada usa **Visão dos cartões** e **Todos os cartões**. |
| Calendário, vencimentos futuros e faturas fechadas | O recorte da Spec 07 é a fatura em aberto. A Spec 08 define o histórico. |
| Barras, alertas e saldo de limite, **Pix e outros** e seu botão **Ver**, **Copiar resumo**, lançamento manual e edição em lote | Controles de outras jornadas do canvas. A Spec 07 entrega as duas categorias de cartões na faixa. A busca, as categorias da lista e as edições individuais e em série já entregues continuam disponíveis. |
| **Últimas parcelas** | Retomar no [planejamento de vencimentos](../../../docs/entregas.md#virada-da-fatura-e-últimas-parcelas). A projeção precisa distinguir os valores confirmados dos estimados. |
| Convites, concessões e permissões, cadastro e exclusão de responsável em Configurações | A Spec 07 vincula cartões aos responsáveis existentes. O cadastro atual pelo menu do lançamento continua disponível. Specs 09 e 10 definem o acesso compartilhado. |
| Reordenação manual dentro da coluna ou histórico de vínculo | O gesto aprovado troca o vínculo entre responsáveis. O plano preserva a ordenação do Finny e a Spec 08 decide as regras de histórico. |

## Assumptions

Os dados de exemplo ficam nas capturas e nas fixtures de teste. O Finny em uso lê os dados persistidos da conta. Aplicar a mesma composição em 1280 × 900 e conferir a jornada também em 375 × 844, usando o empilhamento e a rolagem já adotados na Geral. Os novos menus devem ficar acessíveis sem rolagem horizontal da página em largura estreita.

**Open questions:** none - decisões de escopo registradas abaixo.

## Answers

- Q1 · Proteções do acesso, das atribuições e dos valores indisponíveis: "Aprovo essas proteções" - criteria RESP-01, RESP-04, RESP-09, RESP-10, RESP-11. A conciliação aprovada na proposta anterior é aplicada a **Totais** e ao resumo da mesma seleção, conforme Q2.
- Q2 · Seguir o recorte testado no canvas: "Show. Segue o canva então e monta a doc seguindo a TLC que vc achar adequada para essa spec." - criteria RESP-02, RESP-03, RESP-05, RESP-08, RESP-09, RESP-13 / Out of scope.
- Q3 · Manter a spec em três fatias e preparar a entrega para outro modelo: "ta, pode ser. ja ajeita isso ai, deixa a branch criada ja no padrao q vinhamos fazendo e faz toda documentação pra deixar pronta pra um modelo mais barato fazer a parte operacional. Siga a tlc q vc quiser mas siga meticulosamente, até o fim da documentação só." - criteria S1, S2, S3 / Handoff.
- Q4 · Limitar os controles do canvas à jornada de vínculo e consulta: "Confirmo o recorte" - AD-017 / Out of scope.
- Q5 · Menu primeiro, arraste entre responsáveis na terceira fatia: "Confirmo menu primeiro e arrastar entre responsáveis depois" - criteria RESP-02, RESP-15, RESP-16 / AD-018.
- Q6 · Totais no cartão da fatura da pessoa, com a **Geral** mantida: "o geral é mais pra ter uma noção do todo", "Vamos de A" e, sobre o balão, "achei bom mas quero q seja preto" - criteria RESP-09, RESP-10, RESP-20, RESP-21, RESP-22 / AD-021.
- Q7 · Entregar a faixa de duas colunas e adiar as projeções de parcelas, limites e Pix: "ok siga como vc falou mas registre em algum lugar pra n esquecermos" - criterion RESP-23 / AD-023 / Out of scope.
- Q8 · Registrar a primeira rodada e dar prioridade ao canvas: "Beleza, mas registra em toda a documentação pertinente e que o fluxo siga certinho sabendo sempre o proximo passo sem perder nada, e o canva tem prioridade pq acabei de ajustar ele la" - AD-024 / Handoff.
- Q9 · Aprovar a S1, abrir o PR e documentar a rodada seguinte: "Eu aprovo a S1. Bora finalizar ela, abrir o PR e trabalhar na doc da outra, siga a tlc" - criteria 1, criterion 2, criterion 3, criterion 4, criterion 5, criterion 6, criterion 7 / Handoff.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Calendário, Dezembro/Janeiro/Fevereiro, **Copiar resumo**, lançamento manual, seleção em lote. | Fatura em aberto e o controle de cartões da Spec 07. Os controles de outras jornadas ficam fora da entrega. | y - AD-017 |
| Em Configurações, **Novo responsável**, nome, limites, e-mail, convite e permissões. | Colunas dos responsáveis já cadastrados, cartões e comandos de vínculo. | y - AD-017 |
| Arrastar cartões entre colunas e posicionar a faixa dentro da coluna. | **Mover para** desde S1 e arraste entre responsáveis na S3. O Finny mantém a ordenação dos cartões dentro de cada coluna. | y - AD-018 |
| Faixa de gastos com limites, **Pix e outros** e ação **Ver**. | Duas colunas, **Parcelados e recorrentes** e **Compras do mês**, com os valores atribuídos à pessoa nos cartões marcados. | y - AD-023 |
| **Últimas parcelas** nas abas de pessoa. | Projeção registrada para o planejamento de vencimentos. | y - AD-023 |

## Sources

- [Canvas local · Fatura da Gabi](../../../design/finny-canvas/project/Finny-3-Sem-Limite.dc.html) - binding - abas **Visão dos cartões**, menu, resumo do recorte e **Totais** no cartão da fatura. Conferido em 22/12/2026.
- [Canvas local · Configurações](../../../design/finny-canvas/project/Finny-1-Cartoes.dc.html) - binding - colunas e movimento de cartão. Conferido em 21/12/2026.
- ![Você · Todos os cartões](captures/filtro-voce.png) - binding - filtro aberto na aba **Você**. [ARIA](captures/filtro-voce.aria.yml)
- ![Gabi · Todos os cartões](captures/filtro-gabi.png) - binding - filtro aberto na aba **Gabi**. [ARIA](captures/filtro-gabi.aria.yml)
- ![Gabi · 1 de 2 cartões](captures/filtro-gabi-inter.png) - binding - seleção de um cartão e total do recorte. [ARIA](captures/filtro-gabi-inter.aria.yml)
- ![Você · seis pessoas](captures/resumo-mais-pessoas.png) - binding - **Totais** no cartão da fatura com **Mais N** e o balão aberto. [ARIA](captures/resumo-mais-pessoas.aria.yml)
- ![Configurações · Mover para](captures/configuracoes-mover-cartao.png) - binding - mover um cartão sem responsável. [ARIA](captures/configuracoes-mover-cartao.aria.yml)
- ![Configurações · Arrastar para Gabi](captures/configuracoes-arrastar-cartao.png) - binding - indicação da coluna de destino durante o arraste. [ARIA](captures/configuracoes-arrastar-cartao.aria.yml)

## Handoff

Branch `docs/spec-07-abas-por-responsavel`, baseada na integração da Spec 06 em `bc18c7f`. Antes de codar, ler o [estado do projeto](../../STATE.md#handoff) e abrir o canvas aprovado mais recente de **Configurações** e da **Geral por responsável**. Dentro da fatia ativa, o canvas prevalece como referência da interface e das interações. Se um quadro tiver mudado, alinhar as capturas e a descrição da fatia afetada à versão atual. Quando o ajuste mexer no recorte ou numa regra combinada, registrar a decisão no plano antes de implementá-lo. [Referências do canvas](#sources)

**Rodada S1.** Implemente RESP-01 a RESP-07 de ponta a ponta, com a persistência e a proteção das consultas e escritas previstas em [Surface](#surface) e [Landing](#landing). Comece com Gabi cadastrada na fixture e o cartão sem vínculo. Na interface, abra **Configurações**, use **Mover para → Gabi**, abra **Geral → Gabi** e confira o cartão. Recarregue para verificar o vínculo salvo e confronte **Totais** na Geral antes e depois do movimento. O filtro, **Mais N**, a faixa, a troca de responsável e o arraste pertencem às rodadas posteriores. As proteções de conta, token e escrita versionada valem desde o primeiro comando de vínculo.

Comece por `web/src/app/main.tsx`, `web/src/features/geral/Geral.tsx`, `api/src/Finny.Application/FaturaAberta.cs` e `api/src/Finny.Infrastructure/LeiturasFatura.cs`. Use testes de integração com SQLite temporário no padrão de `api/tests/Finny.Tests/AtribuirCompraApiTests.cs` e as jornadas Playwright no padrão de `web/tests/encontrar-compra.spec.ts`. Identifique os testes pelos IDs RESP. Confira a jornada da rodada em 1280 × 900 e 375 × 844 com dados fictícios. Verifique também a compatibilidade da atribuição e dos estornos na Geral.

Comandos do projeto para o fechamento da implementação:

```powershell
dotnet test api/Finny.slnx
npm.cmd --prefix web run build
node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list
```

Feche a S1 em um commit local após seus testes e conferência no navegador. Registre em [Entregas](../../../docs/entregas.md) o que foi verificado e no [estado do projeto](../../STATE.md#handoff) o commit, o resultado, os pontos pendentes e a S2a como próximo passo. Com o aceite da S1 registrado, publique a entrega para revisão na `main`. Prepare a documentação da S2a conforme a [sequência das rodadas](../../../docs/entregas.md#sequência-da-spec-07). A revisão independente do conjunto da Spec 07 ocorre depois da última rodada.

### Repasse da S2a

A branch local `docs/spec-07-s2a-filtro-de-cartoes` parte do topo do PR da S1. Ao retomar, consulte o estado da S1 e incorpore eventuais ajustes do PR que afetem a próxima rodada.

**Jornada.** Na **Geral**, em **Você** ou em **Gabi**, abra **Todos os cartões** em **Visão dos cartões**. Na aba de Gabi, desmarque Itaú e mantenha Inter. Veja **1 de 2 cartões**, o resumo de R$ 30,00 com R$ 110,00 como referência de todos os cartões, e somente Inter na lista. O aviso abaixo do resumo identifica o cartão excluído e oferece **Mostrar todos os cartões**, assim como o menu. A última caixa marcada fica desabilitada. Trocar de aba começa com todos os cartões da nova aba. Na cópia local do canvas, a mesma conferência na aba Você passa de quatro para três cartões e de R$ 1.306,67 para R$ 972,27 ao desmarcar Itaú. [Você](captures/filtro-voce.png) · [Gabi](captures/filtro-gabi.png) · [Gabi com Inter](captures/filtro-gabi-inter.png)

**Consulta.** Reuse `FaturaController.Consultar`, `ConsultarFaturas` e `CoberturaDaFatura`. Envie os IDs opacos marcados com `cartaoId` repetido e omita o parâmetro para mostrar todos da aba. Valide a seleção contra os cartões elegíveis do vencimento, dentro da conta da sessão. Separe o catálogo da aba e a lista da seleção, de modo que um cartão desmarcado continue disponível no menu. Calcule `totalDaVisao` e `situacaoDaVisao` para o conjunto elegível no mesmo retrato que produz `total`, `situacao`, **Totais** e a lista. Uma seleção explícita inválida recebe `400`. Se a informação confirmada invalidar a seleção, recarregue todos os cartões da aba. Se a aba deixar de existir, recupere a **Geral**. O caminho da **Geral** sem filtro preserva os campos e valores das entregas anteriores. [Surface](#surface) · [Landing](#landing)

**Interface.** Comece em `NavegacaoDaFatura`, `Geral` e `ResumoFatura`. Reuse a tabela **Totais** já exibida na S1 para conferir a projeção da S2a. O resumo pessoal dentro do cartão, **Mais N** e a faixa de gastos são entregues na S2b. A API é responsável por valores, cobertura, contagens e busca. Confirme a seleção e os dados juntos, descartando respostas anteriores, inclusive após uma atualização ou edição. A busca e as categorias de revisão refinam a lista e o subtotal visível dentro da seleção. As rotas de gravação continuam devolvendo os formatos já usados pelos seus clientes. [RESP-08 a RESP-14](#s2a--filtrar-os-cartões-da-aba-ativa)

**Conferência.** Em integração, exercite fatura dividida, estorno e cartão de outra aba, além de um cartão omitido em atualização com outro recém-confirmado. Confira que uma seleção indisponível fica sem valor e que o zero confirmado é distinguível. Em Playwright, percorra a jornada acima em 1280 × 900 e 375 × 844, incluindo reset, teclado e resposta antiga que chega depois da seleção atual. Compare com o canvas aprovado mais recente antes de começar. Na implementação, use fixtures fictícias e os mesmos comandos de fechamento da S1. Registre o resultado no [estado](../../STATE.md#handoff) e em [Entregas](../../../docs/entregas.md#sequência-da-spec-07) antes de passar para a S2b.

## Resultado da S1

RESP-01 a RESP-07 implementados. Os quadros online de **Configurações** e da **Geral por responsável**, conferidos antes de codar, são iguais à cópia local, e as capturas continuam válidas. [Entrega e verificação](../../../docs/entregas.md#s1--vincular-e-conferir) · [Revisão independente](review-s1.md)

A tela da S1 difere do quadro de **Configurações** nestes pontos:

| Quadro | S1 | Motivo |
| --- | --- | --- |
| Alça e textos que pedem para arrastar o cartão. | Sem alça. Os textos pedem para clicar no cartão. | O arraste entra na S3. |
| **Mover cartão** também nos cartões das colunas. | Cartões vinculados aparecem sem menu. | A troca de vínculo entra na S3. |
| **Novo responsável**, engrenagem, limites e **Quem acessa estes cartões**. | Ausentes. | Fora do recorte. O cadastro continua no menu da compra. |
| Coluna sem cartão. | "Nenhum cartão vinculado." em uma área tracejada. | O quadro usado na S1 mostra só colunas com cartões. |
| **Edições salvas no Finny** no topo. | Botão **Sair**. | Controle entregue no login. |

O endereço guarda a aba aberta em `?responsavel=`. Se a pessoa não tiver mais cartão no vencimento, o Finny volta à **Geral**.

## Resultado da S2a

RESP-08 a RESP-14 implementados. O canvas online, conferido antes de codar, era igual à cópia local usada nas capturas do filtro. A mudança posterior do canvas, da Spec 07.1, não altera o filtro. A ordem dos cartões continua a do Finny, conforme a AD-025. [Entrega e verificação](../../../docs/entregas.md#s2a--filtrar-os-cartões)

A S2a acrescenta à resposta de `GET /api/faturas/aberta` os campos `cartoesDaVisao` (`id`, `nome`, `selecionado`), `totalDaVisao` e `situacaoDaVisao`. Marcar todos os cartões equivale a não enviar `cartaoId`.

| Quadro | S2a | Motivo |
| --- | --- | --- |
| Resumo pessoal com **Totais** dentro do cartão e a etiqueta **Recorte de cartões** à direita. | Tabela **Totais** abaixo do resumo e etiqueta ao lado do título. | A apresentação pessoal entra na S2b. |
| Itaú antes de Inter no menu. | Ordem alfabética por banco, a mesma da lista. | AD-025 mantém a ordem atual até a Spec 07.1. |
| A referência mostra só o valor de todos os cartões. | Quando esse valor está incompleto, o texto diz **Subtotal parcial** ou **com dados anteriores**. | RESP-11. O quadro só mostra leituras completas. |

O filtro não fica no endereço: recarregar a página volta a mostrar todos os cartões da aba. Enquanto uma gravação ou atualização está em andamento, a seleção espera, como a troca de aba. A revisão independente do conjunto continua prevista para depois da S3.

## Resultado da S2b

RESP-20 a RESP-23 implementados. Os quadros da pessoa, o `finny.js` e o `finny.css` do canvas online, conferidos antes de codar, eram iguais à cópia local. [Entrega e verificação](../../../docs/entregas.md#s2b--detalhar-o-resumo-da-pessoa)

A S2b acrescenta à resposta de `GET /api/faturas/aberta` o campo `resumoPessoal`, nulo na **Geral**. Ele traz `distribuicao` (as pessoas à vista, já em ordem), `restante` (quantidade, soma e pessoas do balão, ou nulo) e `gastos` (as duas categorias, com `valor` nulo quando a leitura não basta). Os campos existentes continuam iguais.

Uma categoria sem nenhuma parte da pessoa só mostra R$ 0,00 quando a leitura do recorte está completa. Com leitura parcial ou só com dados anteriores, ela mostra **Indisponível**. **Estornos e encargos** não entram na faixa, então as duas colunas podem somar um valor diferente da parte da pessoa no cartão.

| Quadro | S2b | Motivo |
| --- | --- | --- |
| "hoje às 14:02". | Data completa, como "22/12/2026 às 14:02". | Formato que o Finny já usa na **Geral**. |
| O quadro só mostra a faixa com valores completos. | **Subtotal parcial** abaixo do valor ou **Indisponível** no lugar dele. | RESP-23. |
| **Copiar resumo**, limites, **Pix e outros** e **Últimas parcelas**. | Ausentes. | AD-017 e AD-023. |

A revisão independente do conjunto continua prevista para depois da S3.

## Resultado da S3

RESP-15 a RESP-19 implementados. O canvas online, conferido antes de codar, era igual à cópia local, e as capturas de **Configurações** continuam válidas. [Entrega e verificação](../../../docs/entregas.md#s3--trocar-e-remover-vínculos)

O comando de vínculo da S1 já aceitava a troca e a remoção com versão. A S3 abre o menu em todos os cartões, acrescenta o arraste e cobre as regras da troca com testes do servidor. A API e o banco não mudaram.

| Quadro | S3 | Motivo |
| --- | --- | --- |
| A vaga e o cartão ficam na posição em que ele é solto. | A vaga aparece no topo da coluna de destino, como na captura. Depois de confirmado, o cartão entra na ordem do Finny. Na própria coluna, a vaga fica no lugar do cartão. | AD-018. |
| O cartão muda de coluna ao ser solto. | O cartão volta ao lugar salvo e muda quando a gravação é confirmada. | RESP-15. |
| As faixas deslizam ao abrir espaço e o cartão pousa na vaga. | Sem essas animações. | Spec 11. |
| "Arraste cada cartão para quem costuma pagar e diga quem pode acessar." | "Arraste cada cartão para quem costuma pagar." | O acesso está fora do recorte, AD-017. |
| A página rola só enquanto o ponteiro se move perto da borda. | A página também rola com o ponteiro parado na borda. | Em 375 px as colunas ficam empilhadas. |

A área **Sem responsável** segue o canvas e só aparece quando tem algum cartão. Sem ela, a remoção é pelo menu. Soltar o cartão fora das colunas vale para a última coluna por onde ele passou, a que mostra a vaga, também como no canvas.

A revisão do conjunto não confirmou defeito de comportamento. Duas linhas da comparação ficaram como estão: o fundo de **Mais N** com o ponteiro em cima, que o `finny.css` do canvas também desenha, e a faixa 2 px mais baixa, que é o efeito do canvas ao passar o ponteiro. O dono do cartão ("Cartão de Gabi", "Seu cartão") aparece nas abas de pessoa, como nas capturas. Na **Geral**, a API ainda não informa o dono de cada cartão.
