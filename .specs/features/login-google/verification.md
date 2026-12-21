# Verificação · Login com Google

verified_sha: 19e2604495f0acf9ad1033e22e2ae14dce73adc6
fix_pass_sha: 61011dea56fd6153ad13c677999b4e9278a586d7
**Verdict**: FAIL
**Proofs**: `proofs.md` at 19e2604495f0acf9ad1033e22e2ae14dce73adc6
**Verifier**: independent sub-agent (author != verifier)

## Findings

| Finding | Probe | Fix | Closed |
| --- | --- | --- | --- |
| Cancelar logo após a aba ler `autorizada` ainda abre a sessão. `concluirTentativa` busca o token e envia o POST sem conferir se a tentativa foi cancelada nesse intervalo (N2, AUTH-07). | Playwright com API simulada, cookie real e latência de 40 e 150 ms por sentido. Clique em Cancelar antes do envio de `concluir`: `concluir` 204, `cancelar` devolve `concluida` e a Geral abre com a fatura. Clique com `concluir` em curso: `cancelar` recebe 400, porque o token era da identidade anônima, a tela mostra **Você não entrou** e o cookie da sessão continua ativo. Esperado: entrada com o aviso de cancelamento e nenhuma sessão ativa. | Em `useEntrada.ts`, conferir a tentativa atual entre a busca do token e o POST de `concluir`, por exemplo com um `AbortSignal` acionado por Cancelar. Se `cancelar` devolver `concluida` ou falhar, encerrar a sessão criada em vez de chamar `aoEntrar` ou ignorar o erro. | 61011dea56fd6153ad13c677999b4e9278a586d7 |
| Voltar à aba enquanto **Sair** aguarda o servidor remonta a Geral com os dados da sessão que está sendo encerrada (N5, AUTH-13). | Playwright com `/api/auth/sair` retido. Com **Saindo…** na tela, o evento `visibilitychange` consulta a sessão ainda ativa. Resultado: **Saindo…** some e o lançamento volta à tela até `sair` responder. Esperado: área bloqueada até a resposta da saída. | Em `useSessao.ts`, impedir que `revalidar` e `confirmar`, acionados por visibilidade, outra aba, 401 ou histórico, substituam o estado enquanto a saída estiver em curso. | 61011dea56fd6153ad13c677999b4e9278a586d7 |

## Notes

- A janela do primeiro finding dura poucas idas e voltas à API. Em localhost, são milissegundos.
- Na segunda sonda, o evento de visibilidade foi disparado por script. Os dados saem da tela quando `sair` responde.
- C6 segue sem linha `Walked`. A jornada com o Google real precisa confirmar que `janela.closed` continua falso durante o login. Se a política de abertura entre origens cortar o vínculo da janela, a aba cancela a tentativa sozinha.
- Quando outra aba avisa mudança de sessão, a entrada em espera é desmontada e fecha a janela sem cancelar a tentativa no servidor. Nenhuma aba a conclui, e ela vence no prazo. Lido no código, sem sonda.
- Duas abas que abrem a primeira tentativa ao mesmo tempo recebem vínculos diferentes, e o último cookie prevalece. A outra aba mostra falha e permite repetir. Lido no código, sem sonda.
- A leitura de `sub` da ADM, consumo único, vínculo da tentativa, prazo absoluto, revogação do ticket, política padrão e antifalsificação não levantou suspeita Major. Os quadros ficam com o verificador de telas.
