# Spec 09 · Cada pessoa no Finny dela

[Índice do Finny](../../../README.md) · [Estado do projeto](../../STATE.md#handoff) · [Roteiro](../../../docs/entregas.md#sequência-de-specs)

**Status:** proposto em 2026-12-26 e revisto no mesmo dia, com a edição e **Configurações** da pessoa. Aguarda a aprovação do usuário. Nenhum código foi escrito.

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
| Uma conta convidada alterar o que não é dela | O servidor confere cada lançamento, gasto, operação e responsável do pedido antes de gravar. Um item fora do alcance recusa o pedido inteiro | 18, 19 |
| O acesso continuar depois de removido | A concessão é lida do banco em cada chamada | 7 |
| Outra conta Google herdar o acesso pelo e-mail | Na primeira entrada, a concessão guarda o `sub`. Depois, só ele vale | 5 |
| A ADM perder o próprio acesso | A ADM continua definida pelo `sub` da configuração, fora das concessões | 1 |

## External behavior

| Behavior relied on | Verified by | Evidence |
| --- | --- | --- |
| `sub` é único e nunca reutilizado. O e-mail pode mudar e não serve de chave. | doc | [Google OpenID Connect](https://developers.google.com/identity/openid-connect/reference), consultada em 2026-12-26 |
| O e-mail só vem com o escopo `email`, que o Finny ainda não pede. | code | `ConfigurarGoogle` pede só `openid` |
| Com o app do Google em **Testing**, pode ser preciso cadastrar cada e-mail como usuário de teste. As páginas do Google divergem quando o app pede só dados básicos. | a conferir na S1 | [App Audience](https://support.google.com/cloud/answer/15549945?hl=en) · [App state](https://developers.google.com/identity/protocols/oauth2/production-readiness/overview) |

## Shape

1. `Configuracoes.tsx` (exists) libera e remove e-mails por `AcessosController` (new), só para a ADM.
2. `acessos_do_responsavel` (new) guarda conta, responsável, e-mail normalizado, `sub` da primeira entrada e versão.
3. `TentativasDeLogin` (exists) passa a aceitar a ADM ou um e-mail verificado com concessão. A sessão leva o `sub` de quem entrou. Hoje `Concluir` grava sempre o da ADM.
4. `AlcanceDaSessao` (new, `Finny.Application`) responde: ADM, ou os responsáveis que a conta alcança.
5. `ConsultarFaturas` (exists) recebe o alcance. Sem aba pedida, a convidada cai na dela, nunca na **Geral**.
6. `FaturaDaConvidada` (new, `Finny.Application`) retira da resposta o que é de outros. Consulta, edições e atualização dos dados passam por ele.
7. As edições (exists) recebem o alcance e conferem os alvos antes de gravar. As regras de cada edição não mudam.
8. `ConsultarCartoes` (exists) devolve à convidada só a coluna dela.

```mermaid
flowchart LR
    Config["Configuracoes.tsx"] --> Acessos["AcessosController (new)"]
    Acessos --> Tabela["acessos_do_responsavel (new)"]
    Google["TentativasDeLogin"] --> Tabela
    Tabela --> Alcance["AlcanceDaSessao (new)"]
    Alcance --> Fatura["ConsultarFaturas"]
    Fatura --> Corte["FaturaDaConvidada (new)"]
    Corte --> Tela["Geral.tsx"]
```

Uma migração acrescenta a tabela, vazia. Nenhum dado salvo muda.

## Criteria

### S1 · Liberar e entrar (P1)

1. WHEN a ADM entra THEN o Finny SHALL funcionar como hoje, com todas as abas.
2. WHEN a ADM digita um e-mail em **Quem acessa estes cartões**, na coluna de uma pessoa, e confirma THEN o Finny SHALL liberar esse responsável e mostrar **Ainda não entrou** até a primeira entrada.
3. IF o e-mail é inválido ou já está liberado nessa coluna THEN o Finny SHALL recusar e dizer o motivo no campo. Maiúsculas e espaços nas pontas não contam.
4. WHEN alguém entra com um e-mail liberado e verificado pelo Google THEN o Finny SHALL abrir a sessão dessa pessoa.
5. WHEN a primeira entrada acontece THEN o Finny SHALL guardar o `sub`. IF outra conta Google chega depois com o mesmo e-mail THEN SHALL recusar.
6. IF a conta não tem concessão THEN o Finny SHALL mostrar **Nenhum cartão liberado para você**, com o e-mail usado, **Verificar de novo** e **Usar outra conta**, sem nenhum dado da fatura.
7. WHEN a ADM remove um acesso THEN a chamada seguinte dessa pessoa SHALL ser recusada, mesmo com a sessão aberta, e a tela SHALL apagar os dados.
8. O e-mail SHALL NOT aparecer em log nem em endereço.

Até a S2, a pessoa liberada vê uma tela sem valores. Assim, a S1 não expõe nada antes do recorte existir.

### S2 · Ver só o que o e-mail alcança (P1)

9. WHEN a pessoa entra THEN o Finny SHALL abrir a aba do responsável dela, sem **Geral** e sem as outras abas. IF o e-mail foi liberado para dois responsáveis THEN SHALL mostrar essas duas abas.
10. A aba SHALL mostrar a fatura inteira dos cartões da pessoa, inclusive as compras de outras pessoas neles, com o nome e o valor de cada responsável. O total confere com o banco.
11. **Outros cartões e Pix** SHALL mostrar o que a aba mostra hoje: a parte da pessoa e, na compra dividida, **Compra de R$ X** abaixo do nome. O resto do cartão de outra pessoa não aparece.
12. A pessoa SHALL ver os limites dela e quanto resta. A S3 permite alterá-los.
13. A pessoa SHALL trocar de mês pelas setas, nos mesmos meses da ADM. IF ela não tem cartão no mês THEN a tela SHALL dizer isso, sem mostrar a **Geral**.
14. IF ela pede a **Geral**, a aba ou o cartão de outra pessoa pelo endereço ou pela API THEN o servidor SHALL responder 404. A resposta SHALL NOT trazer cartões, totais, limites nem avisos de leitura de outras pessoas.
15. Até a S3, a pessoa SHALL ver a aba só para consulta, e toda escrita, menos sair, SHALL responder 403.
16. WHEN a ADM move um cartão para outro responsável THEN o acesso a ele SHALL acompanhar o novo vínculo na consulta seguinte, também nos meses anteriores.
17. Na conta da pessoa, a ADM SHALL aparecer como **Lucas**, e a pessoa, como **Gabi (você)**.

### S3 · Ajustar o que é dela (P1)

18. A pessoa SHALL editar os lançamentos dos cartões dela e os gastos dela em **Pix e outros** com as funções de hoje: atribuir, dividir, todas as parcelas, tipo, ocultar, seleção em lote, desfazer, estorno a confirmar, compra sem vencimento e **Novo**. **Em outros cartões** continua só para consulta, como hoje na aba (AD-077).
19. IF um pedido inclui um lançamento, gasto ou operação fora do alcance dela THEN o servidor SHALL responder 404 e não gravar nada, também em lote.
20. WHEN ela salva uma edição ou atualiza os dados THEN a resposta SHALL trazer só a aba dela.
21. Ela SHALL poder passar uma compra ou parte dela para outra pessoa. Por isso, os menus mostram os nomes dos responsáveis, sem valores nem cartões deles. A compra no cartão dela continua visível. O gasto de **Pix e outros** passado inteiro para outra pessoa sai da aba dela, e o **Desfazer** do aviso ainda funciona.
22. Em **Configurações**, ela SHALL ver só a coluna dela, com os cartões atribuídos a ela, e SHALL definir os próprios limites pela engrenagem, como hoje. A ADM também pode alterá-los. IF os dois salvam ao mesmo tempo THEN vale a regra de conflito que já existe.
23. Ela SHALL NOT mover cartões, liberar acessos nem ver as colunas de outras pessoas e **Sem responsável**. O servidor responde 403 ou 404 a essas tentativas.

### S4 · Publicar

24. O Finny SHALL abrir pela internet em HTTPS, com a sessão, o banco e as credenciais protegidos. Os critérios desta fatia serão escritos depois da escolha da hospedagem, antes de qualquer deploy.

Já se sabe que a publicação mexe em três pontos: `Program.cs` só atende localhost, as chaves da sessão usam a proteção do Windows (DPAPI), e o endereço de retorno do Google precisa ser cadastrado.

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/acessos` | - | Acessos por responsável | 200, 401, 403 | ADM |
| `POST /api/acessos` | responsável, e-mail | Acesso criado | 200, 400, 401, 403, 404, 409 | ADM |
| `POST /api/acessos/{id}/remover` | versão | - | 204, 401, 403, 404, 409 | ADM |
| `GET /api/auth/sessao` | - | Ganha o papel, o nome e o e-mail da própria conta | 200 | todos |
| `GET /api/faturas/aberta` | como hoje | Recortada para a convidada | 200, 400, 401, 404 | ADM e convidada |
| Edições da fatura, **Pix e outros** e lote | como hoje | Recortada para a convidada | mais 404 fora do alcance | ADM e, na S3, convidada |
| `POST /api/pluggy/atualizacoes` | como hoje | Recortada para a convidada | como hoje | ADM e, na S3, convidada |
| `POST /api/responsaveis` | como hoje | como hoje | como hoje | ADM e, na S3, convidada |
| `GET /api/configuracoes/cartoes` | - | Só a coluna da convidada | como hoje | ADM e, na S3, convidada |
| `POST /api/configuracoes/responsaveis/{id}/limites` | como hoje | como hoje | mais 404 fora do alcance | ADM e, na S3, a própria pessoa |

Mover cartão e as rotas de acesso continuam só da ADM.

## Slices

1. **Canvas.** Atualizar os quadros com a aprovação do usuário, antes da tela.
2. **S1.** Critérios 1 a 8. Teste com uma segunda conta Google neste computador.
3. **S2.** Critérios 9 a 17. Teste com a mesma conta e a fatura real.
4. **S3.** Critérios 18 a 23. Editar e definir limites com a segunda conta e conferir na ADM.
5. **S4.** Critério 24, depois de escolher a hospedagem.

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

| Assumption | Chosen default | Confirmed? |
| --- | --- | --- |
| Compras de outros nos cartões da pessoa | Aparecem inteiras | y - AD-098 |
| Meses | Todos | y - AD-099 |
| Publicação | Última fatia | y - AD-100 |
| Alcance | Só a aba da pessoa, sem **Geral** | y - AD-097 |
| Limites | A pessoa define os dela | y - AD-102 |
| Valor inteiro da compra dividida em cartão de outro | Continua como hoje | y - AD-103 |
| Nome da ADM para as outras contas | **Lucas** | y - AD-104 |
| Mover cartões | Só a ADM. Se a pessoa pudesse, abriria ou perderia acesso a uma fatura | n |
| **Pode ver** e **Pode editar** do canvas | Não aparecem. Todo acesso permite editar o que é da pessoa | n |
| **Atualizar** e **Criar** responsável | Continuam como hoje também para a pessoa | n |

**Open questions:** none. As três linhas com **n** são confirmadas com a aprovação do plano.

## Answers

- Alcance: "O ADM tem acesso a tudo, mas a gabi tem acesso a aba gabi, nem tem outras abas nem nada, só altera os dados ali q pertencem a ela no que aparece a ela, ela pode influenciar jogando pra outra pessoa tbm n tem problema, mas a visualização é limitada ao que o email dela consegue alcançar" - criteria 9, 14, 18, 21 / AD-097.
- "A fatura inteira" - criterion 10 / AD-098.
- "Todos, como você" - criterion 13 / AD-099.
- "Acesso antes, deploy depois" - criterion 24 / AD-100.
- Edição e **Configurações**: "ela vai definir o limite dela, vai ter os cartoes atribuidos pra ela e o simbolo da engrenagem la, nao sou eu q faço isso, é basicamente oq temos hj mas limitando algumas coisas, nao é pra alterar funcionamento saca" - criteria 18, 22 / AD-101 e AD-102.
- Compra dividida: "nao vai mudar o comportamento de hj" - criterion 11 / AD-103.
- Nome **Lucas**: "Sim" - criterion 17 / AD-104.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| [Edição por cartão](../../../design/finny-canvas/project/Finny-5b-Edicao-Por-Cartao.dc.html) com **Geral** e a aba do Bruno para a Gabi | Só a aba da Gabi | y - AD-097. O quadro precisa mudar |
| [Somente leitura](../../../design/finny-canvas/project/Finny-5-Somente-Leitura.dc.html), com uma conta que não edita | O quadro sai do canvas | n |
| **Pode ver** e **Pode editar** em cada acesso | Sem o seletor | n |
| Nenhum quadro de **Configurações** na conta da pessoa | Só a coluna dela | y - AD-102. Falta o quadro |

## Sources

- [Dar acesso](../../../design/finny-canvas/project/Finny-1f-Dar-Acesso.dc.html), [Ainda não entrou](../../../design/finny-canvas/project/Finny-1j-Ainda-Nao-Entrou.dc.html), [Acessos não carregaram](../../../design/finny-canvas/project/Finny-1d-Dados-Parciais.dc.html) e [Sem cartões](../../../design/finny-canvas/project/Finny-6f-Sem-Cartoes.dc.html) - binding, com as diferenças acima.
- Código para começar a leitura: [`AutenticacaoDoFinny.cs`](../../../api/src/Finny.Api/Auth/AutenticacaoDoFinny.cs) e [`FaturaAberta.cs`](../../../api/src/Finny.Application/FaturaAberta.cs), em `ConsultarFaturas.Projetar`.
