# Prompt para o Claude · Atualizar o canvas do Finny

Atualize o protótipo completo do Finny em `design/finny-canvas/project/`. Leia `canvas.json`, `finny.css`, `Main.dc.html` e todos os quadros `Finny-*.dc.html` antes de editar. Use `docs/produto.md`, `docs/dominio.md`, `docs/dados.md`, `docs/guia-de-telas.md` e `docs/entregas.md` como referência de produto. Preserve a identidade visual do Finny, com tipografia, cores, cartões, ícones, valores tabulares e padrões de interação já definidos.

Entregue as mudanças no canvas e no CSS do protótipo. Use dados fictícios. Mantenha o trabalho local, sem push, publicação ou deploy.

## 1. Organize a nova navegação

O percurso principal é **Geral → revisar e editar um lançamento na própria Geral → conferir Totais na mesma tela**.

- **Geral** é a tela inicial e abre na fatura em aberto. Na navegação principal ficam **Geral** e **Configurações**. Remova **Transações** como destino separado. A tela atual de Transações passa a ser o modelo da lista embutida na Geral.
- Preserve o seletor de vencimento e o seletor **Geral / Você / Gabi / Mãe**. Use um rótulo que identifique esse seletor como uma visão dos cartões. As abas por pessoa usam a mesma estrutura, com os cartões vinculados à pessoa. Deixe evidente qual aba e vencimento estão selecionados.
- Revise todos os links **Ver**, **Ver todas**, **Voltar**, **Cancelar**, **Fechar**, **Mudar seleção** e os links de aviso. Quando o destino for a lista de lançamentos, leve à seção ou à compra dentro da mesma Geral. Ao fechar um menu ou modal, preserve vencimento, visão, filtros, posição da lista e foco no controle que o abriu.
- A navegação principal deve representar somente destinos reais do novo desenho. Atualize nomes e destinos no design system e em todas as variantes, incluindo os fundos atrás de modais.

## 2. Gere uma única Geral com Totais e lançamentos

### Preserve o topo

- Use o topo de `Finny-3-Geral.dc.html` até o quadro **Quanto cabe a cada um**, que passa a se chamar **Totais**. Preserve o seletor de vencimento, o bloco de fatura, a informação da leitura e os avisos pertinentes. Mantenha **Fora do cartão** como valor separado do total da fatura nos quadros que demonstram essa jornada.
- Preserve a estrutura de **Totais** do canvas completo. Mostre os totais por responsável e as colunas que existirem no cenário demonstrado. A primeira entrega está centrada na fatura em aberto e na consulta dos lançamentos. Edição, classificação, Configurações, histórico e compartilhamento entram nas entregas seguintes descritas em `docs/entregas.md`.
- **Totais** reflete o que foi salvo nos lançamentos do Finny. A Pluggy abastece as cobranças, estornos e dados de fatura. Uma edição salva aparece na própria página, sem depender de atualizar a Pluggy.
- Toda compra começa com **Você**. Remova a linha **Sem responsável** de Totais para compras e corrija o aviso que diz que as compras de um cartão novo ficam sem atribuição. O cartão pode estar **Sem responsável**, com o selo junto ao nome no cabeçalho da seção e referência a Configurações. As compras dele aparecem como **Você** desde o início.

### Substitua o conteúdo abaixo de Totais

- Use a lista completa de `Finny-2-Revisao.dc.html` e a captura enviada pelo usuário como referência. Traga os blocos por cartão com cor do banco, bandeira quando conhecida, final mascarado, quantidade, subtotal e tabela de lançamentos. Copie a estrutura de busca, filtro e revisão da tela de Transações. Remova a duplicação com **Compras recentes** e as listas resumidas de categorias que hoje aparecem embaixo.
- Na área marcada em vermelho na captura, hoje ocupada por **Revise os lançamentos**, coloque os controles de **Parcelados e recorrentes** e **Compras do mês**. Ao mudar a categoria, filtre a mesma lista agrupada por cartão, sem criar uma segunda lista. Garanta acesso a estornos, créditos e encargos na lista completa e nos filtros.
- Preserve as colunas de lançamento, valor, tipo e responsável. No cabeçalho da tabela use **Responsável**. Na célula, mostre **Você**, o responsável selecionado ou os nomes da divisão. O botão da célula abre o menu de atribuição. Exiba parcelas com sua posição, como **4/10**, junto aos dados que ajudam a identificar a compra.
- Revise a barra de filtros com busca por lançamento, filtro por tipo, recorte visual quando aplicável e ações de seleção em lote. Se a busca ou um filtro reduzir a lista, deixe claro qual subtotal corresponde ao que está visível. O total da fatura permanece identificável como total do vencimento e dos cartões da visão.
- Inclua exemplos com vários cartões, cartão sem lançamentos no vencimento, busca sem resultado, filtro ativo e ação para limpar filtros. Abra os filtros onde houver espaço, sem cobrir as ações essenciais da tabela.

## 3. Atribuição, divisão e revisão de uma compra

- Em `Finny-2f-Menu-Pessoa` e `Finny-2g-Menu-Dividida`, abra o menu a partir da linha na Geral. Mostre as opções de atribuição, **Dividir com [nome]**, **Editar divisão**, os dois valores salvos e **Desfazer divisão**, conforme o estado da compra.
- Use o mesmo exemplo nos quadros conectados. Uma compra de R$ 100,00 começa integralmente atribuída a **Você**. Ao dividir com Gabi, fica R$ 50,00 para cada. Em **Editar divisão**, trocar a primeira parte para R$ 60,00 atualiza o restante para R$ 40,00. Ao aplicar, os dois valores aparecem no menu e em **Totais**. A fatura soma R$ 100,00 uma vez. Ao desfazer, os R$ 100,00 retornam ao responsável anterior.
- Em `Finny-2b-Dividir`, preserve a identificação da compra, o cartão, o valor original, os dois seletores, o valor inicial, o **Valor restante** e **Metade para cada**. Trabalhe em centavos. As duas partes precisam ser positivas, somar o valor integral e ter responsáveis distintos. Corrija o texto que sugere enviar as duas partes para **Parcelados e recorrentes**. A edição distribui o valor da mesma compra e mantém o tipo e o cartão.
- Em `Finny-2e-Valor-Invalido`, **Aplicar** ainda tem aparência ativa e navega por um link. Represente **Aplicar** bloqueado de verdade no estado de erro. Use a mesma regra para responsável repetido ou valor que deixa uma parte zerada. Mantenha o modal e os dados preenchidos quando houver erro. Mostre a mensagem junto ao campo e garanta que ela seja anunciada.
- Trate `Finny-2i-Nova-Pessoa` → `Finny-2j-Pessoa-Atribuida` e `Finny-2k-Novo-Grupo` → `Finny-2l-Grupo-Atribuido` como pares. A criação acontece no contexto da compra, com retorno à mesma linha, seleção visível e confirmação. Criar uma pessoa ou grupo deixa o nome disponível para atribuições futuras. Acesso de usuário é configurado à parte.
- Transforme `Finny-2h-Compra-Aberta` em estado de foco na própria Geral. Realce a linha e exiba o detalhe ligado à compra. Ajuste `Finny-2c-Lembradas` para distinguir uma sugestão ou lembrete de uma edição salva. Atribuição e divisão valem para a ocorrência escolhida. O quadro seguinte pode mostrar uma parcela futura, com atribuição própria.
- Em `Finny-2d-Pessoa-Desligada`, a mensagem atual combina esconder cartões, manter outras compras na lista e retirá-las do resumo. Redesenhe como estado de recorte explícito ou como a visão por cartão permitida. Lista e Totais usam o mesmo conjunto de cartões. Uma compra em cartão visível continua contribuindo para o total de quem recebeu a atribuição.

## 4. Visões por responsável, vencimentos e falhas

- Adapte `Finny-3-Dois-Limites`, `Finny-3-Um-Limite`, `Finny-3-Sem-Limite` e `Finny-3-Mae` para a mesma página, com a lista, os controles e os estados de edição da Geral. Os cartões são selecionados pelo responsável cadastrado em Configurações. Dentro da fatura de um cartão da Gabi, uma compra dividida pode somar uma parte para **Você** e outra para **Gabi**.
- Em `Finny-3-Geral-Grupos`, mantenha um grupo como **Dependentes** em **Totais** quando receber atribuições. Trate grupo de atribuição e acesso por cartão como conceitos diferentes. Use a mesma estrutura de cabeçalho da Geral.
- `Finny-3-Escolher-Mes` mostra o calendário aberto sobre a nova Geral, com mês e ano selecionados. `Finny-3b-Proxima-Fatura` e `Finny-3c-Mes-Escolhido` mostram o mesmo recorte para previsões, sinalizadas como previstas. Preserve a indicação de últimas parcelas como informação útil dentro da estrutura, evitando duplicar toda a lista. Adicione um quadro de fatura fechada com valor oficial, detalhamento persistido do mesmo ciclo e indicação de cobertura.
- Separe **dados incompletos** de **cartões filtrados**. Em `Finny-3-Geral-Incompleta`, um erro da origem mantém os lançamentos já recebidos, exibe o aviso perto do total e oferece **Tentar de novo**. Com linhas disponíveis, identifique **Subtotal parcial**. Sem linhas úteis para calcular, mostre **Total indisponível**. Reserve R$ 0,00 para um zero conhecido.
- Use `Finny-3-Geral-Parcial` para a seleção de cartões, com texto de recorte e ação que explica como voltar a todos os cartões. Remova mensagens que escondem lançamentos com base apenas no nome da pessoa atribuída.
- Inclua estados claros de primeira leitura, atualização com dados já exibidos, falha ao carregar, falha ao salvar e lista vazia. Quando houver hora da sincronização, deixe clara a diferença visual entre a atualização da fonte e uma edição salva no Finny.

## 5. Transforme Cartões em Configurações

- Use `Finny-1-Cartoes` e `Finny-1b-Responsavel` para a tela **Configurações**. Preserve a forma visual de mostrar e mover cartões entre responsáveis, com uma ação direta no teclado e no celular. Mantenha a indicação de cartão novo aguardando vínculo.
- Retire de Configurações o papel de escolher e revisar a fatura do mês. Vencimento, leitura bancária e seus erros pertencem à Geral. Use a base de `Finny-1c-Carregando` e `Finny-1d-Dados-Parciais` para mostrar carregamento e falha da nova área. Se os quadros exibirem troca de vencimento ou falha bancária, mova esses cenários para a Geral.
- Mostre, em cada cartão, quem é o responsável e quais usuários têm acesso. Inclua exemplos de responsável sem usuário vinculado, usuário com edição limitada ao cartão concedido, usuário com somente leitura e acesso removido. A decisão de como convidar e quais ações de edição delegar fica aberta para a spec de compartilhamento.
- Em `Finny-1e-Excluir`, revise o diálogo que hoje anuncia que compras passarão para **Sem responsável**. Distinga remover um vínculo de cartão, revogar um acesso e excluir um responsável. Informe o impacto real antes de confirmar. Preserve o histórico e mantenha as compras atribuídas. Se o destino de lançamentos de um responsável excluído ainda precisar de uma decisão de produto, identifique a decisão pendente em vez de demonstrar uma regra inventada.
- Na visão compartilhada, use o mesmo layout com o conjunto de cartões autorizado. **Somente leitura** aparece com clareza e as ações de salvar, selecionar para editar, atribuir, dividir e adicionar ficam ausentes ou desabilitadas de maneira consistente. Quem edita um cartão vê as ações somente nele. Use exemplos fictícios que mostrem a diferença entre esses dois modos.

## 6. Adapte os lançamentos manuais

- Mantenha `Finny-4-Lancamento-Cartao`, `Finny-4b-Lancamento-Parcelado`, `Finny-4c-Lancamento-Pix`, `Finny-4d-Lancamento-Recorrente` e `Finny-4e-Lancamento-Invalido` como fluxo de lançamento manual no canvas completo. Abra o modal por cima da nova Geral e retorne à mesma visão ao cancelar ou salvar.
- Mostre os campos relevantes para cada tipo. Para cartão, use cartão e vencimento. Para parcelado, torne explícito se o valor digitado é por parcela ou da compra inteira e mostre a relação entre valor, quantidade e total. Para Pix ou recorrente fora do cartão, mostre data e frequência quando aplicável e mantenha esses valores separados da fatura. Preserve uma atribuição inicial a **Você**.
- No estado inválido, bloqueie **Adicionar** e mostre o erro junto ao campo. Mostre também a transição de salvamento e o retorno à lista com o lançamento inserido no grupo correto. Trate esses quadros como parte do protótipo completo, com entrega própria quando essa jornada for especificada.

## 7. Corrija problemas transversais de layout e interação

- Em uma revisão a 390 px, os filtros e o subtotal da revisão ficam cortados à direita. Na Geral, o bloco da fatura e **Copiar resumo** também cortam. Faça controles e valores se acomodarem dentro da janela. Se a tabela precisar rolar horizontalmente, limite a rolagem ao contêiner e mantenha o menu operável nas primeiras e últimas linhas.
- Use hierarquia clara no desktop e no celular. Mantenha o subtotal junto da identificação do cartão, alinhe valores, permita quebra de nomes longos e diminua a densidade dos controles no mobile sem esconder informação financeira. Valide a área tocável de campos e botões.
- Revise modais e painéis laterais. Ações no rodapé devem continuar acessíveis com teclado, tela baixa ou conteúdo longo. Garanta foco inicial, fechamento por Escape quando apropriado e retorno de foco à linha. Use rótulos legíveis, estados de foco visíveis, contraste suficiente e mensagens que não dependam só da cor.
- Em **Totais**, cartões, avisos e linhas, confira que valores, contagens, rótulos de cobertura e nomes usem dados fictícios coerentes dentro de cada cenário. Uma compra dividida continua sendo uma linha e contribui uma vez para o total bancário. A soma das partes aparece nos responsáveis corretos.
- `support.js` é referenciado pelos quadros e o arquivo não está no diretório. Confirme se ele é fornecido pelo ambiente de canvas. Valide os quadros tanto no ambiente de autoria quanto na visualização local. Resolva a dependência se os controles do protótipo falharem por causa dela. Evite deixar ações aparentando estar disponíveis sem transição demonstrável.

## 8. Atualize a organização do canvas e verifique a entrega

- Atualize `canvas.json` com os títulos, tamanhos, grupos e links dos quadros revisados. Organize o canvas em **Design system**, **Geral e vencimentos**, **Revisão na Geral**, **Configurações e acesso** e **Lançamentos manuais**. Ajuste a altura dos quadros para caber o conteúdo, sem sobreposição ou área vazia desnecessária.
- Atualize `Main.dc.html` com exemplos da nova navegação, da barra de revisão, da tabela por cartão, de Totais, do cartão novo, das permissões e dos estados de erro. Use o CSS compartilhado para que as mudanças cheguem às variantes.
- Compare os quadros com a imagem enviada, especialmente o lugar de **Parcelados e recorrentes** e **Compras do mês**. Revise desktop a 1280 px e celular a 390 px. Abra cada fluxo a partir da Geral, incluindo dividir, editar, falhar, cancelar, desfazer, limpar filtro, mudar vencimento e abrir Configurações. Confira os casos com edição permitida e somente leitura.
- Entregue uma lista curta de quadros atualizados, substituídos ou adicionados. Indique quais regras de produto ainda precisam de decisão, como convite, exclusão de responsável, crédito bancário alterado após divisão e limite de edição compartilhada. Inclua capturas da Geral, da visão por responsável, de Configurações e de uma revisão móvel, além dos estados de leitura parcial e divisão inválida.
