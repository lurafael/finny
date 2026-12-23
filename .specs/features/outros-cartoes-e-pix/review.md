verified_sha: 0fae6debd5a3c498a426c74fe0bac02462c3077e
fix_pass_sha: b3ee23ae0a13906612349e520df6f42dac367484

# Revisão da Spec 07.5 · Outros cartões e Pix na aba da pessoa

**Veredito: precisa de um ajuste de comportamento.** O pedido central funciona. A aba da Mãe mostra a parte dela em cartões de outras pessoas, e o valor confere com a linha dela na **Geral**. Falta corrigir um caso em que a coluna afirma R$ 0,00 sem ter a leitura de um cartão. Há também diferenças visuais em relação às capturas para corrigir ou aprovar.

## Findings

### 1. A coluna mostra R$ 0,00 com um cartão sem leitura quando o único Pix da pessoa está oculto

Contraria o critério 6 e a linha de **Must never** "Mostrar R$ 0,00 quando a leitura de um cartão de outra pessoa falhou".

- **Onde:** `OutrosCartoes.Projetar`, em `api/src/Finny.Application/OutrosCartoes.cs`. A condição de `TotalComPix` usa `gastos.Count > 0`, e `gastos` inclui o Pix oculto do total, que soma zero.
- **Sonda A** (programa descartável que chama `ConsultarFaturas.Projetar` com a DLL compilada e dados fictícios):

| Entrada | `Total` | `TotalComPix` | Esperado na coluna |
| --- | --- | --- | --- |
| Nubank de Você sem leitura, nada conhecido da Mãe | nulo | nulo | **Indisponível** |
| O mesmo, com um Pix de R$ 50,00 da Mãe oculto do total | nulo | **0.00** | **Indisponível** |

### 2. Diferenças em relação às capturas

São as linhas `differs` das tabelas abaixo que não vêm dos dados do exemplo nem foram aprovadas no plano. As marcadas com "anterior" já existiam no app: a entrega não mexeu nesse código ou estilo, mas a tela continua diferente da captura.

| # | Tela | Captura | App |
| --- | --- | --- | --- |
| 2.1 | 1280, com e sem Pix | O nome em **Em outros cartões** começa em x = 216, recuado 14 px do título **Compra** | Começa em x = 202, alinhado ao título |
| 2.2 | 1280, com e sem Pix | Linha dividida com cerca de 80 px | 78 px |
| 2.3 | 375 | O nome começa em x = 78, 8 px à direita da etiqueta do tipo | Começa em x = 70, alinhado à etiqueta |
| 2.4 | 375 | Responsáveis da compra dividida: **Dividida** | **Você e Mãe** |
| 2.5 | 375 | Sem linha entre o topo do bloco e o primeiro lançamento | Com linha (anterior) |
| 2.6 | todas | Data com o ano: **dez 26** | **dez** (anterior: o ano só aparece a partir de 12 meses) |
| 2.7 | todas | Caixa de seleção com borda clara e cantos arredondados | Caixa nativa, com borda escura (anterior) |
| 2.8 | com Pix | Linha do Pix sem **Remover** | Com **Remover** (anterior). Em 375 px, ocupa uma segunda linha |
| 2.9 | 375 | **Selecionar todos** à esquerda | À direita (anterior) |
| 2.10 | 375 | **Novo** com a largura do conteúdo | Ocupa a largura toda (anterior) |

## Conferência com as capturas

O app rodou com a API real, SQLite descartável e banco fictício. O estado sem Pix foi obtido alterando a resposta da API no navegador. "Dados" indica uma diferença que vem só do exemplo: no app, a Mãe tem um cartão e quatro linhas em outros cartões, e na captura tem três cartões e duas linhas.

### `aba-da-mae.png` · 1280 × 900

| Item | Resultado | No app |
| --- | --- | --- |
| Marca, **Geral**, **Configurações** e **Sair** | same | |
| Seletor de vencimento com três meses e calendário | differs | Só **Janeiro de 2027**. Anterior, fora desta entrega |
| Abas, com **Mãe** sublinhada em dourado | same | |
| **Todos os cartões** | differs | Desabilitado, porque a Mãe tem um cartão só (dados) |
| Cartão preto: título, hora, botão de atualizar, cor e altura | same | O valor muda pelos dados |
| **Copiar resumo** | differs | Ausente. Aprovado em Out of scope |
| Faixa com três colunas, divisórias e largura | same | |
| **Parcelados e recorrentes** e **Compras do mês**, R$ 0,00 | same | |
| **Outros cartões e Pix**, valor em 26 px e **Ver** com seta | same | R$ 208,55 (dados) |
| Painel **Últimas parcelas** | differs | Ausente. Aprovado em Out of scope |
| Categorias com contagem e sublinhado | same | As contagens mudam pelos dados |
| **Novo**, busca e origens **Tudo**, **Cartões** e **Outros cartões e Pix** | same | |
| **Selecionar todos**: posição e texto | same | |
| Caixas de seleção | differs | Achado 2.7 |
| Painéis dos bancos: fundo, amostra, nome, valor e seta | same | Um banco (dados) |
| Grupo: caixa, ícone da carteira, nome em 18 px, **À parte da fatura**, valor e seta | same | A borda da caixa está no achado 2.7 |
| Bloco **Em outros cartões**: borda, topo de 52 px, **Fatura de janeiro**, subtotal e seta | same | |
| Títulos das colunas: textos, fundo, alinhamento e 40 px | same | |
| Dia em destaque | same | |
| Mês da data | differs | Achado 2.6 |
| Nome da compra: texto e cor | same | |
| Nome da compra: alinhamento | differs | Achado 2.1 |
| **Compra de R$ 99,70** e **R$ 120,00**, com valor em peso 600 | same | |
| **Inter · Final 3456** e **Nubank · Final 5530** | same | |
| Valor da parte à direita, R$ 49,85 e R$ 60,00 | same | |
| Etiqueta azul **Compra do mês**, sem menu | same | |
| Bolinhas V e M com **Você e Mãe**, sem menu | same | |
| Altura da linha dividida | differs | Achado 2.2 |
| Divisória entre as linhas | same | |
| Bloco **Pix e outros**: topo, **Gastos de dezembro**, R$ 50,00 e colunas | same | |
| Linha do Pix: caixa, nome, **Manual**, valor, menus e 54 px | same | |
| Ações da linha do Pix | differs | Achado 2.8 |
| Largura | same | Sem rolagem lateral |

### `aba-da-mae-sem-pix.png` · 1280 × 900

| Item | Resultado | No app |
| --- | --- | --- |
| Topo, abas e cartão preto | same | Vencimento, filtro e **Copiar resumo** como na tabela anterior |
| **Últimas parcelas** | differs | Ausente. Aprovado em Out of scope |
| Coluna **Outros cartões e Pix** com **Ver**, sem Pix | same | R$ 158,55 (dados) |
| Categorias, **Novo**, busca e as três origens | same | As contagens mudam pelos dados |
| **Selecionar todos** e caixas dos bancos | differs | Só a borda, achado 2.7 |
| Painéis dos bancos | same | Um banco (dados) |
| Grupo sem caixa, com o ícone em x = 139 e o nome em x = 193 | same | |
| **À parte da fatura**, valor e seta | same | |
| Só o bloco **Em outros cartões**, com mês, subtotal e colunas | same | |
| Mês da data | differs | Achado 2.6 |
| Nome da compra: alinhamento | differs | Achado 2.1 |
| **Compra de**, cartão, valor, tipo e responsáveis | same | |
| Altura da linha dividida | differs | Achado 2.2 |
| Largura | same | Sem rolagem lateral |

### `aba-da-mae-celular.png` · 375 × 844

| Item | Resultado | No app |
| --- | --- | --- |
| Marca, **Sair** e navegação | same | |
| Seletor de vencimento | differs | Só **Janeiro de 2027**. Anterior, fora desta entrega |
| Abas | same | |
| **Todos os cartões** em largura total | differs | Desabilitado (dados) |
| Cartão preto: título, hora, atualizar e valor | same | |
| **Copiar resumo** e **Últimas parcelas** | differs | Ausentes. Aprovado em Out of scope |
| Faixa em três linhas, com **Ver** à direita | same | |
| Categorias em uma linha que rola | same | |
| **Novo** | differs | Achado 2.10 |
| Busca e origens em largura total | same | |
| **Selecionar todos** | differs | Achado 2.9 |
| Painéis dos bancos | same | Um banco (dados) |
| Topo do grupo: nome em duas linhas, **À parte da fatura**, valor e seta | same | A borda da caixa está no achado 2.7 |
| Topo dos blocos: nome, mês embaixo, subtotal e seta, 60 px | same | |
| Divisória sob o topo do bloco | differs | Achado 2.5 |
| Dia em destaque | same | |
| Mês da data | differs | Achado 2.6 |
| Nome da compra: alinhamento | differs | Achado 2.3 |
| **Compra de**, cartão e valor da parte à direita | same | |
| Etiqueta do tipo embaixo do nome | same | |
| Bolinhas V e M sobrepostas | same | |
| Texto dos responsáveis | differs | Achado 2.4 |
| Altura da linha dividida, cerca de 126 px | same | |
| Linha do Pix: caixa, nome, **Manual**, valor e menus de 44 px | same | |
| Ações da linha do Pix | differs | Achado 2.8 |
| Largura | same | Sem rolagem lateral |

## O que foi conferido e está certo

- **Pedido e respostas citadas.** A Mãe vê as divisões de outros cartões, e a **Geral** não muda. O nome novo só aparece nas abas. As linhas não trazem **Sua parte** nem **Cartão de Você**. A aba não avisa sobre leitura incompleta (AD-078).
- **Critério 8.** A sonda C comparou a aba com a **Geral** em 3.000 faturas sorteadas, para três pessoas. As faturas tinham divisões com centavos ímpares, estornos, encargos, itens ocultos e estornos atribuídos a outra pessoa. Não houve divergência, e a soma das linhas foi sempre igual ao total.
- **No app real.** Os números foram: Mãe, R$ 158,55 na **Geral** e em outros cartões; Você, R$ 90,00 + R$ 2.826,95 = R$ 2.916,95. As buscas "60" e "120" encontram o Mercado do Bairro, e a coluna não muda. **Selecionar todos** marca só o Itaú e o Pix.
- **Critérios 16 e 17.** Ocultar o Mercado na **Geral** tira R$ 60,00 da coluna, sem oferecer **Ocultos** na aba. Vincular o Nubank à Mãe leva as compras para os bancos dela.
- **Testes.** Os 246 da web passaram. Os de `OutrosCartoesTests` também passaram. A suíte completa da API não pôde ser conferida, como explicam as notas.

## Notes

- Um estorno atribuído à Mãe, de uma compra parcelada que é de Você, aparece como **R$ -100,00** com **Compra de R$ 0,00** e **Vários responsáveis**. O total está certo, mas a linha é difícil de entender.
- Nesse mesmo caso, a linha conta em **Parcelados e recorrentes** mesmo que a parte da Mãe seja só o estorno.
- Uma compra dividida e toda estornada aparece como R$ 0,00 sem **Compra de**, porque a parte e o valor líquido são iguais. Segue a regra de valor líquido do plano.
- A busca em outros cartões não encontra a descrição do estorno dentro da compra agrupada, ao contrário dos cartões da própria pessoa.
- A mensagem de recusa da origem na API ainda diz "Escolha Tudo, Cartões ou Pix e outros", também na aba.
- A etiqueta do tipo que quebra a linha (`.lanc-tipo > .etiqueta`) vale para todas as listas. O plano registra a mudança.
- A fatura real não foi aberta. A conferência com ela continua com o usuário, como o plano prevê.
- A suíte completa da API ficou sem conferência: 111 testes passaram e 385 falharam ao carregar. Em todos os 385, o Controle de Aplicativo do Windows bloqueou a `Finny.Api.dll` compilada na pasta de rascunho. Nenhuma falha veio de uma verificação do código. O bloqueio não foi contornado, e a suíte precisa rodar de novo em um ambiente que carregue essa DLL.
