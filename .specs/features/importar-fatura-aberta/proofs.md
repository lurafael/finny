# importar-fatura-aberta proofs

**HEAD**: e89dcf9
**Tree**: clean
**Shell**: C:/Program Files/Git\bin\bash.exe -o pipefail
**Result**: 36 pass, 0 fail

| Check | Proof | Result |
| --- | --- | --- |
| C1 | `browser - salvar .specs/features/importar-fatura-aberta/captures/Finny-3f-Primeira-Leitura.running.png a 1280 ` | pass |
| C2 | `browser - salvar .specs/features/importar-fatura-aberta/captures/Finny-3-Geral.running.png a 1280 × 3412.` | pass |
| C3 | `browser - salvar .specs/features/importar-fatura-aberta/captures/Finny-3g-Atualizando.running.png a 1280 × 341` | pass |
| C4 | `browser - salvar .specs/features/importar-fatura-aberta/captures/Finny-3-Geral-Incompleta.running.png a 1280 ×` | pass |
| C5 | `browser - salvar .specs/features/importar-fatura-aberta/captures/Finny-3h-Sem-Lancamentos.running.png a 1280 ×` | pass |
| C6 | `browser - salvar .specs/features/importar-fatura-aberta/captures/Finny-3e-Indisponivel.running.png a 1280 × 12` | pass |
| C7 | `walk - importar pela Geral em localhost, conferir vencimento, cobertura, **Totais** e lista por cartão e reabr` | pass (Walked) |
| FAT-01 | `run navegador` | pass |
| FAT-02 | `run backend` | pass |
| FAT-03 | `run backend` | pass |
| FAT-04 | `run navegador` | pass |
| FAT-05 | `run backend` | pass |
| FAT-06 | `run backend` | pass |
| FAT-07 | `run backend` | pass |
| FAT-08 | `run navegador` | pass |
| FAT-24 | `run navegador` | pass |
| FAT-09 | `run backend` | pass |
| FAT-10 | `run backend` | pass |
| FAT-11 | `run backend` | pass |
| FAT-12 | `run backend` | pass |
| FAT-13 | `run backend` | pass |
| FAT-14 | `run backend` | pass |
| FAT-15 | `run backend` | pass |
| FAT-16 | `run backend` | pass |
| FAT-17 | `run backend` | pass |
| FAT-18 | `run backend` | pass |
| FAT-19 | `run backend` | pass |
| FAT-20 | `run navegador` | pass |
| FAT-21 | `run backend` | pass |
| FAT-22 | `run backend` | pass |
| FAT-23 | `run backend` | pass |
| Build | `dotnet --version && node --version && npm --version` | pass |
| Build | `test ! -d api && test ! -d web // dotnet build api/Finny.slnx` | pass |
| Build | `test ! -d api && test ! -d web // npm --prefix web run build` | pass |
| Build | `test ! -d api && test ! -d web // dotnet test api/Finny.slnx` | pass |
| Build | `test ! -d api && test ! -d web // node web/node_modules/@playwright/test/cli.js test --config web/playwright.c` | pass |

## Output

`Run backend` - exit 0

```
[xUnit.net 00:00:06.72]   Finished:    Finny.Tests
  Aprovado FAT-13 requisições sobrepostas recebem a mesma atualização consolidada [209 ms]
  Aprovado FAT-05 apresenta cartão adicional e agrupamento Sem final [56 ms]
  Aprovado FAT-10 reconhece um identificador da instituição informado primeiro no ID novo [88 ms]
  Aprovado FAT-22 API devolve cobertura e valores do mesmo recorte persistido [68 ms]
  Aprovado FAT-09 reimporta a mesma ocorrência e mantém sua identidade [71 ms]
  Aprovado FAT-18 falha sem leitura útil devolve total ausente [53 ms]
  Aprovado FAT-12 conserva a leitura ambígua fora da soma e resolve depois [72 ms]
  Aprovado FAT-03 mantém cobrança sem ciclo pendente e a inclui uma vez ao resolver o vínculo [71 ms]
  Aprovado FAT-19 falha total mantém valores, lançamentos e data da última leitura útil [73 ms]

Execução de Teste Bem-sucedida.
Total de testes: 24
     Aprovados: 24
Tempo total: 7,1505 Segundos
```

`Run navegador` - exit 0

```
  ok 1 web\tests\geral.spec.ts:33:1 › FAT-01 apresenta primeira leitura e abre a fatura quando a atualização conclui (341ms)
  ok 2 web\tests\geral.spec.ts:46:1 › FAT-04 apresenta vencimento, cobertura, totais e lançamentos agrupados (303ms)
  ok 3 web\tests\geral.spec.ts:56:1 › FAT-08 mantém os dados enquanto Atualizar dados do banco aguarda (334ms)
  ok 4 web\tests\geral.spec.ts:70:1 › FAT-24 empilha a lista em largura estreita sem rolagem lateral (318ms)
  ok 5 web\tests\geral.spec.ts:84:1 › FAT-15 expõe o motivo da cobertura e o subtotal parcial (292ms)
  ok 6 web\tests\geral.spec.ts:96:1 › FAT-16 apresenta zero confirmado e lista vazia (276ms)
  ok 7 web\tests\geral.spec.ts:112:1 › FAT-18 informa Total indisponível e oferece nova tentativa sem leitura anterior (272ms)
  ok 8 web\tests\geral.spec.ts:121:1 › FAT-19 mostra valores e data da última leitura útil após falha total (372ms)
  ok 9 web\tests\geral.spec.ts:133:1 › FAT-20 Tentar de novo recupera a fatura e retira o aviso anterior (370ms)

  9 passed (4.4s)
[WebServer] (node:35756) Warning: The 'NO_COLOR' env is ignored due to the 'FORCE_COLOR' env being set.
[WebServer] (Use `node --trace-warnings ...` to show where the warning was created)
(node:29912) Warning: The 'NO_COLOR' env is ignored due to the 'FORCE_COLOR' env being set.
(Use `node --trace-warnings ...` to show where the warning was created)
```
