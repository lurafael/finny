# login-google proofs

**HEAD**: 61011de
**Tree**: clean
**Shell**: C:/Program Files/Git\bin\bash.exe -o pipefail
**Result**: 23 pass, 1 fail

| Check | Proof | Result |
| --- | --- | --- |
| C1 | `browser - salvar .specs/features/login-google/captures/Finny-6-Entrar.running.png a 1280 × 900.` | pass |
| C2 | `browser - salvar .specs/features/login-google/captures/Finny-6b-Aguardando.running.png a 1280 × 900.` | pass |
| C3 | `browser - salvar .specs/features/login-google/captures/Finny-6c-Cancelado.running.png a 1280 × 900.` | pass |
| C4 | `browser - salvar .specs/features/login-google/captures/Finny-6d-Falha.running.png a 1280 × 900.` | pass |
| C5 | `browser - salvar .specs/features/login-google/captures/Finny-6e-Sessao-Terminou.running.png a 1280 × 900.` | pass |
| C6 | `walk - em Chrome, abrir o Finny pelo endereço HTTPS registrado no Google. Entrar com a ADM, abrir a Geral, sai` | **no Walked line** |
| AUTH-01 | `run navegador` | pass |
| AUTH-02 | `run backend` | pass |
| AUTH-03 | `run backend` | pass |
| AUTH-04 | `run backend` | pass |
| AUTH-05 | `run backend` | pass |
| AUTH-06 | `run navegador` | pass |
| AUTH-07 | `run backend` | pass |
| AUTH-08 | `run backend` | pass |
| AUTH-09 | `run backend` | pass |
| AUTH-10 | `run navegador` | pass |
| AUTH-11 | `run backend` | pass |
| AUTH-12 | `run backend` | pass |
| AUTH-13 | `run navegador` | pass |
| AUTH-14 | `run navegador` | pass |
| Build | `dotnet build api/Finny.slnx` | pass |
| Build | `npm --prefix web run build` | pass |
| Build | `dotnet test api/Finny.slnx` | pass |
| Build | `node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list` | pass |

## Output

`Run backend` - exit 0

```
[xUnit.net 00:00:07.13]   Finished:    Finny.Tests
  Aprovado AUTH-08 o erro do Google encerra a tentativa e permite outra [78 ms]
  Aprovado AUTH-07 o retorno de uma tentativa cancelada não cria sessão(retornoAntes: True) [74 ms]
  Aprovado AUTH-07 o retorno de uma tentativa cancelada não cria sessão(retornoAntes: False) [76 ms]
  Aprovado AUTH-04 outra identidade não recebe sessão, mesmo com o e-mail da ADM(sub: "SUB-DA-ADM") [89 ms]
  Aprovado AUTH-04 outra identidade não recebe sessão, mesmo com o e-mail da ADM(sub: "outra-conta") [90 ms]
  Aprovado AUTH-12 a sessão válida continua após reiniciar com o mesmo banco e as mesmas chaves [122 ms]
  Aprovado AUTH-03 a conta ADM recebe uma sessão própria e consulta a fatura [198 ms]
  Aprovado AUTH-05 um retorno inválido do Google não cria sessão [69 ms]
  Aprovado AUTH-09 leitura e atualização sem sessão respondem 401 sem dados nem importação [65 ms]

Execução de Teste Bem-sucedida.
Total de testes: 19
     Aprovados: 19
Tempo total: 7,5619 Segundos
```

`Run navegador` - exit 0

```
  ok  5 web\tests\login-google.spec.ts:112:1 › AUTH-06 a espera mantém Cancelar e deixa o botão de entrada indisponível (391ms)
  ok  6 web\tests\login-google.spec.ts:121:1 › AUTH-07 Cancelar fecha a janela, avisa e ignora a autorização tardia (1.9s)
  ok  7 web\tests\login-google.spec.ts:136:1 › AUTH-07 fechar a janela antes do fim cancela a tentativa no servidor (1.2s)
  ok  8 web\tests\login-google.spec.ts:145:1 › AUTH-08 a falha do Google aparece na entrada e permite nova tentativa (2.1s)
  ok  9 web\tests\login-google.spec.ts:182:1 › AUTH-11 Sair volta à entrada nesta e na outra aba e permite entrar de novo (1.5s)
  ok 10 web\tests\login-google.spec.ts:200:1 › AUTH-11 Sair sem resposta do servidor não confirma a saída e pode ser repetido (415ms)
  ok 11 web\tests\login-google.spec.ts:211:1 › AUTH-13 a resposta pendente não volta à tela depois de Sair (822ms)
  ok 12 web\tests\login-google.spec.ts:223:1 › AUTH-13 a troca de sessão descarta os dados e as respostas da anterior (1.9s)
  ok 13 web\tests\login-google.spec.ts:242:1 › AUTH-13 a expiração limpa os dados e ignora a resposta pendente (4.9s)
  ok 14 web\tests\login-google.spec.ts:257:1 › AUTH-14 a chamada recusada por sessão expirada leva à entrada com o aviso (376ms)
  ok 15 web\tests\login-google.spec.ts:267:3 › AUTH-07 cancelar durante a conclusão (token) não deixa sessão aberta (1.9s)
  ok 16 web\tests\login-google.spec.ts:267:3 › AUTH-07 cancelar durante a conclusão (conclusao) não deixa sessão aberta (1.9s)
  ok 17 web\tests\login-google.spec.ts:287:1 › AUTH-13 voltar à aba enquanto Sair aguarda não mostra os dados (731ms)

  17 passed (26.9s)
```
