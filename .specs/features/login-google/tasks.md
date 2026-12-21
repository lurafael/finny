# Login com Google · Tasks

**Approved**: 2026-12-21 - user: "Aprovo o plano de execução de Login com Google"

**Slice gate**: `dotnet test api/tests/Finny.Tests --filter FullyQualifiedName~LoginGoogle --logger "console;verbosity=normal" && node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list login-google.spec.ts`

**Run backend**: `dotnet test api/tests/Finny.Tests --filter FullyQualifiedName~LoginGoogle --logger "console;verbosity=normal"`

**Run navegador**: `node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list login-google.spec.ts`

**Build**: `dotnet build api/Finny.slnx`; `npm --prefix web run build`; `dotnet test api/Finny.slnx`; `node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list`

Use Git Bash para os comandos do plano no Windows. Os testes HTTP de autenticação ficam em `LoginGoogleApiTests` e os de navegador em `web/tests/login-google.spec.ts`. Nomeie os testes com o ID do requisito.

## Slices

- [x] **S1** Entrar como ADM e abrir a Geral protegida — AUTH-01, AUTH-03, AUTH-09, AUTH-10
  Where: middleware OIDC e de sessão, adaptação do SQLite, contrato OpenAPI, entrada React e proteção da Geral. Referência em `.specs/features/login-google/captures/Finny-6-Entrar.png`. Provar login com retorno OIDC válido de teste e consulta autenticada. Provar leitura e atualização recusadas por HTTP sem sessão, com verificação de que a origem simulada ficou sem chamadas. Provar que a visita direta sem sessão não faz requisições de fatura.
  Gate also runs: `dotnet test api/tests/Finny.Tests --logger "console;verbosity=normal" && node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list geral.spec.ts`. Adaptar a autenticação das suítes da Spec 01 em suas fixtures e preservar as asserções atuais.
- [x] **S2** Recusar outra identidade e retornos inválidos — AUTH-02, AUTH-04, AUTH-05
  Where: decisão de ADM, callback e aviso de recusa no componente da entrada. Provar que e-mail igual com `sub` diferente não dá acesso, e que a ADM continua reconhecida pelo mesmo `sub` com outro e-mail. Provar nova tentativa pela entrada e rejeição de retorno inválido, não correlacionado, repetido ou concorrente.
- [x] **S3** Cancelar uma tentativa e recuperar falhas — AUTH-06, AUTH-07, AUTH-08
  Where: coordenação da janela e transições de tentativa. Referências em `.specs/features/login-google/captures/Finny-6b-Aguardando.png`, `.specs/features/login-google/captures/Finny-6c-Cancelado.png` e `.specs/features/login-google/captures/Finny-6d-Falha.png`. Provar espera com botão de entrada indisponível, cancelamento explícito, fechamento antes do retorno, erro do Google e timeout. Entregar retorno tardio e verificar que a sessão continua ausente.
- [x] **S4** Sair, expirar e limpar o contexto privado — AUTH-11, AUTH-12, AUTH-13, AUTH-14
  Where: cabeçalho, ticket de sessão, ciclo do cliente HTTP e documentação de operação. Referência em `.specs/features/login-google/captures/Finny-6e-Sessao-Terminou.png`. Provar revogação da sessão ativa para outra aba, expiração com relógio controlado e preservação da sessão válida ao reabrir o aplicativo no mesmo banco com as mesmas chaves. Cobrir respostas financeiras pendentes após saída, expiração e troca, e confirmar nova entrada após sair. Registrar a entrega em `docs/entregas.md` com o início do fluxo, a regra principal e a configuração local do Google sem valores reais.

## Checks

**C1** - Composição da entrada (AUTH-01)
Proof: browser - salvar `.specs/features/login-google/captures/Finny-6-Entrar.running.png` a 1280 × 900.

**C2** - Composição da espera (AUTH-06)
Proof: browser - salvar `.specs/features/login-google/captures/Finny-6b-Aguardando.running.png` a 1280 × 900.

**C3** - Composição do cancelamento (AUTH-07)
Proof: browser - salvar `.specs/features/login-google/captures/Finny-6c-Cancelado.running.png` a 1280 × 900.

**C4** - Composição da falha (AUTH-08)
Proof: browser - salvar `.specs/features/login-google/captures/Finny-6d-Falha.running.png` a 1280 × 900.

**C5** - Composição da sessão encerrada (AUTH-14)
Proof: browser - salvar `.specs/features/login-google/captures/Finny-6e-Sessao-Terminou.running.png` a 1280 × 900.

**C6** - Jornada com o Google e o Finny em localhost (AUTH-03, AUTH-04, AUTH-07, AUTH-11)
Proof: walk - em Chrome, abrir o Finny pelo endereço HTTPS registrado no Google. Entrar com a ADM, abrir a Geral, sair e entrar novamente. Abrir a tentativa e fechar a janela antes de concluir. Usar uma segunda conta Google sem autorização para verificar o aviso. Pedir intervenção do operador se o Google exigir interação pessoal. Registrar resultados sem capturar dados financeiros ou credenciais.

## Handoff

Base da feature em `f96c046`, na branch `spec-02/login-google`. S1 a S4 implementadas, uma por commit.

**Estados para as telas** — Gerar a web, compilar a API e iniciar `Finny.Api` com banco e chaves temporários, `Finny__PrazoDaTentativa=00:00:10` e valores fictícios em `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` e `GOOGLE_ADM_SUB`. Abrir `https://localhost:<porta>/` para a entrada. Clicar em **Entrar com o Google** para a espera, com a rota `/api/auth/tentativas/*/google` respondida por uma página local, porque o cliente fictício leva a uma página de erro do Google. **Cancelar** mostra o cancelamento. Esperar 10 s mostra a falha. Gravar um cookie `finny.sessao` qualquer e recarregar mostra a sessão encerrada.

**Dispatched:** Verificador e telas sobre `19e2604`. Ambos `returned`. Dois achados corrigidos em um commit.

**Walked:** 2026-12-21, pelo operador, em `https://localhost:5183` com o Google real. Roteiro: entrar com a ADM e abrir a Geral, sair, entrar de novo, fechar a janela do Google antes do fim e ver **Você não entrou**, tentar com outra conta e ver a recusa. Resultado informado pelo operador: "deu tudo certo, pode registrar e fechar a entrega". Os demais estados seguem o roteiro das telas acima.
