# Spec 09 · Compartilhar para leitura

[Índice do Finny](../../../README.md) · [Estado do projeto](../../STATE.md#handoff) · [Roteiro](../../../docs/entregas.md#sequência-de-specs)

**Status:** proposto em 2026-12-26. Aguarda a aprovação do usuário e as respostas às [perguntas abertas](#open-questions). Nenhum código foi escrito.

## Problem

Só a conta ADM entra no Finny. Para a Gabi conferir os cartões dela, o usuário precisa mostrar a tela ou mandar o resumo.

Com esta entrega, a ADM libera um e-mail do Google para um responsável. A pessoa entra e vê só a aba desse responsável. O que ela não alcança não chega ao navegador dela. Editar é da Spec 10.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Enviar a uma conta convidada dados fora do alcance dela | O servidor decide o recorte pela sessão e monta a resposta só com o permitido. Esconder na tela não basta | 9 a 14 |
| Uma rota nova ou antiga abrir para a convidada por esquecimento | A política padrão exige a ADM. Só as rotas liberadas de propósito aceitam a convidada | 15 |
| Uma conta convidada alterar qualquer dado | Toda escrita, menos sair, responde 403 | 15 |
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
6. `FaturaDaConvidada` (new, `Finny.Application`) retira da resposta o que é de outros.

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
2. WHEN a ADM digita um e-mail em **Quem acessa estes cartões**, na coluna de uma pessoa, e confirma THEN o Finny SHALL liberar a leitura desse responsável e mostrar **Ainda não entrou** até a primeira entrada.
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
11. **Outros cartões e Pix** SHALL mostrar só a parte da pessoa, como na aba vista pela ADM.
12. A pessoa SHALL ver os limites definidos para ela e quanto resta, sem alterar.
13. A pessoa SHALL trocar de mês pelas setas, nos mesmos meses da ADM. IF ela não tem cartão no mês THEN a tela SHALL dizer isso, sem mostrar a **Geral**.
14. IF ela pede a **Geral**, a aba ou o cartão de outra pessoa pelo endereço ou pela API THEN o servidor SHALL responder 404. A resposta da aba dela SHALL NOT trazer nomes de quem não aparece nas compras visíveis, cartões, totais, limites nem avisos de leitura de outras pessoas.
15. A pessoa SHALL NOT ver menus de edição, caixas de seleção, **Novo**, atualização dos dados nem **Configurações**. Toda escrita, menos sair, SHALL responder 403 pela API.
16. WHEN a ADM move um cartão para outro responsável THEN o acesso a ele SHALL acompanhar o novo vínculo na consulta seguinte, também nos meses anteriores.
17. Na conta da pessoa, **Você** SHALL aparecer com o nome da ADM, e a pessoa, como **Gabi (você)**.

### S3 · Publicar

18. O Finny SHALL abrir pela internet em HTTPS, com a sessão, o banco e as credenciais protegidos. Os critérios desta fatia serão escritos depois da escolha da hospedagem, antes de qualquer deploy.

Já se sabe que a publicação mexe em três pontos: `Program.cs` só atende localhost, as chaves da sessão usam a proteção do Windows (DPAPI), e o endereço de retorno do Google precisa ser cadastrado.

## Surface

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `GET /api/acessos` | - | Acessos por responsável | 200, 401, 403 | ADM |
| `POST /api/acessos` | responsável, e-mail | Acesso criado | 200, 400, 401, 403, 404, 409 | ADM |
| `POST /api/acessos/{id}/remover` | versão | - | 204, 401, 403, 404, 409 | ADM |
| `GET /api/auth/sessao` | - | Ganha o papel, o nome e o e-mail da própria conta | 200 | todos |
| `GET /api/faturas/aberta` | como hoje | Recortada para a convidada | 200, 400, 401, 404 | ADM e convidada |

As demais rotas continuam só da ADM.

## Slices

1. **Canvas.** Atualizar os quadros com a aprovação do usuário, antes da tela.
2. **S1.** Critérios 1 a 8. Teste com uma segunda conta Google neste computador.
3. **S2.** Critérios 9 a 17. Teste com a mesma conta e a fatura real.
4. **S3.** Critério 18, depois de escolher a hospedagem.

## Verification

- **Servidor.** A regra principal é o alcance. Um teste percorre todas as rotas registradas com a sessão da convidada e falha se uma rota fora da lista responder. Outro procura, na resposta inteira, nomes, finais e valores fictícios de outras pessoas. Cobrir também a remoção com sessão aberta, o segundo `sub` com o mesmo e-mail e a mudança de vínculo.
- **Interface.** Playwright para liberar, remover, entrar sem acesso e consultar a aba, com uma passada em 375 px.
- **Fatura real.** O usuário compara a aba da pessoa na conta dela e na ADM.

## Out of scope

| Excluded | Why |
| --- | --- |
| Editar lançamentos, inclusive passar uma compra para outra pessoa | Spec 10. O usuário já definiu a regra: ela altera só o que pertence a ela e aparece para ela, e pode atribuir a outra pessoa |
| **Configurações** para a convidada | Spec 10, só com a coluna dela |
| Enviar o convite por e-mail | A ADM avisa a pessoa. O Finny não envia mensagens |
| Outra conta com acesso total | Só a ADM vê tudo |

## Assumptions

| Assumption | Chosen default | Confirmed? |
| --- | --- | --- |
| Compras de outros nos cartões da pessoa | Aparecem inteiras | y - AD-098 |
| Meses | Todos | y - AD-099 |
| Publicação | Última fatia | y - AD-100 |
| Alcance | Só a aba da pessoa, sem **Geral** | y - AD-097 |
| Limites para a pessoa | Aparecem só para consulta. A resposta falou do alcance em geral, não dos limites | n |
| **Configurações** da pessoa | Fica na Spec 10, junto com a edição | n |
| **Pode ver** e **Pode editar** do canvas | Não aparecem na Spec 09, porque todo acesso é de leitura | n |

## Open questions

1. No que a pessoa tem em cartões de outros, ela vê também o valor inteiro da compra, **Compra de R$ 100**, ou só os R$ 40 dela? O [produto](../../../docs/produto.md#configurações-e-compartilhamento) fala só na parte. A aba da ADM mostra os dois (AD-076). **Recomendação:** mostrar os dois, para ela conferir a divisão.
2. Que nome a ADM tem para as outras contas? **Recomendação:** **Lucas**, que já apareceu no lugar de **Você** nas abas de outras pessoas.

## Answers

- Alcance: "O ADM tem acesso a tudo, mas a gabi tem acesso a aba gabi, nem tem outras abas nem nada, só altera os dados ali q pertencem a ela no que aparece a ela, ela pode influenciar jogando pra outra pessoa tbm n tem problema, mas a visualização é limitada ao que o email dela consegue alcançar" - criteria 9, 14, 15 / AD-097.
- "A pessoa tem acesso dela tanto na tela quanto na config entende? Ou é outra etapa isso?" - a tela é desta spec, e a edição e **Configurações** são propostas para a Spec 10.
- "A fatura inteira" - criterion 10 / AD-098.
- "Todos, como você" - criterion 13 / AD-099.
- "Acesso antes, deploy depois" - criterion 18 / AD-100.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| [Somente leitura](../../../design/finny-canvas/project/Finny-5-Somente-Leitura.dc.html) com **Geral** e a aba da pessoa | Só a aba da pessoa | y - AD-097. O quadro precisa mudar |
| **Pode ver** e **Pode editar** em cada acesso | Só leitura, sem o seletor | n |

[Edição por cartão](../../../design/finny-canvas/project/Finny-5b-Edicao-Por-Cartao.dc.html) mostra **Geral** e a aba do Bruno para a Gabi. Também contraria a AD-097 e será revisto na Spec 10.

## Sources

- [Dar acesso](../../../design/finny-canvas/project/Finny-1f-Dar-Acesso.dc.html), [Ainda não entrou](../../../design/finny-canvas/project/Finny-1j-Ainda-Nao-Entrou.dc.html), [Acessos não carregaram](../../../design/finny-canvas/project/Finny-1d-Dados-Parciais.dc.html) e [Sem cartões](../../../design/finny-canvas/project/Finny-6f-Sem-Cartoes.dc.html) - binding, com as diferenças acima.
- Código para começar a leitura: [`AutenticacaoDoFinny.cs`](../../../api/src/Finny.Api/Auth/AutenticacaoDoFinny.cs) e [`FaturaAberta.cs`](../../../api/src/Finny.Application/FaturaAberta.cs), em `ConsultarFaturas.Projetar`.
