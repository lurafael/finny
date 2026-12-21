# Dividir um lançamento

**Status** · Implementada em 21/12/2026 na branch `spec-05/dividir-lancamento`. A ADM conferiu a divisão, a edição e o desfazimento com a fatura real no mesmo dia. **Totais** fechou com a fatura.

**Settled mid-build:**

- Q1 e Q2 foram aprovadas como propostas. O tratamento de Q3 ficou para uma correção futura, se o caso aparecer. O encerramento por mudança bancária do critério 14, o critério 15, a coluna `MotivoEncerramentoDivisao` e o campo `motivoEncerramentoDivisao` saíram da entrega.
- Sem o tratamento de Q3, se o banco mudar o valor de uma compra dividida, as partes salvas continuam iguais. A soma de **Totais** diverge do total da fatura até a ADM editar ou desfazer a divisão.
- O vínculo da Spec 03 exige crédito e parcela do mesmo valor. O rateio de um crédito parcial está no domínio e testado, mas um crédito parcial ainda não se liga à compra e fica em **Você**.
- `divisao` traz também a categoria de **Totais**, usada no texto do diálogo.
- O diálogo fecha ao aplicar. **Salvando…** aparece na linha, e a falha aparece acima de **Totais** com o rascunho guardado. Outra operação na Geral descarta esse rascunho.
- O aviso de gravação dura 9 segundos, como no canvas, e espera enquanto está com foco ou ponteiro.

**Verificação** · 176 testes do servidor, com 30 novos, e 83 da interface, com 15 novos, além do build da web. A jornada de ponta a ponta usa a interface real com um servidor fictício. A contagem de commits do React no modo de desenvolvimento mostrou que abrir o diálogo e digitar renderizam só a célula da compra. Telas comparadas com o canvas em 1280 px e conferidas em 375 × 844. [Capturas](captures)

**Break the plan:** round 1 - critical: 1, high: 2 - o desfazimento usa a versão do comando confirmado. A conciliação trata a mudança de natureza e persiste o motivo do encerramento para exibir após recarregar a Geral.

## Problem

Na Geral, a ADM consegue atribuir uma compra inteira a um responsável. Quando duas pessoas pagam a mesma compra, **Totais** não mostra quanto cabe a cada uma. A Spec 05 entrega a divisão de uma ocorrência, a conferência das partes e a possibilidade de editar ou desfazer.

## Must never

| Must never | Mechanism | Criterion |
| --- | --- | --- |
| Duplicar a compra, trocar seu cartão ou perder centavos na distribuição. | A fatura e a busca usam a ocorrência bancária. A distribuição em centavos alimenta **Totais**. | 2, 4, 6, 13 |
| Gravar duas partes inválidas, alterar outra conta ou sobrescrever uma edição mais nova. | Sessão ADM, validação de origem e token, recorte da conta, validação no servidor e versão compartilhada com a atribuição. | 7, 9–11 |
| Publicar uma edição pela metade ou anunciar sucesso sem confirmação. | A escrita confirma as duas partes, a atribuição anterior e a versão em uma transação. A interface relê o estado quando a resposta é incerta. | 8, 11–12 |
| Usar partes antigas após a mudança de valor ou de natureza da cobrança. | Validação do valor exibido no comando e tratamento na conciliação da ocorrência, com registro do motivo. | 9, 14–15 |

## External behavior

None — os comandos operam sobre a fatura persistida. A verificação da conciliação usa o transporte Pluggy fictício já adotado nas Specs 01 e 03.

## Shape

1. `Geral` e `MenuDoResponsavel` (exists) apresentam a ação na ocorrência elegível, usando os responsáveis da conta e o estado que a API devolve.
2. `FaturaController` (exists) recebe a alteração autenticada. A aplicação reaproveita a elegibilidade de `AtribuirCompra` (exists) e valida versão, escopo, responsáveis e centavos.
3. `LeiturasFatura` (exists) grava ou remove a divisão junto à mudança de versão. Na reimportação, trata a divisão pela identidade conciliada e pelo valor confirmado.
4. `ConsultarFaturas` e `DistribuicaoPorResponsavel` (exists) projetam os nomes, as partes e **Totais**. `RevisaoDaFatura` (exists) continua consultando as ocorrências no recorte. A Geral reaplica a busca e a categoria ativas.

```mermaid
sequenceDiagram
    participant G as Geral e MenuDoResponsavel
    participant C as FaturaController e AtribuirCompra
    participant L as LeiturasFatura
    participant F as ConsultarFaturas, DistribuicaoPorResponsavel e RevisaoDaFatura
    G->>C: Comando com versão e valor exibido
    C->>L: Validar e gravar no escopo da conta
    L-->>C: Resultado confirmado
    C->>F: Projetar a fatura e os responsáveis com RevisaoDaFatura na consulta filtrada
    F-->>G: Fatura atualizada, via API
```

**Changes underneath**

| Front | What changes |
| --- | --- |
| Domínio | Uma compra tem um responsável integral ou duas partes ordenadas. Uma divisão registra o responsável a restaurar quando for desfeita. |
| Dados | O registro de divisão é opcional. Atribuições atuais conservam seu significado e sua versão. A atribuição registra o motivo de encerramento por mudança bancária. O valor bancário segue na cobrança. |
| Leitores | `ConsultarFaturas.ExibirCompra`, `ExibirLancamento` e `TotalizarPorResponsavel` passam a usar a distribuição. A linha do grupo resume os responsáveis. O menu de edição fica na ocorrência. Critérios 3, 5, 6 e 13. |
| Shared code · Consulta | `ConsultarFaturas.ExecutarAsync` atende GET da fatura, atribuição, confirmação e desfazimento de ajuste de estorno em `FaturaController` e atualização em `ImportarCobrancas`. Todos recebem valores integrais consistentes, inclusive com filtro ativo na tela. Critérios 2, 12–14. |
| Shared code · Escrita | `FaturaController.Atribuir` chama `LeiturasFatura.AtribuirAsync`. A atribuição e os novos comandos usam a mesma versão da ocorrência. A atribuição direta de uma ocorrência dividida exige desfazer a divisão. `ImportarCobrancas` chama `LeiturasFatura.GravarAsync`, que aplica o critério 14 ao conciliar a ocorrência. Critério 9. |

```mermaid
erDiagram
    COBRANCA ||--o| ATRIBUICAO : recebe
    ATRIBUICAO ||--o| DIVISAO : detalha
    RESPONSAVEL ||--o{ DIVISAO : participa
```

New: divisão opcional com a mesma chave da atribuição. A versão fica na atribuição, inclusive depois de desfazer.

```mermaid
stateDiagram-v2
    Integral --> Salvando : Dividir com
    Dividida --> Editando : Editar divisão
    Editando --> Dividida : Cancelar
    Editando --> Salvando : Aplicar
    Dividida --> Salvando : Desfazer divisão
    Salvando --> Dividida : Criação ou edição confirmada
    Salvando --> Integral : Desfazimento confirmado
    Salvando --> Falha : Erro de escrita
    Falha --> Salvando : Tentar de novo
    Salvando --> Revisar : Conflito ou resposta incerta
    Dividida --> Integral : Banco altera o valor ou a natureza da ocorrência
```

## Surface

Proposta de contrato. A resposta dos comandos inclui `versaoConfirmada`, obtida na transação da escrita, e `fatura`, com a projeção integral que pode refletir uma gravação posterior. A interface pode mostrar o desfazimento do aviso quando a versão projetada coincide com a versão confirmada.

| Route | In | Out | Status | Who |
| --- | --- | --- | --- | --- |
| `POST /api/faturas/aberta/lancamentos/{id}/divisao` | `versao`, `valorDoLancamentoCentavos`, `primeiroResponsavelId`, `segundoResponsavelId`, `primeiraParteCentavos`. Valores em centavos inteiros. O servidor calcula a segunda parte. Editar e restaurar as partes de uma edição anterior usam esse comando. | `versaoConfirmada` e `fatura`. | `200`, `400` validação, `401` sessão, `403` origem, `404` ID fora da conta ou inexistente, `409` estado incompatível. | ADM |
| `POST /api/faturas/aberta/lancamentos/{id}/divisao/desfazer` | `versao`, `valorDoLancamentoCentavos`. | `versaoConfirmada` e `fatura`. | `200`, `400`, `401`, `403`, `404`, `409`. | ADM |
| `GET /api/faturas/aberta` | Parâmetros vigentes da Spec 04. | Campo opcional `divisao` na ocorrência, com as duas partes ordenadas, IDs, nomes, valores formatados, versão e categoria. `atribuicao` representa a edição integral quando aplicável. | `200`, `400`, `401`. | ADM |

## Landing

| One-way door | Literal shape | Alternative rejected |
| --- | --- | --- |
| Persistência de divisões | Acrescentar `divisoes_lancamento`, chave `(ContaId, LancamentoId)` e vínculo com `atribuicoes_lancamento`. Colunas `PrimeiroResponsavelId`, `SegundoResponsavelId`, `PrimeiraParteCentavos`, `SegundaParteCentavos`. IDs nulos nas partes representam **Você**. Usar chaves estrangeiras compostas `(ContaId, ResponsavelId)` nas duas partes e comparação nula segura (`IS NOT`) para garantir que sejam distintos. Os centavos são inteiros positivos. O `ResponsavelId` da atribuição conserva o responsável anterior e `Versao` governa todas as mutações. Criar o registro pai na primeira divisão de uma compra sem atribuição explícita. Remover somente a divisão ao desfazer e avançar a versão. Bases existentes partem com a tabela de divisões vazia. | Registros independentes de atribuição e divisão permitiriam gravações concorrentes sem uma versão comum. Um aviso só na resposta da atualização se perderia em outro carregamento. |
| Contrato da Geral | Acrescentar `divisao` na ocorrência e dois comandos autenticados. Conservar a versão única por ocorrência e retornar a versão da gravação separada da fatura projetada. | Usar só a versão da projeção permitiria que o aviso oferecesse desfazer sobre uma edição concorrente mais recente. |

## Criteria

### S1: Dividir e restaurar uma compra (P1)

**Acceptance Criteria**

1. WHEN a ADM abre **Responsável** na ocorrência de uma compra elegível de pelo menos R$ 0,02 THEN a Geral SHALL oferecer **Dividir com** para os responsáveis existentes distintos do atual, quando houver algum. O menu de atribuição integral continua disponível enquanto a compra estiver inteira. Em um grupo parcelado, a ação fica na linha da parcela elegível. Uma compra pendente, um estorno, uma sugestão, um pagamento, um encargo ou uma compra fora da fatura em aberto fica fora da divisão.
2. WHEN a ADM escolhe **Dividir com Gabi** numa compra de R$ 100,01 atribuída a **Você** THEN o Finny SHALL salvar R$ 50,01 para **Você** e R$ 50,00 para Gabi, na categoria da compra em **Totais**. O valor, o cartão, o ciclo e a contagem da compra permanecem os mesmos. A mesma divisão persiste após recarregar a Geral.
3. WHEN a ADM abre **Responsável** em uma ocorrência dividida THEN a Geral SHALL exibir os nomes e os valores das duas partes, **Editar divisão** e **Desfazer divisão**, conforme o quadro de [compra dividida](../../../design/finny-canvas/project/Finny-2g-Menu-Dividida.dc.html).
4. WHEN a ADM usa **Desfazer divisão** THEN o Finny SHALL restaurar o valor inteiro ao responsável que antecedia a primeira divisão, mesmo depois de editar as partes ou recarregar a página. Exemplo: compra atribuída a Mãe antes da divisão volta integralmente para Mãe. Em uma parcela, o desfazimento afeta aquela ocorrência.

### S2: Ajustar as partes e recuperar a gravação (P1)

**Acceptance Criteria**

5. WHEN a ADM usa **Editar divisão** THEN a Geral SHALL abrir o diálogo com a compra, o cartão e as duas partes salvas, conforme o quadro de [divisão](../../../design/finny-canvas/project/Finny-2b-Dividir.dc.html). Ela pode alterar ambos os responsáveis e digitar o **Valor** da primeira parte. **Valor restante** mostra a diferença e é somente leitura. **Metade para cada** deixa um eventual centavo ímpar para a primeira parte. **Cancelar**, **Fechar** ou Escape antes do envio descartam o rascunho e restauram o foco ao controle da ocorrência.
6. WHEN a ADM usa **Aplicar** com R$ 60,00 na primeira parte de uma compra de R$ 100,00 THEN o Finny SHALL confirmar R$ 60,00 e R$ 40,00 em **Totais** e avisar **Divisão salva**, conforme o quadro de [divisão aplicada](../../../design/finny-canvas/project/Finny-2o-Divisao-Aplicada.dc.html), se a projeção ainda mostra a edição confirmada. **Desfazer** no aviso pede a restauração das partes imediatamente anteriores usando exclusivamente a versão retornada pelo comando. Se outra aba gravou depois, a Geral omite a ação quando já conhece essa versão mais nova e trata `409` se o conflito surgir no clique. **Desfazer divisão** no menu restaura o responsável integral anterior, conforme o critério 4.
7. IF a primeira parte for vazia, zero, negativa, maior ou igual ao valor da compra, tiver mais de duas casas decimais ou repetir o responsável da outra parte THEN a Geral SHALL exibir a validação correspondente e impedir a gravação. O campo aceita valores em reais no formato do canvas. Para R$ 100,00, a faixa válida vai de R$ 0,01 a R$ 99,99. A API devolve `400` para partes inválidas e responsáveis repetidos. [Valor inválido](../../../design/finny-canvas/project/Finny-2e-Valor-Invalido.dc.html)
8. WHILE a gravação estiver em andamento THEN a Geral SHALL exibir **Salvando…**, impedir envio duplicado da mesma operação e apresentar os valores confirmados em **Totais**. Se a escrita falhar antes do commit, a Geral mostra a última divisão confirmada, guarda o rascunho e oferece **Tentar de novo**. [Falha ao salvar](../../../design/finny-canvas/project/Finny-2p-Falha-Ao-Salvar.dc.html)
9. IF a versão, a elegibilidade ou o valor bancário exibido tiver mudado, ou o comando de atribuição integral alcançar uma ocorrência dividida THEN a API SHALL responder `409`. A Geral relê a fatura e solicita revisão antes de uma nova tentativa. Nenhum comando grava sobre uma versão mais recente.
10. IF o lançamento ou um responsável estiver fora da conta ou inexistir THEN a API SHALL responder `404`. A API mantém os bloqueios de origem, sessão e token da atribuição (`403`, `401` e `400` respectivamente) e preserva os dados nesses casos.
11. IF a gravação falhar em qualquer ponto antes do commit THEN o servidor SHALL preservar a atribuição ou divisão anterior e sua versão. Se a resposta se perder, a Geral consulta a ocorrência no recorte integral. Se as partes coincidirem, exibe o estado que encontrou, sem oferecer o desfazimento do aviso. Quando houver divergência, informa o estado e pede revisão antes de um novo envio.
12. WHEN uma divisão é criada, editada, desfeita ou recuperada com a busca ativa THEN a Geral SHALL reaplicar os critérios aos dados confirmados. A busca usa a descrição e o valor da ocorrência, **Subtotal visível** continua somando as ocorrências encontradas e **Totais** considera a fatura inteira. Conferir menu e diálogo com teclado e toque, inclusive em 375 × 844.

### S3: Conciliar a distribuição na fatura (P1)

**Acceptance Criteria**

13. WHEN houver um crédito contabilizado ligado de forma única à parcela dividida pela regra da Spec 03 THEN **Totais** SHALL distribuir o crédito na proporção das partes, em **Estornos e encargos**. Um estorno integral devolve a cada pessoa exatamente sua parte. Para estorno parcial, arredondar o valor proporcional da primeira parte ao centavo mais próximo, com empate para a primeira, e entregar o saldo à segunda. Uma compra de R$ 100,00 dividida em R$ 60,00 e R$ 40,00 com crédito de R$ 10,01 recebe −R$ 6,01 e −R$ 4,00. A troca de ajuste manual por crédito bancário único conserva a regra. Créditos sem vínculo único ficam em **Você**. Sugestões ficam fora de **Totais**.
14. WHEN a reimportação concilia a mesma ocorrência ainda classificada como compra e com o mesmo valor THEN o Finny SHALL preservar a divisão e sua versão, inclusive quando o ciclo fecha. **Adiado (Q3):** se o valor mudar, a transação encerra a divisão, avança a versão e restaura o responsável anterior para o novo valor inteiro. Se a natureza deixar de ser compra, a mesma transação encerra a divisão e avança a versão. A nova natureza segue as regras vigentes de contabilização e atribuição. A divisão permanece encerrada se uma leitura posterior voltar a trazer o valor ou a natureza anterior.
15. **Adiado (Q3).** WHEN uma ocorrência com divisão encerrada pelo banco está visível na Geral THEN a interface SHALL indicar na linha o motivo que o servidor gravou na mesma transação do encerramento. A informação aparece após recarregar ou recuperar uma resposta perdida. Persiste até uma nova edição confirmada naquela ocorrência ou até ela sair do recorte. Se valor e natureza mudarem juntos, o motivo é a mudança de natureza.

### Verificação prevista

Usar xUnit com SQLite temporário para migração de uma base da Spec 04, centavos, versões concorrentes, atomicidade, escopo da conta, importação conciliada e estornos. Usar Playwright com dados fictícios para menu, diálogo, validação, edição, desfazimento, falha, resposta perdida e busca ativa. Conferir as referências do canvas e a largura de 375 × 844. Usar o React Profiler para verificar que a edição evita renderizações de cartões com dados inalterados. Um teste ponta a ponta deve dividir R$ 100,01, ajustar as partes, recarregar e desfazer a divisão.

## Out of scope

| Excluded | Why |
| --- | --- |
| **Todas as parcelas**, seleção em lote e edição de uma série | A Spec 06 define o alcance sobre a série. Nesta entrega cada comando alcança uma ocorrência. |
| Lançamentos manuais, **Fora do cartão**, navegação entre faturas, visões por pessoa, mútuo acesso e edição de tipo | São jornadas próprias do roteiro ou do canvas. A base da Spec 05 é a Geral da fatura em aberto. |

## Assumptions

| Assumption | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Q1 · Recorte e fluxo visual | Usar **Dividir com** para gravar a metade direto, **Editar divisão** para ajustar, e editar somente a ocorrência selecionada. Incluir os estados de validação, falha e desfazimento. | É a jornada do canvas aplicada ao recorte da Spec 05. A Spec 06 entrega a escolha de alcance. | sim |
| Q2 · Estorno vinculado | Adotar a distribuição do critério 13. | Estende a associação da Spec 03 para duas pessoas e conserva o valor integral do crédito. | sim |
| Q3 · Mudança do valor ou da natureza no banco | Adotar o encerramento informado dos critérios 14–15. | A nova cobrança mantém uma distribuição íntegra sem recalcular automaticamente um acordo entre pessoas. | Adiado |

**Open questions:** nenhuma. Q3 volta se o caso ocorrer. A garantia sobre partes antigas em **Must never** depende dela e vale hoje só para os comandos, que conferem o valor exibido.

## Answers

Respostas do usuário em 21/12/2026.

| ID | Resposta |
| --- | --- |
| Q1 | “Como na proposta” |
| Q2 | “Proporcional às partes” |
| Q3 | “Não acho que aconteceria esse cenário, mas caso aconteça tratamos depois como fix.” |

## Differences from the source

| Source shows | Product shows | Confirmed |
| --- | --- | --- |
| Seletor de alcance antes de dividir e no diálogo de uma parcela | Edição na própria ocorrência. A escolha **Só esta parcela** ou **Todas as parcelas** entra na Spec 06. | Sim · Q1 |
| Quadros contextualizam a divisão com seleção em lote, navegação de mês, visões, lançamentos fora do cartão e outras ações do canvas | A Geral da fatura em aberto com as ações entregues nas Specs 01–04 e a divisão individual. Dados do canvas na verificação visual. | Sim · Q1 |

## Sources

- [Produto](../../../docs/produto.md#atribuição-e-divisão), [domínio](../../../docs/dominio.md#regras), [dados](../../../docs/dados.md#vínculos-e-edições-das-próximas-entregas) e [roteiro](../../../docs/entregas.md#sequência-de-specs) registram as regras e o recorte.
- [Atribuir uma compra](../atribuir-compra/spec.md) define elegibilidade, concorrência, escopo e vínculo de estorno. [Encontrar uma compra](../encontrar-compra/plan.md) define a consulta e os totais com filtro ativo.
- Canvas de referência da jornada. [Menu de responsável](../../../design/finny-canvas/project/Finny-2f-Menu-Pessoa.dc.html) · [Divisão](../../../design/finny-canvas/project/Finny-2b-Dividir.dc.html) · [Valor inválido](../../../design/finny-canvas/project/Finny-2e-Valor-Invalido.dc.html) · [Compra dividida](../../../design/finny-canvas/project/Finny-2g-Menu-Dividida.dc.html) · [Divisão aplicada](../../../design/finny-canvas/project/Finny-2o-Divisao-Aplicada.dc.html) · [Falha ao salvar](../../../design/finny-canvas/project/Finny-2p-Falha-Ao-Salvar.dc.html) · [Divisão de parcela](../../../design/finny-canvas/project/Finny-2r-Dividir-Parcela.dc.html)
