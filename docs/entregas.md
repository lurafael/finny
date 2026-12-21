# Entregas

[Índice do Finny](../README.md)

## Sequência proposta

| Spec | Resultado verificável |
| --- | --- |
| 01 · Ver a fatura em aberto na Geral | Ler as cobranças da Pluggy, gravar a leitura e abrir a tela inicial com situação da fatura, **Totais** e lançamentos agrupados por cartão. As compras entram como **Você**. |
| 02 · Revisar lançamentos na Geral | Usar a busca e os filtros da lista, incluindo **Parcelados e recorrentes** e **Compras do mês**. Atribuir responsáveis, dividir e desfazer na própria lista. **Totais** reflete a edição salva no Finny. |
| 03 · Configurar cartões e abrir a visão por responsável | Vincular um responsável a cada cartão em **Configurações** e abrir a fatura em aberto com o recorte da pessoa. |
| 04 · Conferir faturas fechadas | Navegar por vencimento e comparar o valor oficial com o detalhamento persistido do mesmo ciclo. |
| 05 · Compartilhar cartões com acesso controlado | Conceder e revogar leitura ou edição por cartão e validar o acesso pelo servidor antes de disponibilizar a aplicação para outras pessoas. |

## Sugestão para a primeira spec

Começar por uma leitura completa do início ao fim. A pessoa importa a fatura em aberto, vê o vencimento e a cobertura dos dados, confere o total e abre a lista dos cartões ali mesmo. A consulta da tela usa a leitura persistida. Os exemplos e testes usam uma origem fictícia compatível com o comportamento observado no piloto.

O [guia de telas](guia-de-telas.md) registra a mudança de canvas que dá base a essa primeira spec. As specs começarão após a escolha do recorte e serão publicadas no índice do projeto.
