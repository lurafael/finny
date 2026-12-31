# Spec 09 · Cada pessoa no Finny dela

[Índice do Finny](../../../README.md) · [Estado do projeto](../../STATE.md#handoff) · [Roteiro](../../../docs/entregas.md#sequência-de-specs)

**Approved**: 2026-12-26 - user: "Aprovo o plano, com o nome Fatura no menu da pessoa e a lista de Must never como está."
**Settled mid-build:** 2026-12-28 - S1 aprovada depois do teste com uma segunda conta Google: "a legal, segue a tlc e vamos finalizar a s1, aprovei". A lista de quem já entrou, para não digitar o e-mail, entra na S1 (critérios 26 a 29): "eu gostaria q aparecesse pra mim a lista de emails das pessoas q entraram, para eu nao ter q digitar". PR da S1, sem a S2: "é só pra finalizar a s1 vc entendeu ne? abrir o pr e td mais, nao é pra fazer a s2" 2026-12-28 - Na conta da pessoa, o nome dela fica sem **(você)**: "(Você) nao faz sentido se só vai ter a pessoa" (critério 17, AD-110). O topo fica sem **Conta de Gabi**: "ponto 1 nao precisa de conta de gabi em cima". S2 aprovada: "ja validei". S3 aprovada, com o PR só dela: "Faça a etapa 1 e depois pare".
**Review:** <depois da última fatia>
**Fix pass:** <depois da revisão>
**Break the plan:** round 1 - critical: 1 - a pessoa podia encerrar um Pix recorrente da ADM a partir de um mês que era dela: a repetição e os próximos passam a contar como alvos (critérios 19 e 24). High: 4, todas incorporadas - o **Desfazer** sumia ou era recusado depois de passar algo para outra pessoa (critério 21, door 2); a tela pedia a **Geral** ao abrir e ao se recuperar de erro (critérios 9 e 20); o mês sem cartão ficava sem setas (critério 13); **Verificar de novo** não funcionava para quem entrou antes da liberação (critério 6)

## Problem

Só a conta ADM entra no Finny. A Gabi não consegue conferir nem ajustar os cartões dela, e tudo passa pelo usuário.

Com esta entrega, a ADM libera um e-mail do Google para um responsável. A pessoa usa o Finny de hoje, com as mesmas funções, limitado ao que é dela. Nenhuma função muda de comportamento. O que ela não alcança não chega ao navegador dela.

Esta spec absorve a Spec 10, de revisão delegada (AD-101).

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Enviar a uma conta convidada dados fora do alcance dela | O servidor decide o recorte pela sessão e monta a resposta só com o permitido. Esconder na tela não basta | 9 a 14 |
| Uma rota nova ou antiga abrir para a convidada por esquecimento | A política padrão exige a ADM. Só as rotas liberadas de propósito aceitam a convidada | 15 |
| Uma edição da convidada devolver a **Geral** | Hoje toda edição responde com a **Geral** do mês. Para a convidada, a resposta passa pelo mesmo recorte da consulta | 20 |
| Uma conta convidada alterar o que não é dela | O servidor reúne todos os alvos antes de gravar: os do pedido e os que a edição alcança sozinha, como a repetição de um Pix e os próximos já criados. Um alvo fora do alcance recusa tudo | 19, 24 |
| O **Desfazer** virar um caminho para editar o que não é dela | O comprovante assinado vale para uma operação, as versões que ela gravou, uma conta e 10 minutos (door 2) | 21 |
| O acesso continuar depois de removido | A concessão é lida do banco em cada chamada | 7 |
| Outra conta Google herdar o acesso pelo e-mail | Na primeira entrada, a concessão guarda o `sub`. Depois, só ele vale | 5 |
| A ADM perder o próprio acesso | A ADM continua definida pelo `sub` da configuração, fora das concessões | 1 |

## External behavior

| Behavior relied on | Verified by | Evidence |
| --- | --- | --- |
| `sub` é único e nunca reutilizado. O e-mail pode mudar e não serve de chave. | doc | [Google OpenID Connect](https://developers.google.com/identity/openid-connect/reference), consultada em 2026-12-26 |
| O e-mail e `email_verified` só vêm quando o pedido inclui o escopo `email`. Hoje o Finny pede só `openid`. | doc | [Google OpenID Connect](https://developers.google.com/identity/openid-connect/openid-connect), consultada em 2026-12-26 |
| `email_verified` pode continuar verdadeiro depois que o endereço muda de dono. Por isso o `sub` é guardado na primeira entrada. | doc | [Google OpenID Connect](https://developers.google.com/identity/openid-connect/reference), consultada em 2026-12-26 |
| Com o app do Google em **Testing**, a conta cadastrada em **Test users** entra, até 100 contas. A ADM cadastra cada e-mail lá antes do primeiro teste. | doc | [App Audience](https://support.google.com/cloud/answer/15549945?hl=en), consultada em 2026-12-26 |

## Shape

Reaproveita o login, a projeção da fatura e todas as edições que já existem. As regras de alcance ficam em `Finny.Application`, onde o xUnit alcança. A web só mostra o que o servidor devolve.

1. `POST /api/acessos` -> `AcessosController` (new) - só a ADM. Normaliza o e-mail e persiste `ACESSO` (door 1).
2. `TentativasDeLogin` (exists) - aceita a ADM ou um e-mail verificado. Hoje `AuthController.Concluir` grava sempre o `sub` da ADM, e passa a gravar o de quem entrou, com o e-mail verificado pelo Google.
3. `AlcanceDaSessao` (new) - em cada chamada, lê `ACESSO` e responde: ADM, ou os responsáveis que a conta alcança. Um acesso ainda sem `sub` é ligado à sessão que tem o mesmo e-mail verificado. Sem concessão, 403.
4. `FaturaController` (exists) - entrega o alcance à consulta e às edições. As edições conferem todos os alvos na mesma transação em que gravam.
5. `ConsultarFaturas` (exists) - projeta a aba pedida. Sem aba no pedido, a convidada recebe a primeira que alcança, e nunca a **Geral**.
6. `FaturaDaConvidada` (new) - recorta a resposta da consulta, das edições e da atualização dos dados, e troca **Você** por **Lucas**.
7. `ConfiguracoesController` (exists) - devolve à convidada só a coluna dela e aceita só os limites dela.
8. out: `Geral.tsx` (exists) e `Configuracoes.tsx` (exists) mostram o que chegou, sem **Geral**, outras abas nem outras colunas.

```mermaid
flowchart LR
    A["1. AcessosController (new)"] -->|"1. e-mail"| D["ACESSO (door 1)"]
    T["2. TentativasDeLogin (exists)"] -->|"2. sub"| D
    D --> S["3. AlcanceDaSessao (new)"]
    S --> F["4. FaturaController (exists)"]
    F --> C["5. ConsultarFaturas (exists)"]
    C --> R["6. FaturaDaConvidada (new)"]
    S --> G["7. ConfiguracoesController (exists)"]
    R --> W["8. Geral.tsx (exists)"]
    G --> X["8. Configuracoes.tsx (exists)"]
```

```mermaid
erDiagram
    CONTA ||--o{ RESPONSAVEL : "tem"
    RESPONSAVEL ||--o{ ACESSO : "é visto por"
    RESPONSAVEL ||--o{ VINCULO_DE_CARTAO : "tem cartões por"
    RESPONSAVEL ||--o| LIMITES : "tem"
    CONTA ||--o{ SESSAO : "guarda"
```

New: `ACESSO`, um por conta, responsável e e-mail. One-way constraints: e-mail normalizado único por responsável (door 1). `CONTA_QUE_ENTROU`, uma por conta Google, só sugere a quem liberar e não dá acesso (door 3).

```mermaid
stateDiagram-v2
    [*] --> Liberado : a ADM informa o e-mail
    Liberado --> EmUso : a sessão com o mesmo e-mail verificado guarda o sub
    EmUso --> EmUso : o e-mail da conta muda no Google, e o sub continua
    Liberado --> Removido : a ADM remove
    EmUso --> Removido : a ADM remove, e a chamada seguinte recusa
    Removido --> Liberado : a ADM libera de novo, sem o sub antigo
```

**Changes underneath**

| Front | What changes |
| --- | --- |
| domain | A sessão significava a ADM e passa a significar uma conta com alcance. A identidade é conferida em `AutenticacaoDoFinny.cs`, `TentativasDeLogin.cs` e `AuthController.cs` |
| domain | **Você** é um responsável fixo, que é a ADM. Para a convidada, ele aparece como **Lucas**, também em **Novo**, cuja primeira opção passa a ser a própria pessoa (critério 17). |
| stored data | Uma tabela nova, vazia. Nenhum dado salvo muda. As sessões abertas da ADM continuam valendo |
| readers | **Geral**, **Configurações**, a entrada e a tela **Nenhum cartão liberado** |
| shared code | `ConsultarFaturas.ExecutarAsync` - chamada em `FaturaController.cs`, `LotesDaFaturaController.cs`, `EditarParcelas.cs` e na importação em `FaturaAberta.cs`. Toda resposta à convidada passa pelo recorte (critérios 14 e 20) |
| shared code | `ConsultarFaturas.Projetar` - chamada também em `SelecionarLancamentos.cs`, na prévia do lote (critério 19) |
| shared code | `AtualizacoesEmAndamento.AtualizarAsync` - chamada em `FaturaController.cs`. Quem pede junto recebe a mesma resposta, que é a **Geral**. O recorte é feito depois, por quem pediu (critério 20) |
| shared code | `ConfiguracaoDoLogin.EhAdm` - chamada em `AutenticacaoDoFinny.cs` e `TentativasDeLogin.cs` (critérios 1 e 4) |
| shared code | `ConsultarCartoes.ExecutarAsync` - chamada em `ConfiguracoesController.cs` (critério 22) |
| shared code | `consultarFatura` - chamada em `Geral.tsx`, `useAtribuicoes.ts`, `useRevisao.ts` e `useTipos.ts`. Hoje, ao abrir e ao conferir um erro, o pedido vai sem a pessoa. Passa a levar a aba da tela (critérios 9 e 20) |
| shared code | Avisos com **Desfazer** em `useAtribuicoes.ts`, `useGastos.ts`, `SelecaoEmLote.tsx` e `Geral.tsx` - hoje dependem de a linha voltar na resposta. Passam a usar a confirmação da gravação (critério 21) |
| shared code | `RemoverGastoAsync`, `ClassificarAsync`, `AtribuirAsync`, `EditarProximosAsync` e `EncerrarProximosAsync`, em `LeiturasFatura.cs` e `ProximosJaCriados.cs`, e `GravarLoteAsync`, em `LotesDaFatura.cs` - mudam a repetição e os próximos sem olhar de quem são (critério 24) |
| shared code | `aoPerderAba` e `NavegacaoDaFatura` - no 404 da aba, a tela abre a **Geral** e perde as setas (critério 13) |
| shared code | `ContaLocal` - usada em `ConfiguracoesController.cs`, `FaturaController.cs` e `ResponsaveisController.cs`. Continua sendo a única conta de dados. O alcance limita quem a lê |

## Criteria

### S1: Liberar e entrar (P1)

**Acceptance Criteria**

1. WHEN a ADM entra THEN o Finny SHALL funcionar como hoje, com todas as abas.
2. WHEN a ADM digita um e-mail em **Quem acessa estes cartões**, na coluna de uma pessoa, e confirma THEN o Finny SHALL liberar esse responsável e mostrar **Ainda não entrou** até a primeira entrada, conforme `captures/liberar-email.png` e `captures/ainda-nao-entrou.png`.
3. IF o e-mail é inválido ou já está liberado nessa coluna THEN o Finny SHALL recusar e dizer o motivo no campo. Maiúsculas e espaços nas pontas não contam.
4. WHEN alguém entra com um e-mail liberado e verificado pelo Google THEN o Finny SHALL abrir a sessão dessa pessoa.
5. WHEN a primeira entrada acontece THEN o Finny SHALL guardar o `sub`. IF outra conta Google chega depois com o mesmo e-mail THEN SHALL recusar.
6. IF a conta não tem concessão THEN o Finny SHALL mostrar **Nenhum cartão liberado para você**, com o e-mail usado, **Verificar de novo** e **Usar outra conta**, sem nenhum dado da fatura.
   - entrou antes, a ADM liberou depois e a pessoa usa **Verificar de novo** -> a aba abre, sem entrar outra vez
   - acesso removido e liberado de novo com a sessão aberta -> volta a abrir
7. WHEN a ADM remove um acesso THEN a chamada seguinte dessa pessoa SHALL ser recusada, mesmo com a sessão aberta, e a tela SHALL apagar os dados.
8. O Finny SHALL NOT escrever o e-mail em log nem em endereço.
26. WHEN a ADM abre o campo **Quem acessa estes cartões** THEN o Finny SHALL listar os e-mails das contas que já entraram e ainda não acessam aquela coluna, e filtrar conforme ela digita. A conta da ADM não aparece.
27. WHEN a ADM escolhe um e-mail da lista THEN o Finny SHALL liberar a coluna só para a conta Google que entrou, já sem **Ainda não entrou**. IF essa conta mudou ou saiu da lista THEN SHALL recusar e dizer o motivo.
28. IF o e-mail já é usado em um acesso de outra conta Google THEN o Finny SHALL deixar a conta nova fora da lista, para o critério 5 continuar valendo.
29. WHEN a ADM usa o **X** de um e-mail da lista THEN o Finny SHALL apagá-lo da lista. O **X** só aparece para quem não tem nenhum acesso. Se a pessoa entra de novo, ela volta para a lista.

Os critérios 26 a 29 foram acrescentados em 2026-12-28 e ficam no fim da numeração para não mudar a dos outros.

Até a S2, a pessoa liberada vê uma tela sem valores. Assim, a S1 não expõe nada antes do recorte existir.

### S2: Ver só o que o e-mail alcança (P1)

**Acceptance Criteria**

9. WHEN a pessoa abre o Finny sem aba no endereço THEN o servidor SHALL responder 200 com a aba do responsável dela, sem **Geral** e sem as outras abas, conforme `captures/conta-da-gabi.png` e `captures/conta-da-gabi-celular.png`. IF o e-mail foi liberado para dois responsáveis THEN SHALL mostrar essas duas abas e abrir a primeira.
10. O Finny SHALL mostrar na aba a fatura inteira dos cartões da pessoa, inclusive as compras de outras pessoas neles, com o nome e o valor de cada responsável. O total confere com o banco.
11. O Finny SHALL mostrar em **Outros cartões e Pix** o que a aba mostra hoje: a parte da pessoa e, na compra dividida, **Compra de R$ X** abaixo do nome. O resto do cartão de outra pessoa não aparece.
12. O Finny SHALL mostrar à pessoa os limites dela e quanto resta. A S3 permite alterá-los.
13. WHEN a pessoa usa as setas THEN o Finny SHALL trocar de mês, nos mesmos meses da ADM. IF ela não tem cartão no mês THEN SHALL responder 200 com a situação `semCartoesNoMes` e o mês, e a tela SHALL mostrar **Nenhum cartão seu em novembro**, com as setas.
   - endereço aberto direto nesse mês -> a mesma mensagem, com as setas
   - pessoa liberada sem nenhum cartão -> a mesma mensagem
   - edição salva que tira o último cartão do mês -> a edição vale, e a tela mostra a mensagem
14. IF ela pede a aba ou o cartão de outra pessoa pelo endereço ou pela API THEN o servidor SHALL responder 404. A resposta da aba dela SHALL NOT trazer cartões, totais, limites nem avisos de leitura de outras pessoas.
15. WHILE a S3 não foi entregue, o Finny SHALL mostrar a aba só para consulta e responder 403 a toda escrita da pessoa, menos sair.
16. WHEN a ADM move um cartão para outro responsável THEN o acesso a ele SHALL acompanhar o novo vínculo na consulta seguinte, também nos meses anteriores.
17. O Finny SHALL mostrar, na conta da pessoa, a ADM como **Lucas** e a pessoa pelo nome, como **Gabi**, sem **(você)** (AD-110).

### S3: Ajustar o que é dela (P1)

**Acceptance Criteria**

18. O Finny SHALL permitir que a pessoa edite os lançamentos dos cartões dela e os gastos dela em **Pix e outros** com as funções de hoje: atribuir, dividir, todas as parcelas, tipo, ocultar, seleção em lote, desfazer, estorno a confirmar, compra sem vencimento e **Novo**. **Em outros cartões** continua só para consulta, como hoje na aba (AD-077).
19. IF um pedido inclui um lançamento, gasto ou operação fora do alcance dela THEN o servidor SHALL responder 404 e não gravar nada.
   - lote com três compras dela e uma do cartão de Lucas -> 404, nenhuma muda
   - Pix dividido entre Gabi e Lucas -> ela edita, porque tem parte
   - compra de Lucas no cartão da Gabi -> ela edita, porque o cartão é dela
20. WHEN ela salva uma edição, desfaz, atualiza os dados ou confere um erro THEN o pedido SHALL levar a aba da tela, e a resposta SHALL trazer só essa aba.
21. WHEN ela passa uma compra, um Pix ou uma parte para outra pessoa THEN o Finny SHALL salvar e mostrar o aviso com **Desfazer**, mesmo que a linha saia da aba dela. Os menus mostram os nomes dos responsáveis, sem valores nem cartões deles, conforme `captures/conta-da-gabi-editando.png` e `captures/conta-da-gabi-editando-celular.png`.
   - compra no cartão dela passada para Lucas -> continua visível
   - Pix, lote de Pix, **Este e os próximos** e **Novo** para Lucas -> saem da aba, e **Desfazer** funciona por 10 minutos
   - Lucas mudou o gasto depois -> **Desfazer** responde 409 e não muda nada
22. WHEN ela abre **Configurações** THEN o Finny SHALL mostrar só a coluna dela, com os cartões atribuídos a ela, conforme `captures/configuracoes-da-gabi.png` e `captures/configuracoes-da-gabi-celular.png`. WHEN ela usa a engrenagem THEN SHALL abrir os limites dela, conforme `captures/limites-da-gabi.png` e `captures/limites-da-gabi-celular.png`, e salvá-los como hoje. A ADM também pode alterá-los. IF os dois salvam ao mesmo tempo THEN vale a regra de conflito que já existe.
23. IF ela tenta mover cartões ou mexer em acessos THEN o servidor SHALL responder 403. IF tenta mudar os limites de outra pessoa THEN SHALL responder 404.
24. IF uma edição dela mudaria a repetição ou os próximos meses de um Pix em que ela não tem parte THEN o servidor SHALL responder 409, com **Os próximos meses são de outra pessoa**, e não gravar nada. Vale para atribuir, dividir, remover, trocar o tipo e o lote. **Só este** continua funcionando.
   - Pix mensal de Lucas, só dezembro passado para Gabi, janeiro ainda não criado -> ela não encerra a repetição
   - o mesmo Pix, ela troca **Recorrente** por **Compra do mês** -> 409
   - Pix mensal todo da Gabi -> ela muda e encerra como hoje

### S4: Publicar na Vercel, com o banco no Neon

**Situação:** critérios aprovados pelo usuário em 28/12/2026, “Faça a etapa 1 e depois pare: S4a”. Ele escolheu a Vercel com o Neon (AD-111). A S4a foi [implementada](../../../docs/entregas.md#s4a--trocar-o-banco) em 28/12/2026 com dados fictícios. A S4b foi liberada no mesmo dia, “pode fazer mas quero todos os meus dados atuais la”, e tem o [código pronto](../../../docs/entregas.md#s4b--publicar). Os dados reais foram levados para o Neon em 31/12/2026. O projeto na Vercel está criado, com as variáveis, e ligado ao GitHub. Faltam o merge, que publica, e a conferência no endereço.

A tela em React e o servidor em .NET continuam como são, no mesmo contêiner. O SQLite dá lugar ao Postgres, porque a Vercel não guarda arquivos. Nenhuma função muda de comportamento.

**Acceptance Criteria · S4a, trocar o banco**

30. O Finny SHALL guardar no Postgres tudo o que hoje fica em `dados/`: lançamentos, edições, limites, acessos, sessões e as chaves que protegem a sessão. As chaves SHALL ficar cifradas por um segredo que não está no banco.
31. WHEN duas gravações chegam ao mesmo tempo THEN o Finny SHALL aplicar uma de cada vez, como hoje, mesmo com dois servidores abertos. IF a segunda partiu de uma versão antiga THEN SHALL responder 409 e não gravar nada.
32. WHEN duas pessoas atualizam os dados do banco ao mesmo tempo THEN o Finny SHALL fazer uma atualização por vez, sem lançamento repetido.
33. WHEN o servidor desliga ou outro assume THEN a sessão, a entrada com o Google já iniciada e o **Desfazer** dentro dos 10 minutos SHALL continuar valendo.
34. WHEN os dados são levados do SQLite THEN a contagem de cada tabela e o total de cada mês, por pessoa e por cartão, SHALL ser iguais nos dois bancos. IF algo difere THEN a cópia SHALL falhar inteira. O arquivo `dados/finny.db` SHALL NOT ser alterado.

**Acceptance Criteria · S4b, publicar**

25. WHEN alguém abre o endereço publicado THEN o Finny SHALL responder em HTTPS, com a sessão, o banco e as credenciais protegidos. O servidor SHALL aceitar só o endereço publicado e o local, e SHALL NOT mostrar credenciais, e-mails nem valores nos logs.
35. O app do Google SHALL continuar em teste, só com as contas que o usuário incluir. Assim, um desconhecido não entra na lista de quem já entrou (critério 26).
36. WHEN o endereço abre depois de um tempo parado THEN a tela SHALL abrir sem erro, mesmo que demore.
37. O endereço de produção SHALL ser o único com acesso ao banco real. As prévias da Vercel ficam desligadas.
38. O Finny SHALL ter uma cópia do banco guardada fora do Neon antes da publicação e um comando para o usuário repeti-la quando quiser. A volta a partir da cópia SHALL ser testada com dados fictícios.
39. WHEN a versão publicada passa a valer THEN o Neon SHALL ser o único banco em uso. O SQLite fica só como cópia, para não haver duas faturas diferentes.

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/acessos` | - | `liberados`, os acessos por responsável, e `entraram`, as contas que já entraram, sem o `sub` | 200, 401, 403 | ADM. Convidada recebe 403 |
| `POST /api/acessos` | responsável, e-mail e, na escolha pela lista, a conta que entrou | acesso criado | 200, 400, 401, 403, 404, 409 | ADM. Convidada recebe 403 |
| `POST /api/acessos/contas/{id}/remover` | - | - | 204, 400, 401, 403, 404, 409 | ADM. Convidada recebe 403 |
| `POST /api/acessos/{id}/remover` | versão | - | 204, 400, 401, 403, 404, 409 | ADM. Convidada recebe 403 |
| `GET /api/auth/sessao` | - | ganha papel, o nome de quem são os cartões liberados e o e-mail da própria conta. Os dois últimos ficam nulos para a ADM | 200 | anyone |
| `GET /api/faturas/aberta` | como hoje | recortada pelo alcance, com a situação nova `semCartoesNoMes` | 200, 400, 401, 403, 404 | ADM e convidada. Sem concessão, 403 |
| Edições em `/api/faturas/aberta` e `/api/pix-e-outros` | como hoje, mais a aba opcional e o comprovante no desfazer | recortada pelo alcance, com a confirmação e o comprovante | 200, 400, 401, 403, 404, 409 | ADM e, na S3, convidada. Fora do alcance, 404 |
| `POST /api/pluggy/atualizacoes` | como hoje, mais a aba opcional | recortada pelo alcance | 200, 400, 401, 403, 500 | ADM e, na S3, convidada. Sem concessão, 403 |
| `POST /api/responsaveis` | como hoje | como hoje | 200, 400, 401, 403, 404, 409 | ADM e, na S3, convidada. Sem concessão, 403 |
| `GET /api/configuracoes/cartoes` | - | só a coluna da pessoa | 200, 401, 403, 500 | ADM e, na S3, convidada. Sem concessão, 403 |
| `POST /api/configuracoes/responsaveis/{id}/limites` | como hoje | como hoje | 200, 400, 401, 403, 404, 409 | ADM e, na S3, a própria pessoa. Os demais, 404 |

Mover cartão continua só da ADM, com 403 para a convidada.

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| 1. Tabela de acessos | `acessos_do_responsavel(id, conta_id, responsavel_id, email, sub null, versao)`, com `email` em minúsculas e sem espaços, único com `conta_id` e `responsavel_id`. `responsavel_id` guarda o identificador fixo também para **Você**, como em `limites_do_responsavel` | E-mails no `.env`: a ADM não conseguiria liberar pela tela. Só o e-mail, sem `sub`: quem herdasse o endereço herdaria o acesso |
| 2. Comprovante do desfazer | Texto assinado por `IDataProtector`, com propósito `Finny.Desfazer.v1`: operação, gastos e repetições que ela gravou com as versões, `sub` e validade de 10 minutos. Segue o padrão de `Finny.PreviaDoLote.v1` | Guardar o autor em cada gasto: daria acesso permanente a um gasto que já é de outra pessoa |
| 3. Contas que já entraram | `contas_que_entraram(id, conta_id, sub, email)`, com `email` normalizado, único com `conta_id`, e `sub` único com `conta_id`. A linha nasce ou muda em cada entrada de quem não é a ADM. Se o e-mail muda de conta, fica só a mais recente | Tirar a lista das sessões abertas: quem saiu sumiria, e o e-mail está cifrado no ticket. Liberar só pelo e-mail: outra conta poderia usar a liberação antes da escolhida |

| 4. Banco publicado | Postgres no Neon, em São Paulo, com um esquema novo criado de uma vez. Gravações da conta em fila por uma trava do próprio Postgres | Turso: não achamos suporte oficial para o EF Core. Manter SQLite e Postgres juntos: duas versões do banco para testar. Confiar só no isolamento padrão do Postgres: duas gravações poderiam correr juntas |
| 5. Hospedagem | Um contêiner na Vercel, em São Paulo, com a tela e o servidor no mesmo endereço | Next.js: reescrita do servidor sem ganho. Tela e servidor em endereços separados: complica a sessão |

- Nothing else in this change is hard to reverse

## Slices

1. **Canvas.** Atualizar os quadros com a aprovação do usuário, antes da tela.
2. **S1.** Critérios 1 a 8 e 26 a 29. Teste com uma segunda conta Google neste computador.
3. **S2.** Critérios 9 a 17. Teste com a mesma conta e a fatura real.
4. **S3.** Critérios 18 a 24. Editar e definir limites com a segunda conta e conferir na ADM.
5. **S4a.** Critérios 30 a 34, no computador e com dados fictícios. Depois, uma pausa para o usuário conferir a cópia dos dados dele.
6. **S4b.** Critérios 25 e 35 a 39. Publicar só com o ok do usuário.

## Verification

- **Servidor.** A regra principal é o alcance. Um teste percorre todas as rotas registradas com a sessão da convidada e falha se uma rota fora da lista responder. Outro procura, na resposta inteira, nomes, finais e valores fictícios de outras pessoas. Cada edição tem um caso com alvo de outra pessoa, e o lote, um caso misto que não grava nada. Cobrir também a remoção com sessão aberta, o segundo `sub` com o mesmo e-mail e a mudança de vínculo.
- **Interface.** Playwright para liberar, remover, entrar sem acesso, consultar e editar a aba e definir limites, com uma passada em 375 px.
- **Fatura real.** O usuário compara a aba da pessoa na conta dela e na ADM.

## Out of scope

| Excluded | Why |
| --- | --- |
| Enviar o convite por e-mail | A ADM avisa a pessoa. O Finny não envia mensagens |
| Outra conta com acesso total | Só a ADM vê tudo |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Compras de outros nos cartões da pessoa | Aparecem inteiras | Resposta do usuário em Answers | y - AD-098 |
| Meses | Todos | Resposta do usuário em Answers | y - AD-099 |
| Quando publicar | Cada merge na `main` publica. O merge continua só do usuário | Evita um passo manual e mantém a decisão com ele | y - AD-111 |
| Limites dos planos gratuitos | Vercel: 4 horas de CPU e 360 GB-hora de memória por mês. Neon: 1 GB e 100 horas de uso. Ao passar, o serviço para até renovar | Lidos nas páginas oficiais em 28/12/2026. O contêiner na Vercel ainda é beta | y - AD-111 |
| Publicação | Última fatia | Resposta do usuário em Answers | y - AD-100 |
| Alcance | Só a aba da pessoa, sem **Geral** | Resposta do usuário em Answers | y - AD-097 |
| Limites | A pessoa define os dela | Resposta do usuário em Answers | y - AD-102 |
| Valor inteiro da compra dividida em cartão de outro | Continua como hoje | Resposta do usuário em Answers | y - AD-103 |
| Nome da ADM para as outras contas | **Lucas** | Resposta do usuário em Answers | y - AD-104 |
| Mover cartões | Só a ADM. A pessoa vê só a coluna dela, então não há destino | Resposta do usuário em Answers | y - AD-105 |
| **Pode ver** e **Pode editar** do canvas | Não aparecem. Todo acesso permite editar o que é da pessoa | Resposta do usuário em Answers | y - AD-105 |
| Nome no menu do topo da pessoa | **Fatura**, no lugar de **Geral** | Ela não tem a **Geral** | y - AD-107 |
| **Atualizar dados do banco** e **Criar** responsável | Continuam como hoje também para a pessoa. A atualização busca todos os cartões, e ela vê só os dela | Resposta do usuário em Answers | y - AD-106 |

**Open questions:** none

## Answers

- Alcance: "O ADM tem acesso a tudo, mas a gabi tem acesso a aba gabi, nem tem outras abas nem nada, só altera os dados ali q pertencem a ela no que aparece a ela, ela pode influenciar jogando pra outra pessoa tbm n tem problema, mas a visualização é limitada ao que o email dela consegue alcançar" - criteria 9, 14, 18, 21 / AD-097.
- "A fatura inteira" - criterion 10 / AD-098.
- "Todos, como você" - criterion 13 / AD-099.
- "Acesso antes, deploy depois" - criterion 25 / AD-100.
- Edição e **Configurações**: "ela vai definir o limite dela, vai ter os cartoes atribuidos pra ela e o simbolo da engrenagem la, nao sou eu q faço isso, é basicamente oq temos hj mas limitando algumas coisas, nao é pra alterar funcionamento saca" - criteria 18, 22 / AD-101 e AD-102.
- Compra dividida: "nao vai mudar o comportamento de hj" - criterion 11 / AD-103.
- Nome **Lucas**: "Sim" - criterion 17 / AD-104.
- Mover cartões: "ela só vai ver o delaaaaaaaaaaa" - criteria 22, 23 / AD-105.
- **Pode ver** e **Pode editar**: "se vc limitar tanto config quanto a aba só dela, ja resolve tudo" - criteria 2, 18 / AD-105.
- **Atualizar dados do banco** também para ela, os dois itens acima e o ajuste dos desenhos no canvas local: "ok pode ser, segue a tlc hein vc esta fazendo isso?" - criterion 20 / AD-105 e AD-106.
- Nome **Fatura** e lista de `Must never`: "Aprovo o plano, com o nome Fatura no menu da pessoa e a lista de Must never como está." - AD-107.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Os quadros antigos **5 · Somente leitura** e **5b · Edita os cartões dela**, com **Geral** e outras abas | Os quadros novos 5, 5a, 5b e 5c, só com o que é da Gabi. Os antigos saíram do canvas local em 2026-12-26 | y - AD-097 e AD-105 |
| **Pode ver** e **Pode editar** em cada acesso | Sem o seletor, também no canvas local | y - AD-105 |
| **Gabi** e **Rafael**, o nome de quem já entrou | O e-mail. A door 1 não guarda nome, e o Google só o envia com o escopo `profile`, que o plano não pede | y - AD-109 |
| O campo de e-mail abre só ao digitar | Abre ao receber o foco, com quem já entrou, quando há alguém | y - AD-109 |
| **Gabi (você)** na conta da pessoa | **Gabi** | y - AD-110 |
| **Conta de Gabi** no topo | Só **Sair** | y - Settled mid-build |
| **Novo responsável** no topo de **Configurações** | Continua fora, como hoje. O cadastro fica em **Novo**, na **Geral** | y - AD-017 |

O canvas online ainda não foi atualizado.

## Sources

- ![Conta da Gabi](captures/conta-da-gabi.png) - binding - a aba dela. [Quadro](../../../design/finny-canvas/project/Finny-5-Conta-Da-Gabi.dc.html) · [Celular](captures/conta-da-gabi-celular.png)
- ![Mudando o responsável](captures/conta-da-gabi-editando.png) - binding - a edição. [Quadro](../../../design/finny-canvas/project/Finny-5a-Editando.dc.html) · [Celular](captures/conta-da-gabi-editando-celular.png)
- ![Configurações da Gabi](captures/configuracoes-da-gabi.png) - binding - só a coluna dela. [Quadro](../../../design/finny-canvas/project/Finny-5b-Configuracoes-Da-Gabi.dc.html) · [Celular](captures/configuracoes-da-gabi-celular.png)
- ![Limites da Gabi](captures/limites-da-gabi.png) - binding - a engrenagem. [Quadro](../../../design/finny-canvas/project/Finny-5c-Limites-Da-Gabi.dc.html) · [Celular](captures/limites-da-gabi-celular.png)
- ![Liberar o e-mail](captures/liberar-email.png) - binding - a ADM digitando o e-mail.
- ![Ainda não entrou](captures/ainda-nao-entrou.png) - binding - o acesso liberado antes da primeira entrada.
- [Dar acesso](../../../design/finny-canvas/project/Finny-1f-Dar-Acesso.dc.html), [Ainda não entrou](../../../design/finny-canvas/project/Finny-1j-Ainda-Nao-Entrou.dc.html), [Acessos não carregaram](../../../design/finny-canvas/project/Finny-1d-Dados-Parciais.dc.html) e [Sem cartões](../../../design/finny-canvas/project/Finny-6f-Sem-Cartoes.dc.html) - binding, com as diferenças acima.
- Código para começar a leitura: [`AutenticacaoDoFinny.cs`](../../../api/src/Finny.Api/Auth/AutenticacaoDoFinny.cs) e [`FaturaAberta.cs`](../../../api/src/Finny.Application/FaturaAberta.cs), em `ConsultarFaturas.Projetar`.
