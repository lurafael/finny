# Spec 03 · Design

**Spec**: [Atribuir uma compra](spec.md)
**Status**: Proposta para aprovação.
**Reviewed**: review.md

## Architecture Overview

Guardar a edição financeira separada da cobrança bancária, com vínculo pelo ID interno canônico. A importação continua dona dos campos bancários e a consulta combina as duas fontes. Esta estrutura evita que a gravação da Pluggy apague uma atribuição e deixa espaço para evoluir a edição na Spec 05. Usar o mesmo SQLite, a mesma conta e a mesma sessão ADM.

```mermaid
sequenceDiagram
    participant G as Geral
    participant H as API
    participant A as Aplicação
    participant B as SQLite
    G->>H: Atribuir responsável à ocorrência
    H->>A: ContaLocal do servidor, ID, versão e escolha
    A->>B: Validar recorte e gravar em uma transação
    B-->>A: Gravação confirmada
    A->>B: Ler fatura e atribuições no mesmo recorte
    H-->>G: Fatura pronta para exibição
```

## Code Reuse Analysis

| Ponto existente | Como entra no fluxo |
| --- | --- |
| [Geral.tsx](../../../web/src/features/geral/Geral.tsx), [fatura.ts](../../../web/src/shared/api/fatura.ts) e [cliente.ts](../../../web/src/shared/api/cliente.ts) | Estender a linha, os dados de Totais e a coordenação das gravações. Usar os tipos OpenAPI gerados e o cancelamento da montagem autenticada. Adaptar o cliente privado para enviar JSON com o token antifalsificação já usado nas escritas e permitir distinguir o conflito de outras falhas. |
| [FaturaController.cs](../../../api/src/Finny.Api/FaturaController.cs) e [Program.cs](../../../api/src/Finny.Api/Program.cs) | Novo POST na mesma superfície privada da fatura. O middleware já protege operações POST de outra origem. A conta vem da resolução existente no servidor. |
| [FaturaAberta.cs](../../../api/src/Finny.Application/FaturaAberta.cs) e [LeiturasFatura.cs](../../../api/src/Finny.Infrastructure/LeiturasFatura.cs) | Reutilizar a seleção de vencimento e as condições de inclusão da ocorrência. Ler responsáveis e atribuições em lote na mesma transação da leitura existente. |
| [EstornosParcelados.cs](../../../api/src/Finny.Application/EstornosParcelados.cs) | Reusar a chave de identidade já aplicada ao grupo de estorno. A projeção usa a ocorrência contabilizada e o número da parcela para resolver ATR-16..17. |
| [ConciliarCobrancas.cs](../../../api/src/Finny.Application/ConciliarCobrancas.cs) e [BancoFinny.cs](../../../api/src/Finny.Infrastructure/BancoFinny.cs) | Preservar a origem do ID interno e usar o padrão de mapeamento e migrações atual. |

## Components

### Aplicação e API

- Adicionar um caso de uso de atribuição na aplicação. A elegibilidade usa o mesmo vencimento, o mesmo conjunto de ciclos abertos e a mesma inclusão por cartão da consulta. A ocorrência também precisa ser uma compra bancária positiva contabilizada. Resolver e validar todos os IDs no escopo da conta antes de gravar.
- Usar `POST /api/faturas/aberta/lancamentos/{id:guid}/atribuicao` com JSON `{ versao, responsavelId?, nome? }`. Exigir exatamente um entre `responsavelId` e `nome`. No seletor, **Você** usa o GUID vazio, reservado e implícito dentro da conta. Validar a sessão ADM separadamente da resolução da `ContaLocal`. Na decisão entre item conhecido e inexistente, reconhecer também os IDs das sugestões atuais geradas pelo cálculo de estorno no recorte da conta. A validação de nome retorna HTTP 400 com Validation Problem Details e `errors.nome`. A Geral usa essa chave para mostrar a mensagem junto ao campo e usa o aviso de linha para falhas gerais.
- Responder com a mesma representação de `GET /api/faturas/aberta`. Acrescentar à raiz `responsaveis` (opções com `id` e `nome`) e `totaisPorResponsavel` (opção, `categorias` alinhadas às colunas da fatura e `valor` com decimal e texto formatado). Cada linha recebe o nome do responsável quando aplicável. Linhas editáveis também recebem `atribuicao` com `responsavelId` e `versao`. Mostrar **Vários responsáveis** no resumo do grupo quando suas linhas contabilizadas pertencerem a pessoas diferentes. Escrever o novo contrato no snapshot OpenAPI e regenerar os tipos pelo comando da web.
- Somar centavos no servidor a partir das ocorrências contabilizadas no recorte. Manter encargos em **Você**. Montar as células de cada responsável na ordem das categorias do rodapé, incluindo valores zero. Quando uma categoria tem totais individuais que se cancelam, conservar a coluna com zero no rodapé para expor a distribuição. Quando existe valor conhecido, incluir **Você** mesmo se o subtotal for zero e incluir outros responsáveis com pelo menos uma ocorrência contabilizada no recorte, inclusive se o líquido for zero. Ordenar **Você** primeiro, depois por nome com desempate por ID. Sem valor conhecido, devolver a lista de totais vazia e preservar a apresentação atual de indisponibilidade.

### Geral

- Manter o texto do responsável na coluna existente e oferecer um botão apenas em linha editável. No grupo, abrir o detalhe pela ação existente e editar ali. Usar um menu acessível por teclado com indicação da escolha atual e rolagem própria quando necessário. O cadastro expõe campo **Nome**, **Adicionar** e **Cancelar**, com foco inicial no campo. Exibir a validação no campo e manter o texto digitado ao corrigir.
- Estado de abrir e fechar fica na linha. A Geral coordena atribuição, ajuste manual e atualização bancária para aplicar uma resposta financeira de cada vez na mesma aba. Enquanto aguarda, manter lista e Totais montados com os dados confirmados. Usar anúncio acessível para salvamento e falha. Ao perder a sessão, descartar respostas pendentes pelo tratamento de autenticação existente.
- Em conflito, consultar a fatura e pedir nova escolha. Em timeout, falha de transporte ou resposta HTTP 5xx, consultar a fatura porque a gravação pode ter sido confirmada antes de a resposta falhar. Quando a versão avançou, usar a projeção retornada. Se ela mostra o destino solicitado, exibir a edição confirmada. Se mostra outra escolha, pedir revisão. Se a versão ainda é a anterior, conservar a indicação de indeterminação. A ADM pode consultar de novo ou repetir explicitamente a mesma escolha com a mesma versão. A guarda de versão impede dois efeitos ou a sobrescrita de uma escolha posterior. Se a linha saiu do recorte, mostrar a fatura atual e avisar que a compra saiu da fatura em aberto.
- Em 375 px, incorporar o seletor à linha sem abrir rolagem horizontal da página. Em 1.280 px, manter os alinhamentos atuais de Lançamento, Valor, Tipo e Responsável. Conservar leitura e foco em lista longa e quando o menu abrir perto da borda.

| Estado da linha | Apresentação |
| --- | --- |
| Menu fechado | Nome do responsável com o mesmo tratamento visual da coluna existente e indicação de que a ação abre um menu nas compras elegíveis. |
| Menu aberto | **Você** primeiro, responsáveis cadastrados em seguida e **Adicionar responsável** depois da lista. Escape fecha o menu. |
| Cadastro | **Nome**, **Adicionar** e **Cancelar** na interação aberta pela linha. A validação aparece junto ao campo. |
| Gravação em andamento | A linha não mostra carregamento. **Salvando…** é anunciado só ao leitor de tela. A distribuição anterior continua visível. |
| Versão vencida | Mostrar o estado confirmado pelo servidor e **A atribuição mudou. Revise a compra e tente de novo.** |
| Resultado indeterminado | Mostrar **Não deu para confirmar a alteração.** e a ação **Conferir alteração** se a consulta automática falhar. |

## Data Models

| Dado | Chave e regras |
| --- | --- |
| `responsaveis` | `ContaId`, `Id`, `Nome`, `NomeNormalizado`. Chave `(ContaId, Id)` e unicidade de `(ContaId, NomeNormalizado)`. A chave de nome usa NFC, trim e caixa invariante, com comparação ordinal. Preservar grafia e acentos da primeira criação. **Você** vem da conta autenticada e não exige linha prévia. |
| `atribuicoes_lancamento` | Chave `(ContaId, LancamentoId)`, referência composta ao ID canônico da cobrança e referência composta ao responsável quando preenchido. `ResponsavelId` nulo indica **Você**. `Versao` é um inteiro de edição, zero antes da primeira gravação. Preservar a linha e a versão depois de voltar a **Você**. |

Usar migração aditiva. O backfill é implícito pela ausência de atribuição. Usar uma chave alternativa composta na cobrança se necessária para a integridade referencial. A edição nunca cria nem move uma cobrança.

Executar validação do recorte, resolução ou criação do responsável e atualização condicional da atribuição na mesma transação SQLite. Usar escrita condicional pela versão ou token de concorrência, mais a unicidade da primeira edição. Em corrida de cadastro, reaproveitar o responsável único e revalidar a versão antes de escrever. Tratar erro de disputa do SQLite com reavaliação curta e limitada da operação para devolver o resultado sem duplicidade. Retornar conflito para edição sobre versão vencida. Repetir o mesmo responsável atual com versão válida preserva a versão. Uma transação que já confirmou pode preceder uma falha de resposta, por isso a tela volta à consulta em caso indeterminado.

## Must never

| # | Mechanism |
| --- | --- |
| N1 | A atribuição escreve apenas na edição local. A projeção distribui cada ocorrência por um destino, com a mesma base de centavos da fatura. |
| N2 | Atribuição ligada ao ID canônico e segregada dos campos gravados pelo importador. |
| N3 | Autorização ADM padrão, proteção de origem e antifalsificação, conta definida no servidor, filtros e vínculos compostos no SQLite. |
| N4 | Versão crescente com comparação na gravação, inclusive ao voltar para **Você**. |
| N5 | Cadastro e edição na mesma transação. A consulta da fatura lê os valores e as edições em uma transação de leitura. |

## Risks & Concerns

| Concern | Mitigation |
| --- | --- |
| Um grupo de estorno pode reunir parcelas diferentes, e o ID da linha de resumo pode coincidir com o da primeira compra. | A linha do grupo fica sem ação. A projeção de crédito avalia cada ocorrência com chave mais número da parcela e conta débitos e créditos do par antes de atribuir. |
| Reimportação pode mudar o ID externo, fechar o ciclo ou mudar quais referências são conciliáveis. | Testar alteração de referência com o mesmo ID canônico, preservação em leitura parcial e recusa de edição após o fechamento. |
| Respostas de gravação e de atualização podem chegar fora de ordem. | Coordenar as operações da aba junto ao estado que aplica a resposta e manter a versão como guarda entre abas. |
| Dados financeiros e nomes podem vazar em erros e capturas. | Usar Problem Details com metadados operacionais sem nome, valor ou descrição. Usar fixture fictícia nas provas. |

## Tech Decisions

| Decision | Choice | Rationale |
| --- | --- | --- |
| Edição embutida na cobrança ou tabela própria | Tabela própria, uma atribuição por ocorrência. | Separa dado bancário e decisão da ADM e evita que rotinas de importação escrevam a atribuição por acidente. |
| Atualização parcial do cliente ou projeção completa | Mesmo DTO de consulta como resposta da gravação. | Mantém subtotais, linhas, cobertura e lista no mesmo recorte. |
