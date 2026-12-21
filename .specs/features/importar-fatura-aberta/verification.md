# Verificação · Importar a fatura em aberto

verified_sha: 6468a58071ba5552aa84b872480f496ec98d1c49
fix_pass_sha: d38382b62087ba83a53c22ccc97e312dcef0f5f0
**Verdict**: FAIL
**Proofs**: `proofs.md` at 6468a58071ba5552aa84b872480f496ec98d1c49
**Verifier**: independent sub-agent (author != verifier)

## Findings

| Finding | Probe | Fix | Closed |
| --- | --- | --- | --- |
| O valor dobra quando o novo ID Pluggy chega antes da referência antiga que apresenta pela primeira vez o mesmo ID da instituição (N1, FAT-09, FAT-10). | POST em SQLite temporário com uma cobrança persistida de R$ 60,00 sem ID da instituição. A leitura seguinte traz primeiro um novo ID Pluggy com descrição diferente e depois a referência antiga, ambos com o mesmo ID da instituição. Resultado: HTTP 200, leitura completa de R$ 120,00. Esperado: uma ocorrência de R$ 60,00 com a identidade interna anterior. | Registrar os IDs da instituição recebidos para as referências já conhecidas no lote antes de conciliar novas referências. | d38382b62087ba83a53c22ccc97e312dcef0f5f0 |
| Uma previsão continua compondo o total após a origem informar vínculo oficial com vencimento ainda desconhecido (FAT-02, FAT-03, FAT-15). | Após importar compra de R$ 60,00 com mês previsto, o POST seguinte devolveu para o mesmo ID um vínculo oficial ainda sem mês. Resultado: HTTP 200, leitura completa de R$ 60,00. Esperado: conservar a ocorrência pendente fora da soma e indicar a confirmação de vencimento pendente. | Distinguir a omissão de metadados de um novo vínculo oficial explícito. Persistir o vínculo explícito e manter a compra pendente enquanto faltar seu vencimento. | d38382b62087ba83a53c22ccc97e312dcef0f5f0 |
| Um elemento inválido na resposta da origem impede gravar as cobranças válidas da mesma página (FAT-14, FAT-23). | Cliente Pluggy simulado devolveu `results` com um elemento nulo seguido de uma compra válida de R$ 6,50. Resultado: HTTP 500. Esperado: HTTP 200, cobertura parcial e R$ 6,50 persistidos. | Validar cada elemento, registrar cobertura incompleta e preservar os itens válidos. | d38382b62087ba83a53c22ccc97e312dcef0f5f0 |
| O retorno exclusivo de faturas históricas já conhecidas oculta a falha de leitura da fatura em aberto (FAT-19, Q3). | Após persistir uma fatura em aberto de R$ 85,50, a tentativa seguinte falhou nas transações e retornou somente o mesmo registro de uma fatura fechada anterior. Resultado: HTTP 200 com subtotal parcial de R$ 85,50. Esperado: aviso de falha com os valores persistidos e a data da última leitura útil. | Reconhecer como úteis os resultados que confirmam ou modificam o recorte da Geral. A mera repetição de um ciclo fechado fora do recorte não muda a classificação da falha. | d38382b62087ba83a53c22ccc97e312dcef0f5f0 |

## Notes

- Com resposta parcial, um novo ID com os mesmos atributos da cobrança de R$ 60,00 foi guardado fora dos valores. A Geral manteve o subtotal parcial em R$ 60,00.
- Os cinco cenários usaram dados fictícios e SQLite temporário. A revisão dos quadros vinculados foi encaminhada ao verificador de telas.
