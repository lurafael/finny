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

## Handoff

Spec 01 concluída. Correções de layout verificadas nos seis quadros do canvas. Build e 33 testes passaram. Leitura real em localhost com cobertura parcial e reabertura da fatura persistida verificadas durante a entrega.

## Testing

Proposta para a primeira base executável do Finny. A profundidade segue a [arquitetura](../docs/arquitetura.md#verificação-para-as-specs). O projeto de testes e os manifests entram na primeira etapa.

| Camada | Teste | Local |
| --- | --- | --- |
| Domínio e casos de uso | xUnit com casos nomeados pelo ID do requisito, valores de fronteira e origens simuladas. | `api/tests/Finny.Tests` |
| API e persistência | xUnit com `WebApplicationFactory`, transporte Pluggy fictício e SQLite temporário por cenário. | `api/tests/Finny.Tests` |
| Geral | Playwright com o Chrome local em sessão de teste, respostas da API controladas, larguras do canvas e uma largura estreita. | `web/tests` |

O nome exibido pelo executor começa com o ID, como `FAT-09 mantém a identidade na reimportação`. Os comandos que publicam esses nomes ficam no [plano da Spec 01](features/importar-fatura-aberta/tasks.md). A checagem TypeScript faz parte do build da web.
