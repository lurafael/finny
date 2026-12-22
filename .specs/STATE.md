# STATE

## Decisions

### AD-001
- **Decision**: Na primeira Geral, a interface segue a composição do canvas para importar e conferir a fatura em aberto.
- **Reason**: Pergunta “O quadro Geral mostra controles de entregas futuras. Para a Spec 01, seguimos a composição do canvas com vencimento, atualização, Totais e lista por cartão, deixando calendário, visões por pessoa, busca, filtros, edição, Configurações, lançamento manual e Copiar resumo para fora deste recorte?” Resposta “Sim, só a jornada de importar e conferir”.
- **Trade-off**: A primeira entrega omite os controles e os dados de exemplo associados às demais jornadas do quadro.
- **Scope**: Spec 01, controles e composição da Geral.
- **Date**: 2026-12-21
- **Status**: AD-001 active

### AD-002
- **Decision**: Após uma falha total da atualização, a Geral mantém os últimos valores úteis quando eles existem.
- **Reason**: Pergunta “Se uma atualização falhar por completo depois de uma leitura útil, como a Geral deve tratar os valores já salvos?” Resposta “Mostrar os últimos valores com aviso de falha e data da última leitura útil”.
- **Trade-off**: A tela mostra valores anteriores com aviso e data. O estado sem valor fica reservado para a ausência de leitura útil.
- **Scope**: Spec 01, apresentação da falha de importação na Geral.
- **Date**: 2026-12-21
- **Status**: AD-002 active

### AD-003
- **Decision**: A entrada do Finny avisa quando a conta Google não tem acesso e mantém disponível a ação de entrada.
- **Reason**: Pergunta “Quando o Google confirmar uma conta sem acesso, como a entrada do Finny deve responder?” Resposta "Mostrar “Esta conta Google não tem acesso ao Finny” e manter “Entrar com o Google” disponível".
- **Trade-off**: A entrada recebe um aviso próprio para a recusa de acesso. A pessoa pode repetir o fluxo com outra conta.
- **Scope**: Entrada do Finny, AUTH-04.
- **Date**: 2026-12-21
- **Status**: AD-003 active

### AD-004
- **Decision**: A Geral oferece Sair no cabeçalho e retorna à entrada após o encerramento da sessão.
- **Reason**: Pergunta “O canvas deixou em aberto onde fica ‘Sair’. Como você quer que a ADM encerre a sessão na Geral?” Resposta "Botão “Sair” no cabeçalho da Geral, com retorno à entrada".
- **Trade-off**: A ação fica visível no cabeçalho da Geral.
- **Scope**: Navegação autenticada da Geral, AUTH-11.
- **Date**: 2026-12-21
- **Status**: AD-004 active

### AD-005
- **Decision**: O Finny guarda sessões revogáveis no SQLite e persiste as chaves dos cookies para preservar a sessão em reinícios de uma instância.
- **Reason**: Pergunta “Você aprova usar sessões revogáveis no SQLite, com as chaves dos cookies persistidas, para preservar o login em reinícios de uma instância do Finny?” Resposta "Aprovo sessões no SQLite com persistência após reinício".
- **Trade-off**: A instalação precisa conservar o banco e o diretório de chaves entre reinícios. O encerramento e a expiração continuam sob controle do servidor.
- **Scope**: Sessões autenticadas e operação em uma instância.
- **Date**: 2026-12-21
- **Status**: AD-005 active

### Spec 04 · Encontrar uma compra

| ID | Decision | Rationale | Status | Date |
| --- | --- | --- | --- | --- |
| AD-006 | A Geral oferece busca por descrição e valor, contagens, limpeza e as abas **Todos**, **Parcelados e recorrentes**, **Compras do mês** e **Estornos e encargos**. As ações já entregues continuam disponíveis. | À recomendação “Entregar busca por descrição e valor, contagens, limpeza e as abas **Todos**, **Parcelados e recorrentes**, **Compras do mês** e **Estornos e encargos**. Preservar as ações atuais da Geral e deixar os demais controles do canvas para suas entregas”, o usuário respondeu “confirmo”. | active | 2026-12-21 |
| AD-007 | Usar os dados fictícios do canvas nas fixtures de teste e na conferência visual. Verificar a jornada também em 375 × 844. A Geral em uso lê os dados persistidos da conta. | À recomendação “Usar os dados fictícios do canvas nos testes e conferir também a jornada em **375 × 844**”, o usuário respondeu “confirmo”. As capturas são reproduzíveis com fixtures. | active | 2026-12-21 |
| AD-008 | Manter o nome **Parcelados e recorrentes** e incluir as parcelas que já podem ser identificadas. O reconhecimento de cobranças recorrentes fica para uma etapa própria. | À recomendação “Manter o rótulo **Parcelados e recorrentes** do canvas e incluir nesta etapa as parcelas que o Finny já identifica. Hoje o modelo trata recorrências e compras avulsas da mesma forma. Recomendo definir a identificação de recorrências numa etapa própria”, o usuário respondeu “confirmo”. | active | 2026-12-21 |
| AD-009 | A API aplica os critérios de busca e categoria à lista de revisão e expõe os subtotais visíveis em campos próprios. Os valores integrais continuam nos campos financeiros existentes. | A decisão faz parte do [contrato do plano da Spec 04](features/encontrar-compra/plan.md#landing), aprovado pelo usuário com “aprovo”. | active | 2026-12-21 |

### Spec 05 · Dividir um lançamento

| ID | Decision | Rationale | Status | Date |
| --- | --- | --- | --- | --- |
| AD-010 | **Dividir com** grava a metade na hora, **Editar divisão** ajusta, e cada comando vale para uma ocorrência. | Q1 do [plano](features/dividir-lancamento/plan.md#answers), “Como na proposta”. | active | 2026-12-21 |
| AD-011 | O estorno ligado a uma compra dividida é distribuído na proporção das partes. | Q2, “Proporcional às partes”. | active | 2026-12-21 |
| AD-012 | A mudança bancária de valor ou natureza em uma compra dividida fica sem tratamento próprio. | Q3, “Não acho que aconteceria esse cenário, mas caso aconteça tratamos depois como fix.” | active | 2026-12-21 |

### Spec 06 · Editar todas as parcelas

| ID | Decision | Rationale | Status | Date |
| --- | --- | --- | --- | --- |
| AD-013 | A edição em série alcança parcelas já importadas e editáveis. Preserva os ciclos fechados e deixa as parcelas ausentes para revisão posterior. | Q1 do [plano](features/editar-todas-as-parcelas/plan.md#answers), “Já importadas e editáveis, com contagem”. | active | 2026-12-21 |
| AD-014 | A divisão aplica a proporção ao valor próprio de cada parcela. Um ajuste incompatível recusa o lote inteiro. | Q2 e Q3, “Manter a proporção em cada parcela” e “Bloquear diante de ajuste incompatível”. | superseded by AD-016 | 2026-12-21 |
| AD-015 | O desfazimento do aviso restaura todas as parcelas alteradas se as versões e a elegibilidade ainda coincidirem. Desfazer uma divisão pelo menu não pergunta e volta as parcelas divididas na mesma operação. | Q4, “Pode seguir com essas proteções”. | active | 2026-12-21 |
| AD-016 | Um modal único pergunta **Só esta parcela**, **Todas as parcelas** ou **Cancelar**, e a escolha grava na hora. Todas substitui o ajuste de cada parcela. **Dividir com** aplica metade, e **Editar divisão** vale só para a parcela aberta. | [Revisão do plano](features/editar-todas-as-parcelas/plan.md#revisão-de-2026-12-21), “Vamos voltar a simplicidade”. | active | 2026-12-21 |

### Spec 07 · Ver a fatura por pessoa

| ID | Decision | Rationale | Status | Date |
| --- | --- | --- | --- | --- |
| AD-017 | Usar o canvas para **Visão dos cartões**, **Todos os cartões** e vínculo em **Configurações**. As abas pessoais mostram os cartões vinculados no vencimento. O recorte da Spec 07 mantém a fatura em aberto e os controles de revisão já entregues. | À pergunta “O canvas também mostra calendário, limites, Copiar resumo, gastos fora do cartão e controles de acesso. Para a Spec 07, minha recomendação é seguir o desenho das abas, do filtro e de mover cartões, deixando esses outros controles para as etapas próprias. Confirma esse recorte do canvas?”, o usuário respondeu “Confirmo o recorte”. [Limites do recorte](features/fatura-por-responsavel/plan.md#out-of-scope) | active | 2026-12-21 |
| AD-018 | Entregar **Mover para** na primeira fatia e arraste entre responsáveis na terceira. A ordenação do Finny determina a posição dos cartões na coluna. | À pergunta “Em Configurações, o canvas deixa mover por menu e arrastar. Recomendo entregar primeiro o menu Mover para, depois permitir arrastar entre responsáveis na terceira fatia. A ordem dos cartões dentro de uma coluna segue a ordenação do Finny. Confirma?”, o usuário respondeu “Confirmo menu primeiro e arrastar entre responsáveis depois”. | active | 2026-12-21 |
| AD-019 | O vínculo atual é separado das atribuições de lançamentos e usa a identidade do cartão independente do ciclo. A migração para a Spec 07 começa com cartões sem responsável e mantém a distribuição financeira salva. | O vínculo precisa sobreviver à troca de vencimento sem reatribuir compras. [Persistência planejada](features/fatura-por-responsavel/plan.md#landing) | active | 2026-12-21 |
| AD-020 | O recorte por cartões usa evidência de leitura por ciclo de cartão. A data da última atualização da conta não confirma a leitura de um cartão omitido. | A revisão do plano encontrou casos em que uma atualização de outro cartão faria o valor anterior parecer recém-confirmado. [Cobertura do recorte](features/fatura-por-responsavel/plan.md#landing) | active | 2026-12-21 |
| AD-021 | Na aba de uma pessoa, **Totais** fica dentro do cartão da fatura, com até quatro colunas e um balão para as demais pessoas. A tabela **Totais** fica só na **Geral**. | O usuário escolheu no canvas a opção que mostra a divisão junto do valor que ela explica e pediu para manter a **Geral**. [Totais na aba](features/fatura-por-responsavel/plan.md#s2-escolher-os-cartões-exibidos-p1) | active | 2026-12-22 |
| AD-022 | **Fora do cartão** passa a se chamar **Pix e outros** no canvas. Nas abas de pessoa, ele divide uma faixa com **Parcelados e recorrentes** e **Compras do mês**, e **Ver** leva ao grupo na lista. O cartão da fatura é preto liso em todas as telas e na folha de estilo. | O usuário achou o nome anterior estranho e escolheu **Pix e outros** e a faixa. Specs anteriores mantêm o nome que valia na época. [Fatura de um responsável](../docs/guia-de-telas.md) | active | 2026-12-22 |
| AD-023 | A Spec 07 entrega a faixa pessoal de **Parcelados e recorrentes** e **Compras do mês** pelos valores atribuídos nos cartões selecionados. Limites e **Pix e outros** ficam para suas jornadas. **Últimas parcelas** volta ao planejamento de vencimentos, com distinção entre valores confirmados e estimados. | À proposta de entregar a faixa de duas colunas agora e adiar esses pontos, o usuário respondeu “ok siga como vc falou mas registre em algum lugar pra n esquecermos”. [Últimas parcelas](../docs/entregas.md#últimas-parcelas) | active | 2026-12-22 |
| AD-024 | A próxima rodada da Spec 07 entrega somente a S1 e termina com validação da jornada de vínculo. O canvas aprovado mais recente prevalece como referência visual e de interação dentro da fatia. | O usuário aceitou o repasse por fatia e pediu “que o fluxo siga certinho sabendo sempre o proximo passo sem perder nada” e “o canva tem prioridade pq acabei de ajustar ele la”. [Sequência e retomada](../docs/entregas.md#sequência-da-spec-07) | active | 2026-12-22 |

### Spec 07.1 · Organizar e classificar a fatura

| ID | Decision | Rationale | Status | Date |
| --- | --- | --- | --- | --- |
| AD-025 | Depois da S3, uma spec intermediária ordena os cartões por banco e responsável, separa os lançamentos por dia com o maior valor primeiro e permite trocar entre **Compra do mês** e **Recorrente**. A escolha do tipo vale também para as próximas cobranças da mesma loja no mesmo cartão. Até lá, a S2a, a S2b e a S3 mantêm a ordenação e a lista atuais do Finny, mesmo com o canvas já atualizado. | O usuário pediu a spec intermediária para começar a usar o Finny, viu a prévia e a regra do recorrente no chat e respondeu “Aplica no canva e nao esquece por favor de padronizar na folha de estilos”. [Recorte](../docs/entregas.md#organizar-a-lista-e-definir-o-tipo) | superseded by AD-026 | 2026-12-22 |
| AD-026 | Depois da S3, a 07.1 ordena os cartões por banco e responsável vinculado, separa os lançamentos por dia com o maior valor primeiro e limita a troca entre **Compra do mês** e **Recorrente** à compra selecionada. O menu informa **Vale só para esta compra.** S2a, S2b e S3 da Spec 07 mantêm a ordenação anterior. | À pergunta “Onde deve valer a troca de tipo? O canvas publicado diz que vale também para as próximas cobranças da mesma loja no mesmo cartão. Recomendo aplicar só à compra selecionada e ajustar o texto do menu no plano.”, o usuário respondeu “1- é isso msm, pode fazer assim”. [Diferenças em relação ao canvas](features/organizar-e-classificar-fatura/plan.md#differences-from-the-source) | active | 2026-12-22 |
| AD-028 | Na 07.1, a primeira parcela isolada sem a data original da compra fica no dia da transação. A lista usa só os grupos por dia e **Parcelas**, sem grupo **Sem data**. | A Pluggy exige a data da transação e não garante a data original. No banco local, as 1.020 parcelas importadas têm a data original, e nas 201 compras em primeira parcela ela é igual à da transação. À proposta de registrar essa conclusão, o usuário respondeu “Pode registrar”. [Critério ORG-04](features/organizar-e-classificar-fatura/plan.md#s1-organizar-a-lista-p1) | active | 2026-12-22 |
| AD-029 | Na lista, os cartões do mesmo banco e responsável seguem pelo maior subtotal, no lugar do final do cartão. Os cartões sem lançamentos ficam no fim da lista. Complementa a AD-026. | Com a fatura real, um cartão vazio apareceu antes de outro com valor. O usuário respondeu “n faz sentido olhar o numero final do cartao nao foi isso q eu especifiquei, é essa regra q vc falou agora por ultimo, altere por gentileza, dps vemos o layout ali”. [Critério ORG-01](features/organizar-e-classificar-fatura/plan.md#s1-organizar-a-lista-p1) | superseded by AD-030 | 2026-12-22 |
| AD-030 | Na lista, os cartões ficam agrupados por banco, com o maior total primeiro. Em cada banco, o maior subtotal vem primeiro, o responsável desempata e os cartões sem lançamentos ficam no fim do banco. Substitui a AD-029 e a ordem dos cartões da AD-026. | O usuário pediu “Maior subtotal, Responsavel, Banco” e “Os q estao sem ficam no final desse agrupamento NO BANCO”, e confirmou que o Itaú, de maior total, deve vir antes do Inter. [Critério ORG-01](features/organizar-e-classificar-fatura/plan.md#s1-organizar-a-lista-p1) | active | 2026-12-22 |
| AD-031 | A lista passa a ter um painel por banco que abre e fecha, com os cartões como botões e um cartão por vez. Todos os cartões são clicáveis, inclusive os vazios. **Compras** e **Parcelas** ficam separadas, a data aparece em destaque à esquerda e a lista começa com 8 lançamentos. | O usuário achou os cabeçalhos por dia poluídos e escolheu no chat a opção E, ajustada para listas grandes: “gostei mas queria q todos fossem clicaveis. mas fechamos assim, principalemnte com a data em destaque bonita ali”. [Critérios ORG-09 a ORG-15](features/organizar-e-classificar-fatura/plan.md#s1b-lista-por-banco-p1) | active | 2026-12-22 |
| AD-032 | Os testes seguem um [padrão](../docs/arquitetura.md#padrão-de-testes): arquivos da parte alterada durante o trabalho e suíte completa só no fechamento, perto de um minuto na interface. | A suíte da interface levou 8,4 minutos com a tela nova. O usuário pediu: “Implemente um padrão de testes e que sejam focados pra evitar isso, 7 minutos rodando uma suite é demais”. Os testes quebrados esperavam até 30 segundos e 8 navegadores disputavam a máquina. Nenhum teste foi removido. | active | 2026-12-22 |
| AD-033 | Na lista por banco, os cartões viram abas claras, e o banco com um só cartão mostra o final ao lado do nome. O menu **Compras** / **Parcelas** sai e as parcelas ficam no fim da lista. O tipo volta à coluna própria do canvas original. Cartões sem lançamentos não aparecem na lista. Substitui a AD-031 nesses pontos e a posição dos cartões vazios da AD-030. | No teste, o usuário rejeitou o cartão preto e o menu, aceitou “uma tab tranquilinha” e pediu o tipo no padrão do canvas. Depois respondeu “Sem lançamentos n precisa trazer. O resto esta bom”. [Critérios ORG-10 a ORG-13](features/organizar-e-classificar-fatura/plan.md#s1b-lista-por-banco-p1) | active | 2026-12-22 |

### Spec 07.2 · Lançamentos manuais e Pix e outros

| ID | Decision | Rationale | Status | Date |
| --- | --- | --- | --- | --- |
| AD-027 | Depois da 07.1 e antes da Spec 08, uma spec própria entrega juntos o cadastro manual, a coluna **Pix e outros** com **Ver** na faixa e o grupo na lista. | A AD-023 adiou **Pix e outros** sem lugar no roteiro. À pergunta “Quer que eu registre essa spec no roteiro, nessa posição?”, o usuário respondeu “ok aprovo ja testei td”. [Recorte](../docs/entregas.md#lançamentos-manuais-e-pix-e-outros) | active | 2026-12-22 |
| AD-034 | Na Geral, **Pix e outros** continua em um card ao lado da fatura e usa o mesmo componente da faixa das abas de pessoa, com **Ver** até o grupo na lista. A faixa com três colunas fica só nas abas de pessoa. | O usuário estranhou o card na Geral. Depois de ver que a faixa da AD-022 vale só para as abas, respondeu “precisa usar o msm componente com o ver”. [Geral](../design/finny-canvas/project/Finny-3-Geral.dc.html) | active | 2026-12-22 |

## Handoff

- **Spec 03**: [Atribuir uma compra](features/atribuir-compra/spec.md) implementada e verificada. Integrada à `main` pelo [PR #5](https://github.com/lurafael/finny/pull/5).
- **Spec 04**: [Encontrar uma compra](features/encontrar-compra/plan.md) implementada, revisada e integrada à `main` pelo [PR #6](https://github.com/lurafael/finny/pull/6), no commit `366d44b`. O plano registra as correções e a verificação com dados fictícios. A conferência com a fatura real segue pendente.
- **Spec 05** · Divisão implementada, conferida com a fatura real, revisada e integrada à `main` no commit `77c8c37`. No fechamento, passaram 176 testes do servidor, 83 de interface e o build da web. [Revisão](features/dividir-lancamento/review.md) · [PR #7](https://github.com/lurafael/finny/pull/7)
- **Spec 06** · Edição de todas as parcelas integrada à `main` pelo [PR #8](https://github.com/lurafael/finny/pull/8), no commit `bc18c7f`. Passaram 218 testes do servidor, 102 de interface e o build da web. Atribuir todas, dividir todas e desfazer foram conferidos com a fatura real. [Entrega](../docs/entregas.md#editar-todas-as-parcelas)
- **Spec 07** · [Ver a fatura por pessoa](features/fatura-por-responsavel/plan.md). S1 aprovada e integrada à `main` pelo [PR #9](https://github.com/lurafael/finny/pull/9), no commit `427dcfb`. S2a e S2b aprovadas e integradas à `main` pelo [PR #10](https://github.com/lurafael/finny/pull/10), no commit `c3ea4bd`. S3 aprovada e integrada à `main` pelo [PR #11](https://github.com/lurafael/finny/pull/11), no commit `7265506`.
- **Entrega da S2a** · [S2a · Filtrar os cartões da aba ativa](features/fatura-por-responsavel/plan.md#resultado-da-s2a), RESP-08 a RESP-14. Testada e aprovada pelo usuário em 2026-12-22. Na aba Gabi, manter só o Inter mostrou **1 de 2 cartões**, R$ 30,00 com R$ 110,00 como referência e só o Inter na lista, em 1280 × 900 e 375 × 844. Passaram 244 testes do servidor, 129 de interface e o build da web. [Entrega](../docs/entregas.md#s2a--filtrar-os-cartões)
- **Pendente na S1** · Conferir com a fatura real. Copiar `dados/finny.db` antes da primeira execução, que aplica a migração, e usar **Atualizar dados do banco** para datar a leitura de cada cartão. [Diferenças em relação ao quadro](features/fatura-por-responsavel/plan.md#resultado-da-s1)
- **Entrega da S2b** · [S2b · Apresentar o resumo pessoal](features/fatura-por-responsavel/plan.md#resultado-da-s2b), RESP-20 a RESP-23. Testada e aprovada pelo usuário em 2026-12-22, “ok aprovo ja testei td”. Com seis pessoas, a aba Você mostrou R$ 1.306,67 e **Mais 3** com R$ 133,70, em 1280 × 900 e 375 × 844. Passaram 252 testes do servidor, 137 de interface e o build da web. [Entrega](../docs/entregas.md#s2b--detalhar-o-resumo-da-pessoa)
- **Entrega da S3** · [S3 · Trocar e remover vínculos](features/fatura-por-responsavel/plan.md#s3-trocar-e-remover-vínculos-p1), RESP-15 a RESP-19, integrada à `main` pelo [PR #11](https://github.com/lurafael/finny/pull/11), no commit `7265506`. Implementada e aprovada pelo usuário em 2026-12-22, “confirmo”. Passaram 259 testes do servidor e 145 da interface com dados fictícios, além da checagem TypeScript e do build da web. Revisão independente do conjunto concluída, sem defeito de comportamento, com a aparência corrigida. [Revisão](features/fatura-por-responsavel/review.md) Falta conferir o arraste em um celular e com a fatura real. [Entrega](../docs/entregas.md#s3--trocar-e-remover-vínculos)
- **Entrega ativa** · [Spec 07.1 · Organizar e classificar a fatura](features/organizar-e-classificar-fatura/plan.md), S1, S1b e S2, na branch local `docs/spec-07-1-organizar-lista`. Implementada e em ajuste após o teste do usuário. O cartão vazio que aparecia como “Não chegou” na Geral foi [corrigido](../docs/entregas.md#correção--cartão-vazio-na-geral). Passaram 283 testes do servidor e 167 da interface com dados fictícios, além da checagem TypeScript e do build da web. [Lista por banco](../docs/entregas.md#s1b--lista-por-banco) · [Tipo](../docs/entregas.md#s2--editar-o-tipo-da-compra) · [Revisão](features/organizar-e-classificar-fatura/review.md)
- **Decisão pendente** · Definir com o usuário quando uma cobrança pendente antiga deixa de contar. As do Inter e do Santander ainda deixam a Geral parcial.
- **Next step** · O layout ajustado da lista está [aprovado e especificado](features/organizar-e-classificar-fatura/plan.md#correções-no-teste-do-usuário) (AD-033), com o canvas e as capturas atualizados. O código ainda mostra a versão anterior. Implementar a partir de `ListaPorBanco.tsx`, `CartaoDaFatura.tsx` e `MenuDoTipo.tsx` e rodar as suítes. Depois, o usuário reinicia o Finny e confere com a fatura real. A migração cria `tipos_lancamento` nessa abertura, por isso convém copiar `dados/finny.db` antes. Com o aceite, abrir o PR da 07.1 quando ele autorizar.
- **Depois da 07.1** · Spec 07.2, [Lançamentos manuais e Pix e outros](../docs/entregas.md#lançamentos-manuais-e-pix-e-outros), ainda sem plano (AD-027).
- **Roadmap**: A Spec 11, **Animar a interface conforme o canvas**, está prevista após a Spec 10. [Sequência de entregas](../docs/entregas.md#sequência-de-specs)

## Testing

O Finny verifica as regras no servidor e as jornadas na interface. A profundidade de cada entrega segue os [critérios de verificação](../docs/arquitetura.md#verificação-para-as-specs).

| Camada | Teste | Local |
| --- | --- | --- |
| Domínio e casos de uso | xUnit com casos nomeados pelo ID do requisito, valores de fronteira e origens simuladas. | `api/tests/Finny.Tests` |
| API e persistência | xUnit com `WebApplicationFactory`, transporte Pluggy fictício e SQLite temporário por cenário. | `api/tests/Finny.Tests` |
| Geral | Playwright com o Chrome local em sessão de teste, respostas da API controladas, larguras do canvas e uma largura estreita. | `web/tests` |

Nas specs que usam IDs de requisito, o nome do teste inclui o ID, como `FAT-09 mantém a identidade na reimportação`. Os comandos para a Spec 01 estão em seu [plano de implementação](features/importar-fatura-aberta/tasks.md). O build da web inclui a checagem TypeScript.
