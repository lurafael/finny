# atribuir-compra proofs

**HEAD**: 4cbc013
**Tree**: clean
**Shell**: C:/Program Files/Git\bin\bash.exe -o pipefail
**Result**: 28 pass, 0 fail

| Check | Proof | Result |
| --- | --- | --- |
| C1 | `browser - .specs/features/atribuir-compra/captures/menu-1280.running.png e .specs/features/atribuir-compra/cap` | pass |
| C2 | `walk - usar React Profiler com uma fatura fictícia representativa, abrir e fechar o menu, digitar um nome e sa` | pass (Walked) |
| C3 | `walk - abrir a Geral com duas compras fictícias de R$ 100,00 e R$ 50,00. Cadastrar um responsável no menu da p` | pass (Walked) |
| ATR-01 | `run backend` | pass |
| ATR-02 | `run backend` | pass |
| ATR-03 | `run backend` | pass |
| ATR-04 | `run backend` | pass |
| ATR-05 | `run backend` | pass |
| ATR-06 | `run backend` | pass |
| ATR-07 | `run backend` | pass |
| ATR-08 | `run backend` | pass |
| ATR-09 | `run backend` | pass |
| ATR-10 | `run backend` | pass |
| ATR-11 | `run backend` | pass |
| ATR-12 | `run backend` | pass |
| ATR-13 | `run backend` | pass |
| ATR-14 | `run backend` | pass |
| ATR-15 | `run backend` | pass |
| ATR-16 | `run backend` | pass |
| ATR-17 | `run backend` | pass |
| ATR-18 | `run navegador` | pass |
| ATR-19 | `run backend` | pass |
| ATR-20 | `run backend` | pass |
| ATR-21 | `run backend` | pass |
| Build | `dotnet build api/Finny.slnx` | pass |
| Build | `npm --prefix web run build` | pass |
| Build | `dotnet test api/Finny.slnx` | pass |
| Build | `node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list` | pass |

## Output

`Run backend` - exit 0

```
info: Microsoft.AspNetCore.Routing.EndpointMiddleware[1]
      Executed endpoint 'Finny.Api.FaturaController.Atribuir (Finny.Api)'
info: Microsoft.Hosting.Lifetime[0]
      Application is shutting down...
[xUnit.net 00:00:10.53]   Finished:    Finny.Tests
  Aprovado ATR-01 transfere R$ 100,00 de Você para outra pessoa na linha e em Totais [76 ms]
  Aprovado ATR-19 distribui cada categoria por responsável e fecha com o total em todas as colunas [102 ms]
  Aprovado ATR-21 token antifalsificação ausente ou inválido responde 400 sem mudar dados [144 ms]
  Aprovado ATR-13 reutiliza o responsável quando a grafia só muda em maiúsculas, espaços ou composição [83 ms]
  Aprovado ATR-14 altera só a ocorrência escolhida entre recorrências e parcelas da mesma compra [86 ms]

Execução de Teste Bem-sucedida.
Total de testes: 40
     Aprovados: 40
Tempo total: 10,9517 Segundos
```

`Run navegador` - exit 0

```
  ok  5 web\tests\atribuir-compra.spec.ts:123:1 › ATR-12 o nome recusado mostra o motivo no campo e mantém o texto para corrigir (504ms)
  ok  6 web\tests\atribuir-compra.spec.ts:154:1 › ATR-06 o conflito recarrega a fatura e pede revisão antes de outra tentativa (585ms)
  ok  7 web\tests\atribuir-compra.spec.ts:177:1 › ATR-06 a compra que saiu da fatura em aberto mostra a fatura atual com aviso (447ms)
  ok  8 web\tests\atribuir-compra.spec.ts:189:1 › ATR-07 a falha depois da gravação mostra a atribuição confirmada pela consulta (447ms)
  ok  9 web\tests\atribuir-compra.spec.ts:200:1 › ATR-07 sem resposta no prazo, a escolha fica indeterminada até a consulta confirmar (600ms)
  ok 10 web\tests\atribuir-compra.spec.ts:225:1 › ATR-07 repetir envia a mesma escolha e reconhece a primeira gravação tardia (527ms)
  ok 11 web\tests\atribuir-compra.spec.ts:244:1 › ATR-07 a atualização do banco também resolve o resultado indeterminado (554ms)
  ok 12 web\tests\atribuir-compra.spec.ts:256:1 › ATR-07 a recusa do servidor aparece na linha e mantém a atribuição (856ms)
  ok 13 web\tests\atribuir-compra.spec.ts:265:1 › ATR-18 enquanto salva, mostra o andamento com o último estado e não reenvia (433ms)
  ok 14 web\tests\atribuir-compra.spec.ts:290:1 › ATR-18 cancelar o menu ou o cadastro devolve o foco sem alterar dados (543ms)
  ok 15 web\tests\atribuir-compra.spec.ts:311:1 › ATR-04 perder a sessão ao salvar descarta a fatura e leva à entrada (424ms)
  ok 16 web\tests\atribuir-compra.spec.ts:323:1 › ATR-15 no grupo parcelado, a ação fica na linha da parcela (425ms)
  ok 17 web\tests\atribuir-compra.spec.ts:346:1 › ATR-09 em 375 px o menu longo rola sozinho e a página não rola para o lado (414ms)

  17 passed (10.5s)
```
