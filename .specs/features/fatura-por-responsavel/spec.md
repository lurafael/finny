# Spec 07 · Ver a fatura por pessoa

Rascunho para discussão. As escolhas marcadas em **Open questions** são propostas.

## Problem Statement

Na Geral, a conta ADM já vê quanto cabe a cada responsável em **Totais**. Falta conferir quais lançamentos compõem cada valor e quais cartões estão vinculados à pessoa. Quem recebe parte de uma compra precisa aparecer na consulta mesmo sem cartão vinculado.

## Goals

- Vincular um cartão a um responsável em **Configurações** e conferir seus cartões na Geral.
- Abrir a aba de uma pessoa e conciliar cada parte atribuída com **Totais**, no mesmo vencimento e com a mesma cobertura.

## Out of Scope

| Jornada | Entrega |
| --- | --- |
| Seletor de vencimento, histórico e efeito de mover um cartão em faturas fechadas | Spec 08 e decisões de Configurações no roteiro de dados. |
| Convite, concessão de leitura e edição delegada | Specs 09 e 10. |
| Cadastro de gastos fora do cartão, limites e alterações de nome | Jornadas próprias. |
| Edição de lançamentos na aba pessoal | Proposta da Q2. As edições da Geral seguem o fluxo já entregue. |

## Must never

| # | Must never | Criterion |
| --- | --- | --- |
| N1 | Uma conta sem autorização acessa a consulta ou grava um vínculo. | RESP-01 |
| N2 | Vincular, trocar ou remover o responsável de um cartão altera atribuições, divisões ou valores das faturas. | RESP-05 |
| N3 | **A pagar** diverge de **Totais** para a mesma pessoa, vencimento e cobertura. | RESP-12 |
| N4 | Dados indisponíveis são exibidos como R$ 0,00. | RESP-15 |
| N5 | Uma falha ou disputa de gravação aplica um vínculo diferente do confirmado. | RESP-06, RESP-07 |

## External behavior

None - A jornada consulta e grava dados locais. A importação da Pluggy e o login com Google mantêm os fluxos já entregues. A troca de aba e a gravação do vínculo não disparam importação.

## Assumptions & Open Questions

| Assumption / decision | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Q1 · Efeito da troca de vínculo | Vincular, trocar ou remover muda apenas quem vê o cartão em **Meus cartões**. | Vínculo do cartão e atribuição financeira são conceitos distintos no domínio. | n |
| Q2 · Interações da aba pessoal | Abrir em **A pagar**. **A pagar** e **Meus cartões** servem para conferência. As edições de lançamentos ficam na Geral. | A visão pessoal resolve a conferência e mantém os comandos de edição na jornada atual. | n |
| Q3 · Navegação | Abrir em **Geral** na primeira visita, preservar a seleção ao recarregar e voltar à **Geral** se a aba perder elegibilidade. **Você** segue a regra das demais abas. | Evita abas duplicadas ou vazias por seleção desatualizada. | n |

**Open questions:** Q1, Q2, Q3.

## Answers

- Q1 · Efeito da troca de vínculo. User: "Queria discutir um pouco sobre isso, realmente não sei." Discussão em aberto sobre o efeito do vínculo. RESP-03, RESP-04, RESP-05.
- Q2 · Referência visual da aba pessoal. User: "de qual canva vc ta falando?" O [quadro da Gabi](../../../design/finny-canvas/project/Finny-3-Sem-Limite.dc.html) é a referência existente. **A pagar** e **Meus cartões** são a proposta registrada para um quadro novo. RESP-09, RESP-13, RESP-14, RESP-19.
- Q3 · Navegação. User: "me explica melhor" A regra em discussão trata a entrada inicial, a seleção após recarregar e a perda de elegibilidade. RESP-08, RESP-10, RESP-11, RESP-23.
- Q4 · Proteções. User: "Aprovo essas proteções" Acesso restrito à ADM, preservação dos valores atribuídos, indisponibilidade distinta de zero e soma de **A pagar** igual a **Totais** no mesmo recorte. RESP-01, RESP-05, RESP-12, RESP-15.

## User Stories

### P1: Configurar os cartões

A ADM define a pessoa que deve ver o cartão em **Meus cartões** e consegue conferir a mudança após recarregar.

1. **RESP-01** IF uma requisição de consulta ou de gravação desta jornada vier sem sessão ADM válida THEN o Finny SHALL responder HTTP 401 sem retornar dados financeiros nem aplicar a gravação.
2. **RESP-02** WHEN a ADM abrir **Configurações** THEN o Finny SHALL listar os cartões importados da conta com instituição, final mascarado e vínculo atual ou **Sem responsável**.
3. **RESP-03** WHEN a ADM salvar a seleção de um responsável existente, incluindo **Você**, para um cartão da conta THEN o Finny SHALL persistir um único vínculo para o cartão e mostrar a seleção confirmada ao reabrir a tela.
4. **RESP-04** WHEN a ADM salvar **Sem responsável** em um cartão vinculado THEN o Finny SHALL remover o vínculo e apresentar o cartão como **Sem responsável** ao reabrir a tela.
5. **RESP-05** WHEN um vínculo de cartão for alterado THEN o Finny SHALL preservar os lançamentos, as atribuições, as divisões e os valores em **Totais** do mesmo recorte antes e depois da ação.
6. **RESP-06** IF um cartão ou responsável informado for desconhecido ou estiver fora da conta THEN o Finny SHALL rejeitar a gravação sem alterar o vínculo confirmado.
7. **RESP-07** IF uma gravação falhar ou o vínculo tiver sido alterado desde a leitura da tela THEN o Finny SHALL manter a última gravação confirmada e indicar à ADM que precisa tentar novamente ou recarregar antes de confirmar outra escolha.

**Independent Test** · Vincular um cartão fictício a Gabi, recarregar, trocar para Você e remover o vínculo. Comparar os valores atribuídos antes e depois das três ações.

### P1: Abrir a aba de um responsável

A ADM encontra a pessoa pela qual precisa conferir o vencimento aberto.

1. **RESP-08** The Finny SHALL mostrar exatamente uma aba por responsável que tenha cartão vinculado ou pelo menos uma parte contabilizada no vencimento exibido. Uma soma líquida de zero não elimina uma aba elegível.
2. **RESP-09** WHEN a ADM abrir uma aba de responsável THEN o Finny SHALL apresentar **A pagar** e oferecer acesso a **Meus cartões** para a mesma pessoa e o mesmo vencimento.
3. **RESP-10** IF a aba selecionada não for mais elegível ou o identificador da pessoa for desconhecido THEN o Finny SHALL abrir a **Geral** ao aplicar o novo recorte.
4. **RESP-11** WHEN a ADM abrir a tela inicial sem seleção na navegação THEN o Finny SHALL abrir a **Geral**.
5. **RESP-23** WHEN a ADM recarregar uma visão identificada na navegação e ainda válida THEN o Finny SHALL restaurar a aba e a opção selecionadas.

**Independent Test** · Abrir a aba de Gabi depois de atribuir a ela parte de uma compra em cartão alheio. Recarregar a visão e retirar a última atribuição para verificar o retorno à Geral.

### P1: Conferir o valor e os cartões

A ADM identifica de onde veio a parte de cada pessoa e confere as faturas dos cartões vinculados.

1. **RESP-12** WHILE a fatura exibida tiver valor conhecido, o Finny SHALL usar em **A pagar** as mesmas ocorrências e partes contabilizadas em **Totais**, com igualdade em centavos para a pessoa no mesmo vencimento e com a mesma cobertura.
2. **RESP-13** WHEN a ADM abrir **A pagar** THEN o Finny SHALL agrupar as partes atribuídas por cartão de origem e apresentar descrição, data, valor da parte, cartão com final mascarado e responsável do cartão, quando conhecido.
3. **RESP-14** WHEN a ADM abrir **Meus cartões** THEN o Finny SHALL mostrar os cartões vinculados à pessoa e o detalhe da fatura aberta de cada um, pelo valor inteiro dos lançamentos exibidos no cartão, independentemente da atribuição.
4. **RESP-15** IF a leitura do vencimento estiver parcial, indisponível ou tiver falhado com dados anteriores THEN o Finny SHALL usar o estado de cobertura da Geral nas visões pessoais, preservando valores úteis e exibindo como indisponível o que ainda não puder ser calculado.
5. **RESP-16** WHILE uma pessoa com cartão vinculado estiver sem partes atribuídas em um vencimento com cobertura completa e total conhecido, o Finny SHALL mostrar **A pagar** vazio com R$ 0,00.
6. **RESP-17** WHILE a pessoa não tiver cartão vinculado, o Finny SHALL mostrar o estado vazio em **Meus cartões** mesmo quando houver lançamentos em **A pagar**.
7. **RESP-18** WHEN a ADM alternar rapidamente de aba ou voltar para a Geral THEN o Finny SHALL mostrar dados da última visão selecionada, mesmo se uma resposta anterior chegar depois.
8. **RESP-19** WHEN a ADM sair de uma aba pessoal para revisar a fatura THEN o Finny SHALL oferecer os controles existentes de busca, categorias, atribuição, divisão e edição em série na Geral.
9. **RESP-20** WHEN uma atribuição, divisão, vínculo ou atualização de fatura for confirmada THEN o Finny SHALL refletir o novo estado das abas e valores a partir da mesma leitura usada em **Totais**.
10. **RESP-21** WHILE a consulta inicial de uma visão estiver em andamento, o Finny SHALL mostrar carregamento sem apresentar saldo zero ou lançamentos de outra pessoa.
11. **RESP-22** IF a consulta de uma visão falhar sem uma leitura útil daquele recorte THEN o Finny SHALL mostrar falha de carregamento com opção de tentar novamente.

**Independent Test** · Dividir uma compra de R$ 100,00 no cartão de Você e atribuir R$ 40,00 a Gabi. Conferir R$ 40,00 em **A pagar** e em **Totais**, mesmo sem cartão vinculado. Vincular outro cartão a Gabi e conferir que o detalhe de **Meus cartões** mostra a fatura daquele cartão.

## Implicit Requirements

| Dimensão | Tratamento |
| --- | --- |
| Validação e limites | O cartão e o responsável precisam pertencer à conta. O valor vazio em Configurações é a ação explícita de remover o vínculo. RESP-03, RESP-04, RESP-06. |
| Falhas e recuperação | Uma gravação que falha mantém o vínculo confirmado. A leitura herda a distinção entre cobertura parcial, indisponível e falha com dados anteriores. RESP-07, RESP-15, RESP-22. |
| Repetição e duplicação | Um cartão tem no máximo um vínculo e uma pessoa tem no máximo uma aba. RESP-03, RESP-08. |
| Autorização | A sessão ADM e o escopo da conta protegem a consulta e a gravação. A operação é local e usa a proteção existente. RESP-01, RESP-06. |
| Concorrência e ordenação | Proteger a gravação contra sobrescrita desatualizada e descartar respostas de seleções anteriores. RESP-07, RESP-18. |
| Ciclo de vida | O vínculo persiste após recarregar e pode ser removido. A fatura consultada é a fatura aberta da Geral. RESP-03, RESP-04, RESP-12. |
| Observabilidade | O tratamento HTTP reutiliza a correlação e os registros técnicos previstos em [Arquitetura](../../../docs/arquitetura.md#persistência-erros-e-concorrência). |
| Dependências externas | A jornada usa a leitura local. O estado da importação já realizada aparece na cobertura. RESP-15. |
| Transições | A elegibilidade da aba é reavaliada após mudanças confirmadas. RESP-10, RESP-20. |

## Sources

- [Produto](../../../docs/produto.md#fatura-por-responsável) e [Domínio](../../../docs/dominio.md) registram a distinção entre vínculo do cartão e atribuição de lançamento.
- [Guia de telas](../../../docs/guia-de-telas.md#proposta-para-a-visão-por-pessoa) reúne as referências existentes do canvas e os estados propostos para o quadro novo.
- [Roteiro das specs](../../../docs/entregas.md#sequência-de-specs) delimita a consulta ADM, o histórico e o compartilhamento.
