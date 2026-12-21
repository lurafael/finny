# Ajustar um estorno parcelado · Tasks

**Approved**: 2026-12-21 - user: "Pode fazer a documentação e toda a lógica."

**Slice gate**: `dotnet build api/Finny.slnx && dotnet test api/tests/Finny.Tests --no-build --logger "console;verbosity=normal" && node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list`

**Run backend**: `dotnet test api/tests/Finny.Tests --logger "console;verbosity=normal"`

**Run navegador**: `node web/node_modules/@playwright/test/cli.js test --config web/playwright.config.ts --reporter=list`

**Build**: `dotnet build api/Finny.slnx`; `npm --prefix web run build`

Usar Git Bash. Cada teste começa pelo ID do requisito.

## Slices

As três etapas saem em um único commit porque mudam os mesmos arquivos. O usuário aprovou a exceção: "Eu aprovo ja testei ficou muito bom!"

- [x] **S1** Confirmar o crédito que falta, com o novo layout — EST-01, EST-02, EST-03, EST-04, EST-05, EST-11, EST-12
  Where: protótipo atual, `Geral.tsx` e `style.css`. Separar `AgruparParcelasEEstornos` em testes por ID, sem perder asserções. Acrescentar duas lacunas, conflito sem gravação, confirmações simultâneas e tela de 375 px.
- [x] **S2** Desfazer e preservar o registro — EST-06, EST-07, EST-09
  Where: migração com o desfecho do ajuste, rota de desfazer e `SubstituirEstornosManuais`, que hoje apaga o registro. Provar reativação, substituição com registro e falha de leitura.
- [x] **S3** Explicar a ambiguidade e isolar o fechamento — EST-08, EST-10
  Where: consulta da fatura, que hoje esconde o ajuste pendente, e linha em conferência na Geral. Provar dois créditos iguais, virada do vencimento e crédito em outro mês.

## Checks

- Conferir o ajuste com a fatura real em localhost, sem registrar valores — EST-04. Proof: usuário em 2026-12-21, "ja testei ficou muito bom!"
