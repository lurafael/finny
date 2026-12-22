verified_sha: d6d03405ae7c670ebaf4db09d936374fafcead34

# Revisão da S1 · Vincular e conferir

**Veredito** · A jornada aprovada está pronta para PR. O teste de navegador e os testes de integração confirmaram o funcionamento com dados fictícios.

## Findings

Nenhum desvio funcional confirmado na S1. As diferenças visuais estão discriminadas abaixo com a origem e o alcance de cada uma.

## Notes

- Chrome com a interface em execução e respostas fictícias da API, em 1280 × 900 e 375 × 844. Abri o menu por tecla, fechei com **Escape**, conferi que o foco voltou ao cartão e usei **Mover para → Gabi**. O cartão permaneceu na coluna de Gabi depois de recarregar.
- Antes de mover o Nubank de R$ 100,00, os dois cartões de Gabi somavam R$ 110,00. A aba passou a mostrar os três cartões e R$ 210,00. Na lista, a compra permaneceu em R$ 100,00 com Você e Gabi. Na Geral, comparei o texto de **Totais** antes e depois, sem diferenças. Recarregar manteve a aba e a compra. Sem rolagem horizontal nas duas larguras.
- Os 15 testes do servidor em `VincularCartaoTests` passaram. Os casos exercitam SQLite temporário e origem fictícia para catálogo, sessão, conta, proteção da escrita, concorrência, persistência após reinício, troca de ciclo, separação entre vínculo e divisão e leitura incompleta. A fatura real não foi usada.
- Q1–Q2 e Q4–Q5 delimitam o vínculo e a consulta protegidos, o canvas e o menu antes do arraste. Q6–Q7 descrevem a apresentação pessoal, a faixa e a projeção de parcelas em outras rodadas. Q3 e Q8 determinam a sequência e a prioridade da referência aprovada. Revisei a S1 pelos RESP-01 a RESP-07, preservando essa sequência.
- Fonte observada: as duas capturas vinculadas à S1 e sua estrutura ARIA. As outras capturas descrevem estados a alcançar na S2 e S3. Os valores, bandeiras e contagens que dependem da fixture foram distinguidos das escolhas de interface.

### `configuracoes-mover-cartao.png`

| Elemento | Comparação | Interface em execução |
| --- | --- | --- |
| Marca Finny e ícone | same | Ícone de cartão em fundo escuro e marca à esquerda. |
| Links **Geral** e **Configurações** | same | Navegação central com o link ativo em fundo preto e texto dourado, inclusive com indicação de página atual. |
| Indicador de edições no cabeçalho | differs | A S1 mantém **Sair**, controle do login existente, como registrado no resultado da S1. |
| Título Configurações | same | Mesmo título, hierarquia, alinhamento com o conteúdo e tipografia. |
| Instrução abaixo do título | differs | “Clique em um cartão sem responsável e escolha quem costuma pagar.” A referência usa arraste e acesso. Menu primeiro em AD-018 e acesso futuro em AD-017. |
| Novo responsável | differs | Ausente por AD-017. O cadastro segue no menu de lançamento. |
| Painel **Sem responsável** | same | Tom creme, borda dourada suave, raio e título à esquerda. No desktop, começa em x=120 e tem largura 1040 px. |
| Instrução do painel | differs | “As compras já entram como Você. Clique no cartão e escolha quem costuma pagar.” O quadro pede arraste. AD-018. |
| Faixa Nubank sem responsável | same | Roxo, texto branco, bandeira à direita no topo, final mascarado e quantidade abaixo do nome, valor destacado à direita. A faixa tem cerca de 300 × 88 px. O R$ 100,00 da fixture substitui R$ 72,00 do quadro. |
| Alça de seis pontos | differs | Retirada na S1 conforme AD-018. O nome, final e contagem começam mais à esquerda para usar o espaço da alça. |
| Indicação do cartão ativo | same | Contorno dourado quando o cartão está em foco no desktop. |
| Painel do menu | same | Superfície branca com borda, cantos arredondados e sombra, posicionada sob o cartão. Mostra a instrução **Mover para** e opções **Você**, **Gabi** e **Mãe**, na mesma ordem. |
| Estado da primeira opção | differs | A execução por teclado realça **Você** quando recebe foco. A captura representa menu aberto com ponteiro, sem realce de uma opção. |
| Colunas de Você, Gabi e Mãe | same | Três painéis brancos, em colunas da mesma largura com 24 px de vão em 1280. Em 375, empilham e o menu fica na largura disponível. |
| Títulos, totais e contagens das colunas | same | Nome, valor destacado e “cobrados em N cartões”. Dados da fixture. |
| Engrenagens e seção **Quem acessa estes cartões** | differs | Ausentes por AD-017. A remoção comprime o cabeçalho de cada coluna e aproxima suas faixas do total. |
| Faixas abaixo dos totais | same | Faixas com cores das instituições, bandeira, final, contagem e subtotal, separadas por espaço de 10 px. A fixture determina quantidade e conteúdo. |
| Mover cartão já vinculado | differs | As faixas de colunas são informativas. O gesto de troca ou remoção está na S3, conforme recorte da S1. |
| Linhas de limites nas colunas | differs | Ausentes por AD-017. O quadro usa essas linhas no rodapé das colunas. |
| Conteúdo no fim de 900 px | differs | Sem acesso e limites, e com a quantidade da fixture, mais faixas ficam inteiras na janela. O painel de configurações começa na mesma posição e conserva a largura do quadro. |

### `filtro-gabi.png`

| Elemento | Comparação | Interface em execução |
| --- | --- | --- |
| Marca e links do cabeçalho | same | Marca à esquerda e Geral selecionada em preto com texto dourado, links alinhados ao centro no desktop. |
| Indicador de edições do cabeçalho | differs | Usa o **Sair** que a Geral já oferece, conforme resultado da S1. |
| **Vencimento** e mês em foco | same | A informação do vencimento fica à esquerda. |
| Outras opções de vencimento e ícone de calendário | differs | Só o vencimento aberto é mostrado, como **Dezembro de 2026**. AD-017. |
| **Visão dos cartões** e abas | same | Botões Geral, Você, Gabi e Mãe quando todos têm cartão no vencimento; texto e linha dourada indicam Gabi. Sem filtro, o grupo termina na borda direita, de modo que começa mais à direita que na captura. |
| Fundo claro no botão da aba | differs | O ponteiro sobre Gabi revela o estado de hover da implementação. A imagem do canvas foi tirada com o ponteiro no filtro. |
| Seletor **Todos os cartões**, ícone, marcações, amostras e reset | differs | Pertencem à S2a. A S1 sempre usa todos os cartões da aba. |
| Cartão **Faturas em aberto** | same | Preto liso, cantos arredondados, texto em branco, título no canto esquerdo e valor destacado. R$ 110,00 com os dois cartões antes de mover o terceiro. |
| Posição e altura do resumo | differs | Aproximadamente y=206, altura 196 px, em vez de y=210, altura 228 px. A S1 usa a apresentação vigente, sem a faixa de Totais interna. |
| Horário do banco e atualizar | same | Existe data da última leitura e ação de atualização no canto superior direito. A data absoluta é a apresentação atual da Geral. |
| **Copiar resumo** | differs | Ausente por AD-017. |
| Divisória e **Totais** dentro do cartão | differs | A S1 mostra a tabela vigente em um painel abaixo do resumo. A S2b muda para as colunas dentro do cartão. |
| Faixa **Parcelados e recorrentes** e **Compras do mês** | differs | Entra na S2b. |
| Faixa **Pix e outros** e **Ver** | differs | Ausentes por AD-023. |
| **Últimas parcelas** | differs | A entrega está no planejamento de vencimentos, conforme AD-023. |
| Lançamentos, categorias e contagem | same | A lista fica abaixo do resumo e de Totais. Só mostra cartões da aba, com categorias derivadas dos lançamentos da fixture. Preserva a busca da Geral. |
| **Adicionar lançamento** | differs | Ausente por AD-017. |
| Espaços e conteúdo em 900 px | differs | Com a S1, o início do primeiro cartão da lista aparece na janela. No quadro, a faixa e **Últimas parcelas** antecedem a lista. Em 375 px, navegação e cartões empilham e ficam dentro da página. |
