# Revisão da Spec 07.1

**Resultado** · A revisão independente leu o código da S1b e da S2 e conferiu os critérios 1 a 24, sem executar testes. Nenhum defeito grave. Os cinco achados, todos na interface, foram corrigidos e cada correção foi verificada antes do fechamento.

## Achados corrigidos

| Critério | Achado | Correção |
| --- | --- | --- |
| TIPO-08 | O foco se perdia ao usar os botões do aviso de tipo. | O foco vai para a compra ou, se ela não está na lista, para a categoria ativa. |
| ORG-13 | Repetir uma busca trazia de volta um banco fechado na vez anterior. | Cada filtro começa do zero. |
| ORG-15 | Um estorno a confirmar na outra parte do cartão aberto não era apontado. | O botão da parte recebe o mesmo sinal do cartão. |
| ORG-12 | Abrir outro banco recolhia a lista completa do primeiro. | A lista só recolhe ao trocar de cartão ou de parte. |
| TIPO-08, TIPO-09 | Um conflito seguido de falha na releitura deixava dados antigos sem saída. | O aviso oferece **Recarregar lista**. |

## Conferido sem achados

- Os totais de banco, cartão e parte fecham com o subtotal da revisão, e cada linha está em uma só parte.
- A troca de tipo alimenta a lista, **Totais**, a faixa pessoal e a categoria da divisão pela mesma regra.
- A versão é comparada na mesma transação da gravação, e o tipo tem versão própria.
- A migração só acrescenta a tabela, e a importação não apaga cobranças com tipo gravado.

## Defeitos achados pelos testes

- **Mostrar lançamento** não abria o banco fechado da compra.
- No celular, o aviso de gravação cobria a última linha da lista.

## Ajuste do layout (AD-033)

A revisão independente do ajuste foi interrompida pelo limite de uso. A revisão foi concluída por quem retomou a entrega, com a leitura do código, os critérios 9 e 19 a 24 e a comparação da tela com as capturas em 1280 e 375 px. Nenhum defeito encontrado. O menu **Compras** / **Parcelas**, citado nos achados ORG-12 e ORG-15 acima, saiu da tela.

## Falta conferir

A fatura real e um celular.

## Revisão da S3
verified_sha: 3b9c837be73628bc22d1008219a68f225ba80b2e
fix_pass_sha: 8dec670f9ab8af54b87ecb9a7ecca8426dcdd5b3

**Veredito** · A S3 faz o que o pedido e os critérios 26 a 33 pedem, sem defeito alto ou médio. Nenhum valor, texto, ordem ou ação mudou. As respostas citadas em **Answers** para a S3 foram respeitadas: o destaque dourado saiu, **Você e Gabi** continua a 375 px, a cor segue a ordem dos responsáveis e os commits estão separados. Restam um caso raro de bolinha trocada e diferenças pequenas de aparência.

**Como foi conferido** · Leitura do diff de `77e8e21` a `3b9c837`, suíte da interface (177 passaram) e build. O app rodou com a API simulada a partir do `data-estado` dos próprios quadros, ao lado do canvas, em 1280 e 375 px, com os estilos computados dos dois lados. As janelas dos quadros 2b e 2q, o aviso do 2o e a entrada foram simulados do mesmo modo. O servidor .NET não foi executado.

### Findings

1. **Baixo · VIS-04, bolinha da pessoa errada em um nome ambíguo.** `idsDoNome` (`web/src/shared/ui/Pessoa.tsx`) procura primeiro uma pessoa com o nome exato. Sonda: responsáveis Você, Ana, "Ana e Gabi", Gabi e outros, e um estorno com `responsavel: "Ana e Gabi"`. Resultado: uma bolinha só, `An` na cor 3, da pessoa "Ana e Gabi". O estorno de uma compra dividida entre Ana e Gabi chega com esse mesmo texto e deveria mostrar duas. O nome e o valor continuam certos. Só ocorre se existir uma pessoa cadastrada com o nome das outras duas, e só em linhas sem edição.
2. **Baixo · VIS-01, contagem da categoria ativa.** O canvas usa `#66666F` em **Todos 18**. O app usa `#2B2B31`.
3. **Baixo · VIS-01, busca.** Ícone `#8E8E93` e texto de exemplo `#73737A` no canvas. No app, os dois são `#66666F`, com contraste maior.
4. **Baixo · quadro 2q, janela do alcance.** O canvas tem 560 px, botão de fechar e **Cancelar** com borda, `#2B2B31`, no rodapé. O app tem 420 px, sem botão de fechar, **Cancelar** sem borda, `#66666F`, na largura toda, valor em Inter Tight 16 px (Inter 15 px no canvas) e outro ícone em **Só esta parcela**. A forma já era essa antes da S3.
5. **Baixo · VIS-06, total do banco.** O atalho `font` de `.banco-total strong` desfaz os algarismos de largura fixa. **R$ 758,97** ocupa 87,7 px, contra 93,5 px no canvas, e os totais não alinham dígito a dígito entre os bancos. Já era assim antes da S3.
6. **Baixo · VIS-06, espaço entre letras dos títulos.** -.02em no canvas e -.025em no app em: nome Finny, valor da fatura, títulos e valores de Configurações e título da entrada. O texto da entrada usa -.176 px, contra -.09 px. O valor da janela de divisão usa -.09 px, contra -.4 px.
7. **Baixo · 375 px, cartão da fatura.** Margem 18 × 16 px e valor de 37,5 px no canvas. Margem 20 × 24 px e valor de 28 px no app, como antes da S3.
8. **Baixo · 375 px, categorias.** Uma linha que rola no canvas, duas linhas no app. O resultado da S3 registra a diferença, mas o plano não traz a aprovação do usuário.
9. **Baixo · compra agrupada, seta.** Seta fina de 14 px no canvas. No app, seta de 6 px com traço mais grosso. Já era assim antes da S3.
10. **Baixo · detalhes de medida.** Menu do tipo com 131 px de altura (138 no canvas). Janela de divisão com 440 px (433 no canvas), seta nativa nos seletores e foco inicial no valor, em vez do botão de fechar. Bandeira com 32 px de largura (34 no canvas).

### Notes

- `plan.md`, em **Differences from the source**, ainda diz "O app ainda não acompanha essas cores". A frase ficou desatualizada com a S3.
- Duas pessoas com as mesmas duas primeiras letras, como Ana e André, mostram as duas **An**. O critério 30 pede só duas letras, e a cor e o nome distinguem.
- Ângela aparece como **Ân**, com acento. O critério cita **An** como exemplo, sem definir o acento.
- Um nome de 66 letras quebra em seis linhas na etiqueta fixa a 375 px. A página não rola de lado.
- O menu do responsável tem **Adicionar responsável**, que o quadro 2f não mostra. Já existia.
- A ordem dos responsáveis vem da mesma função do servidor na Geral, nas abas e em Configurações, por isso a cor é a mesma nas três. Conferido por leitura.
- As linhas de **Must never** não são afetadas: a S3 não muda servidor, contrato, gravação nem cálculo.
- Falta conferir com a fatura real e em um celular.

### Inventário por captura

`aprovado` marca a diferença que o plano autoriza. Ela não conta como achado. As posições verticais mudam pelos blocos fora do recorte.

#### geral.png · 1280 px

| Item | Resultado | No app |
| --- | --- | --- |
| Fundo da página `#F2F2F7` | same | |
| Marca: ícone, fundo preto, nome | differs | Nome com -.025em (achado 6) |
| Menu Geral e Configurações, cores e altura 44 | same | |
| Sair: cor, borda, altura 34 | same | Canto de 7 px, contra 8 |
| Vencimento, meses e calendário | aprovado | Só **Dezembro de 2026** |
| Abas da visão: cor, peso, linha dourada | same | |
| Todos os cartões: ícone, borda, altura 36 | same | |
| Cartão da fatura: preto, canto, título, cobertura, botão atualizar | same | |
| Largura e altura do cartão da fatura | aprovado | Largura toda, 196 px, sem Pix e outros |
| Valor da fatura: 48 px, peso 600 | differs | -.025em (achado 6) |
| "Dados do banco: hoje às 14:02" | aprovado | Data completa, texto do app mantido |
| "Os valores podem mudar até o fechamento." | aprovado | Texto do app mantido |
| Copiar resumo, Pix e outros | aprovado | Ausentes |
| Aviso de cartão novo | aprovado | Ausente, o app já não o mostrava |
| Totais: título, painel, borda, sombra | same | |
| Totais: títulos de coluna, 40 px, 12 px, 600, `#F4F4F8` | same | |
| Totais: linhas de 46 px, bolinhas V, G e M, cores | same | |
| Totais: negativo verde, coluna forte, rodapé | same | |
| Traço no valor zerado | aprovado | `R$ 0,00` |
| Coluna Pix e outros | aprovado | Ausente |
| Categorias: texto, peso, linha dourada | same | Altura 39 px, contra 44 |
| Contagem da categoria ativa | differs | `#2B2B31` (achado 2) |
| Contagens das outras categorias | same | |
| Busca: campo, borda, altura 44, texto | same | |
| Busca: cor do ícone e do exemplo | differs | `#66666F` (achado 3) |
| Adicionar lançamento, origem, Selecionar todos | aprovado | Ausentes |
| Bancos: ordem, fundo, borda, canto, altura 68, espaço 24 | same | |
| Bancos: amostra em degradê, nome, final, texto de apoio, seta | same | |
| Bancos: total | differs | Algarismos de largura variável (achado 5) |
| Painel Pix e outros | aprovado | Ausente |

#### geral-375.png · 375 px

| Item | Resultado | No app |
| --- | --- | --- |
| Marca, Sair de 44 px, menu em duas metades | same | |
| Meses e calendário | aprovado | Só o vencimento |
| Abas de 44 px e filtro na largura toda | same | Margem interna 12 px, contra 10 |
| Cartão da fatura: margem interna | differs | 20 × 24 px (achado 7) |
| Cartão da fatura: tamanho do valor | differs | 28 px (achado 7) |
| Copiar resumo, Pix e outros, aviso de cartão novo | aprovado | Ausentes |
| Totais: blocos, bolinhas, nomes, valores, rodapé | same | |
| Totais: linhas zeradas | aprovado | Visíveis, com `R$ 0,00` |
| Categorias em uma linha | differs | Duas linhas (achado 8) |
| Contagem da categoria ativa | differs | `#2B2B31` (achado 2) |
| Busca: largura toda, 44 px | same | Letra de 16 px, contra 15 |
| Busca: cor do ícone e do exemplo | differs | `#66666F` (achado 3) |
| Adicionar, origem, Selecionar todos | aprovado | Ausentes |
| Bancos: fundo, amostra, nome, final, seta, espaço | same | |
| Bancos: total | differs | Largura variável (achado 5) |
| "vence 28/12" no Inter | aprovado | "vence em 28/12", texto do app mantido, também em duas linhas |
| Sem rolagem lateral | same | Largura 375 |

#### lista-longa.png · 1280 px, Nubank aberto

| Item | Resultado | No app |
| --- | --- | --- |
| Cabeçalho, fatura e Totais | ver geral.png | Mesmas linhas |
| Topo do Nubank aberto: fundo, amostra, nome, seta virada | same | |
| Total do banco | differs | Largura variável (achado 5) |
| Bloco do cartão: borda, canto, margem 12, espaço 10 | same | |
| Topo do bloco: 52 px, final roxo, bolinha V, dono, total, seta | same | |
| Títulos de coluna: fundo, letra, alinhamento | same | |
| Dia e mês em destaque, uma vez por dia | same | |
| Caixas de seleção | aprovado | Ausentes, e o nome começa 34 px à esquerda |
| Nome da compra `#4A4A53`, 14 px, 500 | same | |
| Valor `#2B2B31`, 600, à direita | same | |
| Tipo: fundo azul, texto, seta, 160 × 34 | same | |
| Responsável: borda, bolinha, nome, seta, 172 × 34 | same | |
| Farmácia Popular com bolinha M | same | |
| Altura das linhas e divisória só na troca de dia | same | |
| 10 lançamentos e **Mostrar mais 15** | same | |
| Final 6120: sem bolinha, vencimento, selo **Sem responsável** | same | |
| Santander, Itaú e Inter fechados | same | Total com a diferença do achado 5 |
| Pix e outros | aprovado | Ausente |

#### menu-tipo.png · 1280 px, Itaú aberto

| Item | Resultado | No app |
| --- | --- | --- |
| Cabeçalho, fatura, Totais e bancos fechados | ver geral.png | Mesmas linhas |
| Bloco Final 2345: final azul, bolinha V, dono, total | same | |
| Botão do tipo aberto: borda azul, halo dourado, seta virada | same | |
| Menu: posição, 220 px de largura, borda, sombra | same | |
| Opções e marca dourada na atual | same | |
| "Vale só para esta compra." | same | |
| Altura do menu | differs | 131 px, contra 138 (achado 10) |
| Recorrente em roxo | same | |
| Plano de celular com V, G e **Você e Gabi** | same | |
| Selo **Manual** na compra e caixas de seleção | aprovado | Ausentes |
| Bloco Final 1234 com bolinha G | same | |
| Pix e outros | aprovado | Ausente |

#### compra-agrupada.png · 1280 px

| Item | Resultado | No app |
| --- | --- | --- |
| Cabeçalho, fatura e Totais | ver geral.png | Mesmas linhas |
| Filtro de cartões desativado com um cartão | same | |
| Topo do Itaú: nome, Final 2345, dono sem bolinha, selo **1 a confirmar** | same | |
| Total do banco | differs | Largura variável (achado 5) |
| Títulos de coluna | same | |
| Linhas de compra, tipos azul e roxo, responsáveis | same | |
| Selo **Manual** na compra e caixas de seleção | aprovado | Ausentes |
| Loja Exemplo: data 8 out, resumo, valor verde, bolinha V | same | |
| Seta da compra agrupada | differs | Menor e mais grossa (achado 9) |
| Itens: fundo `#FAFAFC`, nome, "Compra 08/10/2026" | same | 58,8 px de altura, contra 60,3 |
| Etiquetas: parcela em vinho e estorno em verde, 26 px | same | |
| Estorno a confirmar: fundo, tracejado, texto, valor cinza | same | |
| Botão Confirmar: preto, 34 px | same | |
| Valores negativos em verde e bolinha dos itens | same | |

#### Quadro 1 · Configurações, 1280 px

| Item | Resultado | No app |
| --- | --- | --- |
| Título da página: letra, tamanho, cor | same | |
| Frase de apoio | aprovado | Texto do app mantido |
| Novo responsável, engrenagem, Quem acessa, limites | aprovado | Ausentes |
| Faixa Sem responsável: fundo, borda, textos | same | |
| Colunas: borda, margem, espaço 24, bolinhas V, G e M | same | |
| Nome e total de cada pessoa | differs | -.025em (achado 6) |
| "cobrados em 4 cartões" | same | |
| Faixas dos cartões: cor cheia, 88 px, pega, nome, final, quantidade | same | C6 em `#3A3A40` |
| Valor da faixa | differs | -.025em (achado 6) |
| Bandeiras | differs | 32 px de largura, contra 34 (achado 10) |
| Menu Mover para, com bolinhas e Sem responsável sem bolinha | same | |

#### Quadro 2b · Editar divisão

| Item | Resultado | No app |
| --- | --- | --- |
| Janela: 560 px, canto, sombra, véu | same | Altura 440 px, contra 433 (achado 10) |
| Título, frase, botão de fechar | same | |
| Resumo da compra: fundo, amostra azul, nome, origem | same | |
| Valor da compra | differs | Espaço entre letras (achado 6) |
| Rótulos e campos: cor, borda, 44 px, fundo do valor restante | same | |
| Seta dos seletores | differs | Nativa do navegador (achado 10) |
| Foco inicial | differs | No valor, contra o botão de fechar (achado 10) |
| Metade para cada, Desfazer divisão, Cancelar, Aplicar | same | |

#### Quadro 2f · Menu do responsável

| Item | Resultado | No app |
| --- | --- | --- |
| Botão aberto: borda preta, halo dourado, seta virada | same | |
| Menu: 224 px, borda, sombra, opções de 40 px | same | |
| Bolinhas V, G e M e marca na atual | same | |
| Dividir com Gabi e com Mãe, sem bolinha | same | |
| Adicionar responsável | aprovado | Presente, controle que o app já tinha |

#### Quadro 2o · Divisão salva

| Item | Resultado | No app |
| --- | --- | --- |
| Botão com V, G e **Você e Gabi** | same | |
| Partes com bolinha, nome e valor | same | |
| Editar divisão e Desfazer divisão em vermelho | same | |
| Aviso: fundo grafite, quadrado dourado, 58 px, 32 px do pé, Desfazer | same | |
| "Divisão salva" | aprovado | "Livraria Central: dividida com Gabi", texto do app mantido |

#### Quadro 2q · Só esta parcela ou todas

| Item | Resultado | No app |
| --- | --- | --- |
| Largura da janela | differs | 420 px, contra 560 (achado 4) |
| Botão de fechar | differs | Ausente (achado 4) |
| Resumo: nome e parcela | same | |
| Valor da compra | differs | Inter Tight 16 px (achado 4) |
| Opções: borda, textos, fundo dourado do ícone | same | |
| Ícone de **Só esta parcela** | differs | Outro desenho (achado 4) |
| Cancelar | differs | Sem borda, cinza, largura toda (achado 4) |

#### Quadro 6 · Entrar

| Item | Resultado | No app |
| --- | --- | --- |
| Fundo, linhas douradas, pilha ouro e preta | same | |
| Título: cor, 48 px, peso | differs | -.025em (achado 6) |
| Frase: cor, 16 px | differs | -.176 px entre letras (achado 6) |
| Botão do Google | same | |
| Cartões: cores cheias, nomes, final, bandeira | same | Espaço entre letras do achado 6 |
