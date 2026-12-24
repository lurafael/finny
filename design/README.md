# Design do Finny

[Índice do Finny](../README.md) · [Guia de telas](../docs/guia-de-telas.md)

O canvas fica no claude.ai e é privado: abre só com a conta de quem o criou.

**[Abrir o canvas: Finny, Geral e Configurações](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5)**

## Páginas

As telas estão divididas em seis páginas. Troque de página pelo nome no canto superior esquerdo ou abra direto:

| Página | O que tem |
| --- | --- |
| [Folha de estilo](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-folha) | Cores, tipografia, espaços e todos os componentes, com nome e props para o React. |
| [Geral e meses](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-g) | Fatura em aberto, banco fechado, mês seguinte, visões por responsável, limites e falhas de leitura. |
| [Revisão na Geral](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-r) | Tabs, busca, seleção em lote, menu do responsável e divisão. |
| [Configurações e acesso](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-c) | Arrastar cartões, dar acesso, editar responsável e contas compartilhadas. |
| [Lançamentos manuais](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-m) | Adicionar no cartão, parcelado, Pix e recorrente. |
| [Login](https://claude.ai/artifact/SNnRVh4a6497UygEkK8oM5#page-l) | Entrar com o Google, espera, falhas, sessão terminada e conta sem cartões. |

Para usar uma tela, clique no ▷ ao lado do nome dela.

## Arquivos

| Caminho | Conteúdo |
| --- | --- |
| [finny-canvas/project](finny-canvas/project) | Cópia local do canvas: quadros, `finny.js` (comportamento), `finny.css` (estilo) e `canvas.json` (páginas e posições). |
| [quadros](quadros) | Gerador dos quadros. Comece por [quadros.cjs](quadros/quadros.cjs), a lista de telas. A folha de estilo está em [design-system.cjs](quadros/design-system.cjs). |
| [serve-preview.mjs](serve-preview.mjs) | Abre os quadros no navegador, em `http://127.0.0.1:4192`. |

As capturas das specs registram estados de conferência. Se houver uma versão aprovada mais recente do quadro no canvas online, ela é a referência da interface para a rodada ativa. Atualize as referências afetadas no plano conforme o [fluxo do projeto](../AGENTS.md#fluxo-de-trabalho).

## Como mudar uma tela

1. Edite o `finny.js`, o `finny.css` ou os arquivos de `quadros`. O HTML dos quadros é gerado, então mudança feita à mão nele se perde.
2. Na raiz do Finny, gere de novo:

   ```powershell
   node design/quadros/gerar.cjs
   ```

3. Confira no navegador:

   ```powershell
   node design/serve-preview.mjs
   ```

4. Se a altura de uma tela mudou, atualize `quadros/alturas.json` e gere outra vez. O canvas corta quadros acima de 8.000 px.
5. Antes de enviar, compare o `canvas.json` online com o local. O gerador conserva a ordem dos quadros, as notas e o tamanho ajustado à mão do quadro 3j, e refaz as posições dos demais.
6. Envie os arquivos alterados para o canvas. Ele não se atualiza sozinho.
