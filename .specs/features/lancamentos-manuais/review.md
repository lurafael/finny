verified_sha: f7ff39cadf02c6e4f00ca715174983af84d992dd
fix_pass_sha: 7892e139e50a3598621223e93cdefd52f335932e

# Revisão da Spec 07.2 · Lançamentos manuais e Pix e outros

[Plano](plan.md) · Revisão dos commits depois de `f89c400`, exceto o `c8ec70e`, que planeja a 07.3.

## Veredito

**Precisa de correção.** O pedido, as respostas citadas no plano e os critérios foram atendidos, com uma exceção no criterion 21: **Desfazer divisão** pode deixar os próximos meses com a pessoa errada. Há também sete diferenças visuais que o plano não aprovou. A mais visível é a dos círculos dos botões de rádio, que cobrem o texto de **Tipo** enquanto a janela salva.

## Findings

### 1. Desfazer divisão troca o responsável dos próximos meses

**Desfazer divisão** não volta os próximos ao que eram antes da divisão. Eles passam a ser do dono do gasto deste mês, mesmo quando a ADM escolheu esse dono com **Só este**. O valor inteiro dos meses seguintes vai para a pessoa errada, e o aviso diz só **Divisão desfeita em Aluguel e nos próximos**, sem **Desfazer**.

- **Regra quebrada.** Criterion 21: **Só este** não muda os próximos, e **Desfazer divisão** "volta também os próximos quando eles foram divididos junto, sem perguntar, como nos parcelados". Nos parcelados, cada parcela volta para o próprio dono.
- **Causa.** Em `LeiturasFatura.cs`, `DividirAsync` grava os próximos com o dono deste mês (`new(dono, partes)`). `DesfazerDivisaoAsync` só tira a divisão (`repeticao.Proximos with { Divisao = null }`) e não usa o estado anterior, que está em `edicoes_recorrencia`.
- **Sonda no servidor**, com relógio de teste e banco descartável:

| Passo | Pedido |
| --- | --- |
| 1 | Aluguel recorrente de R$ 1.000,00, a partir de 27/12/2026, de **Você** |
| 2 | Atribuir a Gabi com `alcance: este` |
| 3 | Dividir entre Gabi e Mãe, R$ 500,00 cada, com `alcance: este-e-proximos` |
| 4 | `POST .../divisao/desfazer` |
| 5 | Consultar em 05/01/2027 |

- **Resultado.** O aluguel de janeiro veio de **Gabi**. O esperado era **Você**. Com o **Desfazer** do aviso no passo 4 (`alcance/desfazer`), janeiro veio de **Você**.
- **Na tela.** Os mesmos passos pelos menus, no app com banco fictício, deixaram a recorrência gravada para Gabi.

### 2. Diferenças visuais que o plano não aprovou

| Quadro | Elemento | O que a tela mostra |
| --- | --- | --- |
| 4f | **Tipo** enquanto salva | Os círculos dos rádios aparecem em cima de **Gasto por Pix** e **Recorrente**. O mesmo acontece no aviso **Não deu para confirmar se foi salvo.** A regra `.partes :is(input, select):disabled { opacity: 1 }` vence o `opacity: 0` do rádio. |
| 4f | Giro do botão **Salvando…** | Cinza (`#94959d`) sobre o dourado, quase invisível. No quadro, é branco. |
| 4g | Linha recém-adicionada | Fundo branco. No quadro, a linha tem o fundo creme `#fbf6ea` (`.lanc.recem`), também ao salvar em **Pix e outros**. |
| 4e | Ícone do erro no campo | Triângulo de aviso. No quadro, é um círculo com X. |
| 4c, 4d | Texto das opções de **Tipo** | 13 px. No quadro, 14 px. |
| 4c, 4d | **Fica à parte e não soma no total da fatura.** | 14 px. No quadro, 13 px. |
| 3, 4h, 3 Gabi, 3 Mãe | Botão **Novo** | 115 px de largura, com 14 px de margem interna. No quadro, 123 px e 18 px. |

## Notes

- Trocar **Tipo** com a **Descrição** vazia já mostra **Digite uma descrição.**, porque sair do campo conta como visita. A janela cresce nesse momento, e um clique na borda de **Cancelar** pode não pegar. Esse clique não foi testado.
- **Adicionar** bloqueado usa opacidade 0,6. No quadro, 0,42.
- Os campos ficam com fundo cinza enquanto a janela salva. No quadro, continuam brancos. Decorre de travar os campos.
- No canvas, a linha de um gasto por Pix traz **Pix · gasto em 18/12** quando o grupo está aberto. A tela mostra só a data em destaque. O estado aberto não está desenhado nos quadros citados.
- **Divisão desfeita em … e nos próximos** não oferece **Desfazer**. É o mesmo comportamento dos parcelados.
- Um gasto cadastrado para um mês futuro só pode ser removido pelo aviso, até o mês chegar. Decorre de a tela mostrar só o mês atual.
- O comentário de `TipoDoLancamento`, em `CartaoDaFatura.tsx`, ainda diz que o gasto fora do cartão tem só a etiqueta. Mudou na S5.
- Em 375 px, **Remover** desce para outra linha com recuo de 8 px quando a descrição é longa.

## Conferência do pedido e das respostas

| Trecho | Resultado |
| --- | --- |
| Partir da `main`, em um branch novo, e registrar a aprovação antes de codar | Atendido. |
| Uma fatia por vez, na ordem S1, S2, S3, S5 e S4, com testes e um commit local por fatia | Atendido na ordem. A S1 ficou em dois commits, `7707ef1` e `769ca1c`. As outras têm um cada. |
| Q1 "Só Pix e outros" | Atendido. Não há cadastro em cartão. |
| Q2 "o dia que o cara definir" e Q5 "n tem relacao uma coisa com a outra" | Atendido. Com a fatura de janeiro aberta, os gastos aparecem em dezembro. |
| Q3 "seguir a data uai sempre igual" | Atendido. Conferido no código e nos testes dos dias 27 e 31, por mês e por ano. |
| Q4 "Remover na linha" e Q6 "Perguntar na hora" | Atendido no app. **Desfazer** devolveu o gasto e o valor nos dois casos. |
| Q7 "se eu divido um mes precisa perguntar igual faz com parcelados po" | A pergunta aparece. O desfazimento falha no caso do Finding 1. |
| Q8 "é compra do mes ou recorrente, n muda nada, pra q regra diferente?" | Atendido. Usa o mesmo menu **Tipo** das compras. |
| Q9 "nao é pra mudar nada em limite em" | Atendido. O cadastro pede só o nome. |

## Must never

| Regra | Resultado |
| --- | --- |
| Somar o gasto na fatura | Fatura em R$ 964,40 com R$ 85,00, R$ 127,00 e R$ 1.095,00 em **Pix e outros**. Os subtotais dos cartões não mudaram, e Configurações não mostra o gasto. |
| Cadastrar duas vezes | O ID é conferido antes das outras regras, com a trava de escrita. **Tentar de novo** depois de uma falha simulada deixou um gasto só. |
| Repetir duas vezes no mês ou trazer o mês removido | Índice único por recorrência e mês. O mês removido conserva o registro. |
| Perder o gasto ao atualizar o banco | A conciliação e a troca de estorno ignoram o gasto. |
| Apagar de vez | Remover só marca o desfecho. |
| Confundir com estorno | As duas rotas exigem um ajuste de estorno. |
| Gravar sem sessão ou em outra conta | As rotas usam a proteção existente, e a conta é conferida na transação. Conferido no código e nos testes. |

## Quadros

O app rodou com origem bancária fictícia e banco descartável, em 1280 px e na altura de cada quadro. As telas longas foram capturadas inteiras. Só a sessão foi simulada em todas. No 4f, a resposta do cadastro foi segurada no navegador. Os nomes e valores bancários dos quadros são outros e não contam como diferença.

"aprovada" indica uma diferença prevista no plano. "fora" indica um elemento de outra spec, que já faltava ou já era assim antes desta.

### 3 · Geral (1280 × 1476)

| Elemento | Resultado | Tela |
| --- | --- | --- |
| Cabeçalho, navegação e **Sair** | same | |
| Navegação de vencimentos com calendário | differs, fora | Só o vencimento aberto. |
| Abas e **Todos os cartões** | same | Só há aba para quem tem cartão vinculado. |
| Cartão preto: título, valor, data, contagem e atualizar | same | |
| **Copiar resumo** | differs, fora | Não aparece. |
| Altura do cartão preto e do card | differs, fora | 196 px em vez de 172, pela linha **Os valores podem mudar até o fechamento.** |
| Card **Pix e outros**: posição, largura, fundo, borda e cantos | same | |
| Card: título, valor e **Ver** com seta, dourado | same | |
| Card: texto menor | differs, aprovada | **2 lançamentos de dezembro, à parte da fatura** |
| Aviso de cartão novo | differs, fora | Não aparece. |
| **Totais**: título, colunas, alinhamento e altura das linhas | same | |
| **Totais**: coluna **Pix e outros** com divisória à esquerda e valor em negrito | same | |
| **Totais**: pessoa sem compra no cartão | differs, aprovada | **R$ 0,00** em vez de travessão (criterion 7). |
| **Totais**: linha de total com fundo cinza | same | |
| Categorias com contagem e traço dourado | same | |
| Botão **Novo**: posição, ícones, borda e altura | same | |
| Botão **Novo**: largura | differs | 115 px em vez de 123. |
| Busca | same | |
| **Tudo**, **Cartões** e **Pix e outros** | same | |
| **Selecionar todos** | differs, fora | Não aparece. |
| Painéis dos bancos | same | |
| Grupo **Pix e outros** no fim: ícone de carteira, nome, valor, seta e altura | same | |
| Grupo: texto menor | differs, aprovada | **Gastos de dezembro, à parte da fatura** |

### 3 · Visão da Gabi (1280 × 1275)

| Elemento | Resultado | Tela |
| --- | --- | --- |
| Cabeçalho, abas e aba ativa | same | |
| Navegação de vencimentos e **Copiar resumo** | differs, fora | Não aparecem. |
| Cartão preto com valor, data e atualizar | same | |
| Distribuição por pessoa no cartão preto | same | Não aparece nestes dados, porque só uma pessoa tem saldo. |
| Faixa com três colunas iguais e divisórias | same | |
| Coluna **Pix e outros** com valor e **Ver** | same | R$ 60,00, a parte dela. |
| **Últimas parcelas** | differs, fora | Não aparece. |
| Categorias, busca e origem | same | |
| Botão **Novo**: largura | differs | 115 px em vez de 123. |
| **Selecionar todos** | differs, fora | Não aparece. |
| Painel do banco | same | |
| Grupo **Pix e outros** só com os gastos dela | same | |
| Grupo: texto menor | differs, aprovada | Traz o mês. |

### 3 · Visão da Mãe (1280 × 1003)

| Elemento | Resultado | Tela |
| --- | --- | --- |
| Cabeçalho, abas e filtro bloqueado com um cartão | same | |
| Navegação de vencimentos e **Copiar resumo** | differs, fora | Não aparecem. |
| Cartão preto sem distribuição | same | |
| Faixa com **Pix e outros** em R$ 0,00, sem **Ver** | same | |
| **Últimas parcelas** e **Selecionar todos** | differs, fora | Não aparecem. |
| Categorias e busca | same | |
| Sem filtro de origem | same | |
| Botão **Novo**: largura | differs | 115 px em vez de 123. |
| Painel do banco e nenhum grupo **Pix e outros** | same | |

### 4h · Novo (1280 × 1476)

| Elemento | Resultado | Tela |
| --- | --- | --- |
| Menu alinhado à direita do botão, com 240 px, fundo branco e sombra | same | |
| **Adicionar lançamento** com ícone de recibo | same | |
| **Adicionar responsável** com ícone de pessoa | same | |
| Botão **Novo**: largura | differs | 115 px em vez de 123. |
| Restante da página | same | Como no quadro da Geral. |

### 4c · Gasto por Pix (1280 × 938)

| Elemento | Resultado | Tela |
| --- | --- | --- |
| Janela de 560 px, centralizada, com cantos de 8 px, sombra e fundo escurecido | same | |
| Altura da janela | differs, aprovada | 509 px em vez de 588, sem **Onde foi**. |
| Título e botão de fechar | same | |
| Subtítulo | differs, aprovada | **Para o que foi pago sem cartão.** |
| **Onde foi** | differs, aprovada | Não aparece. |
| **Tipo**: fundo, borda, opção marcada e altura | same | |
| **Tipo**: tamanho do texto | differs | 13 px em vez de 14. |
| **Descrição** e **Valor** na mesma linha, com **R$** | same | |
| **Data do gasto** e **Responsável** na largura toda | same | |
| Dica: texto e cor | same | |
| Dica: tamanho | differs | 14 px em vez de 13. |
| Campos preenchidos e foco | differs, aprovada | Abre vazio, com a data de hoje e o foco em **Descrição** (criterion 1). |
| Rodapé com divisória, **Cancelar** e **Adicionar** | same | **Adicionar** fica bloqueado até preencher. |

### 4d · Recorrente (1280 × 938)

| Elemento | Resultado | Tela |
| --- | --- | --- |
| Janela, título, fechar e rodapé | same | |
| Subtítulo e **Onde foi** | differs, aprovada | Como no 4c. |
| **Recorrente** marcado | same | |
| **Tipo** e dica: tamanho do texto | differs | Como no 4c. |
| **Valor de cada vez** | same | |
| **Próxima data** e **Frequência** lado a lado, com **Todo mês** | same | |
| **Responsável** | same | |

### 4e · Valor inválido (1280 × 938)

O quadro usa a janela de cartão. A conferência vale para o que é comum.

| Elemento | Resultado | Tela |
| --- | --- | --- |
| **Cartão** e **Vencimento da fatura** | differs, aprovada | Não aparecem. |
| Borda e halo vermelhos no campo | same | |
| **Informe um valor maior que zero.** em 13 px, abaixo do campo | same | |
| Ícone do erro | differs | Triângulo em vez de círculo com X. |
| **Adicionar** bloqueado | same | Um pouco menos claro. Ver as notas. |

### 4f · Salvando (1280 × 938)

| Elemento | Resultado | Tela |
| --- | --- | --- |
| Janela aberta com os valores digitados | same | |
| Texto das opções de **Tipo** à vista | differs | Os círculos dos rádios cobrem os nomes. |
| **Salvando…** no botão, com os dois botões bloqueados | same | |
| Cor do giro | differs | Cinza em vez de branco. |

### 4g · Adicionado (1280 × 1927)

| Elemento | Resultado | Tela |
| --- | --- | --- |
| Grupo aberto com o lançamento no lugar da data | differs, aprovada | O grupo é **Pix e outros**. |
| Colunas **Data**, **Compra**, **Valor**, **Tipo** e **Responsável** | same | |
| Selo **Manual** e menus de tipo e responsável | same | |
| Fundo creme na linha recém-adicionada | differs | Fundo branco. |
| **Remover** na linha | differs, aprovada | AD-055. |
| Caixa de seleção na linha | differs, fora | Não aparece. |
| Aviso escuro no pé, com marca dourada e **Desfazer** | same | **Feira do livro adicionado em Pix e outros** |

### 1b · Responsável (1280 × 1010)

| Elemento | Resultado | Tela |
| --- | --- | --- |
| Gaveta de 520 px à direita, na altura toda | same | |
| Cabeçalho com título, fechar e divisória | same | **Novo responsável**, como no canvas para um cadastro. |
| **Nome** | same | Vazio e com o foco. |
| **Limites do mês** | differs, aprovada | Não aparece. |
| **Excluir** | differs, aprovada | Não aparece. |
| Rodapé com **Cancelar** e **Salvar** | same | |

## Como foi verificado

- Leitura do código do servidor e da interface, com atenção a desfazimento, centavos, limites e regras existentes.
- Jornada no Chrome com a API em execução: cadastro a partir da aba da Gabi com busca ativa, mês futuro, data e valor fora do limite, troca de tipo, remoção, os dois desfazimentos, origem e Configurações.
- Em 1280 px e 375 px, a página não rolou de lado com o grupo aberto, nem com a pergunta do **Remover**.
- Passaram 371 testes do servidor e 218 da interface. Nenhum deles cobre a sequência do Finding 1.
- A fatura real não foi usada.
