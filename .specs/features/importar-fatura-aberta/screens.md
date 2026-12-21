# Importar a fatura em aberto — telas

**Verifier**: independent sub-agent (author != verifier)
**Round**: 2

Após a segunda revisão independente, o usuário pediu fidelidade ao canvas. O autor corrigiu os pontos registrados e recapturou as seis telas no Chrome com dados fictícios. A conferência local comparou o SVG, a cor e a posição do selo, o texto do aviso, o alinhamento dos ícones e as medidas do resumo zerado. A revisão independente original fica preservada em `spec-01/trabalho-local`.
Recapturei em Chrome a 1× no commit `d38382b62087ba83a53c22ccc97e312dcef0f5f0`, com respostas fictícias e nas dimensões originais de cada quadro. Usei a primeira abertura para o carregamento inicial e o botão **Atualizar dados do banco** para a atualização em curso. AD-001 cobre calendário, navegação por pessoa, seleção, busca, filtros, edição, Configurações, Copiar resumo, lançamentos manuais e fora do cartão, além da atribuição das compras a **Você**. Os valores de exemplo que mudam por essas exclusões foram aceitos. AD-002 rege a falha após leitura útil. O quadro de falha abaixo foi capturado antes de qualquer leitura útil.

| Screen | Compared with | Verdict | Finding |
| --- | --- | --- | --- |
| `captures/Finny-3-Geral.running.png` | `captures/Finny-3-Geral.png` | matches | Conferência local após o ajuste. |
| `captures/Finny-3-Geral-Incompleta.running.png` | `captures/Finny-3-Geral-Incompleta.png` | matches | Conferência local após o ajuste. |
| `captures/Finny-3e-Indisponivel.running.png` | `captures/Finny-3e-Indisponivel.png` | matches | Conferência local após o ajuste. |
| `captures/Finny-3f-Primeira-Leitura.running.png` | `captures/Finny-3f-Primeira-Leitura.png` | matches | Conferência local após o ajuste. |
| `captures/Finny-3g-Atualizando.running.png` | `captures/Finny-3g-Atualizando.png` | matches | Conferência local após o ajuste. |
| `captures/Finny-3h-Sem-Lancamentos.running.png` | `captures/Finny-3h-Sem-Lancamentos.png` | matches | Conferência local após o ajuste. |

### `captures/Finny-3-Geral.running.png`

1280 × 3412 px.

| Element | Result | Picture draws |
| --- | --- | --- |
| Cabeçalho em fundo cinza-claro, marca Finny em preto à esquerda e Geral em amarelo sobre aba preta arredondada | same |  |
| Ícone amarelo de cartão na marca | same | O ícone reutiliza o caminho SVG do canvas, incluindo o traço de uma lateral à outra. |
| Configurações e selo Edições salvas no Finny no topo | same | Ausências abrangidas por AD-001. |
| Faixa Vencimento com mês em branco à esquerda e separador cinza abaixo | same | O mês e o ano ficam visíveis no recorte sem calendário, conforme AD-001 e FAT-04. |
| Janeiro, Fevereiro, calendário, Visão dos cartões, pessoas e Todos os cartões | same | Ausências abrangidas por AD-001. |
| Painel preto arredondado Faturas em aberto com título branco em negrito à esquerda | same |  |
| Espaço entre áreas da página | same |  |
| Fora do cartão e Copiar resumo no cabeçalho da fatura | same | Ausências abrangidas por AD-001. O painel preto ocupa a largura liberada. |
| Dados do banco no canto superior direito e botão quadrado com setas circulares | same | A data aparece por extenso numérico e continua associada à mesma hora. |
| Contagem abaixo dos dados do banco | same | 15 lan?amentos em 7 de 8 cart?es ap?s retirar o lan?amento manual previsto em AD-001. |
| Valor principal branco e grande, na parte inferior esquerda | same | R$ 1.713,97 corresponde aos lançamentos bancários após AD-001. |
| Aviso de cartão novo com ação Definir em Configurações | same | Ausência abrangida por AD-001. |
| Totais em superfície branca, título preto à esquerda e tabela com cabeçalho e rodapé sombreados | same |  |
| Totais com colunas Parcelados e recorrentes, Compras do mês e Estornos e encargos entre Responsável e Total das faturas | same |  |
| Linhas Você e agregado em negrito no rodapé, sem Gabi, Mãe e Fora do cartão | same | Atribuição e exclusões conforme AD-001. |
| Filtros por tipo, adicionar lançamento, busca, seletor Tudo/Cartões/Fora do cartão e Selecionar todos | same | Ausências abrangidas por AD-001. |
| Grupos brancos arredondados em coluna, título e contagem à esquerda e subtotal à direita | same |  |
| Identidade visual por cartão e bandeira ao lado do título | same |  |
| Metadados dos cartões e responsáveis | same | Os responsáveis pessoais, a edição e as referências a Configurações saíram do recorte por AD-001. Os lançamentos ficam em Você. |
| Estado Sem responsável | same |  |
| Subtotal do Inter com destaque laranja | same |  |
| Cabeçalhos Lançamento, Valor, Tipo e Responsável em faixa cinza, com valores à direita | same |  |
| Linhas bancárias com descrição em seminegrito, data cinza logo abaixo e separadores horizontais | same |  |
| Rótulos estáticos cinza de parcela e encargo | same |  |
| C6 •• 9012 com zero, separador e Sem lançamentos neste vencimento. | same |  |
| Linhas manuais, seletores e grupo Fora do cartão | same | Ausências abrangidas por AD-001. A retirada de Restaurante da Praça reduz o Itaú •• 2345 e o total em R$ 80,00. |
| Ordem e conteúdo dos grupos com lançamentos | same | Nubank •• 6120 (Papelaria Aurora), Itaú •• 2345 (Livraria Central, Plano de celular, Academia), Nubank •• 5530 (Mercado da Vila, Farmácia Popular, Notebook, IOF de compra internacional), Santander •• 4021 (Posto Avenida, Curso online, Estorno Loja Online), Itaú •• 1234 (Fone de ouvido), Inter •• 3456 (Padaria do Bairro) e Santander •• 7788 (Feira de sábado, Fogão). |
| Estorno Loja Online, valor negativo verde e chip cinza de tipo | same |  |

### `captures/Finny-3-Geral-Incompleta.running.png`

1280 × 3176 px.

| Element | Result | Picture draws |
| --- | --- | --- |
| Cabeçalho em fundo cinza-claro, marca Finny em preto à esquerda e Geral em amarelo sobre aba preta arredondada | same |  |
| Ícone amarelo de cartão na marca | same | O ícone reutiliza o caminho SVG do canvas, incluindo o traço de uma lateral à outra. |
| Configurações e selo Edições salvas no Finny no topo | same | Ausências abrangidas por AD-001. |
| Faixa Vencimento com mês em branco à esquerda e separador cinza abaixo | same | O mês e o ano ficam visíveis no recorte sem calendário, conforme AD-001 e FAT-04. |
| Janeiro, Fevereiro, calendário, Visão dos cartões, pessoas e Todos os cartões | same | Ausências abrangidas por AD-001. |
| Painel preto arredondado Faturas em aberto com título branco em negrito à esquerda | same |  |
| Espaço entre áreas da página | same |  |
| Fora do cartão e Copiar resumo no cabeçalho da fatura | same | Ausências abrangidas por AD-001. O painel preto ocupa a largura liberada. |
| Dados do banco no canto superior direito e botão de atualização | same | A data em formato numérico acompanha a leitura de exemplo. |
| Chip claro Subtotal parcial na linha do título | same | O selo usa o fundo do canvas e começa 222 px após o início do título. |
| Contagem de lançamentos e cartões recebidos abaixo de Dados do banco | same | 11 lançamentos e 6 de 8 cartões recebidos após retirar o lançamento manual previsto em AD-001. |
| Subtotal grande em branco no canto inferior esquerdo | same | R$ 1.398,67 desconta o lançamento manual previsto em AD-001. |
| Aviso de cobertura amarelo-claro com contorno âmbar e botão branco Tentar de novo à direita | same |  |
| Triângulo e frase compacta com origens em negrito, motivo e indicação de que os itens recebidos continuam na lista | same | O aviso usa Faltam lançamentos de, junta os cartões com e e alinha o triângulo à primeira linha. |
| Totais em superfície branca, título preto à esquerda e tabela com cabeçalho e rodapé sombreados | same |  |
| Totais com colunas Parcelados e recorrentes, Compras do mês e Estornos e encargos entre Responsável e Total das faturas | same |  |
| Linhas Você e agregado em negrito no rodapé, sem Gabi, Mãe e Fora do cartão | same | Atribuição e exclusões conforme AD-001. |
| Filtros por tipo, adicionar lançamento, busca, seletor Tudo/Cartões/Fora do cartão e Selecionar todos | same | Ausências abrangidas por AD-001. |
| Grupos brancos arredondados em coluna, título e contagem à esquerda e subtotal à direita | same |  |
| Identidade visual por cartão e bandeira ao lado do título | same |  |
| Metadados dos cartões e responsáveis | same | Os responsáveis pessoais, a edição e as referências a Configurações saíram do recorte por AD-001. Os lançamentos ficam em Você. |
| Estado Sem responsável | same |  |
| Cabeçalhos Lançamento, Valor, Tipo e Responsável em faixa cinza, com valores à direita | same |  |
| Linhas bancárias com descrição em seminegrito, data cinza logo abaixo e separadores horizontais | same |  |
| Rótulos estáticos cinza de parcela e encargo | same |  |
| C6 •• 9012 com zero, separador e Sem lançamentos neste vencimento. | same |  |
| Linhas manuais, seletores e grupo Fora do cartão | same | Ausências abrangidas por AD-001. A retirada de Restaurante da Praça reduz o Itaú •• 2345 e o total em R$ 80,00. |
| Grupos bancários disponíveis na ordem da referência | same | Nubank •• 6120, Itaú •• 2345, Nubank •• 5530, Itaú •• 1234 e Santander •• 7788 preservam os lançamentos bancários. Os dois cartões pendentes continuam nas posições do Santander •• 4021 e Inter •• 3456. |
| Santander •• 4021 e Inter •• 3456 com chip Não chegou, aguardando o banco e subtotal Indisponível | same |  |
| Divisória e texto dos cartões que ainda não chegaram com explicação de que o valor ficou fora do subtotal | same |  |

### `captures/Finny-3e-Indisponivel.running.png`

1280 × 1270 px.

| Element | Result | Picture draws |
| --- | --- | --- |
| Cabeçalho em fundo cinza-claro, marca Finny em preto à esquerda e Geral em amarelo sobre aba preta arredondada | same |  |
| Ícone amarelo de cartão na marca | same | O ícone reutiliza o caminho SVG do canvas, incluindo o traço de uma lateral à outra. |
| Configurações e selo Edições salvas no Finny no topo | same | Ausências abrangidas por AD-001. |
| Faixa Vencimento com mês em branco à esquerda e separador cinza abaixo | same | O mês e o ano ficam visíveis no recorte sem calendário, conforme AD-001 e FAT-04. |
| Janeiro, Fevereiro, calendário, Visão dos cartões, pessoas e Todos os cartões | same | Ausências abrangidas por AD-001. |
| Painel preto arredondado Faturas em aberto com título branco em negrito à esquerda | same |  |
| Espaço entre áreas da página | same |  |
| Fora do cartão e Copiar resumo no cabeçalho da fatura | same | Ausências abrangidas por AD-001. O painel preto ocupa a largura liberada. |
| Última tentativa com hora e botão quadrado de atualização no alto à direita | same | A data numérica acompanha a tentativa de exemplo. |
| Nenhum lançamento recebido do banco abaixo da última tentativa | same |  |
| Total indisponível em branco na parte inferior esquerda do painel | same |  |
| Aviso vermelho-claro com borda fina e botão branco Tentar de novo à direita | same |  |
| Triângulo, mensagem sobre falha do mês e explicação de que a falha não confirma zero | same | O triângulo fica alinhado à primeira linha. |
| Totais branco com mensagem Sem lançamentos recebidos, não dá para calcular quanto cabe a cada um nas faturas. | same | A mensagem aparece inteira e a tabela fora do cartão foi retirada por AD-001. |
| Área inferior do quadro sem grupos de cartões após a retirada do grupo Fora do cartão e dos filtros | same |  |

### `captures/Finny-3f-Primeira-Leitura.running.png`

1280 × 900 px.

| Element | Result | Picture draws |
| --- | --- | --- |
| Cabeçalho em fundo cinza-claro, marca Finny em preto à esquerda e Geral em amarelo sobre aba preta arredondada | same |  |
| Ícone amarelo de cartão na marca | same | O ícone reutiliza o caminho SVG do canvas, incluindo o traço de uma lateral à outra. |
| Configurações e selo Edições salvas no Finny no topo | same | Ausências abrangidas por AD-001. |
| Painel preto arredondado de largura integral, com título Primeira leitura dos seus cartões | same |  |
| Indicador circular e texto Buscando a fatura em aberto no banco… na segunda linha | same |  |
| Texto auxiliar O total aparece quando os lançamentos chegarem. na base do painel | same |  |
| Totais branco com título à esquerda e duas faixas cinza arredondadas, a segunda mais curta | same |  |
| Duas caixas de cartão brancas arredondadas abaixo de Totais | same |  |
| Esqueletos separados de ícone, título e subtotal no cabeçalho das duas caixas | same |  |
| Três barras de lançamentos em cada caixa, em larguras alternadas | same |  |
| A composição inteira cabe no quadro, sem valor, vencimento ou controles de fatura | same |  |

### `captures/Finny-3g-Atualizando.running.png`

1280 × 3412 px.

| Element | Result | Picture draws |
| --- | --- | --- |
| Cabeçalho em fundo cinza-claro, marca Finny em preto à esquerda e Geral em amarelo sobre aba preta arredondada | same |  |
| Ícone amarelo de cartão na marca | same | O ícone reutiliza o caminho SVG do canvas, incluindo o traço de uma lateral à outra. |
| Configurações e selo Edições salvas no Finny no topo | same | Ausências abrangidas por AD-001. |
| Faixa Vencimento com mês em branco à esquerda e separador cinza abaixo | same | O mês e o ano ficam visíveis no recorte sem calendário, conforme AD-001 e FAT-04. |
| Janeiro, Fevereiro, calendário, Visão dos cartões, pessoas e Todos os cartões | same | Ausências abrangidas por AD-001. |
| Painel preto arredondado Faturas em aberto com título branco em negrito à esquerda | same |  |
| Espaço entre áreas da página | same |  |
| Fora do cartão e Copiar resumo no cabeçalho da fatura | same | Ausências abrangidas por AD-001. O painel preto ocupa a largura liberada. |
| Atualizando dados do banco… e botão de atualização desabilitado na parte superior direita | same |  |
| Indicador circular antes de Atualizando dados do banco… | same |  |
| Contagem do snapshot anterior abaixo do estado de atualização | same | 15 lançamentos em 7 de 8 cartões, preservados durante a atualização, conforme o recorte de AD-001. |
| Valor principal branco e grande, na parte inferior esquerda | same | R$ 1.713,97 corresponde aos lançamentos bancários após AD-001. |
| Aviso de cartão novo com ação Definir em Configurações | same | Ausência abrangida por AD-001. |
| Totais em superfície branca, título preto à esquerda e tabela com cabeçalho e rodapé sombreados | same |  |
| Totais com colunas Parcelados e recorrentes, Compras do mês e Estornos e encargos entre Responsável e Total das faturas | same |  |
| Linhas Você e agregado em negrito no rodapé, sem Gabi, Mãe e Fora do cartão | same | Atribuição e exclusões conforme AD-001. |
| Filtros por tipo, adicionar lançamento, busca, seletor Tudo/Cartões/Fora do cartão e Selecionar todos | same | Ausências abrangidas por AD-001. |
| Grupos brancos arredondados em coluna, título e contagem à esquerda e subtotal à direita | same |  |
| Identidade visual por cartão e bandeira ao lado do título | same |  |
| Metadados dos cartões e responsáveis | same | Os responsáveis pessoais, a edição e as referências a Configurações saíram do recorte por AD-001. Os lançamentos ficam em Você. |
| Estado Sem responsável | same |  |
| Subtotal do Inter com destaque laranja | same |  |
| Cabeçalhos Lançamento, Valor, Tipo e Responsável em faixa cinza, com valores à direita | same |  |
| Linhas bancárias com descrição em seminegrito, data cinza logo abaixo e separadores horizontais | same |  |
| Rótulos estáticos cinza de parcela e encargo | same |  |
| C6 •• 9012 com zero, separador e Sem lançamentos neste vencimento. | same |  |
| Linhas manuais, seletores e grupo Fora do cartão | same | Ausências abrangidas por AD-001. A retirada de Restaurante da Praça reduz o Itaú •• 2345 e o total em R$ 80,00. |
| Ordem e conteúdo dos grupos com lançamentos | same | Nubank •• 6120 (Papelaria Aurora), Itaú •• 2345 (Livraria Central, Plano de celular, Academia), Nubank •• 5530 (Mercado da Vila, Farmácia Popular, Notebook, IOF de compra internacional), Santander •• 4021 (Posto Avenida, Curso online, Estorno Loja Online), Itaú •• 1234 (Fone de ouvido), Inter •• 3456 (Padaria do Bairro) e Santander •• 7788 (Feira de sábado, Fogão). |
| Estorno Loja Online, valor negativo verde e chip cinza de tipo | same |  |
| Totais e lançamentos da leitura anterior continuam no quadro durante a atualização | same | O painel, o valor e a lista da Geral continuam visíveis após o clique. |

### `captures/Finny-3h-Sem-Lancamentos.running.png`

1280 × 1753 px.

| Element | Result | Picture draws |
| --- | --- | --- |
| Cabeçalho em fundo cinza-claro, marca Finny em preto à esquerda e Geral em amarelo sobre aba preta arredondada | same |  |
| Ícone amarelo de cartão na marca | same | O ícone reutiliza o caminho SVG do canvas, incluindo o traço de uma lateral à outra. |
| Configurações e selo Edições salvas no Finny no topo | same | Ausências abrangidas por AD-001. |
| Faixa Vencimento com mês em branco à esquerda e separador cinza abaixo | same | O mês e o ano ficam visíveis no recorte sem calendário, conforme AD-001 e FAT-04. |
| Janeiro, Fevereiro, calendário, Visão dos cartões, pessoas e Todos os cartões | same | Ausências abrangidas por AD-001. |
| Painel preto arredondado Faturas em aberto com título branco em negrito à esquerda | same |  |
| Espaço entre áreas da página | same | O resumo zerado mede 172 px e a seção Totais começa em y=414 px, arredondado como no quadro. |
| Fora do cartão e Copiar resumo no cabeçalho da fatura | same | Ausências abrangidas por AD-001. O painel preto ocupa a largura liberada. |
| R$ 0,00 grande em branco na parte inferior esquerda | same |  |
| Dados do banco e botão quadrado de atualização no canto superior direito | same | Data numérica da amostra. |
| Linha de cobertura 0 lançamentos em 0 de 7 cartões | same |  |
| Totais com mensagem Nenhum lançamento neste vencimento. Total de R$ 0,00. | same | A mensagem de fatura zerada aparece sem divisória sob o título. |
| Filtros por tipo, adicionar lançamento, busca, seletor Tudo/Cartões/Fora do cartão e Selecionar todos | same | Ausências abrangidas por AD-001. |
| Grupos brancos arredondados em coluna, título e contagem à esquerda e subtotal à direita | same |  |
| Identidade visual por cartão e bandeira ao lado do título | same |  |
| Metadados dos cartões e responsáveis | same | Os responsáveis pessoais, a edição e as referências a Configurações saíram do recorte por AD-001. Os lançamentos ficam em Você. |
| Estado Sem responsável | same |  |
| Subtotal do Inter com destaque laranja | same |  |
| Sete grupos vazios na mesma ordem, com título, zero lançamentos, subtotal R$ 0,00 e mensagem Sem lançamentos neste vencimento. | same | Itaú •• 2345, Nubank •• 5530, Santander •• 4021, Itaú •• 1234, Inter •• 3456, Santander •• 7788 e C6 •• 9012. |
| Divisória horizontal antes da mensagem vazia em cada cartão | same |  |
