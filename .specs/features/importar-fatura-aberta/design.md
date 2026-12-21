# Importar a fatura em aberto · Design

**Spec** [Importar a fatura em aberto](spec.md)
**Status** Proposta para implementação

## Architecture Overview

O monólito modular já definido na [arquitetura do Finny](../../../docs/arquitetura.md) hospeda a Geral e a API em loopback. O React consulta a leitura local e aciona a atualização. A aplicação controla importação, conciliação, recorte e totais. A infraestrutura adapta a Pluggy e persiste em SQLite com EF Core.

O `POST` aguarda uma atualização por conta, com prazo limitado nas chamadas externas. Uma fila durável exigiria armazenamento e consulta de tarefas, recuperação após reinício e mais estados na tela. Para a operação local sob demanda, o resultado da própria chamada atende à jornada aprovada. A leitura externa ocorre antes da transação de gravação.

```mermaid
sequenceDiagram
    actor Pessoa
    participant Geral
    participant API
    participant Aplicacao as Aplicação
    participant Pluggy
    participant SQLite
    Pessoa->>Geral: Abre a Geral
    Geral->>API: GET /api/faturas/aberta
    API->>Aplicacao: ConsultarFaturas
    Aplicacao->>SQLite: Consultar o recorte e sua cobertura
    SQLite-->>Geral: Leitura persistida, via API
    opt Primeira leitura ou atualização solicitada
        Geral->>API: POST /api/pluggy/atualizacoes
        API->>Aplicacao: ImportarCobrancas por conta
        Aplicacao->>Pluggy: Ler conexões configuradas
        Pluggy-->>Aplicacao: Páginas e resultado por origem
        Aplicacao->>SQLite: Conciliar e gravar em uma transação
        Aplicacao-->>Geral: Resultado da tentativa e leitura, via API
    end
```

## Code Reuse Analysis

| Referência | Uso |
| --- | --- |
| [Piloto, leitura Pluggy](../../../../piloto-pluggy/conferir.ts) | Reaproveitar os formatos e o comportamento observado de contas, faturas e transações como referência para o adaptador C#. |
| [Piloto, composição da fatura](../../../../piloto-pluggy/fatura.ts) | Aproveitar os cenários de vencimento, cartão adicional, final ausente e cobertura na preparação das origens simuladas. |
| [Canvas local](../../../design/README.md) | Usar folha de estilo, composição e referências visuais da Geral. O contrato da API fornece dados reais e valores calculados para os estados que os quadros ilustram. |
| `finny-legacy` | Usar as convenções do projeto de testes xUnit, do host HTTP de testes e da geração de tipos como referência. |

## Components

| Componente e local | Interface e responsabilidade |
| --- | --- |
| `api/src/Finny.Api` | Controllers traduzem os contratos HTTP para `ConsultarFaturas` e `ImportarCobrancas`. Um provedor local identifica a conta. A composição configura loopback, tratamento de erros, configuração da Pluggy e OpenAPI. |
| `api/src/Finny.Application` | Os casos de uso aceitam a conta tipada, consomem interfaces de leitura da origem, persistência e relógio e retornam a projeção da Geral. A coordenação de atualizações mantém uma operação em andamento por conta. |
| `api/src/Finny.Domain` | Identificadores e valores tipados, classificação de cobranças, evidência de ciclo, identidade da ocorrência e cálculo em centavos. |
| `api/src/Finny.Infrastructure` | `HttpClient` normaliza metadados e valores e devolve páginas válidas mais a cobertura alcançada. EF Core faz as consultas e gravações em SQLite. |
| `web/src/features/geral` | A página consome a projeção tipada e usa componentes para vencimento, cobertura, **Totais** e cartões. O estado em trânsito pertence à ação. Enquanto o `POST` aguarda, a página mantém a projeção atual e descarta respostas antigas. |
| `web/src/shared/api` | Cliente HTTP e tipos gerados do OpenAPI. O contrato comum identifica a situação da tentativa, o período, os instantes relevantes, as origens e seus motivos de cobertura, as linhas e seus totais. O resultado do `POST` entrega a mesma projeção atualizada do `GET`. |

## Data Models

O [modelo relacional do Finny](../../../docs/dados.md#esquema-relacional-inicial) orienta a migração. `contas_finny` delimita todas as consultas e gravações. A identidade canônica do lançamento fica separada das referências Pluggy já observadas. Os cartões usam a combinação de conta de crédito e final mascarado, com um agrupamento próprio na conta de crédito quando o final é desconhecido.

| Informação | Persistência e restrições |
| --- | --- |
| Fatura e lançamento | ID interno estável e vínculo à conta de crédito. Chaves e relacionamentos impedem cruzar contas. A atribuição inicial **Você** é uma projeção do servidor até existir suporte a edição. |
| Referências da origem | Unicidade da referência Pluggy por conexão, com alternativa apontando para a mesma ocorrência. Um identificador de instituição só vale para associação inequívoca na mesma conta de crédito. |
| Pendências | Registro único por referência no escopo da conexão, com os dados normalizados necessários à próxima tentativa e o motivo de ciclo ou identidade. A promoção para lançamento e a remoção da pendência acontecem na mesma transação. |
| Cobertura | Estados por origem e ciclo. A tentativa atual e a última leitura útil têm instantes separados. Um estado persistido depois de falha total mantém o recorte da última leitura útil. |

## Import and query

1. Para cada conexão configurada, o adaptador lê contas, faturas e transações nas APIs paginadas. Registra por conta de crédito se completou a listagem. Cursor inválido ou repetido, limite, tempo esgotado e resposta inválida viram falha da origem afetada. A configuração vem do servidor. O cliente mantém a chave de sessão de API enquanto válida.
2. A aplicação normaliza cada item válido e usa o vínculo oficial quando presente. O mês previsto identifica candidato a ciclo em aberto quando a listagem de faturas da conta permite excluir um ciclo fechado nesse mês. Um `billId` desconhecido indica evidência incompleta. A projeção tem um mês comum ao recorte e mantém a data de vencimento de cada ciclo quando conhecida.
3. A aplicação agrupa os candidatos antes de conciliar. Primeiro usa referência conhecida, depois identidade da instituição e por fim correspondência única no conjunto novo e no persistido. A etapa por atributos exige cartão conhecido, evidência de listagem completa e validação de que o ID antigo deixou de aparecer. A comparação usa a descrição de origem quando disponível e normaliza espaços, caixa e diacríticos.
4. Uma gravação transacional associa referências, atualiza lançamentos ou pendências e registra cobertura. A projeção lê um único recorte persistido e calcula os valores sobre o mesmo conjunto que alimenta a lista. A data e o ID quebram empates na ordenação das linhas. A consulta percorre conjuntos do recorte, sem uma ida ao banco por cartão ou lançamento.
5. A aplicação separa o resultado da tentativa da disponibilidade dos dados persistidos. A Geral combina a projeção com o estado da requisição em andamento para apresentar a primeira leitura ou a atualização com valores anteriores. Zero tem valor monetário e só aparece quando a cobertura sustenta o resultado.

## Must never

| # | Mechanism |
| --- | --- |
| N1 | Associação canônica antes da totalização, unicidade por conexão, pendências fora da projeção, coordenação por conta e gravação transacional. |
| N2 | Gravação incremental dos itens válidos. Omissão de origem mantém os registros prévios. Cobertura e última leitura útil são registradas separadamente. |
| N3 | A projeção deriva disponibilidade da evidência de ciclo e cobertura antes de montar os campos monetários. Valor ausente e zero são representações distintas no contrato. |

## Risks & Concerns

| Concern | Location | Impact | Mitigation |
| --- | --- | --- | --- |
| Seleção de mês e tolerância a falhas estão no mesmo fluxo no piloto. | [conferir.ts](../../../../piloto-pluggy/conferir.ts) | A mistura dificulta verificar a cobertura e resolver períodos quando uma página falha. | O adaptador informa cobertura e fatos de origem. O caso de uso escolhe o ciclo com testes independentes da Pluggy. |
| Campo previsto ou final do cartão pode faltar. | [Campos da Pluggy](https://v2.docs.pluggy.ai/en/reference/transaction/transactions-retrieve) | Atribuir cartão ou vencimento por suposição muda totais. | Agrupar finais ausentes no escopo correto e registrar pendência quando falta evidência do ciclo. |
| Cancelar a requisição HTTP de uma aba pode interromper outra que aguarda a mesma operação. | Coordenação em `Finny.Application` | A tentativa pode terminar antes da gravação ou ser repetida. | Separar o cancelamento de cada espera HTTP do prazo da operação compartilhada. Limpar a operação registrada ao concluir, inclusive em erro. |
| Falha em gravação ou resposta externa inválida pode carregar dados de origem em mensagens de exceção. | `Finny.Api` e adaptador Pluggy | Dados sensíveis podem aparecer no diagnóstico. | Mapear erros para categorias e registrar metadados operacionais e identificador de correlação. Os testes exercitam a resposta pública. |

## Verification

Os testes C# usam SQLite temporário e respostas HTTP Pluggy simuladas. A suíte do navegador usa estados controlados do contrato para exercitar transições e capturar a composição. A verificação local com origem real percorre a jornada pela mesma Geral. As referências de layout e as diferenças aprovadas estão na [spec](spec.md).
