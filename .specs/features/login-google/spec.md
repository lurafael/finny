# Login com Google

**Approved**: 2026-12-21 - user: "Aprovo a spec de Login com Google"

## Problem Statement

O Finny precisa reconhecer a conta administradora antes de abrir faturas e Configurações. O Google confirma a identidade da pessoa. O servidor do Finny decide se essa identidade pode abrir uma sessão e acessar os dados da aplicação.

## Goals

- [ ] A conta ADM entra com **Entrar com o Google**, abre a Geral, encerra a sessão e pode entrar novamente.
- [ ] O servidor protege cada leitura e alteração privada. Pessoa sem sessão válida ou sem autorização recebe apenas o estado de acesso correspondente, sem dados financeiros.

## Out of Scope

| Feature | Reason |
| --- | --- |
| Senha, magic link, outros provedores e cadastro público | Google é a única forma de entrada. |
| Convites, liberação e revogação de acesso de outras pessoas | Entram na entrega de compartilhamento. Só a conta ADM concede acesso, com leitura ou edição por responsável. |
| Estado **Nenhum cartão liberado para você** | Pertence à entrega compartilhada, para quem já tem acesso ao Finny e ainda está sem cartões no recorte autorizado. |
| Redesenho da interface e edição do canvas | Os quadros vigentes guiam os componentes. A spec registra estados, ações e as duas decisões que complementam os quadros. |

## Must never

| # | Must never | Criterion |
| --- | --- | --- |
| N1 | Uma conta Google sem autorização entrar no Finny ou receber dados privados. | AUTH-04, AUTH-09, AUTH-10 |
| N2 | Uma resposta inválida ou de uma tentativa cancelada abrir uma sessão. | AUTH-05, AUTH-07 |
| N3 | Uma sessão encerrada ou expirada continuar a autorizar chamadas privadas. | AUTH-11, AUTH-12 |
| N4 | Uma conta ser promovida a ADM pelo primeiro login ou por enviar um nome ou e-mail igual ao do administrador. | AUTH-02 |
| N5 | Dados da sessão anterior voltarem à tela ao sair, expirar ou trocar de conta. | AUTH-13 |

## External behavior

| Behavior relied on | Verified by | Evidence |
| --- | --- | --- |
| O Google retorna uma resposta de autenticação ao endereço configurado. O servidor valida o token de identidade e correlaciona a resposta com a tentativa iniciada. | doc | [Google OpenID Connect](https://developers.google.com/identity/openid-connect/openid-connect) |
| O identificador `sub` é estável mesmo quando o e-mail da conta muda. | doc | [Google OpenID Connect, campos do token](https://developers.google.com/identity/openid-connect/openid-connect#an-id-tokens-payload) |
| Uma resposta de erro ou a ausência de resposta não fornece identidade autenticada. | doc | [Google OpenID Connect, autenticação no servidor](https://developers.google.com/identity/openid-connect/openid-connect#server-flow) |

## Assumptions & Open Questions

**Open questions:** none. O fluxo de entrada bem-sucedida termina na Geral como no protótipo. Os prazos da tentativa e da sessão são parâmetros do servidor e podem ser controlados nos testes.

## Requirement Coverage

| Dimensão | Cobertura |
| --- | --- |
| Validação de entradas e limites | AUTH-02, AUTH-05, AUTH-08, AUTH-12 |
| Falhas e dependência externa | AUTH-04, AUTH-05, AUTH-07, AUTH-08 |
| Repetição e concorrência | AUTH-05, AUTH-07, AUTH-11, AUTH-13 cobrem retorno repetido, cancelamento e respostas pendentes. |
| Autorização | AUTH-02, AUTH-04, AUTH-09, AUTH-10. Uma política de cotas para múltiplos usuários fica para a entrega de acesso compartilhado. |
| Ciclo de vida e transições | AUTH-03, AUTH-06, AUTH-07, AUTH-08, AUTH-11, AUTH-12, AUTH-13, AUTH-14 |
| Observabilidade | O tratamento HTTP e o diagnóstico técnico seguem a arquitetura vigente. A entrega local não acrescenta requisitos de telemetria. |

## Answers

- Q1 Método de entrada. “Ah o entrar com google é show de bola, adiciona só essa opção.” — AUTH-01, Out of Scope.
- Q2 Limite de acesso. “Ninguem pode ter acesso a nem visualizar se eu não permitir na conta ADM, ok?” — AUTH-02, AUTH-04, AUTH-09, AUTH-10.
- Q3 Unidade de compartilhamento. “Não, pode manter por responsável mesmo. Pra mim fica mais viável, é só eu configurar direitinho.” — Out of Scope.
- Q4 Recorte e referência. “Gostei da separação. Pode escrever a spec utilizando a [$tlc-spec-driven](C:\Users\luluri\&gabizola\.codex\skills\tlc-spec-driven\SKILL.md). Só não especifica detalhe de layout pq pode ser q mude, mas fala pra se guiar pelo canva.” — Out of Scope, Sources.
- Q5 Como mostrar acesso indisponível na entrada? "Mostrar “Esta conta Google não tem acesso ao Finny” e manter “Entrar com o Google” disponível" — AUTH-04.
- Q6 Onde fica Sair e para onde leva? "Botão “Sair” no cabeçalho da Geral, com retorno à entrada" — AUTH-11.

## User Stories

### P1 · Entrar com a conta administradora

Como administrador, quero entrar com minha conta Google e abrir a Geral pela sessão do Finny.

1. **AUTH-01** WHILE a pessoa está sem sessão Finny válida, a entrada SHALL oferecer **Entrar com o Google** como única opção de autenticação, conforme [o quadro de entrada](captures/Finny-6-Entrar.png).
2. **AUTH-02** The Finny SHALL reconhecer como ADM exclusivamente a identidade Google (`sub`) configurada pelo operador antes do primeiro login.
3. **AUTH-03** WHEN o servidor valida a resposta Google da conta ADM para uma tentativa em aberto, THEN o Finny SHALL criar uma sessão própria e abrir a Geral.
4. **AUTH-04** IF o Google confirma uma identidade diferente da conta ADM configurada, THEN o Finny SHALL mostrar **Esta conta Google não tem acesso ao Finny** na entrada e manter **Entrar com o Google** disponível para tentar com outra conta. O servidor rejeita a tentativa sem criar sessão Finny nem devolver dados privados.
5. **AUTH-05** IF o retorno do Google é inválido, não corresponde à tentativa em aberto ou já foi usado, THEN o servidor SHALL rejeitar o retorno sem criar sessão.

**Independent Test** — Com a conta ADM configurada, simular o retorno do Google para ela e para outra conta. Conferir que só a ADM recebe uma sessão e abre a Geral.

### P1 · Recuperar uma tentativa interrompida

Como pessoa que tenta entrar, quero poder cancelar ou repetir a tentativa se o Google não responder.

1. **AUTH-06** WHILE a tentativa aguarda o Google, a interface SHALL apresentar o estado de espera e manter a opção de cancelar, com o botão de entrada indisponível durante a tentativa, conforme [o quadro de espera](captures/Finny-6b-Aguardando.png).
2. **AUTH-07** WHEN a pessoa cancela ou fecha a janela do Google antes de concluir, THEN o Finny SHALL voltar à entrada com [o estado de cancelamento](captures/Finny-6c-Cancelado.png) e rejeitar um eventual retorno daquela tentativa.
3. **AUTH-08** IF o Google retorna erro ou a tentativa ultrapassa o prazo configurado, THEN o Finny SHALL apresentar [o estado de falha](captures/Finny-6d-Falha.png) e permitir uma nova tentativa.

**Independent Test** — Iniciar uma tentativa, cancelar e simular um retorno tardio. Em seguida, simular falha do Google e iniciar outra tentativa pela entrada.

### P1 · Proteger os dados e encerrar a sessão

Como administrador, quero que o Finny bloqueie qualquer leitura ou alteração privada fora da minha sessão autorizada.

1. **AUTH-09** IF uma chamada chega a uma rota privada da API sem sessão Finny válida, THEN o servidor SHALL responder `401` sem devolver faturas, cartões, lançamentos, totais ou configurações e sem executar alterações protegidas.
2. **AUTH-10** IF a pessoa abre diretamente uma página privada sem sessão Finny válida, THEN a interface SHALL apresentar a entrada sem solicitar ou exibir os dados daquela página.
3. **AUTH-11** WHEN a pessoa aciona **Sair** no cabeçalho da Geral, THEN o Finny SHALL invalidar a sessão no servidor para chamadas posteriores, inclusive em outra aba que a usava, e retornar à entrada.
4. **AUTH-12** IF o prazo da sessão expira, THEN o servidor SHALL recusar a sessão nas chamadas privadas seguintes.
5. **AUTH-13** WHEN a interface deixa o contexto autenticado por saída, expiração ou troca de conta, THEN o frontend SHALL limpar os dados privados em memória e descartar respostas pendentes do contexto anterior.
6. **AUTH-14** WHEN a interface recebe do servidor o estado de sessão expirada, THEN o frontend SHALL apresentar a entrada com [o aviso de sessão encerrada](captures/Finny-6e-Sessao-Terminou.png).

**Independent Test** — Abrir a Geral com a conta ADM, sair e tentar consultar uma rota privada com a sessão anterior. Repetir com uma sessão expirada e conferir que a tela e as respostas deixam de exibir dados privados.

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| A entrada tem avisos de cancelamento, falha e expiração. A página Login não tem um quadro para uma conta Google recusada. | A entrada exibe o aviso e mantém a ação definidos em AUTH-04. | y - AD-003 |
| A anotação da página Login deixa a posição de Sair em aberto. | A Geral oferece Sair no cabeçalho, com a ação definida em AUTH-11. | y - AD-004 |

## Sources

- ![Entrada](captures/Finny-6-Entrar.png) - binding - Entrada sem sessão.
- ![Espera](captures/Finny-6b-Aguardando.png) - binding - Tentativa em andamento.
- ![Cancelamento](captures/Finny-6c-Cancelado.png) - binding - Tentativa cancelada.
- ![Falha](captures/Finny-6d-Falha.png) - binding - Google não respondeu.
- ![Sessão terminou](captures/Finny-6e-Sessao-Terminou.png) - binding - Sessão expirada.

- [Login no canvas vigente](../../../design/README.md#páginas) — referência de interface para entrada, espera, cancelamento, falha e fim de sessão. O frontend usa esses estados e exibe o resultado da decisão do servidor. Consulte o canvas vigente durante a implementação.
- [Comportamento do protótipo](../../../design/finny-canvas/project/finny.js#L616) — referência para os gestos de entrada, cancelamento e troca de conta. O retorno do Google no protótipo é simulado.
- [Arquitetura](../../../docs/arquitetura.md#contrato-entre-servidor-e-interface) — o servidor autentica e autoriza. O frontend consome a API e controla o estado da interação e da exibição.
