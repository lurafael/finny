verified_sha: 29bcdfa353be0595117151c0d72d51494db8ed46
fix_pass_sha: 130f57003f5f3a8518e8456c412a8afdca658bfa

Veredito: três falhas de comportamento confirmadas na Spec 07.3. Duas permitem descartar parcelas durante uma leitura parcial. A terceira deixa parcelas calculadas no total após a remoção da última conexão.

## Findings

1. **Critérios 7, 14 e 16. A falha na listagem da conexão não protege as parcelas.** Comecei com uma cobrança bancária 9/12 em dezembro e com as parcelas 10 a 12 calculadas. Na atualização seguinte, janeiro fechava em R$ 100,00 e trazia uma cobrança oficial de R$ 100,00. A primeira página de contas devolveu a conta válida e a segunda respondeu com erro 502. A API gravou as parcelas 10 a 12 como descartadas. Esperado: o fechamento com cobertura parcial não deve decidir o destino das calculadas. `GravarAsync`, em `LeiturasFatura.cs`, inclui a conta de crédito em `completos` sem considerar a cobertura incompleta da conexão.
2. **Critérios 1, 14 e 16. Um `billId` desconhecido deixa a conferência decidir mesmo com a leitura parcial.** No mesmo fechamento fictício de R$ 100,00, enviei também uma cobrança com outra referência e `billId` ausente da lista de faturas. A API descartou as parcelas 10 a 12. Esperado: preservar as calculadas enquanto há uma cobrança da conta cuja fatura oficial ainda não chegou. A cobrança sem mês fica fora da soma antes de a conferência verificar as pendências. A marcação de parcial na consulta não impede a gravação do descarte.
3. **Critério 15. A remoção da última conexão mantém as calculadas em uso.** Consultei a filtragem usada pela Geral com uma calculada de R$ 2,00, vencimento em 07/01, data de consulta em 08/01 e lista de conexões configuradas vazia. A calculada permaneceu disponível. Esperado: a conexão saiu da configuração, então a parcela deixa de contar e de sustentar seu ciclo. `SemAsVencidas` trata a lista vazia como autorização para todas as conexões.

## Notes

- Sondas em cópia do código fora do repositório, com SQLite criado pelos testes, origem HTTP fictícia e artefatos de compilação externos.
- A implementação das três fatias está no servidor. O plano não tem capturas vinculantes nem mudança de interface. A apresentação da fatura fechada e da diferença segue na Spec 08.
- As respostas do plano sobre previsões, sequência, edições e crédito do vencimento anterior foram conferidas no fluxo correspondente. Compras recriadas com identidade ambígua e parcelas recorrentes continuam fora do recorte aprovado.
