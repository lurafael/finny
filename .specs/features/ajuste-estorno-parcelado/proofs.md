# ajuste-estorno-parcelado proofs

**HEAD**: e69f8a4
**Tree**: clean
**Shell**: C:/Program Files/Git\bin\bash.exe -o pipefail
**Result**: 14 pass, 0 fail

| Check | Proof | Result |
| --- | --- | --- |
| EST-01 | `run backend` | pass |
| EST-02 | `run backend` | pass |
| EST-03 | `run backend` | pass |
| EST-04 | `run backend` | pass |
| EST-05 | `run backend` | pass |
| EST-06 | `run backend` | pass |
| EST-07 | `run backend` | pass |
| EST-08 | `run backend` | pass |
| EST-09 | `run backend` | pass |
| EST-10 | `run backend` | pass |
| EST-11 | `run navegador` | pass |
| EST-12 | `run backend` | pass |
| Build | `dotnet build api/Finny.slnx` | pass |
| Build | `npm --prefix web run build` | pass |

## Output

`Run backend` - exit 0

```
      Executed action Finny.Api.FaturaController.Consultar (Finny.Api) in 1.4836ms
info: Microsoft.AspNetCore.Routing.EndpointMiddleware[1]
      Executed endpoint 'Finny.Api.FaturaController.Consultar (Finny.Api)'
info: Microsoft.Hosting.Lifetime[0]
      Application is shutting down...
[xUnit.net 00:00:11.57]   Finished:    Finny.Tests
  Aprovado FAT-12 conserva a leitura ambígua fora da soma e resolve depois [72 ms]
  Aprovado FAT-03 mantém cobrança sem ciclo pendente e a inclui uma vez ao resolver o vínculo [65 ms]
  Aprovado FAT-19 falha total mantém valores, lançamentos e data da última leitura útil [59 ms]
  Aprovado EST-06 desfazer devolve a sugestão e uma nova confirmação reativa o mesmo ajuste [110 ms]

Execução de Teste Bem-sucedida.
Total de testes: 54
     Aprovados: 54
Tempo total: 13,7784 Segundos
```

`Run navegador` - exit 0

```
  ok  1 web\tests\geral.spec.ts:33:1 › FAT-01 apresenta primeira leitura e abre a fatura quando a atualização conclui (367ms)
  ok  2 web\tests\geral.spec.ts:46:1 › FAT-04 apresenta vencimento, cobertura, totais e lançamentos agrupados (303ms)
  ok  3 web\tests\geral.spec.ts:57:1 › FAT-08 mantém os dados enquanto Atualizar dados do banco aguarda (335ms)
  ok  4 web\tests\geral.spec.ts:79:1 › EST-04 EST-06 EST-12 a compra pendente abre sozinha, confirma e desfaz o ajuste (451ms)
  ok  5 web\tests\geral.spec.ts:96:1 › EST-12 a compra sem pendência começa fechada e abre no clique (320ms)
  ok  6 web\tests\geral.spec.ts:106:1 › EST-04 pede para recarregar quando a sugestão deixou de existir (358ms)
  ok  7 web\tests\geral.spec.ts:114:1 › EST-08 EST-11 mostra estorno verde e ajuste em conferência sem rolagem lateral (308ms)
  ok  8 web\tests\geral.spec.ts:126:1 › FAT-24 empilha a lista em largura estreita sem rolagem lateral (313ms)
  ok  9 web\tests\geral.spec.ts:140:1 › FAT-15 expõe o motivo da cobertura e o subtotal parcial (277ms)
  ok 10 web\tests\geral.spec.ts:152:1 › FAT-16 apresenta zero confirmado e lista vazia (278ms)
  ok 11 web\tests\geral.spec.ts:168:1 › FAT-18 informa Total indisponível e oferece nova tentativa sem leitura anterior (289ms)
  ok 12 web\tests\geral.spec.ts:177:1 › FAT-19 mostra valores e data da última leitura útil após falha total (368ms)
  ok 13 web\tests\geral.spec.ts:189:1 › FAT-20 Tentar de novo recupera a fatura e retira o aviso anterior (373ms)

  13 passed (7.8s)
```
