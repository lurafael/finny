# Login com Google · Design

**Spec**: [spec.md](spec.md)
**Status**: Approved for planning

## Architecture Overview

O ASP.NET Core é o cliente confidencial do Google. O middleware OpenID Connect recebe e valida o retorno no servidor. O Finny aplica a regra de ADM e usa autenticação por cookie com um ticket revogável no SQLite. React apresenta os quadros do canvas e consulta o servidor antes de montar a Geral.

```mermaid
sequenceDiagram
    participant R as React
    participant A as API do Finny
    participant G as Google
    participant B as SQLite
    R->>A: Abre tentativa da janela de login
    A-->>R: Identificador e prazo
    A->>G: Desafio OpenID Connect pela janela
    G->>A: Retorno OpenID Connect pela janela
    A->>A: Valida protocolo e confere sub da ADM
    R->>A: Consulta o resultado da tentativa
    A-->>R: Resultado sem credenciais
    R->>A: Conclui a tentativa autorizada
    A->>B: Guarda ticket de sessão
    A-->>R: Cookie de sessão
    R->>A: Confirma a sessão e abre a Geral
```

## Code Reuse Analysis

| Código existente | Uso nesta entrega |
| --- | --- |
| [Program.cs](../../../api/src/Finny.Api/Program.cs), [ConfiguracaoLocal.cs](../../../api/src/Finny.Api/ConfiguracaoLocal.cs) | Registrar autenticação, política e opções na API. Manter configuração de identidade isolada da configuração da Pluggy. |
| [FaturaController.cs](../../../api/src/Finny.Api/FaturaController.cs) | Obter a conta autorizada antes de chamar os casos de uso existentes. Vincular a identidade Google ao `ContaId` interno já configurado para preservar o acesso aos dados importados. |
| [BancoFinny.cs](../../../api/src/Finny.Infrastructure/BancoFinny.cs) | Reusar o SQLite e a sequência de migrações. A infraestrutura guarda as linhas da sessão. A API adapta o armazenamento ao contrato de autenticação do ASP.NET. |
| [main.tsx](../../../web/src/app/main.tsx), [Geral.tsx](../../../web/src/features/geral/Geral.tsx), [fatura.ts](../../../web/src/shared/api/fatura.ts) | Colocar a verificação de sessão acima da montagem da Geral. Reusar a fatura e centralizar a resposta a uma sessão inválida no cliente HTTP privado. |
| [Folha de estilo](../../../design/quadros/design-system.cjs), [finny.js](../../../design/finny-canvas/project/finny.js), [finny.css](../../../design/finny-canvas/project/finny.css) | Implementar os componentes a partir de `blocoEntrada`, `botaoGoogle`, `AVISOS_LOGIN` e `pilhaDeCartoes`. Usar os cartões ilustrativos do canvas como conteúdo estático. |

## Components

| Componente | Responsabilidade |
| --- | --- |
| `Finny.Api/Auth/` | Configurar OpenID Connect, cookie, antiforgery e política ADM. Traduzir os resultados das tentativas em estados públicos. Definir o contrato HTTP no OpenAPI. |
| `Finny.Infrastructure/` | Guardar, recuperar e remover tickets no SQLite. Aplicar a expiração antes de aceitar o ticket e remover linhas vencidas sem depender de chamadas externas. |
| `web/src/features/login/` | Renderizar entrada, aviso, botão e ilustração. Coordenar a janela e a tentativa. Renderizar o estado confirmado pela API. |
| `web/src/app/` e `web/src/shared/api/` | Montar a área privada após validação, disponibilizar **Sair**, propagar perda de sessão e cancelar requisições privadas ao trocar de contexto. |

### Contrato HTTP

| Rota | Contrato |
| --- | --- |
| `GET /api/auth/sessao` | Estado de sessão e token antiforgery da origem, sem dados financeiros. Uma sessão válida pode devolver o instante de expiração para revalidação da interface. |
| `POST /api/auth/tentativas` | Abre a tentativa e devolve o identificador, a URL local para a janela e o prazo. Vincula a tentativa ao navegador por um cookie de correlação HttpOnly do Finny. |
| `GET /api/auth/tentativas/{id}/google` | A janela inicia o desafio OpenID Connect de uma tentativa aberta e vinculada a ela. |
| `GET /signin-oidc` | O middleware processa o retorno do Google. A janela recebe uma página local de conclusão sem tokens nem dados da conta. |
| `GET /api/auth/tentativas/{id}` | A aba principal consulta o resultado. O mesmo vínculo de navegador protege a consulta. |
| `POST /api/auth/tentativas/{id}/concluir` | Consome a confirmação da ADM uma única vez e emite a sessão do Finny. |
| `POST /api/auth/tentativas/{id}/cancelar` | Encerra a tentativa vinculada. Repetir o cancelamento não altera o resultado. |
| `POST /api/auth/sair` | Remove o ticket ativo e o cookie, inclusive se a sessão já tiver terminado. |
| Rotas privadas da API | A política ADM autoriza por padrão. As rotas públicas de autenticação e o documento OpenAPI são explícitos. A API usa o esquema de cookie para responder à chamada privada e reserva o desafio Google para o início da tentativa. |

Usar `Cache-Control: no-store` para estados de autenticação e respostas privadas. As escritas exigem a proteção antiforgery do ASP.NET e a origem esperada. Após login ou saída, buscar novamente o token antiforgery correspondente à identidade atual.

### Tentativa e retorno do Google

O cliente usa fluxo por código e PKCE, `openid`, seleção de conta e resposta por query. O handler do ASP.NET valida correlação, nonce e token conforme o provedor. Configurar o mapeamento para acessar `sub` diretamente. Comparar esse valor com a configuração da ADM. Manter o retorno e os segredos no servidor.

A tentativa tem identificador opaco, vínculo com o navegador, prazo absoluto e estado. As transições são atômicas. O início só permite um desafio por tentativa. A validação do Google prepara a conclusão sem criar a sessão. A única transição que autoriza a emissão do ticket consome a tentativa. Cancelamentos e timeouts tornam essa transição indisponível. Um erro de callback sem correlação válida não altera a tentativa de outra aba. As tentativas ficam em memória no processo local e são removidas após o prazo.

A aba abre a janela diretamente no clique e navega para a URL local após criar a tentativa. Consulta o servidor para determinar o resultado. Quando a janela fecha, consulta o estado antes de distinguir um fechamento antecipado de um retorno processado. O botão **Cancelar** encerra a tentativa ainda apta a concluir. A navegação local de retorno pode sinalizar o fechamento da janela, mas essa sinalização não autentica a aba. A expiração no servidor continua valendo se a aba deixar de responder.

### Sessão e contexto da interface

Usar cinco minutos para a tentativa e oito horas para a sessão como valores iniciais configuráveis. Medir os dois prazos pelo relógio do servidor.

A tabela de sessão contém a chave do ticket, o ticket serializado com a identidade mínima do Finny e o instante de expiração indexado. O esquema de cookie usa `ITicketStore`, prazo absoluto sem renovação deslizante, `HttpOnly`, `Secure`, `SameSite=Lax` e escopo do host. Retirar a sessão elimina o ticket compartilhado pelas chamadas que usam o mesmo cookie. O servidor verifica a identidade autorizada e o prazo em cada requisição privada. A configuração da ADM ausente mantém as rotas privadas fechadas.

As chaves do ASP.NET Data Protection usam diretório configurável fora dos arquivos versionados, com nome de aplicação estável. A verificação local usa HTTPS em loopback e o redirect URI exato do cliente Web no Google. Uma futura instalação em uma instância mantém SQLite e chaves em volume persistente, com acesso exclusivo ao processo e proteção das chaves em repouso. A configuração de domínio e proxy pertence ao deploy.

A área privada monta somente após a confirmação de sessão da API. A consulta inicial, atualização automática e atualização manual da fatura usam cancelamento e são descartadas se pertencerem a um contexto encerrado. Ao receber uma resposta de perda de sessão do contexto atual, desmontar a área privada e limpar seus dados. Revalidar ao voltar para uma aba e ao atingir o prazo informado pelo servidor. Usar `BroadcastChannel` como aviso de saída ou troca entre abas, com confirmação na API e sem transmitir informações privadas. Nas restaurações pelo histórico, revalidar antes de voltar a exibir dados.

**Sair** mantém a área bloqueada enquanto o servidor encerra a sessão. Em falha de transporte, consultar o estado efetivo e permitir repetir a operação se a sessão continuar ativa. A interface só confirma a saída depois de receber do servidor o estado correspondente.

## Must never

| # | Mechanism |
| --- | --- |
| N1 | Política ADM no ASP.NET antes dos casos de uso e verificação no React antes de montar qualquer página privada. |
| N2 | Validação OpenID Connect pelo middleware, vínculo da tentativa ao navegador e consumo atômico com confirmação explícita da aba. |
| N3 | Ticket revogável por chave, expiração absoluta, remoção no servidor e verificação em cada chamada. |
| N4 | Comparação exata com o `sub` pré-configurado e associação ao `ContaId` que o servidor já usa. |
| N5 | Desmontagem do contexto privado, cancelamento de chamadas e guarda que ignora respostas e erros de contextos anteriores. |

## Risks & Concerns

| Observação | Mitigação |
| --- | --- |
| [A API usa uma conta local fixa](../../../api/src/Finny.Api/FaturaController.cs). | Proteger leitura e alteração pela política antes de resolver a conta. Provar que chamadas recusadas não iniciam importação. |
| [A atualização manual da Geral não usa o controlador da consulta inicial](../../../web/src/features/geral/Geral.tsx). | Aplicar o cancelamento e a guarda de contexto a todas as chamadas financeiras. |
| A comunicação entre janelas varia conforme as políticas do navegador. | Consultar o servidor para o resultado. Verificar no Chrome com Google real o retorno e o fechamento antecipado. Se o navegador interromper o vínculo e impedir AUTH-07, registrar a falha antes de aprovar a entrega. |
| SQLite e chaves voláteis derrubariam sessões em reinícios. | Provar persistência entre dois hosts de teste sucessivos com o mesmo banco e diretório de chaves. Registrar a dependência do volume na operação. |

## Tech Decisions

- Middleware OpenID Connect do ASP.NET para o provedor e cookie do Finny com ticket em SQLite. [Configuração OIDC do ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0) · [Google OpenID Connect](https://developers.google.com/identity/openid-connect/openid-connect) · [Armazenamento de tickets no ASP.NET Core](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.authentication.cookies.cookieauthenticationoptions.sessionstore?view=aspnetcore-10.0)
- Sessões sobrevivem ao reinício de uma instância conforme AD-005. [Provedores de chaves do ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/key-storage-providers?view=aspnetcore-10.0)
- O teste em navegador usa respostas controladas para os estados. O teste HTTP exercita o middleware e a política usando um provedor OIDC local de teste, relógio controlado e SQLite temporário. Os segredos do operador entram somente na verificação manual com o Google.
