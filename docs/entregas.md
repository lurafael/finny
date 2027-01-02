# Entregas

[Índice do Finny](../README.md)

## Sequência de specs

Cada spec entrega uma ação completa que a pessoa consegue verificar na interface. O recorte inclui o contrato da API, a regra no servidor, a persistência quando necessária e o resultado na tela. A API devolve os dados prontos para exibição. O frontend envia as escolhas da pessoa, controla o estado da interação e apresenta o resultado conforme o [contrato entre servidor e interface](arquitetura.md#contrato-entre-servidor-e-interface).

Em cada entrega, valide a ação pela interface e cubra a regra principal com um teste no backend. Nas interações frequentes da lista, verifique com o React Profiler se os componentes com dados inalterados evitam renderizações desnecessárias.

| Spec | Resultado verificável |
| --- | --- |
| 01 · [Importar a fatura em aberto](../.specs/features/importar-fatura-aberta/spec.md) | Importar cobranças pela Pluggy e conferir vencimento, cobertura, **Totais** e lançamentos agrupados por cartão na Geral. As compras entram como **Você**. |
| 01.1 · [Ajustar um estorno parcelado](../.specs/features/ajuste-estorno-parcelado/spec.md) | Confirmar um crédito que o banco mostra e a Pluggy omitiu, conferir o total, desfazer e trocar o ajuste pelo crédito importado. |
| 02 · [Entrar com o Google](../.specs/features/login-google/spec.md) | Entrar com a conta ADM, encerrar a sessão e verificar que outra conta fica bloqueada, inclusive em chamadas diretas à API. |
| 03 · [Atribuir uma compra](../.specs/features/atribuir-compra/spec.md) | Atribuir uma cobrança a outra pessoa e conferir a distribuição atualizada em **Totais** após salvar. |
| 04 · [Encontrar uma compra](#encontrar-uma-compra) | Buscar por nome ou valor, combinar a busca com uma categoria e conferir o subtotal dos resultados. |
| 05 · [Dividir um lançamento](#dividir-um-lançamento) | Dividir o valor de um lançamento entre duas pessoas, conferir **Totais**, editar e desfazer a divisão. |
| 06 · [Editar todas as parcelas](../.specs/features/editar-todas-as-parcelas/plan.md) | Ao atribuir ou dividir uma compra parcelada, escolher **Só esta parcela** ou **Todas as parcelas** em um modal e desfazer a edição de todas. |
| 07 · [Ver a fatura por pessoa](../.specs/features/fatura-por-responsavel/plan.md) | Vincular e conferir um cartão, filtrar os cartões da aba ativa e depois trocar ou remover vínculos pelo menu ou por arraste. |
| 07.1 · [Organizar e classificar a fatura](#organizar-a-lista-e-definir-o-tipo) | Conferir os lançamentos por dia, na ordem combinada, e marcar uma compra como **Recorrente** ou **Compra do mês**. Entra após o fechamento da Spec 07 e antes da Spec 08. |
| 07.1.1 · [Confirmar compras sem vencimento](#confirmar-compras-sem-vencimento) | Dizer se uma compra que o banco enviou sem vencimento é da fatura em aberto, conferir o total e desfazer. Entra após a 07.1 e antes da 07.2. |
| 07.2 · [Lançamentos manuais e Pix e outros](#lançamentos-manuais-e-pix-e-outros) | Cadastrar um gasto fora do cartão e conferi-lo na coluna **Pix e outros** da faixa da pessoa e no grupo da lista. Entra após a 07.1 e antes da Spec 08. |
| 07.3 · [Fatura certa quando a Pluggy falha](#fatura-certa-quando-a-pluggy-falha) | Ver no Santander as parcelas que continuam em janeiro, cada compra na fatura certa e o painel de compras sem vencimento vazio. Entra após a 07.2 e antes da Spec 08. |
| 07.4 · [Selecionar vários lançamentos](#selecionar-vários-lançamentos) | Marcar vários lançamentos, atribuir todos de uma vez ou ocultá-los do total, e depois mostrá-los de novo. Entra após a 07.3 e antes da Spec 08. |
| 07.5 · [Outros cartões e Pix na aba da pessoa](#outros-cartões-e-pix-na-aba-da-pessoa) | Abrir a aba da Mãe e encontrar a parte dela nas compras feitas em cartões de outras pessoas, com o mesmo valor da linha dela na **Geral**. Entra após a 07.4. |
| 08 · [Virada da fatura e últimas parcelas](#virada-da-fatura-e-últimas-parcelas) | Com um banco fechado e outro aberto, conferir que o total de dezembro não muda, dividir uma compra em janeiro, voltar a dezembro para pagar, ver quanto as próximas duas faturas aliviam e, com um limite definido para a pessoa, quanto resta dele. Entra após a 07.5 e antes da Spec 09. |
| 09 · Cada pessoa no Finny dela | A conta ADM libera um e-mail para um responsável. Com uma segunda conta, confira que ela vê só a própria aba, edita os próprios lançamentos, define os próprios limites e perde o acesso após a revogação. [Plano](../.specs/features/compartilhar-leitura/plan.md) · [S1](#s1--liberar-e-entrar) · [S2](#s2--ver-só-o-que-é-dela) · [S3](#s3--ajustar-o-que-é-dela) |
| 10 · Delegar a revisão por responsável | Absorvida pela Spec 09 em 26/12/2026 (AD-101). |
| 11 · Animar a interface conforme o canvas | Conferir as animações e transições de elementos, menus, botões, campos, carregamento, janelas, painel lateral e avisos nas telas entregues. Com a redução de movimento ativa no sistema, as telas funcionam sem animação. [Folha de estilo do canvas](../design/finny-canvas/project/finny.css) |

**Ordem atual.** Em 23/12/2026, o usuário pôs a Spec 08 antes das Specs 09 e 10, com a virada da fatura no lugar da conferência com o valor oficial. A 11, de animações, continua por último. Os números não mudam (AD-074 e AD-085).

**Ideia para o futuro.** Cada pessoa escolhe uma figurinha no lugar da bolinha com a inicial. Ainda sem spec (AD-042).

### Sequência da Spec 07

| Rodada | Resultado verificável |
| --- | --- |
| **S1 · Vincular e conferir** | Usar **Mover para** em **Configurações**, encontrar o cartão na aba da pessoa e recarregar para confirmar o vínculo. A distribuição financeira salva continua igual. |
| **S2a · Filtrar os cartões** | Selecionar cartões da aba ativa e conferir o resumo, a distribuição dos valores e a lista para a seleção. |
| **S2b · Detalhar o resumo da pessoa** | Exibir a distribuição no cartão da fatura, **Mais N** com o balão e a faixa com **Parcelados e recorrentes** e **Compras do mês**. |
| **S3 · Trocar e remover vínculos** | Mover entre responsáveis ou deixar **Sem responsável**, pelo menu ou por arraste. Conferir a persistência e a recuperação de falhas e conflitos. |

O [estado do projeto](../.specs/STATE.md#handoff) indica qual rodada está ativa. A S1 foi aprovada pelo usuário em 22/12/2026 e integrada à `main` em `427dcfb`. A S2a e a S2b foram testadas e aprovadas pelo usuário em 22/12/2026 e integradas à `main` em `c3ea4bd`. A S3 foi aprovada pelo usuário em 22/12/2026 e integrada à `main` em `7265506`. [Entrega da S3](#s3--trocar-e-remover-vínculos) · [PR #9](https://github.com/lurafael/finny/pull/9) · [PR #10](https://github.com/lurafael/finny/pull/10) · [PR #11](https://github.com/lurafael/finny/pull/11) · [Entrega da S2a](#s2a--filtrar-os-cartões) · [Entrega da S2b](#s2b--detalhar-o-resumo-da-pessoa)

### Organizar a lista e definir o tipo

**Spec 07.1 · Organizar e classificar a fatura.** As rodadas da Spec 07 estão integradas à `main`. A 07.1 vem antes da Spec 08 sobre faturas fechadas. O canvas publicado em 22/12/2026 é a referência visual e de interação.

- **Cartões.** Ficam agrupados por banco, com o maior total primeiro. Em cada banco, ficam juntos por responsável, a partir de quem tem o cartão de maior valor (AD-039). No empate, **Você** vem primeiro e **Sem responsável**, por último. Cartões sem lançamentos não aparecem na lista (AD-033).
- **Dias.** Cada cartão separa os lançamentos por dia, do mais recente ao mais antigo, com a data, o dia da semana e o total do dia. Dentro do dia, o maior valor vem primeiro. Com busca ou categoria, o total soma o que está visível.
- **Parcelas.** A primeira parcela fica no dia da compra. As seguintes ficam em **Parcelas**, no fim do cartão, com a data da compra na linha, da mais recente para a mais antiga (AD-043).
- **Lista por banco.** Aprovada no chat em 22/12/2026 (AD-031). Cada banco abre e fecha. Com mais de um cartão, cada um é um bloco que também abre e fecha, com o primeiro aberto (AD-038). As compras vêm primeiro e as parcelas no fim, a data aparece em destaque e a lista começa com 10 lançamentos. O resultado está no canvas e [no código](#ajuste--blocos-por-cartão). O total do dia sai da tela. [Critérios](../.specs/features/organizar-e-classificar-fatura/plan.md#s1b-lista-por-banco-p1)
- **Tipo.** Um botão em coluna própria, antes do responsável, troca entre **Compra do mês** e **Recorrente** e salva na hora para a compra selecionada. Parcela, estorno e encargo mantêm seus tipos. Filtros, **Totais** e a faixa de gastos acompanham a troca.

O plano separa a organização da lista e a edição do tipo em duas fatias. Se o banco omitir a data original da compra, a primeira parcela fica no dia da transação (AD-028). O plano foi aprovado em 22/12/2026. As fatias foram aprovadas pelo usuário em 22/12/2026 e integradas à `main` pelo [PR #12](https://github.com/lurafael/finny/pull/12). [S1](#s1--organizar-a-lista) · [S1b](#s1b--lista-por-banco) · [S2](#s2--editar-o-tipo-da-compra) · [S3](#s3--visual-novo-do-canvas) · [Plano da Spec 07.1](../.specs/features/organizar-e-classificar-fatura/plan.md)

Referências no canvas: [Geral](../design/finny-canvas/project/Finny-3-Geral.dc.html) · [Menu do tipo](../design/finny-canvas/project/Finny-2s-Menu-Tipo.dc.html) · [Folha da lista](../design/finny-canvas/project/Finny-DS-Lista.dc.html)

### Lançamentos manuais e Pix e outros

**Spec 07.2.** Entra depois da 07.1 e antes da Spec 08. O Finny importa só os lançamentos dos cartões, então **Pix e outros** depende do lançamento manual. A spec entrega juntos:

- o cadastro de um gasto fora do cartão, como um Pix, uma vez ou repetido na mesma data;
- a coluna **Pix e outros** na faixa da pessoa, com o botão **Ver** que leva ao grupo;
- o grupo **Pix e outros** na lista.

O gasto segue o mês da própria data, sem relação com o vencimento da fatura (AD-053). O lançamento manual em um cartão, à vista ou parcelado, está no canvas e fica para uma spec própria (AD-052). O [plano](../.specs/features/lancamentos-manuais/plan.md) tem cinco fatias e foi aprovado em 22/12/2026.

Referências no canvas: [Pix](../design/finny-canvas/project/Finny-4c-Lancamento-Pix.dc.html) · [No cartão](../design/finny-canvas/project/Finny-4-Lancamento-Cartao.dc.html) · [Parcelado](../design/finny-canvas/project/Finny-4b-Lancamento-Parcelado.dc.html) · [Recorrente](../design/finny-canvas/project/Finny-4d-Lancamento-Recorrente.dc.html) · [Faixa da pessoa](../design/finny-canvas/project/Finny-3-Sem-Limite.dc.html)

### Fatura certa quando a Pluggy falha

**Spec 07.3.** Entra depois da 07.2 e antes da Spec 08. A Pluggy pode enviar uma compra sem a fatura ou omitir uma parcela, e o Finny depende dela para montar a fatura em aberto. A spec muda só o servidor, sem etiqueta nem aviso novo na tela (AD-059 e AD-060):

- **S1** põe cada compra na fatura certa, pela previsão confiável do banco, pela sequência das parcelas ou pela data de fechamento;
- **S2** completa as parcelas que continuam e que o banco ainda não enviou;
- **S3** confere a fatura fechada com o total do banco e confirma ou descarta o que foi calculado.

O [plano](../.specs/features/fatura-certa-sem-pluggy/plan.md) foi aprovado em 22/12/2026. A [S1](#s1--pôr-cada-compra-na-fatura-certa) foi conferida pelo usuário com a fatura real em 22/12/2026. A [S2](#s2--completar-as-parcelas-que-o-banco-ainda-não-enviou) foi conferida pelo usuário com a fatura real em 22/12/2026. A [S3](#s3--conferir-com-o-total-do-banco) está implementada e o usuário aprovou a spec em 22/12/2026.

### Selecionar vários lançamentos

**Spec 07.4.** Entra depois da 07.3 e antes da Spec 08 (AD-063). A seleção age sobre os lançamentos e o total da fatura em aberto. O [plano](../.specs/features/selecao-em-lote/plan.md), aprovado em 22/12/2026, liga os quadros do canvas aos critérios de seleção, atribuição, ocultação e restauração. A S1, seleção e atribuição, e a [S2, ocultação e restauração](#s2--ocultar-e-devolver-lançamentos-ao-total), e o [filtro Ocultos](#s3--filtro-ocultos) estão implementados. O usuário aprovou a spec em 23/12/2026.

- **Selecionar.** Marcar lançamentos um a um, todos os da lista ou só os visíveis com um filtro. A barra branca mostra quantos estão marcados e a soma deles (AD-048). A caixa no cabeçalho marca um banco ou um cartão inteiro (AD-069).
- **Atribuir a.** Passar todos os marcados para a mesma pessoa. Um aviso único explica o efeito em parcelados, recorrentes e divididos e permite confirmar o alcance, aplicar só neste mês ou cancelar (AD-066). Vale também para estornos e encargos, e cada tipo tem um **Desmarcar** (AD-071).
- **Ocultar do total.** A linha continua na lista, riscada e cinza. Na compra parcelada, vale só para a parcela da fatura (AD-047).
- **Mostrar.** O botão ghost na linha restaura aquele lançamento. **Mostrar todos** restaura só os ocultos que correspondem aos filtros ativos da lista (AD-067 e AD-068).

Referências no canvas: [Seleção em lote](../design/finny-canvas/project/Finny-2n-Selecao-Em-Lote.dc.html) · [Fora do total](../design/finny-canvas/project/Finny-2u-Fora-Do-Total.dc.html)

### Pagamentos de fatura reconhecidos em qualquer banco

Feito em 23/12/2026, como primeira parte da Spec 08. Alguns pagamentos chegam sem a chave da Pluggy e eram salvos como estorno: quatro **PAGTO DEBITO AUTOMATICO** e um **Pagamento PIX**, todos em faturas fechadas. A regra olha primeiro `operationType` e `category`. Sem essa indicação, vale o crédito cujo texto começa com pagamento, pagto, pgto ou débito automático. Os lançamentos já salvos se corrigem na próxima atualização, quando a Pluggy os envia de novo. [PluggyOrigem.cs](../api/src/Finny.Infrastructure/PluggyOrigem.cs)

### Outros cartões e Pix na aba da pessoa

**Spec 07.5.** Visual e [plano](../.specs/features/outros-cartoes-e-pix/plan.md) aprovados pelo usuário em 23/12/2026. S1 e S2 [implementadas](#outros-cartões-e-pix) no mesmo dia. Antes, a aba somava só os cartões vinculados à pessoa, então a parte dela em uma compra do cartão de outra pessoa aparecia na **Geral** e faltava na aba.

- **Faixa.** Na aba da pessoa, **Pix e outros** vira **Outros cartões e Pix** e soma o que é dela em outros cartões e no Pix (AD-075).
- **Lista.** O grupo separa **Em outros cartões**, com o mês da fatura, de **Pix e outros**, com o mês do gasto. A linha mostra o valor da compra e o cartão, e a coluna **Valor** mostra só a parte da pessoa (AD-076).
- **O que não muda.** O cartão preto continua com a fatura dos cartões da pessoa. A **Geral** continua com **Pix e outros** e com os mesmos valores.

A S1 entrega o valor e a lista, e a S2, a busca, a origem e a seleção. Referência: [Aba da Mãe](../.specs/features/outros-cartoes-e-pix/captures/aba-da-mae.png)

### Virada da fatura e últimas parcelas

**Spec 08.** [Plano](../.specs/features/faturas-e-meses/plan.md) aprovado pelo usuário em 23/12/2026. A [S1](#s1--acompanhar-a-virada-e-voltar-para-pagar), a [S2](#s2--arrumar-cada-mês) e a [S3](#s3--saber-quanto-as-próximas-faturas-aliviam) estão implementadas e aprovadas. A [S4](#s4--combinar-limites-por-pessoa) também está implementada e aprovada. A [S5](#s5--ver-só-o-que-é-da-pessoa) e a [S6](#s6--receber-cada-lançamento-com-o-dono-do-cartão) estão implementadas e aguardam a conferência do usuário. Os [pagamentos de fatura](#pagamentos-de-fatura-reconhecidos-em-qualquer-banco) já estão feitos.

- **Virada.** O banco que fecha mostra **Fechada** e continua no total, com um botão para o mês seguinte. As setas trocam de mês, que passa a ter o nome das compras (AD-081 e AD-082).
- **Edição.** Atribuir e dividir valem na fatura fechada e no mês seguinte.
- **Últimas parcelas.** Na aba da pessoa, uma linha diz quanto as próximas duas faturas aliviam (AD-084).
- **Limites.** Na S4, a ADM define em **Configurações** um limite para **Parcelados e recorrentes** e outro para **Compras do mês**. A conta inclui a parte da pessoa em cartões de outras pessoas (AD-089). A aba mostra quanto resta, **Quase no limite** ou **Estourou** (AD-088). [Critérios](../.specs/features/faturas-e-meses/plan.md#s4-combinar-limites-por-pessoa-e-ver-quanto-resta-p1)
- **Sem regra nova.** Nada sai da soma sozinho, e a tela não bloqueia ação na fatura fechada (AD-086 e AD-087).
- **Só o que é da pessoa.** Na S5, o filtro da aba oferece **Tudo** e **Somente meus lançamentos** (AD-090). [Critérios](../.specs/features/faturas-e-meses/plan.md#s5-ver-só-o-que-é-da-pessoa-p1)
- **Fora.** O aviso de diferença com o valor oficial (AD-083).

Referência: [Dezembro com banco fechado](../.specs/features/faturas-e-meses/captures/dezembro-com-banco-fechado.png) · [Janeiro](../.specs/features/faturas-e-meses/captures/janeiro.png) · [Últimas parcelas](../.specs/features/faturas-e-meses/captures/ultimas-parcelas.png)

**Canvas.** Saíram o calendário e os quadros de janeiro previsto, fevereiro, março e novembro fechado. Entraram o banco fechado, janeiro com edição, tudo fechado e **Últimas parcelas** aberta. O total da aba passou a somar **Outros cartões e Pix**, como no app (AD-080). Os 69 quadros foram gerados e medidos em 1280 e 375 px, e os cliques da linha, de **Ver janeiro** e das setas funcionam. O canvas online recebeu tudo em 23/12/2026, com autorização do usuário.

## Primeira spec

Validar o caminho da Pluggy até a Geral. A pessoa importa a fatura em aberto, vê o vencimento e a cobertura dos dados, confere o total e consulta os lançamentos por cartão a partir da leitura persistida. Use uma origem fictícia compatível com o piloto nos testes e valide uma leitura real em ambiente local. O login é a segunda entrega e precisa estar ativo antes de disponibilizar o Finny com dados reais fora do ambiente local.

O [guia de telas](guia-de-telas.md) registra a mudança de canvas que dá base a essa primeira spec. As specs serão publicadas no índice do projeto.

## Execução local

Na raiz do Finny, instale as dependências da interface na primeira execução. Depois, use `start` para gerar o build, encerrar instâncias locais deste checkout e iniciar o servidor.

```powershell
npm.cmd --prefix web ci
npm.cmd --prefix web start
```

Para encerrar o servidor sem reiniciar, rode `npm.cmd --prefix web stop`.

O servidor atende em HTTPS no endereço de loopback, com o certificado de desenvolvimento do .NET. Se o navegador não confiar nele, rode uma vez:

```powershell
dotnet dev-certs https --trust
```

Configure o [login com Google](#login-com-google) e abra [o Finny em localhost](https://localhost:5183). Depois do login, a primeira abertura importa as conexões Pluggy configuradas no `.env` e guarda a leitura em `dados/finny.db`. Use **Atualizar dados do banco** para consultar a origem novamente.

Após atualizar o servidor com a correção da FAT-06, acione **Atualizar dados do banco** na Geral. A nova leitura recupera as compras antes classificadas como pagamentos quando a origem retorna as cobranças. Confira os lançamentos por cartão e o total da fatura.

Parcelas e estornos da mesma compra aparecem em um grupo com o resultado das linhas. O grupo abre sozinho quando falta um crédito. **Confirmar** inclui o crédito no total como **Manual** e **Desfazer** o retira. O crédito do banco substitui o ajuste quando chega. As regras e os casos ambíguos estão na [spec do ajuste](../.specs/features/ajuste-estorno-parcelado/spec.md). Comece a leitura por [EstornosParcelados.cs](../api/src/Finny.Application/EstornosParcelados.cs) e confira a regra em [AjusteEstornoTests.cs](../api/tests/Finny.Tests/AjusteEstornoTests.cs).

O fluxo começa em [Geral.tsx](../web/src/features/geral/Geral.tsx). A [classificação das cobranças da Pluggy](../api/src/Finny.Infrastructure/PluggyOrigem.cs) acontece antes da [conciliação](../api/src/Finny.Application/ConciliarCobrancas.cs) e da [consulta da fatura](../api/src/Finny.Application/FaturaAberta.cs).

## Atribuir uma compra

Entrega da [Spec 03](../.specs/features/atribuir-compra/spec.md). Na Geral, abra o menu na coluna **Responsável** de uma compra, escolha a pessoa ou digite um nome novo e use **Criar**. A escolha é salva na hora e **Totais** mostra uma linha por pessoa. Em um grupo parcelado, abra o grupo e escolha na linha da parcela. Para desfazer, escolha **Você**.

A primeira execução cria as tabelas `responsaveis` e `atribuicoes_lancamento`, sem mudar os lançamentos. Antes de atualizar uma instalação com dados reais, copie `dados/finny.db`.

A leitura da interface começa em [MenuDoResponsavel.tsx](../web/src/features/geral/MenuDoResponsavel.tsx) e segue para [useAtribuicoes.ts](../web/src/features/geral/useAtribuicoes.ts), que salva e recupera conflitos e respostas perdidas. A regra principal, que define a quem cabe cada compra e estorno, está em [DistribuicaoPorResponsavel.cs](../api/src/Finny.Application/DistribuicaoPorResponsavel.cs). As compras que aceitam atribuição estão em [AtribuirCompra.cs](../api/src/Finny.Application/AtribuirCompra.cs), e a gravação, em `AtribuirAsync` de [LeiturasFatura.cs](../api/src/Finny.Infrastructure/LeiturasFatura.cs). Verifique as regras em [AtribuirCompraApiTests.cs](../api/tests/Finny.Tests/AtribuirCompraApiTests.cs) e a interação em [atribuir-compra.spec.ts](../web/tests/atribuir-compra.spec.ts).

## Encontrar uma compra

Na Geral, abaixo de **Totais**, digite parte do nome ou o início do valor em **Buscar por valor ou lançamento**. As categorias mostram contagens e se combinam com a busca. **Subtotal visível** soma os resultados. O total da fatura, **Totais** e o subtotal integral de cada cartão continuam considerando a fatura completa. **Limpar filtros** volta à lista completa. [Plano da Spec 04](../.specs/features/encontrar-compra/plan.md)

Um grupo de parcelas e estornos conta uma vez em cada categoria à qual pertence e uma vez no resultado. Se a correspondência estiver nos detalhes, o grupo abre automaticamente. **Parcelados e recorrentes** reúne as parcelas identificadas nesta entrega.

O PR #6 integrou à `main` a busca, a leitura da fatura no SQLite com transação adiada e a inclusão da Spec 11 no roteiro. A transação de leitura mantém uma visão consistente da fatura sem reservar a trava de escrita ao começar. [PR #6](https://github.com/lurafael/finny/pull/6) · [LeiturasFatura.cs](../api/src/Finny.Infrastructure/LeiturasFatura.cs)

**Verificação.** Passaram 146 testes do servidor e 68 da interface com dados fictícios, além do build da web. Em 22/12/2026, o usuário confirmou que já conferiu a busca com a fatura real.

A leitura da interface começa em [ListaDeLancamentos.tsx](../web/src/features/geral/ListaDeLancamentos.tsx) e segue para [useRevisao.ts](../web/src/features/geral/useRevisao.ts), que espera a pausa da digitação, descarta respostas superadas e repete a consulta depois de uma edição. A regra principal, que define o que corresponde e o que soma, está em [RevisaoDaFatura.cs](../api/src/Finny.Application/RevisaoDaFatura.cs). Verifique as regras em [EncontrarCompraTests.cs](../api/tests/Finny.Tests/EncontrarCompraTests.cs) e a interação em [encontrar-compra.spec.ts](../web/tests/encontrar-compra.spec.ts).

## Dividir um lançamento

Entrega da [Spec 05](../.specs/features/dividir-lancamento/plan.md). Na Geral, abra o menu na coluna **Responsável** e escolha **Dividir com**. A metade é salva na hora, e um centavo ímpar fica com a primeira pessoa. Na compra dividida, o mesmo menu mostra as partes e oferece **Editar divisão** e **Desfazer divisão**, que devolve o valor inteiro a quem o tinha antes. A divisão vale só para a ocorrência escolhida.

A primeira execução cria a tabela `divisoes_lancamento`, sem mudar lançamentos nem atribuições. Antes de atualizar uma instalação com dados reais, copie `dados/finny.db`.

Se o banco mudar o valor de uma compra já dividida, as partes salvas continuam iguais e **Totais** deixa de fechar com a fatura. Edite ou desfaça a divisão para corrigir. O tratamento automático ficou para quando houver um caso concreto.

Um estorno vinculado à parcela é distribuído na proporção das partes. A regra atual de vínculo exige que parcela e crédito tenham a mesma magnitude. Estornos parciais ficam em **Você**.

A ADM conferiu com a fatura real a divisão, a edição e o desfazimento. **Totais** fechou com a fatura.

A leitura da interface começa em [MenuDoResponsavel.tsx](../web/src/features/geral/MenuDoResponsavel.tsx), segue para [JanelaDaDivisao.tsx](../web/src/features/geral/JanelaDaDivisao.tsx) e para [useAtribuicoes.ts](../web/src/features/geral/useAtribuicoes.ts), que grava e recupera falhas. A regra principal, que define quanto cabe a cada pessoa, está em [DistribuicaoPorResponsavel.cs](../api/src/Finny.Application/DistribuicaoPorResponsavel.cs). A validação está em [DividirLancamento.cs](../api/src/Finny.Application/DividirLancamento.cs), e a gravação, em `DividirAsync` de [LeiturasFatura.cs](../api/src/Finny.Infrastructure/LeiturasFatura.cs). Verifique as regras em [DividirLancamentoTests.cs](../api/tests/Finny.Tests/DividirLancamentoTests.cs) e a interação em [dividir-lancamento.spec.ts](../web/tests/dividir-lancamento.spec.ts).

## Login com Google

Entrega da [Spec 02](../.specs/features/login-google/spec.md). A conta ADM entra com o Google, abre a Geral e encerra a sessão em **Sair**. Desde a [S1 da Spec 09](#s1--liberar-e-entrar), outra conta com e-mail verificado também entra, mas só alcança o que a ADM liberou. As rotas privadas da API respondem `401` sem sessão válida.

### Configuração

#### 1. Criar o cliente no Google

No Google Cloud Console, crie um cliente OAuth do tipo **Aplicativo da Web**. Em **URIs de redirecionamento autorizados**, cadastre exatamente este endereço, sem barra no final:

```text
https://localhost:5183/signin-oidc
```

O campo **Origens JavaScript autorizadas** pode ficar vazio, porque o servidor conduz o login. Guarde o ID do cliente e a chave secreta. Se o app estiver em teste, inclua em **Público-alvo**, **Usuários de teste**, a conta ADM e cada conta que a ADM liberar.

#### 2. Descobrir o `sub` da conta ADM

O `sub` é o número que identifica a conta Google. Ele não é o e-mail e não muda se o e-mail mudar.

1. Abra o [OAuth Playground](https://developers.google.com/oauthplayground/).
2. No **Step 1**, digite `openid` em **Input your own scopes**, no fim da lista de APIs. Clique em **Authorize APIs** e entre com a conta ADM.
3. No **Step 2**, clique em **Exchange authorization code for tokens**.
4. No **Step 3**, cole `https://openidconnect.googleapis.com/v1/userinfo` em **Request URI** e clique em **Send the request**.
5. Copie o número do campo `sub`, no fim da resposta à direita.

A página do Playground mostra tokens da conta. Cubra esses valores antes de compartilhar uma captura.

#### 3. Preencher o `.env`

Preencha as três chaves, conforme o [.env.example](../.env.example), e reinicie o servidor, que só lê o arquivo ao iniciar. Enquanto faltar uma delas, o login falha e as rotas privadas ficam fechadas.

```text
GOOGLE_CLIENT_ID=
GOOGLE_CLIENT_SECRET=
GOOGLE_ADM_SUB=
```

#### Problemas comuns

| O que aparece | O que fazer |
| --- | --- |
| `Invalid Credentials` ao consultar o `userinfo` | O endereço foi aberto direto no navegador. Cole-o no **Step 3** do Playground, que envia o token. |
| `redirect_uri_mismatch` na janela do Google | Compare o redirecionamento cadastrado com o endereço acima. Uma alteração recente pode levar alguns minutos para valer. |
| **Esta conta Google não tem acesso ao Finny** com a conta ADM | Confira se `GOOGLE_ADM_SUB` tem o número da conta, e não o e-mail, e reinicie o servidor. |

#### Configurações opcionais

| Configuração opcional | Padrão |
| --- | --- |
| `Finny__PrazoDaTentativa` | `00:05:00` |
| `Finny__PrazoDaSessao` | `08:00:00`, sem renovação por uso |

Desde a [S4a da Spec 09](#s4a--trocar-o-banco), as sessões e as chaves ficam no Postgres. As chaves são cifradas com `FINNY_SEGREDO_DAS_CHAVES`, que fica só no `.env`. Para que as sessões continuem válidas depois de um reinício, conserve o banco e esse segredo.

### Janela do Google

Verificado no Chrome em 21/12/2026: a tela de login do Google preserva o vínculo com a aba, então o Finny percebe quando a janela fecha. A página de erro do Google, exibida quando o cliente ou o redirecionamento está mal configurado, corta esse vínculo. Nesse caso, a entrada mostra **Você não entrou** com a janela de erro ainda aberta. Leia a mensagem nela para corrigir a configuração.

### Leitura do código

O fluxo começa em [Entrada.tsx](../web/src/features/login/Entrada.tsx) e [useEntrada.ts](../web/src/features/login/useEntrada.ts), que acompanham a janela do Google. No servidor, siga por [AuthController.cs](../api/src/Finny.Api/Auth/AuthController.cs).

A regra principal está em [ConfiguracaoDoLogin.cs](../api/src/Finny.Api/Auth/ConfiguracaoDoLogin.cs), que reconhece a ADM, e em [TentativasDeLogin.cs](../api/src/Finny.Api/Auth/TentativasDeLogin.cs), que só deixa uma tentativa autorizada abrir uma sessão uma vez. A proteção padrão das rotas fica em [AutenticacaoDoFinny.cs](../api/src/Finny.Api/Auth/AutenticacaoDoFinny.cs). O ciclo da sessão na interface fica em [useSessao.ts](../web/src/features/login/useSessao.ts). Verifique as regras em [LoginGoogleApiTests.cs](../api/tests/Finny.Tests/LoginGoogleApiTests.cs) e [login-google.spec.ts](../web/tests/login-google.spec.ts).

## Editar todas as parcelas

Entrega da [Spec 06](../.specs/features/editar-todas-as-parcelas/plan.md). Em uma compra parcelada, atribua ou use **Dividir com** no menu da coluna **Responsável**. Um modal pergunta **Só esta parcela**, **Todas as parcelas** ou **Cancelar**, e a escolha grava na hora. **Editar divisão** vale só para a parcela aberta.

**Desfazer divisão** não pergunta: se as parcelas foram divididas juntas, voltam juntas. Se a divisão foi feita ou editada só na parcela aberta, volta só ela. O Finny sabe pela versão que cada parcela tinha ao fim da operação, guardada em `operacoes_parcelas_alvos`.

**Todas as parcelas** alcança as parcelas já importadas e em fatura aberta, inclusive de vencimentos seguintes, e substitui o ajuste que elas tiverem. **Dividir com** aplica metade a cada uma. O aviso mostra quantas mudaram, e **Desfazer** devolve cada uma ao que era enquanto nenhuma mudar ou fechar.

Se os dados do banco não permitirem identificar a compra, o modal explica o motivo e nada é gravado. Duas compras iguais, na mesma loja, no mesmo dia e com números de parcela diferentes são editadas juntas.

A primeira execução cria as tabelas `operacoes_parcelas` e `operacoes_parcelas_alvos`, sem mudar lançamentos, atribuições nem divisões. Antes de atualizar uma instalação com dados reais, copie `dados/finny.db`.

**Verificação.** Passaram 218 testes do servidor e 102 da interface com dados fictícios, além do build da web. Em 21/12/2026, em uma compra real com cinco parcelas em aberto, **Dividir com** em todas, o **Desfazer** do aviso e **Desfazer divisão** alcançaram as cinco. Atribuir todas a outra pessoa e desfazer pelo aviso também. [Capturas](../.specs/features/editar-todas-as-parcelas/verificacao-visual)

A leitura da interface começa em [MenuDoResponsavel.tsx](../web/src/features/geral/MenuDoResponsavel.tsx) e segue para [JanelaDoAlcance.tsx](../web/src/features/geral/JanelaDoAlcance.tsx). A regra principal está em [PlanoDeParcelas.cs](../api/src/Finny.Application/PlanoDeParcelas.cs), que define o que cada parcela recebe e o que recusa a edição, com [SerieDeParcelas.cs](../api/src/Finny.Application/SerieDeParcelas.cs) reunindo as parcelas da compra. A gravação fica em `EditarParcelasAsync`, `DesfazerParcelasAsync` e `DesfazerDivisaoAsync` de [LeiturasFatura.cs](../api/src/Finny.Infrastructure/LeiturasFatura.cs). Verifique as regras em [EditarParcelasTests.cs](../api/tests/Finny.Tests/EditarParcelasTests.cs) e [DividirParcelasTests.cs](../api/tests/Finny.Tests/DividirParcelasTests.cs), e a interação em [editar-parcelas.spec.ts](../web/tests/editar-parcelas.spec.ts).

## Ver a fatura por pessoa

### S1 · Vincular e conferir

Entrega da primeira rodada da [Spec 07](../.specs/features/fatura-por-responsavel/plan.md#s1-vincular-e-conferir-a-fatura-p1). Em **Configurações**, clique em um cartão de **Sem responsável** e escolha a pessoa em **Mover para**. Na **Geral**, a pessoa ganha uma aba em **Visão dos cartões**, com a fatura dos cartões dela. A aba continua aberta depois de recarregar.

Mover um cartão não muda atribuições, divisões nem **Totais** da Geral. Na aba, uma compra dividida aparece inteira, com a parte de cada um em **Totais**. Para trocar ou remover um vínculo, veja a [S3](#s3--trocar-e-remover-vínculos).

A primeira execução cria a tabela `vinculos_cartao` e acrescenta a data de leitura de cada cartão em `ciclos_cartao`, sem mudar lançamentos, atribuições nem divisões. Todos os cartões começam em **Sem responsável**. Um cartão importado antes desta versão ainda não tem data própria, e a aba mostra **Subtotal parcial** até o próximo **Atualizar dados do banco**. Antes de atualizar uma instalação com dados reais, copie `dados/finny.db`.

**Verificação.** Passaram 233 testes do servidor e 114 da interface com dados fictícios, além da checagem TypeScript e do build da web. Em 22/12/2026, a jornada também foi conferida no navegador com o servidor e o SQLite reais e uma origem bancária fictícia, em 1280 × 900 e 375 × 844. O vínculo persistiu ao recarregar e ao reiniciar o servidor, e **Totais** da Geral ficou igual antes e depois, com uma compra dividida. Em 22/12/2026, o usuário confirmou que já conferiu o vínculo de cartões com a fatura real. [Revisão independente](../.specs/features/fatura-por-responsavel/review-s1.md)

A leitura da interface começa em [Configuracoes.tsx](../web/src/features/configuracoes/Configuracoes.tsx) e segue para [Geral.tsx](../web/src/features/geral/Geral.tsx), que abre a aba. A regra principal está em [FaturaAberta.cs](../api/src/Finny.Application/FaturaAberta.cs), que recorta a fatura pelos cartões da pessoa, com [CoberturaDaFatura.cs](../api/src/Finny.Application/CoberturaDaFatura.cs) definindo se o recorte está completo. A gravação fica em [VinculosDeCartao.cs](../api/src/Finny.Infrastructure/VinculosDeCartao.cs). Verifique as regras em [VincularCartaoTests.cs](../api/tests/Finny.Tests/VincularCartaoTests.cs) e a interação em [vincular-cartao.spec.ts](../web/tests/vincular-cartao.spec.ts).

### S2a · Filtrar os cartões

Entrega da segunda rodada da [Spec 07](../.specs/features/fatura-por-responsavel/plan.md#resultado-da-s2a). Em **Visão dos cartões**, abra **Todos os cartões** e desmarque os que não quer ver. O resumo, **Totais** e a lista passam a usar só os marcados, e o resumo mantém o valor de todos os cartões como referência. A busca e as categorias procuram dentro da seleção, sem mudar o resumo.

**Mostrar todos os cartões** desfaz o filtro. Trocar de aba ou recarregar a página também. O último cartão marcado não pode sair. Se a seleção deixar de valer, porque um cartão mudou de pessoa, a aba volta a mostrar todos.

Não há migração. Reinicie o servidor depois de atualizar, porque o filtro depende da API nova.

**Verificação.** Passaram 244 testes do servidor e 129 da interface com dados fictícios, além da checagem TypeScript e do build da web. Em 22/12/2026, a jornada foi conferida no navegador com a API e o SQLite do Finny e uma origem bancária fictícia, em 1280 × 900 e 375 × 844. Na aba Gabi, manter só o Inter passou de R$ 110,00 para R$ 30,00. Na aba Você, desmarcar um cartão passou de R$ 1.306,67 para R$ 972,27. Respostas atrasadas e falhas foram exercitadas nos testes da interface. A conferência com a fatura real está pendente.

A leitura da interface começa em [FiltroDeCartoes.tsx](../web/src/features/geral/FiltroDeCartoes.tsx) e segue para `consultarRecorte` em [Geral.tsx](../web/src/features/geral/Geral.tsx), que confirma a seleção junto dos dados e descarta respostas superadas. A regra principal está em `ConsultarFaturas`, de [FaturaAberta.cs](../api/src/Finny.Application/FaturaAberta.cs), que valida a seleção e calcula os dois totais. Verifique as regras em [FiltrarCartoesTests.cs](../api/tests/Finny.Tests/FiltrarCartoesTests.cs) e a interação em [filtrar-cartoes.spec.ts](../web/tests/filtrar-cartoes.spec.ts).

### S2b · Detalhar o resumo da pessoa

Entrega da terceira rodada da [Spec 07](../.specs/features/fatura-por-responsavel/plan.md#resultado-da-s2b). Na aba de uma pessoa, o cartão preto da fatura mostra quanto é de cada um. A pessoa da aba vem primeiro, e as demais seguem do maior valor para o menor. Com cinco pessoas ou mais, a quarta coluna vira **Mais N**, que soma o restante e abre um balão com os nomes e valores. Se só uma pessoa tem saldo, a divisão não aparece.

Abaixo do cartão, uma faixa mostra **Parcelados e recorrentes** e **Compras do mês** da pessoa nos cartões marcados. A busca e as categorias da lista não mudam esses valores. A tabela **Totais** fica só na **Geral**.

Não há migração. Reinicie o servidor depois de atualizar, porque o resumo depende da API nova.

**Verificação.** Passaram 252 testes do servidor e 137 da interface com dados fictícios, além da checagem TypeScript e do build da web. Em 22/12/2026, a jornada foi conferida no navegador com a API e o SQLite do Finny e uma origem bancária fictícia, em 1280 × 900 e 375 × 844. Com seis pessoas, a aba Você mostrou R$ 1.306,67 e **Mais 3** com R$ 133,70. O contrato publicado pela API coincide com `web/openapi/finny.json`. A conferência com a fatura real está pendente.

A leitura da interface começa em [ResumoPessoal.tsx](../web/src/features/geral/ResumoPessoal.tsx), usado por [ResumoFatura.tsx](../web/src/features/geral/ResumoFatura.tsx) e [Geral.tsx](../web/src/features/geral/Geral.tsx). A regra principal está em [ResumoPessoal.cs](../api/src/Finny.Application/ResumoPessoal.cs), que ordena as pessoas, reúne o restante e soma as categorias. Verifique as regras em [ResumoPessoalTests.cs](../api/tests/Finny.Tests/ResumoPessoalTests.cs) e a interação em [resumo-pessoal.spec.ts](../web/tests/resumo-pessoal.spec.ts).

### S3 · Trocar e remover vínculos

Entrega da quarta rodada da [Spec 07](../.specs/features/fatura-por-responsavel/plan.md#resultado-da-s3). Em **Configurações**, todo cartão pode mudar de pessoa. Arraste o cartão para outra coluna ou clique nele e escolha em **Mover para**, que marca o responsável atual e oferece **Sem responsável**. No toque, o arraste começa pelos pontinhos, e o resto do cartão continua rolando a página. **Escape** cancela.

O cartão só muda de coluna depois que o Finny confirma a gravação. Se ela falhar ou se o vínculo tiver mudado em outra tela, um aviso explica e oferece **Recarregar**. Remover o vínculo tira o cartão da aba da pessoa e o mantém na **Geral**, com as atribuições e divisões. A aba sem cartões desaparece.

A área **Sem responsável** só aparece quando tem algum cartão, como no canvas. Sem ela na tela, remova o vínculo pelo menu.

Não há migração nem mudança na API.

**Verificação.** Passaram 259 testes do servidor e 145 da interface com dados fictícios, além da checagem TypeScript e do build da web. A tela foi comparada com as capturas em 1280 × 900 e conferida em 375 × 844, com respostas fictícias da API. O arraste foi exercitado com mouse e toque simulados. Os 259 testes passaram com o código do servidor entregue na S3. Depois, o Controle de Aplicativo do Windows passou a bloquear a `Finny.Api.dll` recompilada (0x800711C7), e a repetição dos testes do servidor falhou por esse bloqueio. O Finny abriu normalmente no teste do usuário, que gravou vínculos. A correção da revisão só mudou a interface. Em 22/12/2026, o usuário confirmou que já conferiu o arraste com a fatura real. O teste em um celular foi adiado pelo usuário e não bloqueia as entregas. [Revisão independente](../.specs/features/fatura-por-responsavel/review.md)

A leitura da interface começa em [Configuracoes.tsx](../web/src/features/configuracoes/Configuracoes.tsx). O gesto está em [useArraste.ts](../web/src/features/configuracoes/useArraste.ts), e o menu, em [FaixaDoCartao.tsx](../web/src/features/configuracoes/FaixaDoCartao.tsx). Os dois chamam `mover`, de [useCartoes.ts](../web/src/features/configuracoes/useCartoes.ts), que grava e mostra o que o servidor confirmou. A regra principal, que protege a versão do vínculo, está em [VinculosDeCartao.cs](../api/src/Finny.Infrastructure/VinculosDeCartao.cs). Verifique as regras em [VincularCartaoTests.cs](../api/tests/Finny.Tests/VincularCartaoTests.cs) e a interação em [vincular-cartao.spec.ts](../web/tests/vincular-cartao.spec.ts).

### S1 · Organizar a lista

Primeira fatia da [Spec 07.1](../.specs/features/organizar-e-classificar-fatura/plan.md#resultado-da-s1). Na **Geral** e nas abas, os cartões ficam agrupados por banco, com o maior total primeiro. Em cada banco, o maior subtotal vem primeiro e o responsável desempata. Os cartões sem lançamentos ficam no fim do banco. Cada cartão separa os lançamentos por dia, do mais recente ao mais antigo, com o maior valor primeiro.

O cabeçalho traz a data, o dia da semana e o total do dia. A primeira parcela fica no dia da compra. As seguintes e as compras com estorno ficam em **Parcelas**, no fim do cartão, com a data da compra na linha. Com busca ou categoria, os cabeçalhos somam só o que está visível.

Não há migração. A API passou a devolver os grupos de cada cartão.

**Verificação.** Passaram 270 testes do servidor e 150 da interface com dados fictícios, além da checagem TypeScript e do build da web. A tela foi comparada com as capturas em 1280 × 900 e 375 × 844, com respostas fictícias da API. O bloqueio do Windows relatado na S3 não ocorreu. No teste com a fatura real, o usuário pediu a ordem por subtotal, já aplicada, e uma lista menos carregada, a combinar.

A S1b substituiu a tabela e os cabeçalhos por dia. A ordem continua valendo e está em [ListaPorBanco.cs](../api/src/Finny.Application/ListaPorBanco.cs). Verifique as regras em [OrganizarListaTests.cs](../api/tests/Finny.Tests/OrganizarListaTests.cs) e a interação em [organizar-lista.spec.ts](../web/tests/organizar-lista.spec.ts).

### S1b · Lista por banco

Nova apresentação da lista da [Spec 07.1](../.specs/features/organizar-e-classificar-fatura/plan.md#resultado-da-s1b). Cada banco é um painel que abre e fecha, com os cartões em abas e a lista de um cartão por vez. As compras vêm primeiro e as parcelas no fim, a data aparece em destaque e a lista começa com 8 lançamentos. O banco e seus cartões ficam presos no alto durante a rolagem. A busca abre os bancos com resultado, e limpar volta ao que estava aberto. Um estorno a confirmar ou uma gravação com problema é sinalizado no banco e no cartão fechados.

Não há migração. Na API, `partes`, `bancos` e `dia` substituem os grupos por dia.

A leitura da interface começa em [ListaPorBanco.tsx](../web/src/features/geral/ListaPorBanco.tsx) e segue para [CartaoDaFatura.tsx](../web/src/features/geral/CartaoDaFatura.tsx). A regra principal, que ordena e soma os bancos, os cartões e as partes, está em [ListaPorBanco.cs](../api/src/Finny.Application/ListaPorBanco.cs). Verifique as regras em [OrganizarListaTests.cs](../api/tests/Finny.Tests/OrganizarListaTests.cs) e a interação em [organizar-lista.spec.ts](../web/tests/organizar-lista.spec.ts).

### S2 · Editar o tipo da compra

A ADM troca uma compra avulsa entre **Compra do mês** e **Recorrente** no menu da coluna do tipo. A troca salva na hora, vale só para aquela compra e pode ser desfeita no aviso. Filtros, **Totais** e a faixa de gastos acompanham. Valor, responsável, divisão e o dado do banco não mudam. [Resultado](../.specs/features/organizar-e-classificar-fatura/plan.md#resultado-da-s2)

A migração cria a tabela `tipos_lancamento` ao iniciar o Finny. As compras existentes abrem como **Compra do mês**.

**Verificação da S1b e da S2.** Passaram 280 testes do servidor e 167 da interface com dados fictícios, além da checagem TypeScript e do build da web. A tela foi conferida em 1280 × 900 e 375 × 844. Falta conferir com a fatura real e em um celular. [Revisão independente](../.specs/features/organizar-e-classificar-fatura/review.md)

A leitura da interface começa em [MenuDoTipo.tsx](../web/src/features/geral/MenuDoTipo.tsx). A gravação e a confirmação estão em [useTipos.ts](../web/src/features/geral/useTipos.ts). A regra principal, que decide qual compra aceita a troca e quando ela vale, está em [ClassificarCompra.cs](../api/src/Finny.Application/ClassificarCompra.cs). Verifique as regras em [ClassificarCompraTests.cs](../api/tests/Finny.Tests/ClassificarCompraTests.cs) e a interação em [classificar-compra.spec.ts](../web/tests/classificar-compra.spec.ts).

### Ajuste · Layout da lista por banco

A lista segue o layout aprovado depois do teste do usuário (AD-033).

- Cada cartão é uma aba clara com o final e o subtotal. O banco com um só cartão mostra o final ao lado do nome.
- O dono e o vencimento ficam embaixo do nome do banco e acompanham a aba.
- As compras e as parcelas ficam em uma lista única, com as parcelas no fim.
- O tipo e o responsável têm colunas próprias. Em 375 px, ficam lado a lado embaixo do nome.
- O cartão sem lançamentos sai da lista. O que o banco não entregou continua como **Não chegou**.

Não há migração.

**Verificação.** Passaram 285 testes do servidor e 169 da interface com dados fictícios, além da checagem TypeScript e do build da web. A tela foi comparada com as capturas do canvas em 1280 e 375 px. Falta conferir com a fatura real e em um celular. [Revisão](../.specs/features/organizar-e-classificar-fatura/review.md#ajuste-do-layout-ad-033)

A leitura começa em [ListaPorBanco.tsx](../web/src/features/geral/ListaPorBanco.tsx) e segue para [CartaoDaFatura.tsx](../web/src/features/geral/CartaoDaFatura.tsx). A regra que tira o cartão vazio da lista está no método `Agrupar`, de [ListaPorBanco.cs](../api/src/Finny.Application/ListaPorBanco.cs). Verifique em [OrganizarListaTests.cs](../api/tests/Finny.Tests/OrganizarListaTests.cs), nos testes `EsconderCartaoVazio` e `ListaSemBancos`.

### Ajuste · Nomes dos bancos e lista mais limpa

Pedidos do usuário no teste com a fatura real (AD-035 a AD-037).

- O banco aparece como **Itaú**, **Inter** ou **Nubank** em todas as telas, sem sublinhado, e o cartão como **Final 0088**. O texto da origem continua salvo.
- Todos os bancos começam fechados. A busca e as categorias abrem os que têm resultado.
- A divisória aparece só na troca de dia.

Não há migração.

**Verificação.** Passaram 290 testes do servidor e 169 da interface com dados fictícios, além da checagem TypeScript e do build da web. Falta conferir com a fatura real e em um celular.

A regra do nome está em [NomeDoBanco.cs](../api/src/Finny.Domain/NomeDoBanco.cs). Verifique em [OrganizarListaTests.cs](../api/tests/Finny.Tests/OrganizarListaTests.cs), no teste `PadronizarNomeDoBanco`, e a lista em [organizar-lista.spec.ts](../web/tests/organizar-lista.spec.ts).

### Ajuste · Blocos por cartão

Formato escolhido pelo usuário para os cartões do banco (AD-038 e AD-039). Substitui as abas do ajuste anterior.

- O banco com dois ou mais cartões mostra um bloco por cartão, com o final, o dono, o vencimento e o subtotal. Cada bloco abre e fecha sem mexer nos outros, e o primeiro já vem aberto.
- Cada lista tem os títulos das colunas e começa com 10 lançamentos. **Mostrar mais** traz o resto. No celular, os títulos somem.
- Os cartões ficam juntos por responsável. Vem primeiro quem tem o cartão de maior valor.
- Durante a rolagem, o topo do cartão fica preso no alto.
- O canvas local e o online receberam também os nomes, os bancos fechados e as divisórias do ajuste anterior.

Não há migração.

**Verificação.** Passaram 291 testes do servidor e 169 da interface com dados fictícios, além da checagem TypeScript e do build da web. A tela foi conferida em 1280 e 375 px. Falta conferir com a fatura real e em um celular.

A leitura começa em [ListaPorBanco.tsx](../web/src/features/geral/ListaPorBanco.tsx), no componente `BlocoDoCartao`. A regra da ordem está em [ListaPorBanco.cs](../api/src/Finny.Application/ListaPorBanco.cs). Verifique em [OrganizarListaTests.cs](../api/tests/Finny.Tests/OrganizarListaTests.cs), no teste `JuntarCartoesPorResponsavel`, e a interação em [organizar-lista.spec.ts](../web/tests/organizar-lista.spec.ts).

### Ajuste · Cores e limpeza do canvas

Mudança só no canvas (AD-040 e AD-041). A [S3 da Spec 07.1](#s3--visual-novo-do-canvas) levou esse visual ao app.

- **Cores.** Cada banco tem fundo bem claro, nome em tom médio e a amostra em degradê. O tipo da compra e as pessoas têm cor própria. Os textos passaram a cinza escuro.
- **Cabeçalhos.** Tabelas e listas usam o mesmo estilo de título de coluna. **Totais** mantém colunas, linhas e valores.
- **Celular.** **Compra do mês** e **Dividida** cabem inteiros em 375 px.
- **Alinhado às specs.** O cabeçalho mostra **Sair**. Atribuir ou dividir uma compra parcelada abre o modal **Só esta parcela** ou **Todas as parcelas**.
- **Removido.** O quadro da escolha de parcelas dentro da divisão (`2r`), o quadro repetido do filtro de cartões (`2d`), três notas já decididas e os estilos sem uso.

**Verificação.** Os 65 quadros foram gerados. As 37 tabelas de **Totais** têm os mesmos textos e valores do commit anterior. As larguras foram medidas em 375 e 1280 px, e só a faixa no ar do quadro `1g` passa da tela em 375 px, como antes. O branco sobre o laranja do Inter e sobre o botão dourado continua com contraste abaixo de 4,5.

Comece pela [folha de estilo](../design/finny-canvas/project/Finny-DS-Base.dc.html). As cores estão em [finny.css](../design/finny-canvas/project/finny.css), e a lista de quadros em [quadros.cjs](../design/quadros/quadros.cjs).

### Ajuste · Parcelas por data no canvas

No canvas, as parcelas do fim do cartão seguem a data da compra, da mais recente para a mais antiga, como no app (AD-043). Só o [finny.js](../design/finny-canvas/project/finny.js) mudou, na função `ordenarLancamentos`. Os quadros parados ficam iguais. A ordem aparece no [quadro 2t](../design/finny-canvas/project/Finny-2t-Lista-Longa.dc.html), em **Mostrar mais**.

**Verificação.** Os 65 quadros foram gerados. No quadro `2t`, as seis parcelas ficaram na ordem da data em 1280 e 375 px. A mudança foi enviada ao canvas online.

### S3 · Visual novo do canvas

O app usa as cores, os cabeçalhos e as bolinhas do canvas (AD-040 e AD-042). Textos, valores, ordem e ações continuam iguais. [Resultado](../.specs/features/organizar-e-classificar-fatura/plan.md#resultado-da-s3)

- Cada banco tem fundo claro, nome em tom médio e amostra em degradê. O C6 e os bancos desconhecidos ficam em cinza.
- O tipo tem uma cor por categoria, igual no botão e na etiqueta.
- Cada responsável tem uma bolinha com a inicial e a cor. Iniciais repetidas mostram duas letras. Ela substitui o destaque dourado.
- **Totais** e a lista usam o mesmo título de coluna.

Não há migração.

**Verificação.** Passaram 179 testes da interface com dados fictícios e o build da web, que inclui a checagem TypeScript. O servidor não mudou desde os 291 testes do ajuste anterior. A tela foi conferida em 1280 × 900 e 375 × 844. Falta conferir com a fatura real e em um celular. [Revisão independente](../.specs/features/organizar-e-classificar-fatura/review.md#revisão-da-s3)

A leitura começa nas variáveis de [style.css](../web/src/app/style.css) e segue para [Pessoa.tsx](../web/src/shared/ui/Pessoa.tsx), que tem a regra da inicial e da cor, e [ListaPorBanco.tsx](../web/src/features/geral/ListaPorBanco.tsx). Verifique em [visual-novo.spec.ts](../web/tests/visual-novo.spec.ts).

### Correção · Cartão vazio na Geral

Na Geral e em **Configurações**, um cartão sem lançamentos e com leitura confirmada mostra R$ 0,00 e **Sem lançamentos**, mesmo que outro cartão da mesma conta de crédito tenha uma cobrança pendente. Antes ele aparecia como **Não chegou**. O aviso da origem e a situação parcial da fatura continuam. Não há migração.

**Verificação.** Os testes novos falham sem a correção e passam com ela. Passaram 283 testes do servidor e 167 da interface com dados fictícios, além do build da web. Nenhuma expectativa antiga mudou, e o bloqueio do Windows à `Finny.Api.dll` não ocorreu. Falta conferir com a fatura real.

A regra está no método `Integral`, de [CoberturaDaFatura.cs](../api/src/Finny.Application/CoberturaDaFatura.cs), que usa `CobrancasPendentes.Afeta`. Verifique em [FiltrarCartoesTests.cs](../api/tests/Finny.Tests/FiltrarCartoesTests.cs), nos testes `IsolarPendenciaNaContaDeCredito` e `PendenciaSemFinal`.

## Confirmar compras sem vencimento

**Spec 07.1.1.** Em 22/12/2026, a Geral passou a perguntar sobre as compras que o banco envia sem dizer em qual fatura entram. Elas ficam fora do total até a resposta (AD-044).

- **É desta fatura** soma a compra e a leva para a lista, com **Desfazer** na linha. Se o cartão não tinha fatura em aberto no banco, ele passa a aparecer.
- **É de outra** mantém a compra fora do total e retira o aviso de leitura parcial neste vencimento. Na próxima fatura, a pergunta volta.
- Quando o banco informa o vencimento, vale o dele, sem duplicar a compra.

**Como usar.** A pergunta aparece entre **Totais** e a lista. Nos dados de 22/12/2026 há três: uma do Inter e duas do Santander.

**Leitura do código.** Comece por [ComprasSemVencimento.tsx](../web/src/features/geral/ComprasSemVencimento.tsx). A regra está em [ComprasSemVencimento.cs](../api/src/Finny.Application/ComprasSemVencimento.cs) e os testes em [ComprasSemVencimentoTests.cs](../api/tests/Finny.Tests/ComprasSemVencimentoTests.cs).

**Verificação.** Passaram 302 testes do servidor e 182 da interface com dados fictícios, além da checagem TypeScript e do build da web. A migração rodou em uma cópia do banco local. Em 22/12/2026, o usuário pediu para fechar a spec. O teste da pergunta com a fatura real não foi informado.

### Ajuste · Criar, ocultar e bancos iguais no canvas

Em 22/12/2026, o canvas recebeu as escolhas do usuário no chat (AD-045 a AD-051). Os bancos iguais e o **Criar** já [estão no app](#ajuste--bancos-iguais-e-criar-ao-digitar-no-app).

- **+ Novo** abre **Adicionar lançamento** e **Adicionar responsável**. [Quadro 4h](../design/finny-canvas/project/Finny-4h-Novo.dc.html)
- No menu do responsável, digitar um nome que não existe mostra **Criar “nome”**, que cadastra e já atribui. [Quadro 2v](../design/finny-canvas/project/Finny-2v-Criar-Responsavel.dc.html)
- A seleção ganhou **Ocultar do total**. A linha fica riscada e cinza, e só **Mostrar** tem destaque. [Quadro 2u](../design/finny-canvas/project/Finny-2u-Fora-Do-Total.dc.html)
- A barra da seleção é branca, como a do filtro. [Quadro 2n](../design/finny-canvas/project/Finny-2n-Selecao-Em-Lote.dc.html)
- Todo banco mostra a quantidade de cartões, e cada cartão tem o próprio bloco, mesmo quando é um só.
- Saiu o quadro `2c`, com sugestões e lembretes. Entrou o [quadro 3k](../design/finny-canvas/project/Finny-3k-Sem-Vencimento.dc.html), com a pergunta do vencimento.
- A Geral das faturas previstas perdeu o aviso de últimas parcelas (AD-050).
- Clicar no nome da compra não abre mais um detalhe, e o quadro `2h` saiu (AD-051). A compra agrupada continua abrindo as parcelas e os estornos dela.

### Ajuste · Bancos iguais e Criar ao digitar no app

Em 22/12/2026, dois pontos do canvas chegaram ao app, junto com o fechamento da Spec 07.1.1.

- Todo banco mostra o nome e **1 cartão** ou **6 cartões**. Final, responsável e vencimento ficam no bloco do cartão, também quando o banco tem um só (AD-049). O selo **Sem responsável** fica nesse bloco.
- O menu do responsável começa em **Buscar ou criar**. Digitar filtra as pessoas, sem diferenciar acentos. **Enter** escolhe quem já existe. Um nome novo mostra **Criar “nome”**, que cadastra e já atribui (AD-046). O formulário **Adicionar responsável** saiu desse menu.
- Se o servidor recusar o nome, o menu volta com o texto e o motivo. Na compra parcelada, a escolha do alcance continua antes de gravar.

**Leitura do código.** Comece por [ListaPorBanco.tsx](../web/src/features/geral/ListaPorBanco.tsx) para os bancos e por `Opcoes`, em [MenuDoResponsavel.tsx](../web/src/features/geral/MenuDoResponsavel.tsx), para a criação. Os testes são ORG-09 a ORG-14, em [organizar-lista.spec.ts](../web/tests/organizar-lista.spec.ts), e ATR-09 a ATR-18, em [atribuir-compra.spec.ts](../web/tests/atribuir-compra.spec.ts).

**Verificação.** Passaram 183 testes da interface com dados fictícios, a checagem TypeScript e o build da web. O servidor não mudou neste ajuste. As telas foram conferidas em 1280 e 375 px.

## Lançamentos manuais e Pix e outros

### S1 · Cadastrar um gasto e conferir na Geral

Implementada em 22/12/2026, criteria 1 a 13 do [plano](../.specs/features/lancamentos-manuais/plan.md#s1-cadastrar-um-gasto-e-conferir-na-geral-p1). Aprovada pelo usuário em 22/12/2026, com a versão aberta na fatura real.

- **Cadastro.** **Novo**, **Adicionar lançamento** abre a janela com a data de hoje e **Você**. Depois de salvar, a tela limpa os filtros, abre o grupo e leva o foco ao gasto. Se o gasto é de outra pessoa que não a da aba, abre a **Geral**. Se é de outro mês, o aviso diz o mês.
- **Conferência.** A **Geral** mostra o card ao lado da fatura, a coluna em **Totais** e o grupo no fim da lista, com o mês escrito. Eles aparecem também com a fatura zerada ou indisponível.
- **Remover.** Tira o gasto na hora, e **Desfazer** o devolve com o mesmo responsável.
- **Sem resposta.** A janela trava os campos e só deixa repetir o mesmo pedido ou fechar e reler a fatura.

**Até as próximas fatias.** A janela não mostra **Tipo**, porque **Recorrente** entra na S3, e diz **Para o que foi pago sem cartão.** O tipo do gasto aparece como etiqueta até a S5. **Novo** só tem **Adicionar lançamento**, e as contagens das categorias ainda não incluem o gasto, até a S4. Atribuir e dividir já funcionam pelas rotas atuais, e a S2 completa essa parte com a faixa da pessoa.

**Verificação.** Passaram 324 testes do servidor e 197 da interface com dados fictícios, além da checagem TypeScript e do build da web. A jornada foi conferida no Chrome em 1280 × 900 e 375 × 844, com a API e um SQLite temporário, uma origem bancária fictícia e a sessão simulada. Com um Pix de R$ 90,00, a fatura continuou em R$ 456,90.

**Leitura do código.** Comece por `adicionarGasto` em [Geral.tsx](../web/src/features/geral/Geral.tsx) e siga para [AdicionarLancamento.tsx](../web/src/features/geral/AdicionarLancamento.tsx), [useGastos.ts](../web/src/features/geral/useGastos.ts) e [PixEOutros.tsx](../web/src/features/geral/PixEOutros.tsx). A regra do mês e do cadastro está em [PixEOutros.cs](../api/src/Finny.Application/PixEOutros.cs). Os testes estão em [pix-e-outros.spec.ts](../web/tests/pix-e-outros.spec.ts) e [PixEOutrosTests.cs](../api/tests/Finny.Tests/PixEOutrosTests.cs).

### S2 · Conferir por pessoa e dividir o gasto

Implementada em 22/12/2026, criteria 14 a 16 do [plano](../.specs/features/lancamentos-manuais/plan.md#s2-conferir-por-pessoa-e-dividir-o-gasto-p1). Aprovada pelo usuário em 22/12/2026, com a versão aberta na fatura real.

- **Aba da pessoa.** A faixa ganha **Pix e outros** como terceira coluna, com a parte dela. **Ver** leva ao grupo, que lista só os gastos em que ela tem parte, com o valor inteiro na linha. Sem parte no mês, a coluna mostra R$ 0,00 e não tem **Ver**. O filtro de cartões não muda o valor.
- **Atribuir e dividir.** O menu do responsável grava como em uma compra e muda só **Pix e outros**. Em **Editar divisão**, a janela mostra a carteira e diz que o gasto continua à parte da fatura e que as partes entram em **Pix e outros**. O canvas só tem essa janela para compras de cartão.
- **Todas as parcelas.** Um pedido desses para um gasto é recusado com `409` sem gravar. A regra já existia e ganhou teste.

**Verificação.** Passaram 328 testes do servidor e 201 da interface com dados fictícios, além da checagem TypeScript e do build da web. A divisão de R$ 100,00 em R$ 60,00 e R$ 40,00 foi conferida no Chrome em 1280 × 900 e 375 × 844, com a API e um SQLite temporário, uma origem bancária fictícia e a sessão simulada.

**Leitura do código.** Comece por `GastosDaPessoa` em [ResumoPessoal.tsx](../web/src/features/geral/ResumoPessoal.tsx) e siga para `ValorDePixEOutros` em [PixEOutros.tsx](../web/src/features/geral/PixEOutros.tsx). A parte de cada pessoa é calculada por `Projetar` em [PixEOutros.cs](../api/src/Finny.Application/PixEOutros.cs), com teste em `ConferirPorPessoa` de [PixEOutrosTests.cs](../api/tests/Finny.Tests/PixEOutrosTests.cs).

### S3 · Repetir um gasto na mesma data

Implementada em 22/12/2026, criteria 17 a 21 do [plano](../.specs/features/lancamentos-manuais/plan.md#s3-repetir-um-gasto-na-mesma-data-p1). Aprovada pelo usuário em 22/12/2026, com a versão aberta na fatura real.

- **Cadastro.** A janela ganha **Tipo**, com **Gasto por Pix** e **Recorrente**, como no quadro 4d. **Recorrente** pede **Valor de cada vez**, **Próxima data** e **Frequência**, todo mês ou todo ano. Uma data de mês anterior é recusada. Na linha, o gasto diz **Vence em 27/12 · todo mês**. **Desfazer** no aviso do cadastro tira também os próximos.
- **Repetição.** Abrir a **Geral** grava os meses que faltam, uma vez cada. Um gasto do dia 31 fica no último dia dos meses mais curtos e volta ao dia 31 depois.
- **Remover.** Pergunta **Só este**, **Este e os próximos** ou **Cancelar**. O mês removido não volta nas próximas consultas, e **Desfazer** devolve o gasto e a repetição.
- **Atribuir e dividir.** Fazem a mesma pergunta, e **Desfazer** no aviso volta o gasto e os próximos. **Editar divisão** vale só para o mês. **Desfazer divisão** volta também os próximos quando eles foram divididos junto, sem perguntar.

**Até as próximas fatias.** O tipo do gasto só pode ser escolhido no cadastro, até a S5.

**Verificação.** Passaram 345 testes do servidor e 207 da interface com dados fictícios, além da checagem TypeScript e do build da web. No navegador, em 1280 × 900 e 375 × 844, foram conferidas a janela do cadastro e a pergunta do **Remover**. Em 1280 × 900, também encerrar, atribuir com os próximos e desfazer os dois. Com o relógio do servidor adiantado, o aluguel de 31/12/2026 apareceu em 31/01, 28/02 e 31/03, sem repetir ao reler. A API e o SQLite eram temporários, com origem bancária fictícia e sessão simulada.

**Leitura do código.** Comece por `ExecutarAsync` de `ConsultarFaturas`, em [FaturaAberta.cs](../api/src/Finny.Application/FaturaAberta.cs), que grava os meses que faltam antes de ler. A regra das datas está em `Faltam`, em [Recorrencia.cs](../api/src/Finny.Application/Recorrencia.cs), com testes em [PixEOutrosRecorrentesTests.cs](../api/tests/Finny.Tests/PixEOutrosRecorrentesTests.cs). O alcance é gravado em [LeiturasFatura.cs](../api/src/Finny.Infrastructure/LeiturasFatura.cs), por `EditarProximosAsync` e `RemoverGastoAsync`. Na tela, a pergunta está em [AlcanceDoGasto.tsx](../web/src/features/geral/AlcanceDoGasto.tsx), com testes em [pix-e-outros.spec.ts](../web/tests/pix-e-outros.spec.ts).

### S5 · Trocar o tipo do gasto

Implementada em 22/12/2026, criterion 27 do [plano](../.specs/features/lancamentos-manuais/plan.md#s5-trocar-o-tipo-do-gasto-p1). Aprovada pelo usuário em 22/12/2026, com a versão aberta na fatura real.

- **Menu Tipo.** O gasto usa o mesmo menu das compras de cartão, e o texto diz que **Recorrente** repete todo mês na mesma data. A troca grava na hora e avisa com **Desfazer**.
- **Recorrente.** Os próximos meses vêm com o responsável e a divisão que o gasto tem no momento da troca.
- **Compra do mês.** Para a repetição. O mês aberto e os anteriores continuam na lista.
- **Desfazer a parada.** Devolve a frequência e os próximos como eram. Se o gasto foi atribuído ou dividido com a repetição parada, os próximos seguem o que ficou. Um gasto anual que volta a ser recorrente no mesmo mês continua anual.

**Verificação.** Passaram 350 testes do servidor e 210 da interface com dados fictícios, além da checagem TypeScript e do build da web. O menu foi conferido em capturas do Chrome em 1280 × 900 e 375 × 844, com respostas simuladas. A troca não foi conferida no navegador com a API real.

**Leitura do código.** Comece por `ClassificarAsync` e `RepetirAsync`, em [LeiturasFatura.cs](../api/src/Finny.Infrastructure/LeiturasFatura.cs). A regra da repetição parada está em `RepeticaoParada`, em [PixEOutros.cs](../api/src/Finny.Application/PixEOutros.cs), e os testes do criterion 27 em [PixEOutrosRecorrentesTests.cs](../api/tests/Finny.Tests/PixEOutrosRecorrentesTests.cs). Na tela, veja [MenuDoTipo.tsx](../web/src/features/geral/MenuDoTipo.tsx).

### S4 · Encontrar o gasto e criar responsável

Implementada em 22/12/2026, criteria 22 a 26 do [plano](../.specs/features/lancamentos-manuais/plan.md#s4-encontrar-o-gasto-e-criar-responsável-p2). Aprovada pelo usuário em 22/12/2026, com a versão aberta na fatura real.

- **Busca e categorias.** As contagens incluem **Pix e outros**. O resultado mostra separados o **subtotal visível na fatura** e o de **Pix e outros**.
- **Origem.** Quando há gasto na visão, a lista oferece **Tudo**, **Cartões** e **Pix e outros**. A escolha se combina com a busca e a categoria, e **Limpar filtros** volta para **Tudo**.
- **Adicionar responsável.** Fica no menu **Novo** e pede só o nome. A pessoa aparece nos menus sem recarregar a página. Um nome repetido é recusado, mesmo com outro acento ou maiúscula.
- **Primeira leitura.** **Novo** só aparece depois que ela termina.

**Verificação.** Passaram 371 testes do servidor e 218 da interface com dados fictícios, além da checagem TypeScript e do build da web. O menu, o filtro, a busca e o cadastro de responsável foram percorridos no Chrome com a API em execução e um banco fictício, em 1280 × 900 e 375 × 844, sem rolagem lateral.

**Leitura do código.** Comece por `Projetar`, em [RevisaoDaFatura.cs](../api/src/Finny.Application/RevisaoDaFatura.cs), que reúne as contagens e a origem. A regra do nome repetido está em `JaExiste`, em [CadastrarResponsavel.cs](../api/src/Finny.Application/CadastrarResponsavel.cs), e os testes dos criteria 22 a 24 em [PixEOutrosTests.cs](../api/tests/Finny.Tests/PixEOutrosTests.cs). Na tela, veja [ListaDeLancamentos.tsx](../web/src/features/geral/ListaDeLancamentos.tsx) e [AdicionarResponsavel.tsx](../web/src/features/geral/AdicionarResponsavel.tsx).

### Revisão da Spec 07.2

Um sub-agente que não escreveu o código revisou as cinco fatias em 22/12/2026. A [revisão](../.specs/features/lancamentos-manuais/review.md) achou um defeito de comportamento e sete diferenças em relação aos quadros. Todos foram corrigidos.

- **Desfazer divisão.** Quando o mês era de outra pessoa por **Só este**, os próximos ficavam com ela. Agora voltam ao responsável ou à divisão que tinham, também no mês que já nasce dividido (criterion 21).
- **Tela.** Enquanto salva, os nomes do **Tipo** continuam à vista e o giro é branco. O erro usa o ícone do canvas, a linha recém-adicionada fica em destaque com o aviso, e os tamanhos do **Tipo**, da dica e de **Novo** seguem os quadros.

**Verificação.** Passaram 373 testes do servidor e 218 da interface com dados fictícios, além da checagem TypeScript e do build da web. Os estados corrigidos foram abertos no Chrome com a API em execução, em 1280 × 938 e 375 × 844. O caso do **Desfazer divisão** foi repetido pela API.

**Leitura do código.** A regra está em `DividirAsync` e `ProximosAntesDaDivisaoAsync`, em [LeiturasFatura.cs](../api/src/Finny.Infrastructure/LeiturasFatura.cs), e os testes do criterion 21 em [PixEOutrosRecorrentesTests.cs](../api/tests/Finny.Tests/PixEOutrosRecorrentesTests.cs).

### Ajuste · Destaque do Ver e total sem rótulo

Pedidos do usuário em 22/12/2026, depois de aprovar a Spec 07.2.

- **Ver.** Ao chegar em **Pix e outros**, a borda do grupo e cada linha acendem em dourado e apagam, como no canvas. A revisão não tinha notado essa diferença.
- **Subtotal parcial.** O texto saiu da **Geral**, das abas e de **Configurações** (AD-061). O aviso com o banco e o motivo da leitura incompleta continua. O canvas ainda mostra o texto.

**Verificação.** Passaram 220 testes da interface com dados fictícios e a checagem TypeScript. O destaque foi conferido em uma captura de 1280 px. O servidor não mudou.

**Leitura do código.** Comece por `irAte`, em [PixEOutros.tsx](../web/src/features/geral/PixEOutros.tsx). O teste **9 Ver acende a borda e as linhas do grupo na chegada** está em [pix-e-outros.spec.ts](../web/tests/pix-e-outros.spec.ts).

### S3 · Conferir com o total do banco

Terceira fatia da Spec 07.3, implementada em 22/12/2026. Muda só o servidor, sem migração. A tela e o contrato da API continuam iguais.

- **Confirmar.** Quando a fatura fecha e só bate com o total do banco contando uma parcela calculada, ela fica confirmada nessa fatura.
- **Descartar.** Se a fatura bate sem a parcela, ela sai, com as seguintes da mesma compra. Se o banco enviar outra parcela da compra, o cálculo recomeça depois dela, com as edições.
- **Sem decisão.** Se nada bate, ou se há mais de um jeito de bater, as calculadas daquela fatura ficam salvas, fora da fatura em aberto. O log registra só o vencimento e a diferença.
- **Duas faturas seguidas.** Uma compra sem confirmação em duas faturas fechadas seguidas perde as parcelas seguintes.
- **Créditos.** A conferência também aceita a soma sem os créditos lançados até o vencimento da fatura anterior, como faz o Santander.
- **Leitura incompleta.** Não confere nada.

**Verificação.** Passaram 466 testes do servidor e 220 da interface com dados fictícios, além da checagem TypeScript. O contrato gerado pelo servidor é igual a `web/openapi/finny.json`. Em uma cópia do banco real, sem consultar a Pluggy, repetir a leitura não mudou nada, e o fechamento simulado de janeiro confirmou ou descartou as parcelas conforme o total. [Resultado](../.specs/features/fatura-certa-sem-pluggy/plan.md#resultado-da-s3)

**Revisão da Spec 07.3.** Foram corrigidos três casos confirmados pela revisão independente. Uma falha ao listar as contas da conexão ou um `billId` ainda desconhecido adia a conferência. Retirar a última conexão tira suas calculadas do total e libera a Geral de meses sustentados só por elas. [Revisão](../.specs/features/fatura-certa-sem-pluggy/review.md)

**Leitura do código.** Comece por `Conferir`, em [ConferenciaDaFatura.cs](../api/src/Finny.Application/ConferenciaDaFatura.cs). A regra principal está em `Cobradas`, que escolhe as calculadas que completam o total. [CalculadasPersistidas.cs](../api/src/Finny.Infrastructure/CalculadasPersistidas.cs) grava a decisão. As regras estão testadas em [ConferenciaDaFaturaTests.cs](../api/tests/Finny.Tests/ConferenciaDaFaturaTests.cs), e a jornada completa, em [ConferirFaturaTests.cs](../api/tests/Finny.Tests/ConferirFaturaTests.cs).

### S2 · Completar as parcelas que o banco ainda não enviou

Segunda fatia da Spec 07.3, implementada em 22/12/2026. Muda só o servidor. A tela e o contrato da API continuam iguais.

- **Parcelas que continuam.** Uma compra 9/12 na fatura de dezembro gera a 10/12, a 11/12 e a 12/12 em janeiro, fevereiro e março. Elas contam no total, em **Totais**, na busca e nos filtros, e aceitam responsável, divisão e **Todas as parcelas**.
- **A parcela do banco assume o lugar.** Quando ela chega, usa a mesma linha, com o valor e o mês do banco, e soma uma vez. O responsável, a divisão e o tipo continuam. Se o valor mudar em centavos, a divisão conserva a proporção.
- **Herança.** A parcela calculada nasce com o responsável, a divisão e o tipo da anterior.
- **Sem cálculo.** Encargo, compra com estorno parcelado e compra que não dá para identificar não geram parcela.
- **Nome e horário.** O número grudado no nome, como em `RAF01/12`, deixa de separar as parcelas. Duas compras iguais no mesmo dia se separam pelo horário (AD-064).
- **Fatura que não chega.** Passados 10 dias do vencimento estimado, as calculadas daquele mês deixam de contar e de manter o mês aberto. O mesmo vale para as de uma conexão que saiu da configuração.
- **Leitura incompleta.** Conserva as calculadas, sem criar nem encerrar nenhuma.
- **Banco de dados.** A migração cria `Calculada`, `CompraChave` e `HoraCompra` em `lancamentos`. A primeira leitura completa cria as parcelas.

**Verificação.** Passaram 441 testes do servidor e 220 da interface com dados fictícios. O contrato gerado pelo servidor é igual a `web/openapi/finny.json`. Em uma cópia do banco real, sem consultar a Pluggy, as parcelas do Santander bateram com o plano, e repetir a leitura não mudou o total. Em 22/12/2026, o usuário conferiu com a fatura real.

**Leitura do código.** Comece por `Planejar`, em [ParcelasCalculadas.cs](../api/src/Finny.Application/ParcelasCalculadas.cs), que decide quais parcelas faltam. [ComprasParceladas.cs](../api/src/Finny.Application/ComprasParceladas.cs) reúne as parcelas de cada compra, e [CalculadasPersistidas.cs](../api/src/Finny.Infrastructure/CalculadasPersistidas.cs) grava. As regras estão testadas em [ParcelasCalculadasTests.cs](../api/tests/Finny.Tests/ParcelasCalculadasTests.cs), e a jornada completa, em [CompletarParcelasTests.cs](../api/tests/Finny.Tests/CompletarParcelasTests.cs).

### S1 · Pôr cada compra na fatura certa

Primeira fatia da Spec 07.3, implementada em 22/12/2026. Muda só o servidor. A tela e o contrato da API continuam iguais.

- **Ordem da decisão.** O mês vem da fatura informada pelo banco, da resposta da pessoa, da previsão do banco, da sequência das parcelas ou do fechamento, nessa ordem. A previsão deixa de valer na conta em que ela mais erra do que acerta.
- **Everest e Eldorado.** A Everest 11/12 segue a 10/12, vai para fevereiro de 2026 e sai do painel. A Eldorado, lançada depois do fechamento de 30/11, entra em janeiro.
- **Painel.** Só pergunta sobre a compra sem nenhum dado para decidir.
- **Leitura incompleta.** Conserva os meses e as faturas salvas. A compra que chega pela primeira vez nessa leitura fica fora do total até a próxima leitura completa.
- **Mudança de mês.** Quando o banco informa outra fatura, a mesma linha muda, com responsável, divisão e tipo.
- **Banco de dados.** A migração cria `faturas_fechadas` e os campos `Lancamento` e `MesPrevisto`, sem recalcular nada. A primeira leitura completa corrige os meses.

**Verificação.** Passaram 409 testes do servidor e 220 da interface com dados fictícios, além da checagem TypeScript. O contrato gerado pelo servidor é igual a `web/openapi/finny.json`. A migração foi testada sobre um banco fictício já preenchido. Em 22/12/2026, depois de uma cópia do banco, o usuário atualizou os dados e confirmou que os números bateram na tela.

**Leitura do código.** Comece por `Decidir`, em [MesDaFatura.cs](../api/src/Finny.Application/MesDaFatura.cs), que tem a ordem das regras. `DecidirMeses` e `AbrirCiclos`, em [LeiturasFatura.cs](../api/src/Finny.Infrastructure/LeiturasFatura.cs), aplicam a decisão na gravação. As regras estão testadas em [MesDaFaturaTests.cs](../api/tests/Finny.Tests/MesDaFaturaTests.cs), e a jornada completa, em [FaturaCertaTests.cs](../api/tests/Finny.Tests/FaturaCertaTests.cs).

### S2 · Ocultar e devolver lançamentos ao total

Segunda fatia da Spec 07.4, implementada em 23/12/2026. Muda o servidor e a interface.

- **Ocultar do total.** Os lançamentos marcados ficam riscados e cinza, com **Fora do total**, e deixam de contar no cartão, no banco, na fatura, em **Totais**, em **Pix e outros** e em **Configurações**. Ocultar um crédito aumenta o total.
- **Só esta ocorrência.** Ocultar uma parcela não muda as outras. O responsável e a divisão continuam salvos. Quando o banco substitui um estorno manual na mesma fatura, o crédito do banco continua oculto.
- **Mostrar e Mostrar todos.** O cartão-resumo mostra a quantidade e a soma dos ocultos. **Mostrar todos** restaura só os que aparecem com os filtros ativos.
- **Desfazer.** Volta o lote inteiro ou recusa quando algum item mudou depois.
- **Banco de dados.** A migração cria `OcultaDoTotal` em `atribuicoes_lancamento`, com tudo visível no início.

**Correções na conferência.** O subtotal em **Configurações** ainda somava os ocultos. Uma mensagem de conflito da S1 tinha um acento corrompido.

**Verificação.** Passaram 472 testes do servidor e 224 da interface com dados fictícios, além da checagem TypeScript e do build da web. A aparência foi conferida em capturas de 1280 × 900 e 375 × 844. Falta a conferência com a fatura real.

**Leitura do código.** Comece por `Planejar`, em [SelecionarLancamentos.cs](../api/src/Finny.Application/SelecionarLancamentos.cs). A regra principal é `CentavosNoTotal`, em [FaturaAberta.cs](../api/src/Finny.Application/FaturaAberta.cs), que zera a contribuição do oculto. [LotesDaFatura.cs](../api/src/Finny.Infrastructure/LotesDaFatura.cs) grava e desfaz. Na tela, veja [SelecaoEmLote.tsx](../web/src/features/geral/SelecaoEmLote.tsx). Os testes estão em [SelecaoEmLoteApiTests.cs](../api/tests/Finny.Tests/SelecaoEmLoteApiTests.cs) e [selecao-em-lote.spec.ts](../web/tests/selecao-em-lote.spec.ts).

### Ajuste · Barra por tipo e seleção por cartão

Pedido do usuário em 23/12/2026, ao testar com a fatura real. Muda só a interface.

- **Barra por tipo.** Com estornos ou encargos marcados, a barra listava o nome de cada um e travava **Atribuir a**. Agora as compras têm uma linha com **Atribuir a**, e os estornos e encargos, outra com **Desmarcar** (AD-070). O ajuste seguinte mudou essa divisão.
- **Um cartão só.** O cabeçalho de cada banco, cartão e de **Pix e outros** tem uma caixa, que funciona com o grupo fechado, e mostra quantos estão marcados (AD-069).
- **Rolagem.** A barra fica presa no alto, como o canvas já mostrava. No celular, quando está separada por tipo, ela rola com a lista.
- **Canvas.** O quadro 2n e os demais com a lista ganharam as caixas. O quadro novo é o **2w · Seleção com estornos e encargos**.

**Verificação.** Passaram 226 testes da interface com dados fictícios, além da checagem TypeScript e do build da web. A aparência foi conferida em 1280 × 900 e 375 × 844. O servidor não mudou.

**Leitura do código.** Comece por `BarraDaSelecao`, em [SelecaoEmLote.tsx](../web/src/features/geral/SelecaoEmLote.tsx). A regra principal é `MarcarGrupo`, no mesmo arquivo, que marca o que está visível no grupo. O teste **com estorno marcado, a barra separa os tipos** está em [selecao-em-lote.spec.ts](../web/tests/selecao-em-lote.spec.ts).

### Ajuste · Atribuir estornos e encargos em lote

Pedido do usuário em 23/12/2026. Muda o servidor e a interface (AD-071).

- **Um Atribuir a só.** Ele fica na primeira linha da barra e leva tudo o que está marcado. O aviso **Não mudam de responsável** saiu.
- **Desmarcar por tipo.** Com compras e estornos ou encargos marcados, cada tipo tem uma linha com quantidade, soma e **Desmarcar**.
- **De quem é o estorno.** A pessoa escolhida pela ADM prevalece, mesmo que a compra ligada ao estorno mude de responsável depois. Sem escolha, ele continua a acompanhar a compra. **Desfazer** volta a essa regra.
- **Parcelas.** **Confirmar** leva as próximas parcelas da compra. O estorno muda só na fatura em que está.
- **Estorno manual.** Quando o banco envia o crédito que substitui o ajuste na mesma fatura, a pessoa escolhida passa para ele.
- **Banco de dados.** A migração cria `Propria` em `atribuicoes_lancamento`. Nenhum lançamento muda de pessoa com ela.
- **Canvas.** O quadro **2w · Seleção com estornos e encargos** mostra a barra nova.

**Verificação.** Passaram 475 testes do servidor e 226 da interface com dados fictícios, além da checagem TypeScript e do build da web. O contrato gerado pelo servidor é igual a `web/openapi/finny.json`. A aparência foi conferida em 1280 × 900 e 375 × 844. Falta a conferência com a fatura real.

**Leitura do código.** Comece por `AtribuirLoteAsync`, em [LotesDaFatura.cs](../api/src/Finny.Infrastructure/LotesDaFatura.cs). A regra principal é `Partes`, em [DistribuicaoPorResponsavel.cs](../api/src/Finny.Application/DistribuicaoPorResponsavel.cs). Na tela, veja `BarraDaSelecao`, em [SelecaoEmLote.tsx](../web/src/features/geral/SelecaoEmLote.tsx). Os testes estão em [SelecaoEmLoteApiTests.cs](../api/tests/Finny.Tests/SelecaoEmLoteApiTests.cs) e [selecao-em-lote.spec.ts](../web/tests/selecao-em-lote.spec.ts).

### Ajuste · Compra com estornos inteira

Pedido do usuário em 23/12/2026. Muda o servidor e a interface, sem migração (AD-072).

- **Uma caixa.** A compra que reúne parcelas e estornos é marcada na linha principal e entra inteira na seleção. O servidor recusa um lote com só parte dela.
- **Responsável na linha principal.** A troca vale para as parcelas e os estornos da compra. O menu não oferece **Dividir**. Uma divisão que já existia continua até a troca.
- **Linhas de dentro.** Mostram o responsável, sem caixa nem menu. **Confirmar** e **Desfazer** do estorno continuam. O estorno confirmado depois segue o responsável escolhido e a ocultação da compra.
- **Ocultar do total.** A compra sai e volta inteira e conta como um oculto.
- **Barra.** A compra conta como uma, pelo valor líquido. As linhas com **Desmarcar** aparecem com dois ou mais marcados, mesmo de um tipo só. Trocar o responsável pela linha tira só aquela compra da seleção.
- **Correção.** Um estorno manual com responsável próprio e também oculto causaria um erro ao gravar quando o banco enviasse o crédito dele.
- **Canvas.** O quadro novo é o **2x · Compra com estornos selecionada inteira**. Os quadros 3i e 3j acompanham a mudança.

**Verificação.** Passaram 476 testes do servidor e 227 da interface com dados fictícios, além da checagem TypeScript e do build da web. A aparência foi conferida em 1280 × 900 e 375 × 844. Falta a conferência com a fatura real.

**Leitura do código.** Comece por `CompraAgrupada`, em [CartaoDaFatura.tsx](../web/src/features/geral/CartaoDaFatura.tsx). A regra principal é `EstaPelaMetade`, em [SelecionarLancamentos.cs](../api/src/Finny.Application/SelecionarLancamentos.cs). Os testes estão em [SelecaoEmLoteApiTests.cs](../api/tests/Finny.Tests/SelecaoEmLoteApiTests.cs) e [selecao-em-lote.spec.ts](../web/tests/selecao-em-lote.spec.ts).

### S3 · Filtro Ocultos

Pedido do usuário em 23/12/2026. Muda o servidor e a interface, sem migração e sem rota nova (AD-073).

- **Filtro.** **Ocultos** aparece junto das categorias, com a quantidade, enquanto há algum. Ele combina com a busca, a origem e os cartões.
- **Seleção.** Só dentro do filtro as linhas ocultas têm caixa, também no cartão, no banco e em **Selecionar todos**.
- **Mostrar no total.** O botão tem um olho aberto, par do olho riscado de **Ocultar do total**. Devolve os marcados de uma vez, e **Desfazer** volta atrás. Quando o último volta, o filtro some e a lista mostra **Todos**.
- **Canvas.** O quadro novo é o **2y · Filtro Ocultos com seleção**.

**Verificação.** Passaram 477 testes do servidor e 229 da interface com dados fictícios, além da checagem TypeScript e do build da web. A aparência foi conferida em 1280 × 900 e 375 × 844. Falta a conferência com a fatura real.

**Leitura do código.** Comece por `Pertence`, em [RevisaoDaFatura.cs](../api/src/Finny.Application/RevisaoDaFatura.cs), que é a regra principal. Na tela, veja `selecionavel`, em [SelecaoEmLote.tsx](../web/src/features/geral/SelecaoEmLote.tsx). Os testes estão em [SelecaoEmLoteApiTests.cs](../api/tests/Finny.Tests/SelecaoEmLoteApiTests.cs) e [selecao-em-lote.spec.ts](../web/tests/selecao-em-lote.spec.ts).

## Outros cartões e Pix

**Spec 07.5.** S1 e S2 implementadas em 23/12/2026, no servidor e na interface, sem migração. [Plano](../.specs/features/outros-cartoes-e-pix/plan.md)

- **Coluna.** A aba de cada pessoa mostra **Outros cartões e Pix**, com a parte dela em cartões de outras pessoas ou sem responsável, somada ao Pix. A **Geral** não mudou.
- **Lista.** O grupo separa **Em outros cartões**, da fatura em aberto, de **Pix e outros**, do mês atual. Cada linha mostra a parte da pessoa, o valor da compra quando ele é diferente e o cartão.
- **Só consulta.** Para mudar uma compra de outro cartão, a ADM vai à **Geral** ou à aba de quem tem o cartão (AD-077).
- **Busca.** Encontra o nome, a parte e o valor da compra. As contagens e a origem incluem as linhas novas, e o valor da coluna não muda.
- **Oculto do total.** A compra oculta em outro cartão não aparece na aba.
- **Canvas.** Os quadros das abas mostram o grupo novo na cópia local e no canvas online, atualizado em 23/12/2026.

**Verificação.** Passaram 497 testes do servidor e 246 da interface com dados fictícios, além da checagem TypeScript e do pacote da web. A [revisão independente](../.specs/features/outros-cartoes-e-pix/review.md) achou um R$ 0,00 indevido, quando o único Pix da pessoa estava oculto e faltava ler um cartão, e quatro diferenças visuais desta entrega. Tudo isso foi corrigido. Seis diferenças que o app já tinha em relação ao canvas aguardam a decisão do usuário. O contrato gerado pelo servidor é igual a `web/openapi/finny.json`. A jornada foi feita no navegador com a API e o SQLite do Finny e um banco fictício, em 1280 × 900 e 375 × 844. A linha da Mãe na **Geral** e a parte dela na aba mostraram R$ 158,55. Falta a conferência com a fatura real.

**Leitura do código.** Comece por `Linhas` e `Projetar`, em [OutrosCartoes.cs](../api/src/Finny.Application/OutrosCartoes.cs), chamados por `ConsultarFaturas.Projetar`. A regra principal é que a parte nos próprios cartões, somada à parte em outros, seja igual à linha da pessoa na **Geral**. Ela é verificada em `ConferirComGeral`, em [OutrosCartoesTests.cs](../api/tests/Finny.Tests/OutrosCartoesTests.cs). Na tela, veja [OutrosCartoes.tsx](../web/src/features/geral/OutrosCartoes.tsx) e [outros-cartoes.spec.ts](../web/tests/outros-cartoes.spec.ts).

### Ajuste · Duas parcelas na mesma fatura

Pedido do usuário em 23/12/2026, ao comparar a fatura aberta com os apps dos bancos. Muda só o servidor, sem migração.

- **Regra.** Se a previsão do banco põe uma parcela na fatura que já tem a anterior da mesma compra, ela vai para o mês seguinte. As próximas continuam em ordem.
- **Exceções.** Parcelas antecipadas, com a mesma data, e compras estornadas ficam juntas.
- **Fechamento.** Vale a fatura que o banco informar.

**Verificação.** Passaram 502 testes do servidor com dados fictícios. Em uma cópia do banco real, com 3.029 lançamentos, só quatro parcelas mudaram de mês, e Inter e Nubank ficam iguais aos apps dos bancos. Em 23/12/2026, o usuário conferiu no app e aprovou.

**Leitura do código.** A regra é `Repete`, em [MesDaFatura.cs](../api/src/Finny.Application/MesDaFatura.cs). Os testes são os **FC-08**, em [MesDaFaturaTests.cs](../api/tests/Finny.Tests/MesDaFaturaTests.cs).

### Ajuste · Outros cartões e Pix no total da aba

Pedido do usuário em 23/12/2026. Muda o servidor e a interface, sem migração (AD-080).

- **Total.** Na aba de uma pessoa, o cartão preto soma a fatura dos cartões dela com **Outros cartões e Pix**. A parte dela na divisão recebe o mesmo valor.
- **Filtro de cartões.** Com só alguns cartões marcados, o total fica apenas com eles.
- **Sem mudança.** A **Geral**, os bancos da lista e a coluna **Outros cartões e Pix** mostram os mesmos valores.

**Verificação.** Passaram 504 testes do servidor e 246 da interface, com dados fictícios, além da checagem TypeScript e do build da web. O contrato gerado pelo servidor é igual a `web/openapi/finny.json`. Em uma cópia do banco real, sem consultar a Pluggy, o total de cada aba, a divisão dele e a linha da pessoa na **Geral** conferem.

**Leitura do código.** Comece por `Projetar`, em [ResumoPessoal.cs](../api/src/Finny.Application/ResumoPessoal.cs). A regra está nos testes **19**, em [OutrosCartoesTests.cs](../api/tests/Finny.Tests/OutrosCartoesTests.cs).

## Virada da fatura

### S1 · Acompanhar a virada e voltar para pagar

Implementada em 23/12/2026 na branch local `fix/pagamentos-de-fatura`, critérios 1 a 12 do [plano](../.specs/features/faturas-e-meses/plan.md). Não há migração.

- **Mês.** O topo mostra **Dezembro**, com **vence em janeiro**, e as setas trocam de mês. O mês fica no endereço, junto com a aba da pessoa.
- **Banco fechado.** Continua na lista, no total e nas abas, com **Fechada em 30/12** e **Ver janeiro**. Com tudo fechado, o título é **Faturas fechadas**.
- **Virada.** As compras ficam em dezembro até a fatura e as cobranças do banco baterem, em qualquer ordem de chegada.
- **Só consulta fora do mês inicial.** A [S2](#s2--arrumar-cada-mês) liberou a edição e levou **Pix e outros** para cada mês.

**Verificação.** Passaram 531 testes do servidor e 258 da interface, com dados fictícios, além da checagem TypeScript. O contrato gerado pelo servidor é o de `web/openapi/finny.json`. As telas em 1280 × 900 e 375 × 844 foram comparadas com as capturas do plano. O usuário conferiu com a fatura real e aprovou em 24/12/2026.

**Leitura do código.** Comece por `Projetar`, em [FaturaAberta.cs](../api/src/Finny.Application/FaturaAberta.cs), e siga para [MesesDaFatura.cs](../api/src/Finny.Application/MesesDaFatura.cs) e [CartoesDoMes.cs](../api/src/Finny.Application/CartoesDoMes.cs). Na tela, o mês entra em [Geral.tsx](../web/src/features/geral/Geral.tsx). A regra da virada está em [ViradaDaFaturaTests.cs](../api/tests/Finny.Tests/ViradaDaFaturaTests.cs), e a navegação, em [virada-da-fatura.spec.ts](../web/tests/virada-da-fatura.spec.ts).

### S2 · Arrumar cada mês

Implementada em 24/12/2026 na branch local `feat/spec-08-s2-arrumar-cada-mes`, critérios 13 a 20 do [plano](../.specs/features/faturas-e-meses/plan.md). Aprovada pelo usuário em 24/12/2026. Não há migração.

- **Edição em cada mês.** Atribuir, dividir, trocar o tipo, ocultar e mexer em estornos valem na fatura fechada e na seguinte. A tela continua no mês e na aba, com **Desfazer**.
- **Todas as parcelas.** A partir de uma fatura fechada, mudam a parcela escolhida e as que estão em faturas abertas.
- **Pix e outros.** Cada mês mostra os gastos com data nele. Em um recorrente, **Este e os próximos** também muda os meses já criados, e **Desfazer** devolve todos.
- **Atualizar dados do banco.** Se a leitura fecha o mês que está na tela, a tela continua nele.
- **Avisos e celular.** Ao ocultar logo depois de outra edição, os dois avisos ficavam sobrepostos. Com um lançamento oculto, a lista passava da largura do celular. Os dois casos vinham da seleção em lote e foram corrigidos.

**Verificação.** Passaram 554 testes do servidor e 263 da interface, com dados fictícios, além da checagem TypeScript e do build da web. O contrato gerado pelo servidor é o de `web/openapi/finny.json`. A jornada foi feita com o servidor e dados fictícios em 1280 × 900 e 375 × 844: dividir, ocultar, desfazer, cadastrar gastos de dois meses e atualizar em dezembro já fechado.

**Leitura do código.** Comece por [LancamentosEditaveis.cs](../api/src/Finny.Application/LancamentosEditaveis.cs), que diz o que pode ser editado, e siga para [ProximosJaCriados.cs](../api/src/Finny.Infrastructure/ProximosJaCriados.cs), dos recorrentes. Na tela, o mês enviado é `mesDaTela`, em [Geral.tsx](../web/src/features/geral/Geral.tsx). A regra principal está em [ArrumarCadaMesTests.cs](../api/tests/Finny.Tests/ArrumarCadaMesTests.cs), com as parcelas em [ArrumarParcelasFechadasTests.cs](../api/tests/Finny.Tests/ArrumarParcelasFechadasTests.cs) e o Pix em [PixEOutrosPorMesTests.cs](../api/tests/Finny.Tests/PixEOutrosPorMesTests.cs).

### S3 · Saber quanto as próximas faturas aliviam

Implementada em 24/12/2026 na branch local `feat/spec-08-s3-ultimas-parcelas`, critérios 21 a 27 do [plano](../.specs/features/faturas-e-meses/plan.md). Conferida com a fatura real e aprovada pelo usuário em 24/12/2026. Não há migração.

- **Linha.** Na aba da pessoa, **Últimas parcelas** diz quanto alivia cada uma das próximas duas faturas. Ela começa fechada e abre com as compras que terminam em cada mês, da maior para a menor.
- **Valor.** Conta só a parte da pessoa, nos cartões dela e nos de outras pessoas, com o estorno da parcela descontado. A parcela oculta e a toda estornada ficam fora. A calculada pelo Finny conta como a do banco. Nenhum total muda.
- **Cartões marcados.** Com o filtro de cartões, a linha considera só os marcados. A busca e a categoria não mudam a linha.
- **Quando some.** Na **Geral**, sem compra terminando nos dois meses ou com todas as faturas do mês fechadas.

**Verificação.** Passaram 570 testes do servidor e 267 da interface, com dados fictícios, além da checagem TypeScript e do build da web. O contrato gerado pelo servidor é o de `web/openapi/finny.json`. A jornada foi feita com o servidor e dados fictícios em 1280 × 900 e 375 × 844: abrir a linha, com uma parcela calculada em janeiro, comparar com as capturas, atualizar com todos os bancos fechados e ir para janeiro.

**Leitura do código.** Comece por [UltimasParcelas.cs](../api/src/Finny.Application/UltimasParcelas.cs), que escolhe as compras e calcula o valor. Quem decide se a linha aparece é `Projetar`, em [FaturaAberta.cs](../api/src/Finny.Application/FaturaAberta.cs). Na tela, ela está em [UltimasParcelas.tsx](../web/src/features/geral/UltimasParcelas.tsx). A regra principal está em [UltimasParcelasTests.cs](../api/tests/Finny.Tests/UltimasParcelasTests.cs), e a jornada, em [virada-da-fatura.spec.ts](../web/tests/virada-da-fatura.spec.ts).

### S4 · Combinar limites por pessoa

Implementada em 24/12/2026 na branch local `feat/spec-08-s4-limites-por-pessoa`, critérios 28 a 37 do [plano](../.specs/features/faturas-e-meses/plan.md). Conferida com a fatura real e aprovada pelo usuário em 25/12/2026. A migração `202612240022_LimitesDoResponsavel` cria uma tabela vazia e entra no banco real quando o app reiniciar.

- **Definir.** Em **Configurações**, a engrenagem de quem tem cartão vinculado abre um limite para **Parcelados e recorrentes** e outro para **Compras do mês**. Em branco, a categoria fica sem limite. O valor vale para todos os meses.
- **Sem cartão.** Quem não tem cartão vinculado não tem aba nem opção de limite. Ao perder o último cartão, os limites ficam guardados e voltam com o próximo.
- **Acompanhar.** Na aba da pessoa, a barra diz quanto resta, **Quase no limite** a partir de 90% ou **Estourou**. A parte dela em outros cartões também conta, e a [conta do limite](#ajuste--conta-do-limite) mostra quanto é. **Pix e outros** não conta.
- **Estorno.** O estorno desconta do gasto e do limite, conforme o [ajuste de 25/12/2026](#ajuste--estorno-descontado-do-gasto).
- **Filtro de cartões.** Com só parte dos cartões marcada, as barras não aparecem.

**Verificação.** Passaram 594 testes do servidor e 276 da interface, com dados fictícios, além da checagem TypeScript e do build da web. O contrato gerado pelo servidor é o de `web/openapi/finny.json`. A jornada foi feita com o servidor e dados fictícios em 1280 × 900 e 375 × 844: definir, ver quanto resta, chegar perto, estourar e tirar o limite. As telas foram comparadas com os quadros do canvas. Em uma cópia do banco real, a migração passou e os valores das colunas continuaram iguais depois de definir limites.

**Leitura do código.** Comece por [LimitesDoResponsavel.cs](../api/src/Finny.Application/LimitesDoResponsavel.cs), que compara o gasto com o limite, e siga para [ResumoPessoal.cs](../api/src/Finny.Application/ResumoPessoal.cs), que soma o que conta. A gravação está em [LimitesDosResponsaveis.cs](../api/src/Finny.Infrastructure/LimitesDosResponsaveis.cs). Na tela, a barra está em [UsoDoLimite.tsx](../web/src/features/geral/UsoDoLimite.tsx), e a gaveta, em [EditarLimites.tsx](../web/src/features/configuracoes/EditarLimites.tsx). A regra principal está em [LimitesPorPessoaTests.cs](../api/tests/Finny.Tests/LimitesPorPessoaTests.cs), a gravação, em [DefinirLimitesApiTests.cs](../api/tests/Finny.Tests/DefinirLimitesApiTests.cs), e a jornada, em [limites-por-pessoa.spec.ts](../web/tests/limites-por-pessoa.spec.ts).

#### Ajuste · Conta do limite

Implementado em 25/12/2026 na branch local `feat/spec-08-s5-filtro-da-pessoa`, critério 28 do [plano](../.specs/features/faturas-e-meses/plan.md) (AD-095). Não há migração.

- **Balão.** O valor **disponível** ou **acima** abre a conta: **Compras**, **Estornos**, **Em outros cartões** e **Conta no limite**. Só aparece quando há outros cartões ou estornos, e substitui a linha **Inclui R$ X em outros cartões**.

**Leitura do código.** Comece por `UsoDoLimite.Comparar`, em [LimitesDoResponsavel.cs](../api/src/Finny.Application/LimitesDoResponsavel.cs). Na tela, a conta está em [UsoDoLimite.tsx](../web/src/features/geral/UsoDoLimite.tsx), e o balão, em [useBalao.ts](../web/src/shared/ui/useBalao.ts). A jornada está em [limites-por-pessoa.spec.ts](../web/tests/limites-por-pessoa.spec.ts), e o [quadro](../design/finny-canvas/project/Finny-3-Conta-Do-Limite.dc.html), na cópia local do canvas.

#### Ajuste · Recorrente no mês passado e no ano inteiro

Implementado em 02/01/2027, critérios 17 e 18 da [Spec 07.2](../.specs/features/lancamentos-manuais/plan.md) (AD-114 e AD-115). Não há migração.

- **Data.** Um gasto recorrente pode começar no mês passado, que a tela inicial ainda mostra até a fatura ser paga. O Finny grava aquele mês e os seguintes.
- **Meses.** O gasto já aparece em todos os meses até **Dezembro** do ano atual, também nos recorrentes cadastrados antes. Cada mês pode ser editado ou removido, com **Só este** ou **Este e os próximos**. Os do ano seguinte são criados quando o ano começa.
- **Desfazer a divisão.** Em um mês que a recebeu por **Este e os próximos**, volta também os seguintes.

**Verificação.** Passaram 691 testes do servidor e 318 da interface, com dados fictícios, além da checagem TypeScript.

**Leitura do código.** Comece por `Faltam`, em [Recorrencia.cs](../api/src/Finny.Application/Recorrencia.cs), e por `Recusar`, em [PixEOutros.cs](../api/src/Finny.Application/PixEOutros.cs). As regras estão em `MostrarOAnoInteiro` e `ComecarNoMesPassado`, em [PixEOutrosRecorrentesTests.cs](../api/tests/Finny.Tests/PixEOutrosRecorrentesTests.cs).

#### Ajuste · Abrir o ano inteiro

Implementado em 02/01/2027, critério 3 do [plano](../.specs/features/faturas-e-meses/plan.md) (AD-113). Não há migração.

- **Meses.** As setas vão até **Dezembro** do ano atual. Os lançamentos desses meses podem ser editados, ocultados ou removidos como nos outros.
- **Gasto que se repete.** Veja o [ajuste acima](#ajuste--recorrente-no-mês-passado-e-no-ano-inteiro).
- **O que não muda.** O mês inicial e os valores de cada fatura.

**Verificação.** Passaram 688 testes do servidor e 318 da interface, com dados fictícios, além da checagem TypeScript.

**Leitura do código.** Comece por `PodeAbrir`, em [MesesDaFatura.cs](../api/src/Finny.Application/MesesDaFatura.cs). A regra está em `AbrirOAnoAtual`, em [ViradaDaFaturaTests.cs](../api/tests/Finny.Tests/ViradaDaFaturaTests.cs).

#### Ajuste · Valor da coluna com limite

Implementado em 02/01/2027 na branch `fix/valor-da-coluna-com-limite`, critério 28 (AD-112). Não há migração. Aguarda a conferência do usuário com a fatura real.

- **Mesmo valor da barra.** Em **Parcelados e recorrentes** e **Compras do mês**, a coluna com limite mostra a **Conta no limite**, com a parte em outros cartões. O valor e o **disponível** somam o limite.
- **O que não muda.** Sem limite, ou com só alguns cartões marcados, a coluna mostra só os cartões da pessoa. O total da aba e **Outros cartões e Pix** continuam iguais.

**Verificação.** Passaram 688 testes do servidor e 318 da interface, com dados fictícios, além da checagem TypeScript. O quadro do canvas ainda mostra o valor anterior.

**Leitura do código.** Comece por `GastosDaPessoa`, em [ResumoPessoal.tsx](../web/src/features/geral/ResumoPessoal.tsx). A regra está nos testes **28**, em [limites-por-pessoa.spec.ts](../web/tests/limites-por-pessoa.spec.ts).

#### Ajuste · Estorno descontado do gasto

Implementado em 25/12/2026 na mesma branch, critério 48 (AD-096), a pedido do usuário depois de conferir a conta com a fatura real. Não há migração.

- **Em todo lugar.** O estorno desconta do gasto na tabela **Totais**, nas colunas da pessoa e no limite. O parcelado desconta de **Parcelados e recorrentes**, e o à vista, de **Compras do mês**.
- **Totais.** A coluna **Estornos e encargos** virou **Encargos**. As colunas somadas dão o total das faturas em cada linha.
- **O que não muda.** O total da fatura, a parte de cada pessoa e os subtotais dos cartões já descontavam os estornos. O filtro **Estornos e encargos** da lista continua.

**Verificação.** Passaram 614 testes do servidor e 286 da interface, com dados fictícios, além da checagem TypeScript. O esquema gerado pelo servidor é o de `web/openapi/finny.json`. Em uma cópia do banco real, sem consultar a Pluggy, **Parcelados e recorrentes** deu o valor que o usuário calculou, e as colunas fecharam com o total da fatura e o de cada pessoa em janeiro e fevereiro.

**Leitura do código.** A regra é `CategoriaDaFatura.DoGasto`, em [RevisaoDaFatura.cs](../api/src/Finny.Application/RevisaoDaFatura.cs), usada por **Totais**, em [FaturaAberta.cs](../api/src/Finny.Application/FaturaAberta.cs), e pela aba da pessoa, em [ResumoPessoal.cs](../api/src/Finny.Application/ResumoPessoal.cs). Os casos estão em [LimitesPorPessoaTests.cs](../api/tests/Finny.Tests/LimitesPorPessoaTests.cs).

### S5 · Ver só o que é da pessoa

Implementada em 25/12/2026 na branch local `feat/spec-08-s5-filtro-da-pessoa`, critérios 38 a 44 do [plano](../.specs/features/faturas-e-meses/plan.md), depois do aceite do quadro (AD-094). Aguarda a conferência do usuário com a fatura real.

- **Filtro da aba.** A lista oferece **Tudo** e **Somente meus lançamentos**. Nas abas das outras pessoas, o nome é **Somente de Gabi**. A **Geral** não mudou.
- **Valor da parte.** Com o filtro ativo, a coluna **Valor** e os subtotais mostram só a parte da pessoa. A compra dividida mostra também **Compra de R$ 120,00**, e a busca encontra os dois valores.
- **Edição.** Editar e selecionar alcançam a compra inteira. Quando a compra passa para outra pessoa, a linha sai, e o aviso oferece **Desfazer**.

**Verificação.** Passaram 612 testes do servidor e 283 da interface, com dados fictícios, além da checagem TypeScript e do pacote da web. O esquema gerado pelo servidor é o de `web/openapi/finny.json`. Em uma cópia do banco real, sem consultar a Pluggy, a soma do filtro em cada aba foi igual à linha da pessoa na **Geral**, nas faturas de janeiro e fevereiro. As telas em 1280 × 900 e 375 × 844 foram comparadas com o quadro.

**Leitura do código.** Comece por `Correspondentes` e `ParteNaAba`, em [RevisaoDaFatura.cs](../api/src/Finny.Application/RevisaoDaFatura.cs), e por `origensDe`, em [gastos.ts](../web/src/features/geral/gastos.ts). A regra principal está em [FiltroDaPessoaTests.cs](../api/tests/Finny.Tests/FiltroDaPessoaTests.cs), e a jornada, em [filtro-da-pessoa.spec.ts](../web/tests/filtro-da-pessoa.spec.ts).

### Revisão da Spec 08

A [revisão independente](../.specs/features/faturas-e-meses/review.md) de 25/12/2026 cobriu da S2 à S6 e os dois ajustes. Ela encontrou dois comportamentos errados, corrigidos no mesmo dia:

- O estorno sugerido que a ADM confirmava em um cartão de outra pessoa descontava do gasto de **Você**. Agora fica com o dono do cartão.
- **Somente meus lançamentos** mostrava uma compra de outra pessoa quando havia um estorno sugerido nela. A compra não aparece mais.

O valor inteiro sob o filtrado também passou de 10 px para 12 px, como no quadro. As outras diferenças de tela que a revisão listou são anteriores à Spec 08 S2 e ficaram como estão.

**Verificação.** Passaram 617 testes do servidor e 286 da interface, com dados fictícios, além da checagem TypeScript e do pacote da web.

### S6 · Receber cada lançamento com o dono do cartão

Implementada em 25/12/2026 na branch local `feat/spec-08-s5-filtro-da-pessoa`, critérios 45 a 47 do [plano](../.specs/features/faturas-e-meses/plan.md). Aguarda a conferência do usuário com uma compra nova. Só o servidor mudou, e não há migração.

- **Lançamento novo.** Compra, encargo e estorno chegam com o responsável do cartão. Em cartão sem responsável, continuam começando com **Você**.
- **O que já existe.** Nada do que já chegou muda. Trocar o dono do cartão vale para os próximos lançamentos.
- **Parcelas.** A parcela que o Finny completa segue a anterior. Sem atribuição nela, fica com o dono do cartão.

**Verificação.** Passaram 599 testes do servidor, com dados fictícios. A interface e o contrato não mudaram, e a suíte da interface não foi repetida.

**Leitura do código.** Comece por [ResponsavelNaChegada.cs](../api/src/Finny.Infrastructure/ResponsavelNaChegada.cs), chamado por `GravarCobrancasAsync`, em [LeiturasFatura.cs](../api/src/Finny.Infrastructure/LeiturasFatura.cs), e pelas parcelas, em [CalculadasPersistidas.cs](../api/src/Finny.Infrastructure/CalculadasPersistidas.cs). A regra principal está em [ResponsavelNaChegadaTests.cs](../api/tests/Finny.Tests/ResponsavelNaChegadaTests.cs).

## Cada pessoa no Finny dela

Entrega da [Spec 09](../.specs/features/compartilhar-leitura/plan.md), com o plano aprovado pelo usuário em 26/12/2026.

### S1 · Liberar e entrar

Implementada em 26/12/2026 na branch `feat/spec-09-compartilhar-leitura`, critérios 1 a 8. O usuário testou com uma segunda conta Google e aprovou em 28/12/2026, quando pediu a [lista de quem já entrou](#complemento-da-s1--escolher-quem-já-entrou).

- **Liberar.** Em **Configurações**, cada coluna tem **Quem acessa estes cartões**. A ADM digita o e-mail e confirma. A pessoa aparece com **Ainda não entrou** até a primeira entrada. O **X** tira o acesso.
- **Entrar.** A primeira conta Google que chega com o e-mail verificado fica dona do acesso. Outra conta com o mesmo e-mail não entra no lugar dela.
- **Sem acesso.** A pessoa vê **Nenhum cartão liberado para você**, com **Verificar de novo** e **Usar outra conta**.
- **Sem valores por enquanto.** Quem foi liberado vê **Seu acesso está liberado**. A fatura dela chegou na [S2](#s2--ver-só-o-que-é-dela). Até lá, toda rota privada responde `403` a quem não é a ADM.

**Como testar.** Antes, copie `dados/finny.db`, porque a primeira execução cria a tabela `acessos_do_responsavel`. Os lançamentos não mudam.

1. Com o app do Google em teste, inclua a segunda conta em **Público-alvo**, **Usuários de teste**.
2. Reinicie com `npm.cmd --prefix web start`.
3. Em uma janela anônima, entre com a segunda conta. Deve aparecer **Nenhum cartão liberado para você**.
4. Na sua janela, libere o e-mail em **Configurações**, na coluna da pessoa.
5. Na janela anônima, use **Verificar de novo**. Deve aparecer **Seu acesso está liberado**.
6. Recarregue **Configurações**. **Ainda não entrou** some.
7. Tire o acesso e use **Verificar de novo** na janela anônima. O primeiro aviso volta.

**Diferenças do quadro.** Quem já entrou aparece pelo e-mail, e não pelo nome, decisão registrada na AD-109. **Novo responsável** continua fora (AD-017).

**Verificação.** Passaram 631 testes do servidor e 294 da interface, com dados fictícios, além da checagem TypeScript e do pacote da web. O contrato gerado pelo servidor é o de `web/openapi/finny.json`. A jornada foi feita no navegador com o servidor, o SQLite e um banco e um Google fictícios, em 1280 × 900 e 375 × 844: entrar sem acesso, liberar, verificar, entrar com outra conta do mesmo e-mail e tirar o acesso.

**Leitura do código.** Comece por [QuemAcessa.tsx](../web/src/features/configuracoes/QuemAcessa.tsx) e [useAcessos.ts](../web/src/features/configuracoes/useAcessos.ts), para liberar, e por [ContaSemFatura.tsx](../web/src/features/login/ContaSemFatura.tsx), para a tela da pessoa. A regra principal, que decide de quem é cada acesso, está em `AlcancadosAsync`, de [AcessosDoResponsavel.cs](../api/src/Finny.Infrastructure/AcessosDoResponsavel.cs). A sessão a consulta em [AlcanceDaSessao.cs](../api/src/Finny.Api/Auth/AlcanceDaSessao.cs), e o bloqueio das rotas está em [AutenticacaoDoFinny.cs](../api/src/Finny.Api/Auth/AutenticacaoDoFinny.cs). Verifique em [AcessosApiTests.cs](../api/tests/Finny.Tests/AcessosApiTests.cs) e [acessos.spec.ts](../web/tests/acessos.spec.ts).

#### Complemento da S1 · Escolher quem já entrou

Pedido e aprovado pelo usuário em 28/12/2026, critérios 26 a 29. A ADM não precisa mais digitar o e-mail de quem já entrou.

- **Escolher.** O campo **Quem acessa estes cartões** abre com os e-mails de quem já entrou e ainda não acessa aquela coluna. Digitar filtra a lista. O e-mail completo continua valendo para liberar antes da primeira entrada.
- **Só aquela conta.** A escolha libera a conta Google que entrou, e não outra com o mesmo e-mail.
- **Tirar da lista.** O **X** apaga quem não tem nenhum acesso. Se a pessoa entrar de novo, ela volta para a lista.
- **Não dá acesso.** Estar na lista não mostra nada à pessoa. Só a ADM vê a lista.

**Como testar.** A primeira execução cria a tabela `contas_que_entraram`. Copie `dados/finny.db` antes. Quem entrou antes desta versão precisa sair e entrar mais uma vez para aparecer. Tire o acesso da pessoa em **Configurações**, clique no campo da coluna dela e escolha o e-mail.

**Verificação.** Passaram 634 testes do servidor e 300 da interface, com dados fictícios, além da checagem TypeScript e do pacote da web. A jornada foi feita no navegador com o servidor, o SQLite e um banco e um Google fictícios, em 1280 × 900 e 375 × 844. A lista ainda não foi conferida com o Google real.

**Leitura do código.** A tela está em [QuemAcessa.tsx](../web/src/features/configuracoes/QuemAcessa.tsx). A regra principal são `EmailDeOutra` e `Alcanca`, em [AcessosDoResponsavel.cs](../api/src/Finny.Infrastructure/AcessosDoResponsavel.cs), com os casos 26 a 29 de [AcessosApiTests.cs](../api/tests/Finny.Tests/AcessosApiTests.cs).

### S2 · Ver só o que é dela

Implementada em 28/12/2026 na branch local `feat/spec-09-s2-ver-so-o-que-e-dela`, critérios 9 a 17. O usuário validou e aprovou no mesmo dia.

- **A aba dela.** A pessoa liberada entra direto na própria aba, sem **Geral** nem outras abas. No menu, **Fatura** fica no lugar de **Geral**. Um e-mail com duas pessoas liberadas vê as duas abas.
- **O que aparece.** A fatura inteira dos cartões dela, também com as compras de outras pessoas, os limites dela, e, em **Outros cartões e Pix**, só a parte dela.
- **O que não sai do servidor.** Cartões, totais, limites, Pix e falhas de leitura de outras pessoas. Pedir a aba ou o cartão de outra pessoa pelo endereço responde `404`.
- **Os nomes.** A ADM aparece como **Lucas** e a pessoa pelo nome, sem **(você)**, a pedido do usuário (AD-110).
- **Mês sem cartão.** A tela mostra **Nenhum cartão seu em novembro**, com as setas.
- **Só leitura.** Até a S3, os controles que gravam não aparecem, e o servidor responde `403` a toda escrita dela, menos **Sair**.
- **Acesso retirado.** Na próxima consulta, os valores saem da tela.

**Como testar.** Não há migração nova.

1. Reinicie com `npm.cmd --prefix web start`.
2. Em **Configurações**, confirme que o e-mail da segunda conta está na coluna da pessoa.
3. Em uma janela anônima, entre com a segunda conta. Ela deve abrir na aba da pessoa.
4. Compare o total e as linhas com a aba da mesma pessoa na sua conta. Só os nomes mudam.
5. Troque de mês pelas setas nas duas janelas e compare de novo.
6. Tire o acesso em **Configurações** e troque de mês na janela anônima. Deve aparecer **Nenhum cartão liberado para você**.

**Diferenças do quadro.** O canvas ainda mostra **Gabi (você)** e **Conta de Gabi** no topo, que saíram a pedido do usuário. **Novo**, as caixas de seleção, os menus de tipo e responsável, a atualização dos dados do banco e **Configurações** entram na S3. **Copiar resumo** ainda não existe no Finny.

**Verificação.** Passaram 645 testes do servidor e 308 da interface, com dados fictícios, além da checagem TypeScript e do pacote da web. O contrato gerado pelo servidor é o de `web/openapi/finny.json`. A conta da pessoa foi aberta no Chrome com o servidor, o SQLite e um banco e um Google fictícios, em 1280 × 900 e 375 × 812, com os valores do quadro e o mês sem cartão.

**Leitura do código.** Comece por `Consultar`, em [FaturaController.cs](../api/src/Finny.Api/FaturaController.cs), que recebe o alcance da sessão. A regra principal, o que sai da resposta, está em [FaturaDaConvidada.cs](../api/src/Finny.Application/FaturaDaConvidada.cs). Verifique em [FaturaDaConvidadaTests.cs](../api/tests/Finny.Tests/FaturaDaConvidadaTests.cs), que procura os dados de outras pessoas na resposta inteira, e em [AcessosApiTests.cs](../api/tests/Finny.Tests/AcessosApiTests.cs), que percorre todas as rotas com a sessão da pessoa. A tela é a mesma [Geral.tsx](../web/src/features/geral/Geral.tsx), com `convidada`, e os testes estão em [ver-so-o-que-e-dela.spec.ts](../web/tests/ver-so-o-que-e-dela.spec.ts).

### S3 · Ajustar o que é dela

Implementada em 28/12/2026 na branch local `feat/spec-09-s3-ajustar-o-que-e-dela`, critérios 18 a 24. O usuário aprovou no mesmo dia.

- **Editar.** Nos cartões dela e nos gastos dela em **Pix e outros**, a pessoa usa as funções de hoje: responsável, divisão, parcelas, tipo, ocultar, seleção em lote, estorno, compra sem vencimento, **Novo** e **Desfazer**. **Em outros cartões** continua só para consulta.
- **O que não é dela.** O servidor responde `404` e não grava nada. Um lote com um único item de fora é recusado inteiro.
- **Passar para outra pessoa.** Os menus mostram só os nomes. Uma compra do cartão dela continua na aba. Um Pix sai da aba, e o **Desfazer** do aviso o traz de volta por 10 minutos, desde que ninguém o tenha mudado depois.
- **Próximos meses.** Se a edição mexeria em meses de um Pix em que ela não tem parte, aparece **Os próximos meses são de outra pessoa** e nada muda. **Só este** continua valendo.
- **Configurações.** Ela vê os próprios cartões e define os próprios limites pela engrenagem. Mover cartões e liberar acessos continuam só com a ADM.
- **Novo.** Na conta dela, o responsável já vem com o nome dela.

**Como testar.** Não há migração nova.

1. Reinicie com `npm.cmd --prefix web start`.
2. Em uma janela anônima, entre com a segunda conta. Os menus, as caixas de seleção, **Novo** e **Configurações** devem aparecer.
3. Passe uma compra do cartão dela para **Lucas**. A linha continua na aba. Recarregue a sua janela e confira a mudança. Use **Desfazer**.
4. Em **Novo**, cadastre um Pix para ela e passe-o para **Lucas**. A linha some da aba dela e aparece na sua. Use **Desfazer** e confira que voltou.
5. Repita o passo 4, mas mude o gasto na sua janela antes de usar **Desfazer**. Deve aparecer **Não deu para desfazer**, e a sua mudança fica.
6. Em **Configurações**, na janela anônima, defina um limite pela engrenagem e confira o mesmo valor na sua janela.

**Diferenças do quadro.** As da S2 continuam: sem **(você)**, sem **Conta de Gabi** e sem **Copiar resumo**.

**Limite conhecido.** Um Pix cuja repetição já foi encerrada por outra pessoa também responde **Os próximos meses são de outra pessoa** quando ela troca o tipo.

**Verificação.** Passaram 657 testes do servidor e 318 da interface, com dados fictícios, além da checagem TypeScript e do pacote da web. A conta da pessoa foi percorrida no Chrome com o servidor, o SQLite e um banco e um Google fictícios, em 1280 × 900 e 375 × 812: passar uma compra e um Pix para Lucas, desfazer os dois, receber a recusa dos próximos meses e salvar um limite.

**Leitura do código.** Comece por [EdicaoDaFatura.cs](../api/src/Finny.Api/EdicaoDaFatura.cs), que lê quem edita e devolve a aba dela. A regra principal, o que ela pode mudar, é `AlcanceDaEdicao`, em [QuemEdita.cs](../api/src/Finny.Application/QuemEdita.cs). [EdicaoComAlcance.cs](../api/src/Finny.Infrastructure/EdicaoComAlcance.cs) a aplica antes de gravar, e [ComprovantesDoDesfazer.cs](../api/src/Finny.Api/ComprovantesDoDesfazer.cs) assina o **Desfazer**. Verifique em [EdicaoDaConvidadaTests.cs](../api/tests/Finny.Tests/EdicaoDaConvidadaTests.cs). Na tela, o aviso do que saiu da aba está em `confirmarSaida`, de [useAtribuicoes.ts](../web/src/features/geral/useAtribuicoes.ts), e as Configurações dela, em [ConfiguracoesDaConvidada.tsx](../web/src/features/configuracoes/ConfiguracoesDaConvidada.tsx), com os testes em [ajustar-o-que-e-dela.spec.ts](../web/tests/ajustar-o-que-e-dela.spec.ts).

### S4a · Trocar o banco

Critérios 30 a 34 da [S4](../.specs/features/compartilhar-leitura/plan.md#s4-publicar-na-vercel-com-o-banco-no-neon), implementados em 28/12/2026 na branch local `feat/spec-09-s4-publicar`, só com dados fictícios. O banco real não foi aberto nem copiado, e nada foi publicado.

- **Banco.** O Finny passou do SQLite para o Postgres. Ele guarda também as sessões, os logins em andamento e as chaves da sessão, cifradas por um segredo que fica fora do banco. As telas e a API não mudaram.
- **Dois servidores.** As gravações e as atualizações da Pluggy entram em fila no próprio banco. O login, a sessão e o **Desfazer** continuam valendo quando outro servidor assume.
- **Cópia.** Um comando leva os dados do arquivo antigo, aberto só para leitura. Ele compara cada linha e os totais de cada mês por pessoa e por cartão. Qualquer diferença desfaz a cópia inteira.

**Antes de usar.** Esta versão não abre `dados/finny.db`. Sem `FINNY_BANCO` e `FINNY_SEGREDO_DAS_CHAVES` no `.env`, o servidor para e diz qual falta. Até a S4b, use a `main` para ver a fatura real e não integre esta branch, porque os dados reais ainda não foram levados.

**Como copiar, quando chegar a hora.** Com o Finny fechado e `FINNY_BANCO`, no `.env.producao`, apontando para um banco vazio:

```powershell
dotnet run --project api/src/Finny.Copia -- trazer dados/finny.db
```

As sessões são copiadas, mas as chaves antigas não, porque só este computador as abre. Cada pessoa entra de novo uma vez.

**Verificação.** Passaram 670 testes do servidor, em um Postgres 18 local, e 318 da interface, além da checagem TypeScript. O contrato da API é igual. O comando de cópia e dois servidores reais também foram abertos sobre o mesmo banco fictício. O Neon não foi testado. Saíram seis testes que voltavam o SQLite a uma migração antiga e um caso de centavo fracionado, que o tipo inteiro do Postgres já recusa. A cópia é provada a partir de um `finny.db` fictício, criado pela última versão com SQLite.

**Leitura do código.** Comece por `ComecarGravacaoAsync`, em [BancoFinny.cs](../api/src/Finny.Infrastructure/BancoFinny.cs), a regra que põe as gravações em fila. A vez de atualizar está em [FilaDeAtualizacoes.cs](../api/src/Finny.Infrastructure/FilaDeAtualizacoes.cs), as chaves cifradas em [ChavesNoBanco.cs](../api/src/Finny.Api/Auth/ChavesNoBanco.cs) e a cópia em [CopiaDosDados.cs](../api/src/Finny.Copia/CopiaDosDados.cs). Verifique em [AtribuirCompraDoisServidoresTests.cs](../api/tests/Finny.Tests/AtribuirCompraDoisServidoresTests.cs), [LoginDoisServidoresTests.cs](../api/tests/Finny.Tests/LoginDoisServidoresTests.cs) e [CopiaDosDadosTests.cs](../api/tests/Finny.Tests/CopiaDosDadosTests.cs).

### S4b · Publicar

Critérios 25 e 35 a 39 da [S4](../.specs/features/compartilhar-leitura/plan.md#s4-publicar-na-vercel-com-o-banco-no-neon), liberados pelo usuário em 28/12/2026, “pode fazer mas quero todos os meus dados atuais la”. O código está pronto na branch local `feat/spec-09-s4-publicar`. **Ainda não foi publicado.** Os dados reais foram levados para o Neon em 31/12/2026. O projeto `finny` foi criado na Vercel no mesmo dia, com as nove variáveis só em produção e o endereço `https://finny-teal.vercel.app`. O projeto está ligado ao GitHub, e o usuário incluiu o redirecionamento no Google. Faltam o merge, que publica, e a conferência no endereço.

- **Endereço.** Com `FINNY_ENDERECO`, o servidor só atende nesse endereço, em HTTPS. Sem essa variável, ele só atende neste computador.
- **Banco.** A conexão com o Neon é sempre cifrada e confere o certificado. Depois de uma pausa, o Finny troca as conexões que o banco fechou ao dormir.
- **Logs.** Publicado, o servidor registra só avisos e erros, sem e-mails, valores nem credenciais.
- **Prévias.** Só a `main` publica. As outras branches não geram endereço.
- **Cópia de segurança.** Um comando guarda o banco inteiro em `dados/copias/`, fora do Neon, e outro o devolve a um banco vazio e confere cada linha.

**Ordem da publicação.** Os dados entram antes do primeiro acesso, para não haver duas faturas diferentes.

1. **Neon.** Crie um projeto em **AWS South America (São Paulo)**. Em **Connect**, desligue **Connection pooling** e copie a conexão.
2. **Este computador.** Copie o [.env.example](../.env.example) para `.env.producao`, na raiz do Finny, e preencha com os valores publicados. O Git ignora esse arquivo.
3. **Segredo.** Gere um texto aleatório e guarde-o para o passo 4:

```powershell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
```

4. **Vercel.** Importe o repositório `finny` e confira o endereço que o projeto recebeu. Em **Environment Variables**, cadastre as variáveis abaixo só para **Production**. A primeira publicação, antes do merge, pode falhar.

| Variável | Valor |
| --- | --- |
| `FINNY_ENDERECO` | O endereço do projeto, como `https://exemplo.vercel.app`, sem barra no fim |
| `FINNY_BANCO` | A conexão do passo 1 |
| `FINNY_SEGREDO_DAS_CHAVES` | O texto do passo 3 |
| `PLUGGY_CLIENT_ID`, `PLUGGY_CLIENT_SECRET`, `PLUGGY_ITEM_IDS` | Os mesmos do `.env` |
| `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET`, `GOOGLE_ADM_SUB` | Os mesmos do `.env` |

5. **Google.** No cliente OAuth, acrescente o redirecionamento do endereço publicado com `/signin-oidc` no fim. Mantenha o app em **Testing** e inclua em **Test users** só as contas que podem entrar.
6. **Dados.** Feche o Finny deste computador e, na raiz, leve os dados e guarde a primeira cópia:

```powershell
dotnet run --project api/src/Finny.Copia -- trazer dados/finny.db
```

```powershell
dotnet run --project api/src/Finny.Copia -- guardar
```

7. **Merge.** O merge na `main` publica. A partir daí, use só o endereço publicado. O `dados/finny.db` fica como cópia.

**Voltar uma cópia.** Crie um banco vazio no Neon, aponte o `.env.producao` para ele e rode o comando com o nome do arquivo. Depois, troque `FINNY_BANCO` na Vercel.

```powershell
dotnet run --project api/src/Finny.Copia -- voltar dados/copias/ARQUIVO.zip
```

**Verificação.** Passaram 683 testes do servidor e 318 da interface. A versão publicada foi montada nas mesmas pastas da imagem e aberta neste computador com um banco fictício. Ela abriu em cerca de 2 segundos, recusou outro endereço e não registrou valores. A cópia foi ensaiada com o `dados/finny.db` real em um Postgres temporário deste computador, já apagado. Entraram 3.148 lançamentos, com os totais de 35 meses iguais, e o arquivo não mudou. O backup e a volta também passaram com esse volume. O ensaio achou uma diferença de arredondamento no horário da última leitura, corrigida e coberta por teste. **Não foram testados** a montagem da imagem, porque não há Docker aqui, e a Vercel.

**Dados no Neon.** Em 31/12/2026, com a autorização do usuário e o Finny fechado, os 3.148 lançamentos foram para o projeto `finny`, em São Paulo, com Postgres 18. Todas as linhas e os totais de 35 meses ficaram iguais, e o `dados/finny.db` não mudou. O primeiro backup está em `dados/copias/`, e a volta dele em um banco temporário deste computador bateu com o Neon. O teste achou um defeito na volta entre servidores com fusos diferentes, corrigido e coberto por teste. Em uma ramificação de teste do Neon, já apagada, o servidor funcionou com dados fictícios. Depois de o banco dormir, o primeiro pedido respondeu em 0,9 segundo. O que for mudado no Finny local depois da cópia não está no Neon. Se isso acontecer antes da publicação, a cópia precisa ser refeita.

**Limites conhecidos.** O contêiner na Vercel ainda é beta. O arquivo de backup não é cifrado.

**Leitura do código.** Comece por [EnderecoPublicado.cs](../api/src/Finny.Api/EnderecoPublicado.cs), a regra de onde o Finny atende. A conexão está em [ConexaoDoBanco.cs](../api/src/Finny.Infrastructure/ConexaoDoBanco.cs), o backup em [CopiaDeSeguranca.cs](../api/src/Finny.Copia/CopiaDeSeguranca.cs) e a imagem em [Dockerfile.vercel](../Dockerfile.vercel). Verifique em [PublicarTests.cs](../api/tests/Finny.Tests/PublicarTests.cs) e [CopiaDosDadosTests.cs](../api/tests/Finny.Tests/CopiaDosDadosTests.cs).
