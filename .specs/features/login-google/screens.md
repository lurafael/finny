# Login com Google - telas

**Verifier**: independent sub-agent (author != verifier)
**Round**: 1

Recapturei no Chrome a 1280 × 900, 1×, com o app já construído, banco temporário e credenciais fictícias. Cheguei a cada estado pelo fluxo real: abrir a entrada, acionar `Entrar com o Google` (janela do Google real aberta), `Cancelar`, fechar a janela, esperar o prazo e abrir com cookie de sessão inválido. A comparação por pixels acusou diferenças só na região da pilha de cartões e dos textos, de subpixel; nenhuma mudança de posição, cor ou tamanho. AD-003 e AD-004 não alteram estas telas além do aviso de conta recusada, que não tem captura.

| Screen | Compared with | Verdict | Finding |
| --- | --- | --- | --- |
| `captures/Finny-6-Entrar.running.png` | `captures/Finny-6-Entrar.png` | matches | 0 rows differ |
| `captures/Finny-6b-Aguardando.running.png` | `captures/Finny-6b-Aguardando.png` | matches | 0 rows differ |
| `captures/Finny-6c-Cancelado.running.png` | `captures/Finny-6c-Cancelado.png` | matches | 0 rows differ |
| `captures/Finny-6d-Falha.running.png` | `captures/Finny-6d-Falha.png` | matches | 0 rows differ |
| `captures/Finny-6e-Sessao-Terminou.running.png` | `captures/Finny-6e-Sessao-Terminou.png` | matches | 0 rows differ |

### `captures/Finny-6-Entrar.running.png`

1280 × 900 px, 1×.

| Element | Result | Picture draws |
| --- | --- | --- |
| Fundo cinza-claro com molduras arredondadas finas em bege à direita | same | |
| Pilha de cartões: Santander (vermelho, Sonia), Inter (laranja, Gabrieli), Nubank (roxo, Rivaldo) e Itaú (azul, Lucas) com •• 2345 e bandeira, sobre dois cartões girados atrás | same | Texto com diferença de subpixel, sem mudança de posição ou tamanho. |
| Título `Quanto deu a fatura?` grande em negrito preto, subtítulo cinza `Entre para ver o total do mês e a parte de cada um.` | same | |
| Coluna esquerda de 320 px alinhada em x=120, centralizada na vertical; tudo cabe em 1280 × 900 sem corte | same | |
| Botão preto arredondado de 320 px com logotipo G e `Entrar com o Google` em branco | same | |

### `captures/Finny-6b-Aguardando.running.png`

1280 × 900 px, 1×.

| Element | Result | Picture draws |
| --- | --- | --- |
| Fundo cinza-claro com molduras arredondadas finas em bege à direita | same | |
| Pilha de cartões: Santander (vermelho, Sonia), Inter (laranja, Gabrieli), Nubank (roxo, Rivaldo) e Itaú (azul, Lucas) com •• 2345 e bandeira, sobre dois cartões girados atrás | same | Texto com diferença de subpixel, sem mudança de posição ou tamanho. |
| Título `Quanto deu a fatura?` grande em negrito preto, subtítulo cinza `Entre para ver o total do mês e a parte de cada um.` | same | |
| Coluna esquerda de 320 px alinhada em x=120, centralizada na vertical; tudo cabe em 1280 × 900 sem corte | same | |
| Botão preto indisponível com indicador circular e `Aguardando o Google...` em cinza-claro | same | |
| Linha `Termine na janela que abriu.` cinza com `Cancelar` sublinhado em preto | same | `Cancelar` começa 3 px antes, só por subpixel do texto. |
| Ausência do aviso e do botão `Entrar com o Google` | same | |

### `captures/Finny-6c-Cancelado.running.png`

1280 × 900 px, 1×.

| Element | Result | Picture draws |
| --- | --- | --- |
| Fundo cinza-claro com molduras arredondadas finas em bege à direita | same | |
| Pilha de cartões: Santander (vermelho, Sonia), Inter (laranja, Gabrieli), Nubank (roxo, Rivaldo) e Itaú (azul, Lucas) com •• 2345 e bandeira, sobre dois cartões girados atrás | same | Texto com diferença de subpixel, sem mudança de posição ou tamanho. |
| Título `Quanto deu a fatura?` grande em negrito preto, subtítulo cinza `Entre para ver o total do mês e a parte de cada um.` | same | |
| Coluna esquerda de 320 px alinhada em x=120, centralizada na vertical; tudo cabe em 1280 × 900 sem corte | same | |
| Aviso de 400 px com ícone de informação à esquerda e `Você não entrou. A janela do Google foi fechada antes do fim.`, fundo branco, borda cinza, `Você não entrou.` em negrito, em duas linhas, acima do botão | same | |
| Botão preto arredondado de 320 px com logotipo G e `Entrar com o Google` em branco | same | |

### `captures/Finny-6d-Falha.running.png`

1280 × 900 px, 1×.

| Element | Result | Picture draws |
| --- | --- | --- |
| Fundo cinza-claro com molduras arredondadas finas em bege à direita | same | |
| Pilha de cartões: Santander (vermelho, Sonia), Inter (laranja, Gabrieli), Nubank (roxo, Rivaldo) e Itaú (azul, Lucas) com •• 2345 e bandeira, sobre dois cartões girados atrás | same | Texto com diferença de subpixel, sem mudança de posição ou tamanho. |
| Título `Quanto deu a fatura?` grande em negrito preto, subtítulo cinza `Entre para ver o total do mês e a parte de cada um.` | same | |
| Coluna esquerda de 320 px alinhada em x=120, centralizada na vertical; tudo cabe em 1280 × 900 sem corte | same | |
| Aviso de 400 px com triângulo de alerta vermelho à esquerda e `O Google não respondeu. Confira a internet e tente de novo.`, fundo rosa-claro, borda rosada e texto vinho, `O Google não respondeu.` em negrito, em duas linhas, acima do botão | same | |
| Botão preto arredondado de 320 px com logotipo G e `Entrar com o Google` em branco | same | |

### `captures/Finny-6e-Sessao-Terminou.running.png`

1280 × 900 px, 1×.

| Element | Result | Picture draws |
| --- | --- | --- |
| Fundo cinza-claro com molduras arredondadas finas em bege à direita | same | |
| Pilha de cartões: Santander (vermelho, Sonia), Inter (laranja, Gabrieli), Nubank (roxo, Rivaldo) e Itaú (azul, Lucas) com •• 2345 e bandeira, sobre dois cartões girados atrás | same | Texto com diferença de subpixel, sem mudança de posição ou tamanho. |
| Título `Quanto deu a fatura?` grande em negrito preto, subtítulo cinza `Entre para ver o total do mês e a parte de cada um.` | same | |
| Coluna esquerda de 320 px alinhada em x=120, centralizada na vertical; tudo cabe em 1280 × 900 sem corte | same | |
| Aviso de 400 px com ícone de informação à esquerda e `Sua sessão terminou. Suas edições estão salvas. Entre de novo para continuar.`, fundo branco, borda cinza, primeira frase em negrito, em duas linhas, acima do botão | same | |
| Botão preto arredondado de 320 px com logotipo G e `Entrar com o Google` em branco | same | |
