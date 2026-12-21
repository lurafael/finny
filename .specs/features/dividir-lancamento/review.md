verified_sha: c7d3bb46d658e696af502f0d43c2d49b65ee7bd7

# Revisão da Spec 05

**Resultado** · A revisão independente confirmou o fluxo documentado para uma ocorrência, a validação, a recuperação de falha e o desfazimento. Nenhum bloqueio confirmado no recorte aceito. As duas limitações de conciliação permanecem registradas no plano.

## Findings

Nenhum achado de comportamento confirmado dentro do recorte aceito.

## Notes

- A regra de estorno opera na projeção da fatura. Ela exige que a parcela e o crédito tenham o mesmo valor absoluto e vínculo único pela chave da Spec 03. O rateio proporcional de crédito parcial existe no domínio, mas a projeção não o usa para um crédito de valor diferente.
- O tratamento de alteração de valor ou natureza pelo banco foi adiado em Q3. Com valor alterado, as partes antigas podem fazer **Totais** divergir da fatura. A revisão do plano havia proposto o encerramento automático com aviso, e a decisão posterior retirou esse comportamento do recorte.
- A escrita retorna a versão confirmada da própria operação. O aviso perde a ação se a tela conhecer uma versão posterior, e o servidor recusa uma reversão desatualizada. Uma resposta perdida pode ser conferida pela releitura, com o estado confirmado na linha e sem a ação de desfazer do aviso.
- A conferência visual abriu a interface real no Chrome em 1280 × 900 e 375 × 844, com respostas de sessão, fatura e gravação fictícias. Reproduziu os oito estados abaixo e executou o desfazimento da edição confirmada. As verificações visuais comparam os registros da execução anterior com a nova execução. O canvas define os controles da jornada e mantém as diferenças de recorte registradas no plano.

## Inventário visual

### Menu de compra inteira em 1280 px

| Elemento | Resultado | Observação |
| --- | --- | --- |
| Responsável atual e marca de seleção | same | **Você** destacado com marca à direita. |
| Demais responsáveis | same | **Gabi** e **Mãe** na ordem do menu. |
| Ações de divisão e cadastro | same | **Dividir com Gabi**, **Dividir com Mãe** e **Adicionar responsável**, com separadores. |
| Posição, borda e sombra | same | Menu branco acima da coluna, com o botão da linha contornado. |

[Registro visual](verificacao-visual/menu-inteira-1280.png)

### Menu de compra dividida em 1280 px

| Elemento | Resultado | Observação |
| --- | --- | --- |
| Botão da linha | same | **Você e Gabi**, seta para cima e contorno de foco. |
| Partes | same | Nomes à esquerda e R$ 50,00 de cada lado à direita. |
| Ações | same | **Editar divisão** acima de **Desfazer divisão**, esta em vermelho. |
| Posição e espaçamento | same | Ancorado abaixo do botão com as duas ações visíveis. |

[Registro visual](verificacao-visual/menu-dividida-1280.png)

### Janela em 1280 px

| Elemento | Resultado | Observação |
| --- | --- | --- |
| Título, fechar e contexto | same | **Editar divisão**, ícone de fechar, texto do cartão e valor original. |
| Pessoas e valores | same | Dois seletores, foco no primeiro valor, restante somente leitura. |
| Categoria e metade | same | Texto da categoria e botão **Metade para cada**. |
| Rodapé | same | **Desfazer divisão** em vermelho, **Cancelar** com contorno e **Aplicar** em dourado. |
| Layout | same | Fundo escurecido e janela centralizada com campos em duas colunas. |

[Registro visual](verificacao-visual/janela-1280.png)

### Valor inválido em 1280 px

| Elemento | Resultado | Observação |
| --- | --- | --- |
| Valor e restante | same | R$ 120,00 contornado em vermelho e valor restante vazio. |
| Mensagem | same | Faixa de R$ 0,01 a R$ 99,99, em vermelho sob os campos. |
| Controles e janela | same | Texto da categoria e ações do diálogo continuam visíveis. |

[Registro visual](verificacao-visual/valor-invalido-1280.png)

### Falha em 1280 px

| Elemento | Resultado | Observação |
| --- | --- | --- |
| Aviso com ícone e texto | same | Caixa de erro acima de **Totais**, parte salva de R$ 50,00 por pessoa e rascunho de R$ 60,00 e R$ 40,00. |
| Nova tentativa | same | **Tentar de novo** à direita. |
| Totais e lista | same | Total geral e partes confirmadas permanecem expostos. |

[Registro visual](verificacao-visual/falha-1280.png)

### Gravação confirmada em 1280 px

| Elemento | Resultado | Observação |
| --- | --- | --- |
| Aviso e ação | same | Caixa escura no rodapé com ícone de confirmação, **Divisão salva** e **Desfazer**. |
| Totais | same | **Gabi** passa a R$ 40,00 e a soma da fatura permanece R$ 200,02. |
| Linha e lista | same | **Você e Gabi** e o valor original permanecem na coluna da compra. |

[Registro visual](verificacao-visual/aplicada-1280.png)

### Menu de compra dividida em 375 px

| Elemento | Resultado | Observação |
| --- | --- | --- |
| Lista e botão | same | Linhas empilhadas, botão **Você e Gabi** na seção de responsável. |
| Menu e partes | same | Caixa branca com as partes de R$ 50,00 e as duas ações, ajustada à largura. |
| Posicionamento na página | Apresentação equivalente | O menu pode abrir acima ou abaixo da linha conforme a rolagem e o espaço disponível. |

[Registro visual](verificacao-visual/menu-dividida-375.png)

### Janela em 375 px

| Elemento | Resultado | Observação |
| --- | --- | --- |
| Título, contexto e fechar | same | Título no topo, valor original à direita e ícone de fechar visível. |
| Campos e totais | same | Duas colunas, primeiro valor em foco e restante somente leitura. |
| Rodapé | same | Botão de metade em largura plena, **Desfazer divisão** centralizado e **Cancelar** e **Aplicar** lado a lado. |
| Ajuste à janela | same | Janela inteira visível na largura estreita. |

[Registro visual](verificacao-visual/janela-375.png)
