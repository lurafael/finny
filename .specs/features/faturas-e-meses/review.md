verified_sha: caed6e3cafd2c93f2a315e6baaa2702548c17817
fix_pass_sha: 47fe16cfa0924acae8c41715201f817a9696b584

# Revisão da Spec 08 · Virada da fatura e últimas parcelas (S2 a S6)

[Plano](plan.md) · Revisão dos commits depois de `9bb2757`. A única mudança fora de commit era a linha **Review** do plano.

## Veredito

**Precisa de correção.** Dois comportamentos falharam na sonda. O estorno que a ADM confirma em um cartão de outra pessoa pode descontar do gasto de **Você** (critérios 45 e 48). **Somente meus lançamentos** pode mostrar uma compra em que a pessoa não tem parte (critério 39). As outras contas do limite, de **Totais** e do mês bateram com os quadros.

## Findings

### 1. O estorno confirmado no cartão da Gabi desconta do gasto de Você

- **Regra.** Resposta do usuário: "Cada lançamento vem com o responsavel do seu cartão". E o critério 48: o estorno desconta do gasto na parte de quem ficou com ele. O critério 45 fala do lançamento que o banco envia, e este é criado pela confirmação da ADM. Por isso o texto do critério não o cita, mas o efeito contraria a resposta.
- **Causa.** `AcompanharCompraAsync`, em `api/src/Finny.Infrastructure/LeiturasFatura.cs`, só copia a pessoa dos outros estornos quando a atribuição foi escolhida pela ADM (`Propria`). A atribuição da chegada não conta como escolha, e o estorno cai em **Você**. O dono do cartão não é consultado.
- **Sonda.** Teste descartável pela API, com banco temporário e origem fictícia:

| Passo | Entrada ou resultado |
| --- | --- |
| Cartão | Final 1234, da Gabi. Antes, já havia uma compra de R$ 100,00 de **Você** nele |
| Banco envia | Parcela 1/3 de R$ 50,00 e estornos 1/3 e 2/3 de -R$ 50,00. Os três chegam com a Gabi |
| Antes de confirmar | **Totais**: Você R$ 100,00 e Gabi -R$ 50,00 |
| `POST /api/faturas/aberta/estornos-sugeridos/{id}` do 3/3 | 200, com o estorno 3/3 em **Você** |
| Depois | **Totais**: Você R$ 50,00 e Gabi -R$ 50,00 |
| Esperado | Você R$ 100,00 e Gabi -R$ 100,00 |

### 2. **Somente meus lançamentos** mostra uma compra que é toda da Gabi

- **Regra.** Critério 39: a lista mostra só os lançamentos em que a pessoa tem parte.
- **Causa.** O estorno sugerido, ainda sem confirmação, não tem atribuição e vale como de **Você**. `LinhaDaRevisao.Correspondentes`, em `api/src/Finny.Application/RevisaoDaFatura.cs`, aceita essa parte e mantém a compra na lista.
- **Sonda.** Teste descartável da projeção. No cartão de **Você**, parcelas 1/3, 2/3 e 3/3 de R$ 40,00, com os estornos 1/3 e 2/3, tudo da Gabi, e a sugestão do 3/3 pendente. Consulta da aba de **Você** com `origem=da-pessoa`.
- **Resultado.** 1 lançamento visível: a compra com responsável **Gabi** e parte **R$ 0,00**, no grupo do Nubank. Dentro dela, só a sugestão tem parte, de -R$ 40,00. O esperado era nenhum lançamento e nenhum banco. Os valores somados não mudam.

### 3. Diferenças em relação às capturas

Todas já existiam antes desta entrega, salvo indicação. Nenhuma está na tabela **Differences from the source** do plano, que afirma não haver diferença entre o canvas local e ele.

| Elemento | Capturas | O que a tela mostra |
| --- | --- | --- |
| Valor inteiro sob o filtrado, **de R$ 686,97** | somente-meus, somente-meus-celular, somente-de-gabi | 10 px. No quadro, 12 px. O estilo é anterior, mas passou a aparecer no filtro da S5 |
| **Copiar resumo** | as de tela inteira | Ausente (AD-017) |
| Aviso **Cartão novo**, com **Definir em Configurações** | dezembro, janeiro | Ausente |
| Data da leitura | as de tela inteira | **31/12/2026 às 14:02** em vez de **hoje às 14:02** |
| **Os valores podem mudar até o fechamento.** | dezembro, janeiro | Presente, como pede o critério 12. O cartão preto tem 196 px em vez de 172 |
| Texto do grupo **Pix e outros** e do cartão dele | dezembro | **Gastos de dezembro, à parte da fatura** e **2 lançamentos de dezembro, à parte da fatura** |
| Texto de **Outros cartões e Pix** | últimas-parcelas, somente-meus, somente-de-gabi | **Somado ao total da aba** em vez de **À parte da fatura** (AD-080) |
| Zero em **Totais** | dezembro, janeiro | **R$ 0,00** em vez de travessão |
| Caixas de seleção | todas | Borda escura e cantos retos, em vez de borda clara e cantos arredondados |
| Vencimento do cartão | janeiro, somente-meus, somente-de-gabi | Com o ano: **07/01/2027** |
| **total R$ 3.200,00** na parcela | janeiro, somente-meus, somente-de-gabi | Ausente. A linha tem cerca de 54 px em vez de 60 |
| Responsável de encargo e estorno | somente-meus | Texto, sem o menu |
| Linha de Pix | somente-meus, somente-de-gabi | Com **Remover** (AD-055) e sem **Sua parte** ou **Pix · gasto em** |
| Nome de **Você** na aba da Gabi | somente-de-gabi | Um nome próprio fixo no código, em `web/src/shared/api/fatura.ts` |
| **Novo** em 375 px | celular | Largura toda. No quadro, 122 px à esquerda |
| **Selecionar** em 375 px | celular | À direita. No quadro, à esquerda |
| **Limpar filtros** em 375 px | somente-meus-celular | Largura do texto. No quadro, largura toda |
| Data e botão de atualizar em 375 px | ultimas-parcelas-celular | Abaixo do título. No quadro, na mesma linha dele |
| Compra dividida em 375 px | somente-meus-celular | **Você e…** cortado. No quadro, **Dividida** |

## Notes

- As capturas `dezembro-com-banco-fechado` e `ultimas-parcelas` ainda mostram os valores de antes do critério 48. O quadro `.dc.html` está certo e a tela bate com ele.
- Estorno à vista de uma compra marcada como **Recorrente** desconta de **Compras do mês**, como o critério 48 define.
- Com mais estorno que compra, o disponível fica maior que o limite.
- Em **Últimas parcelas**, o estorno parcial sem ligação com a compra segue o dono do cartão e não desconta na aba de quem recebeu a compra.
- Estorno com número de parcela, mas sem o total, conta em **Compras do mês**. É anterior.
- A mensagem de origem inválida da API não cita `da-pessoa`.
- Em **Configurações**, C6 vem primeiro na coluna de **Você**. No quadro, vem por último. É anterior.

## Conferência das respostas

| Resposta | Resultado |
| --- | --- |
| "Fatura de dezembro vence em janeiro" | Atendida. **Dezembro · vence em janeiro**. |
| Voltar ao mês anterior para pagar e arrumar o seguinte | Atendida. As setas e as edições funcionam nos dois meses. |
| "só os meses q temos dados" | Atendida. |
| "a gente para de add valores naquela tabela" e o botão na linha do banco | Atendida. **Fechada em 30/12** e **Ver janeiro**. |
| "o pix é outra parada" | Atendida. O Pix segue o mês da própria data. |
| "Divergencia n podemos aceitar, mas vamos deixar isso pra quando acontecer" | Fora do recorte, como registrado. |
| "Ultimas parcelas queria abaixo dos cards mas antes dos bancos" e "quanto a fatura atual, proxima alivia" | Atendidas. |
| Consolidação na virada, "Isso é obvio kkkk" e "N vamos bloquear nada" | Atendidas. |
| "o 3 acho q é isos msm" e "n quero ficar criando regra" | Atendidas. |
| "Contar outros cartões" | Atendida. R$ 592,30 na coluna e R$ 72,00 em outros cartões contam R$ 664,30. |
| "sim, mostrar "Inclui R$ X em outros cartões"" | Trocada depois pelo balão, com a linha **Em outros cartões** (AD-095). |
| "Limite é só para quem tem cartão vinculado" | Atendida em **Configurações** e nas abas. |
| "o estorno de uma compra devolve o valor ao limite" | Atendida para quem fica com o estorno. O achado 1 pode dar o estorno à pessoa errada. |
| **Tudo** e **Somente meus lançamentos**, "dividido ou só eu" | Atendida, com a exceção do achado 2. |
| "Mostre o quadro do canvas antes" e "Outros cartões segue só consulta" | Quadro registrado e aprovado no plano. As linhas de outros cartões não têm controles. |
| "Cada lançamento vem com o responsavel do seu cartão" | Atendida para o que o banco envia. O achado 1 é a exceção. |
| "A, implementa e ja commita" | Atendida. O balão está em commit. |
| "calculo do q eu gastei - estorno" e "considerar em todo lugar" | Atendida em **Totais**, na aba e no limite. A soma por pessoa falha no achado 1. |

## Must never

Li cada linha da tabela do plano nos caminhos de leitura, edição, desfazimento, lote e atualização. Só os dois achados acima fugiram da regra. As outras suspeitas não se sustentaram na leitura do código.

## Inventário das capturas

**Anterior** marca uma diferença que já existia antes de `9bb2757`. **Aprovada** marca uma que o plano registra.

### dezembro-com-banco-fechado (1280 px)

| Elemento | Resultado | Na tela |
| --- | --- | --- |
| Marca, **Geral** ativa, **Configurações** e **Sair** | same | |
| Rótulo **Mês**, setas, **Dezembro** e **vence em janeiro** | same | Seta esquerda apagada |
| **Visão dos cartões**, abas, traço dourado e **Todos os cartões** | same | O grupo começa cerca de 11 px mais à direita |
| Título **Faturas em aberto** e R$ 1.793,97 | same | |
| Data da leitura | differs, anterior | Data completa |
| Botão de atualizar e **16 lançamentos em 7 de 8 cartões** | same | |
| **Copiar resumo** | differs, anterior | Ausente |
| Altura do cartão preto | differs, anterior | 196 px, pela linha do fechamento |
| Cartão **Pix e outros**, R$ 85,00 e **Ver** | same | |
| Texto do cartão de Pix | differs, anterior | **2 lançamentos de dezembro, à parte da fatura** |
| Aviso **Cartão novo** | differs, anterior | Ausente |
| Título **Totais**, cabeçalho, avatares e nomes | same | |
| **Parcelados e recorrentes** por pessoa e total | same | |
| **Compras do mês** | differs, aprovada | Você R$ 664,30 e total R$ 838,30, com o estorno descontado |
| **Estornos e encargos** | differs, aprovada | **Encargos**, R$ 5,87 |
| Travessão no zero | differs, anterior | **R$ 0,00** nos encargos |
| **Total das faturas**, **Pix e outros** e linha **Total** | same | |
| Categorias com 18, 7, 9 e 2 | same | |
| **Novo**, busca e **Tudo**, **Cartões**, **Pix e outros** | same | |
| **Selecionar todos** e caixas | differs, anterior | Borda escura |
| Nubank, **Fechada em 30/12**, **Ver janeiro** e R$ 758,97 | same | |
| Santander, Itaú e Inter: cor, cartões, valor e seta | same | |
| Grupo **Pix e outros** e R$ 85,00 | same | |
| Texto do grupo | differs, anterior | **Gastos de dezembro, à parte da fatura** |
| Altura das linhas de banco, 70 px, e espaço de 24 px | same | |

### dezembro-com-banco-fechado-celular (375 px)

| Elemento | Resultado | Na tela |
| --- | --- | --- |
| Marca, **Sair** e as duas abas do topo | same | |
| Mês em largura toda, com setas de 44 px | same | |
| Visões e **Todos os cartões** em largura toda | same | |
| Título, total e contagem | same | |
| Data da leitura | differs, anterior | Data completa |
| **Copiar resumo** | differs, anterior | Ausente |
| Linha do fechamento | differs, anterior | Presente |
| Cartão **Pix e outros** | differs, anterior | Só o texto muda |
| Aviso **Cartão novo** | differs, anterior | Ausente |
| **Totais** em blocos por pessoa | same | |
| Valores de compras e encargos | differs, aprovada | Como em 1280 px |
| Linha sem valor | differs, anterior | Aparece com **R$ 0,00** ou travessão. No quadro, some |
| Categorias que rolam de lado | same | |
| **Novo** | differs, anterior | Largura toda |
| Busca e controle de origem | same | |
| **Selecionar todos** | differs, anterior | À direita, com borda escura |
| Nubank com selo e **Ver janeiro** na segunda linha | same | |
| Outros bancos | same | |
| Texto de **Pix e outros** | differs, anterior | Três linhas |

### janeiro (1280 px, Nubank aberto)

| Elemento | Resultado | Na tela |
| --- | --- | --- |
| Topo, visões e filtro | same | |
| **Janeiro**, **vence em fevereiro**, seta direita apagada | same | |
| Total R$ 850,50 e **5 lançamentos em 3 de 8 cartões** | same | |
| Data, **Copiar resumo**, linha do fechamento e aviso **Cartão novo** | differs, anterior | Como em dezembro |
| Cartão e grupo **Pix e outros**, R$ 25,00 | differs, aprovada | Ausentes no estado montado, em 31/12. O gasto de 28/01 é criado quando janeiro chega (critério 19). O cartão preto ocupa a largura toda |
| Coluna **Pix e outros** em **Totais** | differs, aprovada | Ausente pelo mesmo motivo |
| **Totais** por pessoa: R$ 498,25, R$ 142,25 e R$ 210,00 | same | |
| Travessão no zero | differs, anterior | **R$ 0,00** |
| Contagens 6, 4, 2 e 0 | differs, aprovada | 5, 3, 2 e 0, sem o Pix |
| **Tudo**, **Cartões** e **Pix e outros** | differs, aprovada | Ausente sem Pix no mês |
| **Novo** e busca | same | |
| Caixas de seleção | differs, anterior | Borda escura |
| Nubank aberto, R$ 560,50, e final 5530 | same | |
| Vencimento | differs, anterior | **07/02/2027** |
| Cabeçalho da lista | same | |
| Mercado da Vila, R$ 184,50, **Você e Gabi** | same | |
| Cinema, R$ 56,00 | same | O ano **26** não aparece porque o relógio da sonda está em 2026 |
| Notebook, **Parcela 5/10**, R$ 320,00 | same | Mesma observação sobre o ano |
| **total R$ 3.200,00** | differs, anterior | Ausente, com a linha mais baixa |
| Santander R$ 210,00 e Itaú R$ 80,00 | same | |

### ultimas-parcelas (1280 px)

| Elemento | Resultado | Na tela |
| --- | --- | --- |
| Topo, mês e visão **Você** ativa | same | |
| R$ 1.433,67, Você R$ 1.344,97, Mãe R$ 48,70 e Gabi R$ 40,00 | same | |
| Data da leitura e **Copiar resumo** | differs, anterior | Data completa, sem o botão |
| **Parcelados e recorrentes**, R$ 619,80 e barra verde | same | |
| Disponível de parcelados | differs, aprovada | R$ 950,20, com os R$ 30,00 de outros cartões e a seta do balão |
| **Compras do mês** | differs, aprovada | R$ 592,30 e R$ 935,70 disponível |
| **de R$ 1.600,00** | same | |
| **Outros cartões e Pix**, R$ 127,00 e **Ver** | same | |
| **Últimas parcelas: janeiro alivia R$ 149,90, fevereiro mais R$ 30,00** | same | |
| **Terminam em dezembro**, Curso online, R$ 149,90 | same | |
| **Terminam em janeiro**, Fone de ouvido, R$ 30,00 | same | |
| Linhas divisórias, seta e espaços do bloco | same | Diferença de até 1 px |
| Categorias, **Novo** e busca | same | |
| Controle de origem | differs, aprovada | **Tudo** e **Somente meus lançamentos** |
| Caixas de seleção | differs, anterior | Borda escura |
| Nubank, Itaú e Santander | same | |
| Texto de **Outros cartões e Pix** | differs, anterior | **Somado ao total da aba** |

### ultimas-parcelas-celular (375 px)

| Elemento | Resultado | Na tela |
| --- | --- | --- |
| Topo, mês, visões e filtro | same | |
| Título, total e as três partes | same | |
| Data e atualizar | differs, anterior | Abaixo do título |
| **Copiar resumo** | differs, anterior | Ausente |
| Três colunas empilhadas, com barras | same | |
| Valores do limite | differs, aprovada | Como em 1280 px |
| **Últimas parcelas** em duas linhas, com os dois grupos | same | |
| Categorias e busca | same | |
| **Novo** | differs, anterior | Largura toda |
| Controle de origem | differs, aprovada | Duas opções |
| **Selecionar todos** | differs, anterior | À direita, com borda escura |
| Bancos | same | |
| Texto de **Outros cartões e Pix** | differs, anterior | **Somado ao total da aba**, em duas linhas |

### somente-meus (1280 px)

| Elemento | Resultado | Na tela |
| --- | --- | --- |
| Categorias com 14, 6, 6 e 2, e **Novo** | same | |
| Busca e **Somente meus lançamentos** ativo | same | |
| **Selecionar visíveis** e caixas | differs, anterior | Borda escura |
| **Mostrando 13 de 14 lançamentos**, R$ 1.217,97 e R$ 127,00 | same | |
| **Limpar filtros** | same | |
| Nubank, final 5530, R$ 638,27 | same | |
| **de R$ 686,97** e **de R$ 334,40** | differs, anterior | 10 px em vez de 12 px |
| Vencimento | differs, anterior | Com o ano |
| Cabeçalho da lista | same | |
| Mercado da Vila, R$ 312,40 | same | |
| IOF, R$ 5,87, **Encargo** | same | |
| Responsável do IOF e do estorno | differs, anterior | Sem o menu |
| Notebook, **Parcela 4/10**, R$ 320,00 | same | |
| Totais das parcelas | differs, anterior | Ausentes |
| Farmácia Popular fora da lista | same | |
| Itaú, final 2345, R$ 294,40 | same | |
| Restaurante da Praça, R$ 80,00 | same | Sem **Manual**, porque a sonda o cria como compra do banco |
| Livraria Central, R$ 64,50 | same | |
| Plano de celular, R$ 60,00, **Compra de R$ 100,00** | same | |
| Academia, sem repetir a data | same | |
| Santander, final 4021, R$ 285,30 | same | |
| Posto Avenida, R$ 180,00 | same | |
| Estorno Loja Online, -R$ 44,60 em verde | same | |
| Curso online, **Parcela 12/12**, R$ 149,90 | same | Data **jan 26**. No quadro, **jan**, pela mesma diferença de relógio |
| **Outros cartões e Pix**, R$ 127,00 | same | |
| Texto do grupo | differs, anterior | **Somado ao total da aba** |
| **Em outros cartões**, R$ 102,00 | same | |
| Papelaria Aurora e Fone de ouvido, só consulta | same | |
| **Pix e outros**, R$ 25,00 | same | |
| Linha do Streaming | differs, anterior | **Vence em 28/12 · todo mês** e **Remover** |

### somente-meus-celular (375 px)

| Elemento | Resultado | Na tela |
| --- | --- | --- |
| Categorias e busca | same | |
| **Novo** | differs, anterior | Largura toda |
| Controle de origem, com o texto inteiro | same | |
| **Selecionar visíveis** | differs, anterior | À direita, com borda escura |
| Texto do resumo, em três linhas | same | |
| **Limpar filtros** | differs, anterior | Largura do texto |
| Nubank e Itaú, com os valores filtrados | same | |
| Valor inteiro | differs, anterior | 10 px |
| Vencimento | differs, anterior | **vence em 07/01/2027** em vez de **vence 07/01** |
| Mercado, IOF e Notebook | same | |
| Total da parcela e menu do IOF | differs, anterior | Ausentes |
| Restaurante, Livraria e Academia | same | |
| Responsável do Plano de celular | differs, anterior | **Você e…** em vez de **Dividida** |
| Tipo e responsável lado a lado, com 44 px | same | |

### somente-de-gabi (1280 px)

| Elemento | Resultado | Na tela |
| --- | --- | --- |
| Categorias com 4, 2, 2 e 0, e **Novo** | same | |
| Busca e **Somente de Gabi** ativo | same | |
| **Selecionar visíveis** e caixas | differs, anterior | Borda escura |
| **Mostrando 4 de 4 lançamentos**, R$ 80,00 e R$ 100,00 | same | |
| **Limpar filtros** | same | |
| Itaú, final 1234, R$ 50,00 | same | |
| **de R$ 80,00** | differs, anterior | 10 px em vez de 12 px |
| Vencimentos | differs, anterior | Com o ano |
| Fone de ouvido, **Compra de R$ 80,00**, **Parcela 2/3** | same | |
| Total da parcela | differs, anterior | Ausente |
| **Você e Gabi** | differs, anterior | Um nome próprio no lugar de **Você** |
| Inter, Padaria do Bairro, R$ 30,00 | same | |
| **Outros cartões e Pix**, R$ 100,00 | same | |
| Texto do grupo | differs, anterior | **Somado ao total da aba** |
| Plano de celular, R$ 40,00, **Compra de R$ 100,00** | same | |
| Conserto da bicicleta, R$ 60,00, **Manual** | same | |
| Segunda linha do conserto | differs, anterior | **Remover** no lugar de **Pix · gasto em 18/12** |

### Quadros sem captura no plano (1280 px)

| Quadro | Resultado | Na tela |
| --- | --- | --- |
| Você, dois limites | same | Valores, barras, setas e **de R$ 1.600,00**, fora as diferenças anteriores do cartão preto |
| Conta do limite aberta | same | Compras R$ 636,90, estornos -R$ 44,60, outros cartões R$ 72,00 e conta R$ 664,30, na mesma posição e largura |
| Gabi, um limite | same | R$ 110,00 disponível de R$ 200,00. **Compras do mês** sem barra. **Você** aparece com o nome fixo (anterior) |
| Tudo fechado | same | **Faturas fechadas**, sem a linha do fechamento, com selo e **Ver janeiro** nos quatro bancos |
| Cartões | differs, anterior | Sem **Novo responsável** e sem **Quem acessa estes cartões**. Engrenagens e limites iguais |
| Editar responsável | differs, aprovada | Nome só para leitura, sem **Excluir**. O foco começa no primeiro limite |

## Como foi verificado

- `dotnet test`, 614 testes aprovados. Suíte da interface, 286 aprovados.
- As duas sondas são testes em uma cópia do projeto fora do repositório, com banco temporário e origem fictícia.
- Para as telas, montei os dados dos quadros no servidor real de teste, em um banco descartável com o relógio em 31/12/2026. O navegador recebeu essas respostas por interceptação, no pacote de teste da interface. O app do usuário e o banco real não foram usados.
- **Quase no limite** e **Estourou** foram vistos com a resposta alterada no navegador. As cores e os textos apareceram certos.
- Em 1280 × 900 e 375 × 844, nenhuma das telas abertas rolou de lado, inclusive com o balão e a gaveta abertos.
