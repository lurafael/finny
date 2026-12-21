# Atribuir uma compra - telas

**Verifier**: independent sub-agent (author != verifier)
**Round**: 2

Recapturei no Chrome a 1280 × 900 e 375 × 844, 1×, com o app já construído em a9c68b0, banco temporário e dados fictícios. Não existe captura que fixe estes estados. Comparei com os quadros `Finny-2f-Menu-Pessoa` e `Finny-3-Geral`, abertos nos mesmos tamanhos, e com `finny.css`. As diferenças que a spec e o design autorizam entram como `same`: sem dividir, filtros, seleção ou edição de tipo; controle fechado como texto da coluna; valores zero escritos em **Totais**.

Nesta rodada reabri só as oito linhas marcadas `differs` na primeira, sobre 5a163d3. As oito passaram a `same`, com medidas tiradas da página. As demais linhas ficam como estavam. Minhas capturas são idênticas, byte a byte, às que já estavam em `captures/`.

| Screen | Compared with | Verdict | Finding |
| --- | --- | --- | --- |
| `captures/menu-1280.running.png` | `Finny-2f-Menu-Pessoa.dc.html`, `Finny-3-Geral.dc.html` e design.md, a 1280 × 900 | matches | 0 rows differ |
| `captures/cadastro-375.running.png` | `Finny-2f-Menu-Pessoa.dc.html`, `finny.css` e design.md, a 375 × 844 | matches | 0 rows differ |

### `captures/menu-1280.running.png`

1280 × 900 px, 1×.

| Element | Result | Picture draws |
| --- | --- | --- |
| Totais: uma linha por responsável (Você, Gabi, Mãe), categorias, subtotal em negrito à direita e linha Total com fundo cinza | same | Zeros como `R$ 0,00`, conforme o design. As colunas somam o Total. |
| Cabeçalho do cartão: cor do banco, nome, bandeira, contagem e Subtotal à direita | same | |
| Colunas Lançamento, Valor (à direita), Tipo e Responsável, com cabeçalho e linhas alinhados | same | O texto do responsável começa em x=938, no eixo do cabeçalho. |
| Controle fechado: nome no estilo da coluna, com seta, só nas compras elegíveis | same | Grupo, sugestão e estornos aparecem sem seta. |
| Controle aberto: borda preta, anel dourado de 4 px e seta para cima | same | Borda `#0e0e10`, anel dourado de 4 px e seta girada. |
| Distância de 6 px entre o controle e o menu | same | 6 px medidos. |
| Caixa do menu: 224 px, fundo branco, borda `#e3e3e8`, raio 8, sombra, alinhada à direita da coluna, sobre as linhas | same | |
| Opções: Você primeiro, depois Gabi e Mãe, 40 px de altura, 14 px peso 500 | same | |
| Marca da escolha atual à direita, dourada `#8A6A2A`, traço 2,2 | same | `#8a6a2a`, traço 2,2. |
| Divisória com 6 px de espaço acima e abaixo | same | 6 px acima e 6 px abaixo. |
| Adicionar responsável depois da lista, no estilo das opções | same | |
| Página sem rolagem horizontal e menu inteiro na janela | same | Largura de rolagem 1280. |

### `captures/cadastro-375.running.png`

375 × 844 px, 1×.

| Element | Result | Picture draws |
| --- | --- | --- |
| Totais empilhado por pessoa, com rótulo à esquerda e valor à direita | same | |
| Cabeçalho do cartão e linhas empilhadas, com Valor, Tipo e Responsável à direita | same | |
| Controle aberto: borda preta, anel dourado e borda direita alinhada à do menu | same | Borda preta, anel dourado e seta para cima. As duas bordas direitas em x=355. |
| Distância de 6 px entre o controle e a caixa | same | 6 px medidos. |
| Caixa de 224 px com o estilo do menu, dentro da janela | same | |
| Rótulo Nome, 13 px peso 500, acima do campo | same | |
| Campo no estilo `.inp`: 44 px de altura, texto de 15 px | same | 44 px e 15 px. |
| Nome recusado: borda vermelha `#c4352b` e halo vermelho-claro, com o texto digitado mantido | same | |
| Mensagem `Você já está na lista. Digite outro nome.` em vermelho, junto ao campo, em duas linhas | same | |
| Adicionar (preto) e Cancelar (contorno) lado a lado, no estilo `.btn`: peso 600 e 44 px em telas estreitas | same | Os dois em peso 600, 14 px, com 44 px de altura e a mesma largura. |
| Página sem rolagem horizontal | same | Largura de rolagem 375. |

## Interação

Conferida de novo em a9c68b0, nos dois tamanhos. Não entra no veredito das imagens.

| Regra | Resultado |
| --- | --- |
| Teclado | Enter e Espaço abrem com foco na escolha atual. Setas circulam, Home e End vão às pontas e Tab fecha e segue para o próximo controle. |
| Volta de foco | Escape no menu, Escape no cadastro e Cancelar devolvem o foco ao controle da linha. |
| Cadastro | Foco inicial no campo. Após a recusa, o foco volta ao campo e o texto fica. |
| Menu longo | Com 12 responsáveis, só a lista rola (247 px visíveis). Adicionar responsável fica fixo, a página não se move e nome comprido termina em reticências. |
| Perto da borda | Na última linha, o menu abre para cima e cabe na janela, sem rolagem horizontal. |
