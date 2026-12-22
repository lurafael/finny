verified_sha: 67aedfdad73a58c8a69c3ba273bbdea3b05de64a
fix_pass_sha: f7e57a70447d113ec467184e504a2e0d267d15a0

# Revisão independente · Spec 07 completa

**Veredito** · Nenhum defeito funcional confirmado. A interface faz o que o pedido e a spec pedem, com pequenas diferenças visuais listadas abaixo. **A parte do servidor foi conferida só por leitura.** Nesta revisão, o Windows bloqueou o `Finny.Api.dll` compilado, e os testes que sobem a API não rodaram. Os 259 testes do servidor registrados em Entregas não foram confirmados aqui. Rode-os antes de publicar.

**Escopo** · Commits depois de `bc18c7f` até `67aedfd`, sem mudanças pendentes no início. A revisão começou com a S3 ainda sem commit, sobre `c3ea4bd`, e passou para `67aedfd` depois do aviso do coordenador.

**O que foi executado**

| Verificação | Resultado |
| --- | --- |
| Testes de interface de vínculo, filtro e resumo pessoal | 43 de 43 passaram. |
| `dotnet build api/Finny.slnx` | Sem erros nem avisos. |
| Testes do servidor de vínculo, filtro e resumo pessoal | 8 passaram e 33 falharam. Na segunda execução, só com `VincularCartaoTests`, as 22 falhas tinham o mesmo erro: `FileLoadException`, "Uma política de Controle de Aplicativo bloqueou este arquivo. (0x800711C7)", ao carregar `Finny.Api.dll`. A causa das outras 11 falhas da primeira execução não foi lida uma a uma. A proteção do Windows não foi alterada nem contornada. |
| Telas em 1280 × 900 e **Configurações** em 375 × 844 | Vite com respostas fictícias no navegador, com os cartões e valores do canvas. Sem banco e sem a API. |

## Findings

Nenhum problema de comportamento foi confirmado por sondagem.

### Diferenças visuais sem aprovação registrada

Todas são de aparência. Nenhuma muda valor, vínculo ou acesso.

| Captura | Diferença | Tela em execução |
| --- | --- | --- |
| As quatro da Geral | Valor principal | Mais largo e pesado. R$ 1.306,67 termina em x≈421, contra x≈405 na captura. Peso 650. |
| As quatro da Geral | Rótulo **Vencimento** | Fica cerca de 5 px abaixo de **Visão dos cartões**. Na captura, os dois estão alinhados. |
| As quatro da Geral | Posição do cartão preto e do que vem abaixo | Começa em y=206, contra y=210. |
| `filtro-voce`, `filtro-gabi` | **Mostrar todos os cartões** com todos marcados | Texto cinza, desabilitado. Na captura, texto preto. |
| `filtro-gabi-inter` | Subtotal do Inter na lista | R$ 30,00 em laranja-escuro (`#af4900`). Na captura, preto. |
| `filtro-gabi-inter` | Altura do aviso de recorte | 71 px, contra cerca de 64 px. |
| `resumo-mais-pessoas` | Fundo de **Mais 3** com o ponteiro em cima | Retângulo cinza-claro ao redor. Na captura, sem fundo. |
| `configuracoes-mover-cartao` | Faixa em **Sem responsável** | Começa em y=220, contra y≈218. |
| Todas | Cabeçalho | Marca, links e ícone cerca de 1 px mais baixos. Texto da marca e dos links um pouco mais largo. |

### `configuracoes-arrastar-cartao.png`

| Elemento | Comparação | Interface em execução |
| --- | --- | --- |
| Marca e ícone | differs | Mesmo desenho, com cerca de 1 px de diferença. |
| Links, com **Configurações** ativo em preto e dourado | same | Mesmo estado e posição. |
| **Edições salvas no Finny** | differs | Botão **Sair**. Aprovado no plano. |
| Título **Configurações** | same | 32 px, peso 600, em x=120. |
| Instrução | differs | "Arraste cada cartão para quem costuma pagar." Aprovado, AD-017. |
| **Novo responsável** | differs | Ausente. Aprovado, AD-017. |
| Área **Sem responsável** vazia durante o arraste | same | y=201, 1040 × 126 px, fundo creme, borda dourada e os mesmos textos. |
| Três colunas brancas | same | x=120, 475 e 829, 331 px de largura, a partir de y=359. |
| Nome das colunas | differs | y=378 em vez de y≈384, porque falta o botão de engrenagem ao lado. Consequência de AD-017. |
| Engrenagens | differs | Ausentes. Aprovado, AD-017. |
| Totais e "cobrados em N cartões" | same | Mesmos valores, tamanho e cor. Cerca de 12 px mais altos, sem a engrenagem. |
| **Quem acessa estes cartões**, e-mail, pessoas e permissões | differs | Ausentes. Aprovado, AD-017. As faixas sobem para y=487. |
| Vaga **Soltar em Gabi** no topo da coluna | same | 293 × 88 px, tracejado dourado, fundo creme, texto central. Nesta imagem, o cartão no ar a cobre, porque a coluna é mais curta. |
| Cartão no ar | same | Inclinado, com sombra, conteúdo completo e acima das colunas. |
| Cartão retirado da origem | same | Não aparece em **Sem responsável** durante o gesto. |
| Faixas: cor, pontinhos, banco, final, contagem, bandeira e valor | same | 88 px de altura, vão de 10 px, mesma ordem. O Itaú •• 1234 não tem bandeira nos dois. |
| **Sem limite** no rodapé | differs | Ausente. Aprovado, AD-017. |
| O que cabe em 900 px | differs | A coluna Você inteira, com C6. Na captura, corta em Santander. Consequência de AD-017. |

### `configuracoes-mover-cartao.png`

| Elemento | Comparação | Interface em execução |
| --- | --- | --- |
| Cabeçalho, título, instrução e **Novo responsável** | differs | Iguais às linhas da captura anterior, com as mesmas aprovações. |
| Área **Sem responsável** | same | Mesma posição, medida, cores e textos. |
| Faixa Nubank •• 6120 | differs | Mesmo desenho, 300 × 88 px, 2 px mais baixa. |
| Contorno dourado do cartão com menu aberto | same | Anel branco e dourado. |
| Painel do menu | same | y=314, 300 × 166 px, branco, com sombra. |
| **Mover para**, **Você**, **Gabi** e **Mãe** | same | Mesma ordem, tamanho e linhas de 40 px. |
| Colunas, nomes, totais e contagens | same | Como na captura anterior, com o mesmo deslocamento vertical. |
| Engrenagens, acesso e limites | differs | Ausentes. Aprovado, AD-017. |
| Faixas das colunas | same | Mesmos dados, cores e ordem, a partir de y=487. |
| O que cabe em 900 px | differs | Mais faixas inteiras. Consequência de AD-017. |

### `filtro-voce.png`

| Elemento | Comparação | Interface em execução |
| --- | --- | --- |
| Links, com **Geral** ativo | same | Mesmo estado. |
| **Edições salvas no Finny** | differs | Botão **Sair**. Aprovado. |
| Meses e calendário | differs | Só **Dezembro de 2026**. Aprovado, AD-017. |
| Rótulo **Vencimento** | differs | Cerca de 5 px abaixo do rótulo ao lado. |
| Abas, com **Você** sublinhada em dourado | same | Mesma ordem. Grupo cerca de 11 px mais estreito. |
| Divisor e botão **Todos os cartões** com ícone | same | 160 × 36 px, à direita. |
| Painel do filtro | same | 252 × 227 px, preso à direita. |
| Quatro cartões com caixa dourada, amostra de cor e nome | same | Linhas de 40 px. A ordem na tela segue a resposta fictícia. |
| **Mostrar todos os cartões** | differs | Cinza, desabilitado. |
| Cartão preto e título | differs | Mesma medida, 1040 × 228 px, 4 px mais alto na tela. |
| R$ 1.306,67 | differs | Mais largo e pesado. |
| Data, atualizar e **Copiar resumo** | differs | Data e botão ficam sob o menu. **Copiar resumo** ausente, aprovado, AD-017. |
| Você, Mãe e Gabi com os valores | same | Três colunas em x=145, 482 e 818. |
| Faixa de gastos | differs | Duas colunas, sem limites nem **Pix e outros**. Aprovado, AD-023. |
| **Últimas parcelas** | differs | Ausente. Aprovado, AD-023. |
| Categorias da lista | same | Mesmos rótulos, aba ativa e contagem ao lado. As contagens são da resposta fictícia. |
| **Adicionar lançamento** | differs | Ausente. Aprovado, AD-017. |
| O que cabe em 900 px | differs | Busca e primeiro cartão aparecem. Consequência das ausências aprovadas. |

### `filtro-gabi.png`

| Elemento | Comparação | Interface em execução |
| --- | --- | --- |
| Cabeçalho, vencimento e botão do filtro | differs | Iguais às linhas de `filtro-voce`. |
| Aba **Gabi** ativa | same | Texto e sublinhado dourados. |
| Painel com Itaú •• 1234 e Inter •• 3456 marcados | same | 252 × 147 px. |
| **Mostrar todos os cartões** | differs | Cinza, desabilitado. |
| Cartão preto e R$ 110,00 | differs | Mesma composição, 4 px mais alto e valor mais pesado. |
| Gabi R$ 80,00 e Você R$ 30,00, nesta ordem | same | Mesmas colunas. |
| **Copiar resumo** | differs | Ausente. Aprovado, AD-017. |
| R$ 50,00 e R$ 30,00 na faixa | same | Mesmos rótulos e valores. |
| **Pix e outros** e **Últimas parcelas** | differs | Ausentes. Aprovado, AD-023. |
| Categorias da lista | same | Mesma aparência. |
| **Adicionar lançamento** | differs | Ausente. Aprovado, AD-017. |

### `filtro-gabi-inter.png`

| Elemento | Comparação | Interface em execução |
| --- | --- | --- |
| Cabeçalho e vencimento | differs | Iguais às linhas de `filtro-voce`. |
| **1 de 2 cartões** | same | 143 × 36 px, com ícone. |
| Itaú desmarcado com fundo de foco, Inter marcado | same | Mesmo estado. |
| **Mostrar todos os cartões** no menu | same | Preto, habilitado. |
| Cartão preto sem distribuição | same | 164 px de altura. |
| R$ 30,00 | differs | Mais largo e pesado. |
| Etiqueta **Recorte de cartões** | same | À direita, em parte sob o menu. |
| **Copiar resumo** | differs | Ausente. Aprovado, AD-017. |
| Aviso do recorte: ícone, texto e botão | differs | Mesmo conteúdo, 7 px mais alto. |
| R$ 0,00 e R$ 30,00 na faixa | same | Duas colunas. |
| **Pix e outros** | differs | Ausente. Aprovado, AD-023. |
| Categorias e busca | same | Mesma aparência. |
| **Tudo / Cartões / Pix e outros**, **Selecionar todos**, caixas e **Adicionar lançamento** | differs | Ausentes. Aprovado, AD-017. |
| Cartão Inter na lista: amostra, nome e bandeira | same | Mesmos elementos. |
| "Cartão de Gabi · 1 lançamento" | differs | Só "1 lançamento". Sem aprovação específica no plano. |
| Subtotal R$ 30,00 | differs | Laranja-escuro em vez de preto. |
| Cabeçalho da tabela | same | Lançamento, Valor, Tipo e Responsável. |

### `resumo-mais-pessoas.png`

| Elemento | Comparação | Interface em execução |
| --- | --- | --- |
| Cabeçalho, vencimento, abas e filtro fechado | differs | Iguais às linhas de `filtro-voce`. |
| "hoje às 14:02" | differs | "22/12/2026 às 14:02". Aprovado no resultado da S2b. |
| Botão de atualizar | same | Mesmo ícone e posição. |
| R$ 1.306,67 | differs | Mais largo e pesado. |
| **Copiar resumo** | differs | Ausente. Aprovado, AD-017. |
| Você, Adilson, João e **Mais 3** com os valores | same | Quatro colunas em x=145, 398, 650 e 903. |
| Seta de **Mais 3** para cima | same | Mesmo estado aberto. |
| Fundo de **Mais 3** | differs | Retângulo cinza com o ponteiro em cima. |
| Balão escuro com Mãe, Ana e Gabi | same | x=903, 232 px de largura, linhas separadas, valores à direita. |
| R$ 574,80 e R$ 392,40 | same | Mesmos rótulos e valores. |
| Limites, **Pix e outros** e **Últimas parcelas** | differs | Ausentes. Aprovado, AD-017 e AD-023. |
| Categorias da lista | same | Mesma aparência. |
| **Adicionar lançamento** | differs | Ausente. Aprovado, AD-017. |

## Notes

- **Soltar fora das colunas grava.** Sondagem no navegador: levei o Itaú •• 2345 de Você por cima de Gabi e soltei no fundo da página, sem coluna sob o ponteiro. A vaga continuava em Gabi, e o pedido saiu com o ID da Gabi e `versaoEsperada: 1`. O canvas faz igual, por isso não conta como defeito. Só **Escape** ou voltar à própria coluna cancela. Vale experimentar no teste da S3.
- Sem nenhum cartão em **Sem responsável**, a remoção só existe no menu. Segue o canvas e está registrada no plano.
- Leitura do servidor: a troca confere cartão, destino, versão e grava dentro de uma transação. Repetir o destino atual devolve o vínculo salvo sem nova versão. A remoção mantém a linha e a versão.
- Leitura do servidor: o vínculo fica em tabela própria e não toca atribuição, divisão ou valor. Cartão ou destino de outra conta recebe a mesma resposta `404`.
- Leitura do servidor: **Totais**, resumo e lista partem do mesmo conjunto de cartões. Busca e categoria entram depois. Leitura sem evidência fica sem valor, em vez de R$ 0,00.
- Sessão, token e origem externa aparecem cobertos em `VincularCartaoTests`, mas esses testes não rodaram aqui.
- Se a releitura também falhar depois de mover, a tela mostra **Não deu para abrir as configurações** e não diz se o cartão mudou. **Tentar de novo** revela o vínculo salvo.
- Respostas do plano: Q1 e Q2, Q4 a Q9 conferidas contra a tela e o código, sem quebra encontrada. Q3 trata da documentação e da sequência das rodadas.
- Pedido: a branch nova existe e os documentos já dizem que S2a e S2b estão na `main`, pelo PR #10. O uso exclusivo de dados fictícios na implementação não pode ser provado por esta revisão.
- Em 375 px, **Configurações** não tem rolagem lateral. O arraste por toque foi exercitado só com toque simulado, e falta conferir em um celular.
- As capturas da Geral não foram repetidas em 375 px nesta revisão. Os testes de interface nessa largura passaram.
- A fatura real, `dados/finny.db` e `.env` não foram abertos.
