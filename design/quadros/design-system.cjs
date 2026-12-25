/* Folha de estilo do Finny: Main e os quadros DS.
   Cada seção é um componente, com o nome sugerido para o React, as props e os estados.
   As amostras saem das mesmas funções que desenham as telas, então a folha e os quadros não se separam.
   Ordem de leitura: fundamentos, componentes base, componentes da Geral, janelas e Configurações, login, quadros. */
const Finny = require('../finny-canvas/project/finny.js');
const D = require('./dados.cjs');
const P = Finny.partes;
const { ic, b, giro, marca, alerta, avatar, escolha, erro, osso } = P;

/* ---------- Montagem ---------- */
let contador = 0;
/* A mesma peça aparece várias vezes na página: cada amostra ganha ids próprios. */
function semRepetirIds(html) {
  const n = ++contador;
  return html
    .replace(/ (id|for|name|aria-describedby|aria-controls|aria-labelledby)="([^"]+)"/g, (_, atributo, id) => ` ${atributo}="ds${n}-${id}"`)
    .replace(/ role="(status|alert)"| tabindex="-1"| aria-modal="true"/g, '');
}
const amostra = (html, legenda) => `<div class="ds-ex">${semRepetirIds(html)}${legenda ? `<span class="ds-cap">${legenda}</span>` : ''}</div>`;
const lado = (...xs) => `<div class="ds-linha">${xs.join('')}</div>`;
const grade = (colunas, ...xs) => `<div class="ds-grade" style="--n: ${colunas}">${xs.join('')}</div>`;

const secoes = [];
function secao(grupo, nome, texto, props, conteudo) {
  const id = nome.toLowerCase().normalize('NFD').replace(/[^a-z0-9]+/g, '');
  secoes.push({ grupo, nome, id, html: `<section class="card ds-sec" id="ds-${id}">
<div class="ds-topo"><div><h3 class="dsp">${nome}</h3><p>${texto}</p></div>${props ? `<code>${props}</code>` : ''}</div>
${conteudo}
</section>` });
}
/* Recorta o primeiro elemento que começa em `inicio`, com o fechamento certo. */
function recortar(html, inicio) {
  const i = html.indexOf(inicio), tag = inicio.match(/^<(\w+)/)[1], marcas = new RegExp(`<(/?)${tag}\\b[^>]*>`, 'g');
  marcas.lastIndex = i;
  for (let nivel = 0, m; (m = marcas.exec(html));) {
    nivel += m[1] ? -1 : 1;
    if (!nivel) return html.slice(i, marcas.lastIndex);
  }
  throw new Error('Peça não encontrada: ' + inicio);
}

/* ---------- Estados que alimentam as amostras ---------- */
const estado = extra => Finny.completar(D.dezembro(extra));
const config = extra => Finny.completar(D.configuracoes(extra));
const geral = estado(), ajustes = config();
const lancamento = (s, id) => s.lancs.find(l => l.id === id);
const cartao = (s, id) => s.cards.find(c => c.id === id);
const painel = (s, nome, aberto = true) => P.painelDoBanco({ ...s, paineis: { ...s.paineis, [nome]: aberto } }, P.bancosDaVisao(s).find(b => b.nome === nome));
const botao = (classe, texto, extra = '') => `<button class="btn ${classe}" type="button"${extra}>${texto}</button>`;
const DESABILITADO = ' disabled=""', CARREGANDO = ' aria-busy="true" disabled=""';

/* ---------- Fundamentos ---------- */
const F = 'Fundamentos';
const CORES = [
  ['Textos', [['forte', '#2B2B31', 'Valores, totais e títulos'], ['texto', '#4A4A53', 'Nome da compra e campos'], ['cinza', '#66666F', 'Dono, vencimento e detalhe'], ['coluna', '#55555E', 'Título de coluna']]],
  ['Estrutura', [['preto', '#0E0E10', 'Cartão da fatura e item ativo'], ['grafite', '#1C1C1F', 'Botão escuro e toast'], ['cinza-escuro', '#2A2A2E', 'Balão sobre o preto'], ['nevoa', '#F2F2F7', 'Fundo da página'], ['superficie', '#FFFFFF', 'Cartões e campos']]],
  ['Linhas e fundos', [['borda-ativa', '#C4C4CA', 'Borda com ponteiro'], ['linha-forte', '#DCDCE1', 'Borda de campo e de cartão'], ['linha', '#E3E3EA', 'Borda de painel e menu'], ['divisoria', '#EDEDF1', 'Entre linhas'], ['suave', '#F4F4F8', 'Título de coluna e total'], ['neutro', '#EDEDF2', 'Etiqueta e segmento']]],
  ['Ação e situação', [['ouro', '#B39049', 'Ação principal e ativo'], ['ouro-fundo', '#FBF6EA', 'Selecionado e vaga'], ['ouro-texto', '#6A4F1C', 'Texto sobre ouro claro'], ['sucesso', '#216343', 'Valor negativo e confirmação'], ['dentro', '#2F7D4F', 'Dentro do limite'], ['atencao', '#D08A1E', 'Pendente ou perto'], ['erro', '#C4352B', 'Inválido ou acima']]]
];
secao(F, 'Cores', 'O texto é cinza, e o forte fica para valores e títulos. Preto só no cartão da fatura e no item ativo. Ouro só em ação principal e estado ativo.', 'tokens: --cor-*', CORES.map(([grupo, cores]) => `<div class="ds-cores"><h4>${grupo}</h4><div class="ds-grade" style="--n: 7">${cores.map(([nome, hex, uso]) => `<div class="ds-cor"><i style="background: ${hex}"></i><strong>${nome}</strong><span class="ds-cap tn">${hex}<br>${uso}</span></div>`).join('')}</div></div>`).join(''));

const BANCOS = [['nubank', 'Nubank', '#7A12C4', '#F9F5FE', '#7A45AE', '#C39BE8 a #9159C6'], ['santander', 'Santander', '#C30F23', '#FEF6F6', '#B03A48', '#EE9FA6 a #D25C69'], ['itau', 'Itaú', '#12307A', '#F4F7FD', '#3D5A9C', '#86A5DE a #4A6BB3'], ['inter', 'Inter', '#FF7A00', '#FFF8F1', '#A3571B', '#FFC793 a #F99A4C'], ['outro', 'Outro banco', '#3A3A40', '#F7F7FA', '#5C5C65', '#A5A5AF a #71717B']];
secao(F, 'Bancos', 'A cor cheia fica só no cartão de Configurações e na entrada. Na lista, a mesma cor aparece suave: fundo quase branco, nome em tom médio e a amostra em degradê. A cor nunca aparece sem o nome.', 'classes: b-itau, b-nubank, b-santander, b-inter, b-outro', `<div class="ds-grade" style="--n: 5">${BANCOS.map(([id, nome, cor, fundo, texto, amostra]) => `<div class="ds-ex b-${id}"><div class="ds-banco">${nome}</div><div class="ds-banco-claro"><span class="mini-b"></span><span class="dsp banco-nome">${nome}</span></div><span class="ds-cap tn">Cor ${cor}<br>Fundo ${fundo}<br>Nome ${texto}<br>Amostra ${amostra}</span></div>`).join('')}</div>`);

const TIPOS = [[{ t: 'mes' }, 'Troca pelo menu', '#1D5284', '#E6F0FB'], [{ t: 'rec' }, 'Troca pelo menu', '#553C9A', '#EFEAFB'], [{ t: 'parc', p: '4/10' }, 'Só etiqueta', '#8A2C56', '#FBEAF1'], [{ t: 'est' }, 'Só etiqueta', '#216343', '#E3F3EA'], [{ t: 'enc' }, 'Só etiqueta', '#4A4A53', '#EDEDF2']];
secao(F, 'Tipo da compra', 'Cada tipo tem uma cor, igual no botão com menu e na etiqueta.', 'classes: tipo-mes, tipo-rec, tipo-parc, tipo-est, tipo-enc', `<div class="ds-grade" style="--n: 5">${TIPOS.map(([l, uso, cor, fundo]) => `<div class="ds-ex"><span>${P.etiquetaTipo(l)}</span><span class="ds-cap tn">${uso}<br>Texto ${cor}<br>Fundo ${fundo}</span></div>`).join('')}</div>`);

const seis = Finny.completar(D.comMaisPessoas());
const GENTE = [['#6A4F1C', '#F4ECD9'], ['#0F5E6B', '#DDF1F4'], ['#8F3A10', '#FCE7DB'], ['#35459B', '#E5E9FA'], ['#3B611C', '#E7F1DC'], ['#8A2A72', '#F8E3F2']];
secao(F, 'Cores das pessoas', 'A cor segue a ordem dos responsáveis e acompanha sempre o nome. Quando duas pessoas têm a mesma inicial, aparecem duas letras. A partir da sétima, as cores se repetem.', 'classes: p-1 a p-6', `<div class="ds-grade" style="--n: 6">${seis.pessoas.map((p, i) => `<div class="ds-ex">${P.comPessoa(seis, p.id)}<span class="ds-cap tn">Texto ${GENTE[i][0]}<br>Fundo ${GENTE[i][1]}</span></div>`).join('')}</div>`);

const CABECALHOS = [
  ['Seção', 'Inter Tight 20/24 · 600 · forte', 'Totais, Últimas parcelas, responsáveis, janelas e estados vazios.', '<span class="dsp titulo-secao">Totais</span>'],
  ['Banco', 'Inter Tight 18/22 · 600 · cor do banco<br>Altura 68, margem 18, fundo claro', 'Topo de cada banco na lista. O total fica à direita, em 20.', '<div class="b-nubank"><div class="banco-topo"><div class="banco-cabeca"><span class="mini-b"></span><span class="dsp banco-nome">Nubank</span><span class="banco-total"><strong class="dsp tn">R$ 758,97</strong></span></div></div></div>'],
  ['Cartão', 'Inter 15/18 · 600 · cor do banco<br>Altura 52, margem 14, fundo branco', 'Topo de cada cartão. O total fica à direita, também em 15.', '<div class="b-nubank"><div class="cartao-bloco"><div class="cartao-topo"><span class="cartao-abre tn">Final 5530</span><span class="cartao-total tn"><strong>R$ 686,97</strong></span></div></div></div>'],
  ['Coluna', 'Inter 12/16 · 600 · coluna<br>Altura 40, fundo suave', 'Totais, Últimas parcelas e lista de lançamentos.', `<div class="ds-coluna">${P.COLUNAS}</div>`]
];
secao(F, 'Cabeçalhos', 'Quatro níveis, sempre nesta ordem. O mesmo nível tem a mesma letra, altura e margem em qualquer tela.', 'titulo-secao · banco-nome · cartao-abre · colunas-da-lista', `<div class="ds-cabecalhos">${CABECALHOS.map(([nome, medida, uso, exemplo]) => `<div><div class="ds-exemplo">${semRepetirIds(exemplo)}</div><div><strong>${nome}</strong><span class="ds-cap">${medida}</span></div><p>${uso}</p></div>`).join('')}</div>`);

const TEXTOS = [
  ['Entrada', '48/51 · 600 · Inter Tight', 'dsp', 'font-size: clamp(34px, 4vw, 48px); line-height: 1.06; font-weight: 600', 'Quanto deu a fatura?'],
  ['Valor grande', '48/53 · 600 · Inter Tight', 'dsp tn', 'font-size: 48px; line-height: 1.1; font-weight: 600', 'R$ 1.793,97'],
  ['Título', '32/37 · 600 · Inter Tight', 'dsp', 'font-size: 32px; line-height: 1.15; font-weight: 600', 'Configurações'],
  ['Seção', '20/24 · 600 · Inter Tight', 'dsp titulo-secao', '', 'Totais'],
  ['Dia', '18/20 · 600 · Inter', 'tn', 'font-size: 18px; line-height: 1.1; font-weight: 600', '18'],
  ['Corpo', '15/22 · 400 · Inter', '', 'font-size: 15px', 'As compras já entram como Você.'],
  ['Valor', '14/21 · 600 · Inter · forte', 'tn', 'font-size: 14px; font-weight: 600', 'R$ 100,00'],
  ['Compra', '14/19 · 500 · Inter · texto', 'lancamento-nome', '', 'Plano de celular'],
  ['Campo', '13/13 · 500 · Inter · texto', '', 'font-size: 13px; font-weight: 500; color: var(--cor-texto)', 'Você e Gabi'],
  ['Apoio', '13/18 · 400 · Inter · cinza', 'mut', 'font-size: 13px', 'Seu cartão · vence em 28/12'],
  ['Legenda', '12/16 · 400 · Inter · cinza', 'mut', 'font-size: 12px', 'dez']
];
secao(F, 'Tipografia', 'Inter Tight em títulos e valores grandes, Inter no resto. O peso 600 fica para o que se soma ou se escolhe. Números sempre com largura fixa.', '', `<div class="ds-textos">${TEXTOS.map(([nome, medida, classe, estilo, texto]) => `<div><strong>${nome}</strong><span class="ds-cap">${medida}</span><span class="${classe}"${estilo ? ` style="${estilo}"` : ''}>${texto}</span></div>`).join('')}</div>`);

const ESPACOS = [['8', 'ícone e texto'], ['12', 'em volta dos cartões do banco'], ['14', 'margem do cartão e entre colunas'], ['18', 'margem do painel e de Totais'], ['24', 'entre painéis'], ['32', 'entre seções']];
secao(F, 'Espaços, cantos e sombras', 'Seções a 32 px e painéis da mesma seção a 24 px. Totais, banco e lista usam a mesma margem, para os textos ficarem alinhados.', 'token: --radius', `<div class="ds-grade" style="--n: 6">${ESPACOS.map(([n, uso]) => `<div class="ds-ex"><i class="ds-barra" style="width: ${n * 2}px"></i><strong class="tn">${n} px</strong><span class="ds-cap">${uso}</span></div>`).join('')}</div>
<div class="ds-grade" style="--n: 5">${[['border-radius: 8px', 'Raio 8', 'cartão, campo, botão e menu'], ['border-radius: 6px', 'Raio 6', 'amostra do banco'], ['border-radius: 4px', 'Raio 4', 'caixa de seleção'], ['border-radius: 8px; box-shadow: 0 14px 36px rgba(14,14,16,.14), 0 2px 6px rgba(14,14,16,.06)', 'Sombra de menu', 'menus e calendário'], ['border-radius: 8px; box-shadow: 0 22px 44px rgba(14,14,16,.3)', 'Sombra de arraste', 'cartão no ar']].map(([estilo, nome, uso]) => `<div class="ds-ex"><i class="ds-forma" style="${estilo}"></i><strong>${nome}</strong><span class="ds-cap">${uso}</span></div>`).join('')}</div>`);

secao(F, 'Ícones', 'Traço de 1,8 em 24 × 24. Ícone sozinho leva nome acessível.', 'Icone · nome', `<div class="ds-icones">${Object.keys(P.ICONES).map(nome => `<div>${ic(nome)}<span class="ds-cap">${nome}</span></div>`).join('')}</div>`);

const MOVIMENTOS = [['Toque', '150 ms', 'hover, foco e pressionar'], ['Menu', '200 ms', 'menu e cartões que abrem espaço'], ['Pouso', '180 ms', 'cartão solto desce na vaga'], ['Janela', '300 ms', 'janela e gaveta'], ['Barra', '800 ms', 'limite cresce ao abrir']];
secao(F, 'Movimento', 'Curva (.2, .8, .2, 1). Desliga quando o sistema pede menos movimento.', '', `<div class="ds-grade" style="--n: 5">${MOVIMENTOS.map(([nome, ms, uso]) => `<div class="ds-ex"><strong class="dsp tn" style="font-size: 22px">${ms}</strong><strong>${nome}</strong><span class="ds-cap">${uso}</span></div>`).join('')}</div>`);

/* ---------- Componentes base ---------- */
const B = 'Componentes base';
const VARIANTES = [['Primário', 'gold', 'Aplicar', 'Salvando…'], ['Escuro', 'dark', 'Atribuir a', 'Salvando…'], ['Contorno', 'line', 'Cancelar', 'Salvando…'], ['Fantasma', 'ghost', 'Ver', 'Abrindo…'], ['Perigo', 'perigo', 'Excluir', 'Excluindo…'], ['Perigo leve', 'ghost red', 'Desfazer divisão', 'Desfazendo…']];
secao(B, 'Botao', 'Altura de 44 px. O tamanho pequeno tem 34 px e volta a 44 no celular.', 'variante · tamanho · carregando · desabilitado', `<div class="ds-rolagem"><table class="ds-matriz"><thead><tr><th></th><th>Normal</th><th>Foco</th><th>Pequeno</th><th>Carregando</th><th>Desabilitado</th></tr></thead><tbody>${VARIANTES.map(([nome, classe, texto, fazendo]) => `<tr><th>${nome}</th><td>${botao(classe, texto)}</td><td>${botao(classe + ' ds-foco', texto)}</td><td>${botao(classe + ' sm', texto)}</td><td>${botao(classe, giro + fazendo, CARREGANDO)}</td><td>${botao(classe, texto, DESABILITADO)}</td></tr>`).join('')}</tbody></table></div>`);
secao(B, 'BotaoIcone', 'Quadrado de 36 px, com 44 px de toque no celular.', 'icone · rotulo · variante', lado(
  amostra(botao('line ib', ic('config'), ' aria-label="Configurar"'), 'Contorno'), amostra(botao('ghost ib', ic('fechar'), ' aria-label="Fechar"'), 'Fantasma'),
  amostra(`<span class="ds-escuro">${botao('hghost ib', ic('atualizar'), ' aria-label="Atualizar"')}</span>`, 'Sobre fundo escuro'), amostra(botao('line ib ds-foco', ic('config'), ' aria-label="Configurar, em foco"'), 'Foco'), amostra(botao('line ib', ic('config'), ' aria-label="Configurar, desabilitado"' + DESABILITADO), 'Desabilitado')));

const campo = (rotulo, atributos, depois = '', classe = '') => `<div class="fld"><label class="lab" for="campo">${rotulo}</label><input id="campo" class="inp ${classe}"${atributos}>${depois}</div>`;
const dinheiro = (rotulo, atributos, depois = '', classe = '') => `<div class="fld"><label class="lab" for="valor">${rotulo}</label><div class="money"><span>R$</span><input id="valor" class="inp tn ${classe}"${atributos}></div>${depois}</div>`;
secao(B, 'Campo', 'O erro fica logo abaixo e é lido junto com o campo.', 'rotulo · valor · erro · desabilitado', grade(5,
  amostra(campo('Nome', ' placeholder="Escreva um nome"'), 'Vazio'), amostra(campo('Nome', ' value="Gabi"'), 'Preenchido'), amostra(campo('Nome', ' value="Gabi"', '', 'ds-foco-campo'), 'Foco'), amostra(campo('Nome', ' value="Gabi"' + DESABILITADO), 'Desabilitado'),
  amostra(campo('Nome', ' value="Mãe" aria-invalid="true" aria-describedby="e"', erro('e', 'Já existe um responsável com esse nome.')), 'Erro')));
secao(B, 'CampoDinheiro', 'Aceita 60, 60,00 e 1.600,00.', 'rotulo · centavos · erro · somenteLeitura', grade(4,
  amostra(dinheiro('Limite', ' placeholder="Sem limite"'), 'Vazio'), amostra(dinheiro('Valor', ' value="60,00"'), 'Preenchido'),
  amostra(dinheiro('Valor restante', ' value="40,00" readonly="" style="background: var(--cor-suave)"'), 'Somente leitura'), amostra(dinheiro('Valor', ' value="120,00" aria-invalid="true" aria-describedby="e"', erro('e', 'Informe um valor entre R$ 0,01 e R$ 99,99.')), 'Erro')));
const busca = (atributos, classe = '') => `<div class="filtros"><div class="busca">${ic('busca', 'ic bandeira')}<input class="inp ${classe}" type="search" aria-label="Buscar por valor ou lançamento" placeholder="Buscar por valor ou lançamento"${atributos}></div></div>`;
secao(B, 'CampoBusca', 'Procura pelo nome ou pelo começo do valor. “64” e “64,5” acham R$ 64,50.', 'valor · aoMudar', grade(3, amostra(busca(''), 'Vazio'), amostra(busca(' value="80"', 'ds-foco-campo'), 'Por valor'), amostra(busca(' value="padaria"'), 'Por lançamento')));

const OPCOES = [['a', 'Itaú · Final 2345'], ['b', 'Nubank · Final 5530']];
const responsavel = id => P.celulaResponsavel(geral, lancamento(geral, id));
secao(B, 'Seletor', 'No formulário tem 44 px. Na tabela, 34 px.', 'opcoes · valor · tamanho', grade(4,
  amostra(escolha('sel', OPCOES, 'a', {}, ' aria-label="Cartão"'), 'Formulário'), amostra(escolha('sel', OPCOES, 'a', {}, ' aria-label="Cartão indisponível"' + DESABILITADO), 'Desabilitado'), amostra(responsavel('livraria'), 'Na tabela'), amostra(responsavel('livraria').replace('aria-expanded="false"', 'aria-expanded="true"'), 'Aberto')));
secao(B, 'Menu', 'Setas percorrem, Enter escolhe e Esc fecha.', 'itens · selecionado · aoEscolher', grade(3,
  amostra(`<div class="quem-menu">${geral.pessoas.map((p, i) => `<button class="opt" type="button">${P.comPessoa(geral, p.id)}${i ? '' : ic('ok', 'ck')}</button>`).join('')}</div>`, 'Escolha única'),
  amostra(`<div class="quem-menu"><button class="opt" type="button">Editar divisão</button><button class="opt ds-sobre" type="button">Item com ponteiro ou foco</button><div class="quem-linha"></div><button class="opt desfazer" type="button">Desfazer divisão</button></div>`, 'Ações'),
  amostra(recortar(P.navegacao(estado({ recorte: ['sa7788'], menu: { q: 'cartoes', id: 'cartoes' } })), '<div class="quem-menu cartoes-menu"'), 'Escolha múltipla')));
const caixa = (rotulo, atributos) => `<label class="row" style="gap: 10px; min-height: 44px; font-size: 14px"><input class="cb" type="checkbox"${atributos}>${rotulo}</label>`;
secao(B, 'Caixa', 'A área de toque tem 44 px.', 'marcada · parcial · desabilitada', lado(caixa('Desmarcada', ''), caixa('Marcada', ' checked=""'), `<label class="row" style="gap: 10px; min-height: 44px; font-size: 14px"><input class="cb ds-parcial" type="checkbox">Parcial</label>`, caixa('Foco', ' data-foco="1"').replace('class="cb"', 'class="cb ds-foco-caixa"'), caixa('Desabilitada', ' checked=""' + DESABILITADO)));
const segmento = (itens, atual) => `<div class="segmento" role="group"><div>${itens.map(x => `<label><input class="vis" type="radio" name="seg"${x === atual ? ' checked=""' : ''}>${x}</label>`).join('')}</div></div>`;
secao(B, 'Segmento', 'Para duas ou três escolhas curtas dentro de um formulário.', 'opcoes · valor', grade(2, amostra(segmento(['Só esta parcela', 'Todas as parcelas'], 'Só esta parcela'), 'Duas opções'), amostra(segmento(['Compra do mês', 'Parcelado', 'Recorrente'], 'Parcelado'), 'Três opções')));
secao(B, 'Tabs', 'Só o texto e o traço em ouro, sem caixa. A contagem acompanha o mês.', 'itens · atual · aoMudar', recortar(P.ferramentas(geral), '<div class="tabs"') + lado(
  amostra('<button class="tab" type="button" aria-pressed="true"><span>Ativa</span></button>', 'Ativa'), amostra('<button class="tab" type="button" aria-pressed="false"><span>Inativa</span></button>', 'Inativa'), amostra('<button class="tab ds-foco-tab" type="button" aria-pressed="false"><span>Em foco</span></button>', 'Foco')));
secao(B, 'Etiqueta', 'Cor sempre acompanhada de texto. As cores do tipo da compra estão em Fundamentos.', 'tom · tamanho · icone', lado('<span class="chip c-warn">Sem responsável</span>', '<span class="chip c-warn">Quase no limite</span>', '<span class="chip c-ok">No limite</span>', '<span class="chip c-err">Estourou</span>', `<span class="chip c-gold">${ic('lapis')}Você pode editar</span>`, `<span class="chip">${ic('olho')}Somente leitura</span>`, '<span class="chip chip-mini">Manual</span>'));
secao(B, 'Pessoa', 'A bolinha identifica o responsável na lista, nos menus, em Totais e em Configurações. Sempre com o nome ao lado.', 'pessoas · nome', lado(
  amostra(P.comPessoa(geral, 'v'), 'Uma pessoa'), amostra(`<span class="com-pessoa"><span class="gente">${P.bolinha(geral, 'v')}${P.bolinha(geral, 'g')}</span><span>Você e Gabi</span></span>`, 'Compra dividida'), amostra(P.comPessoa(seis, 'a'), 'Inicial repetida')));
secao(B, 'Bandeira e Avatar', 'Sem confirmação da Pluggy, nenhuma bandeira aparece. O avatar é da conta Google e fica em cinza, para não se confundir com o responsável.', 'Bandeira · tipo &nbsp; Avatar · nome', lado(amostra(marca('mc'), 'Mastercard'), amostra(marca('visa'), 'Visa'), amostra(marca('elo'), 'Elo'), amostra(avatar('Gabi'), 'Conta Google')));
secao(B, 'Aviso', 'Fica na página até a situação mudar.', 'tom · titulo · acao', grade(2, ...[
  alerta('info', b('Você está vendo 5 de 8 cartões.') + ' A lista e Totais usam só os marcados.', botao('line sm', 'Mostrar todos')), alerta('warn', b('Faltam lançamentos de Inter · Final 3456.') + ' O que chegou continua na lista.', botao('line sm', 'Tentar de novo')),
  alerta('err', b('A edição não foi salva.') + ' A versão anterior continua valendo.', botao('line sm', 'Tentar de novo')), alerta('ok', b('Acesso liberado.') + ' A pessoa já pode entrar com o Google.')].map(x => amostra(x))));
const toast = (texto, acao) => `<div class="toast ds-parado"><span class="ok-dot">${ic('ok')}</span><span>${texto}</span>${acao ? botao('hghost sm', acao) : ''}</div>`;
secao(B, 'Toast', 'Confirma o que foi salvo e some em 9 segundos.', 'texto · aoDesfazer', lado(toast('Itaú · Final 1234 agora é de Mãe', 'Desfazer'), toast('Resumo copiado')));
secao(B, 'Carregando', 'Giro dentro do botão ou da frase. Esqueleto na primeira leitura.', 'Giro &nbsp; Esqueleto · largura · altura', grade(2, amostra(`<p class="row" style="margin: 0">${giro}Buscando a fatura em aberto no banco…</p>`, 'Giro'), amostra(`<div class="col" style="gap: 12px">${osso('100%', 14)}${osso('86%', 14)}${osso('94%', 14)}</div>`, 'Esqueleto')));
secao(B, 'EstadoVazio', 'Diz o que aconteceu e oferece a saída.', 'titulo · texto · acao', amostra(`<div class="card vazio"><strong class="dsp titulo-secao">Nenhum lançamento encontrado</strong><span class="mut">Nada com “padoca” neste mês e nesta visão. O total da fatura não muda.</span>${botao('line', 'Limpar filtros')}</div>`));

/* ---------- Componentes da Geral ---------- */
const G = 'Componentes da Geral';
secao(G, 'Cabecalho', 'Duas áreas e Sair. Na conta compartilhada, diz de quem é a conta. O que foi salvo aparece no Toast, e a falha, no Aviso.', 'area · conta · aoSair', amostra(P.cabecalho(geral), 'Conta de quem administra') + amostra(P.cabecalho(estado({ conta: { nome: 'Gabi', dono: 'Bruno' } })), 'Conta compartilhada'));
secao(G, 'FiltrosDaGeral', 'Mês, visão e cartões mudam o recorte da página inteira. O mês é o das compras. A seta sem mês para abrir fica desabilitada.', 'mes · visao · cartoes', amostra(P.navegacao(geral), 'Primeiro mês') + amostra(P.navegacao(Finny.completar(D.janeiro())), 'Mês seguinte'));
const tudoFechado = Finny.completar(D.comFechados(['Nubank', 'Itaú', 'Santander', 'Inter', 'C6']));
secao(G, 'ResumoDaFatura', 'O total da fatura e, à parte, Pix e outros, com o mesmo componente da FaixaDeGastos. O cartão da fatura é sempre preto liso.', 'situacao · total · lidoEm · pixEOutros', amostra(P.blocos(geral), 'Em aberto') + amostra(P.blocos(tudoFechado), 'Todos os bancos fechados') + amostra(P.blocos(Finny.completar(D.semResposta(D.dezembro()))), 'Banco não respondeu'));
const daPessoa = extra => P.blocos(estado({ visao: 'v', ...extra }));
secao(G, 'ResumoDaPessoa', 'A fatura na aba de uma pessoa, com quanto é de cada um. Até quatro pessoas aparecem direto. Com cinco ou mais, a última coluna soma o resto. A divisão some quando tudo é de uma pessoa só.', 'total · lidoEm · partes', amostra(daPessoa(), 'Até quatro pessoas') + amostra(daPessoa({ visao: 'g', recorte: ['it1234'] }), 'Recorte de cartões') + amostra(P.blocos(Finny.completar(D.semResposta(D.dezembro({ visao: 'v' }), ['it2345']))), 'O banco não entregou um cartão'));
secao(G, 'BalaoDeTotais', 'Abre ao passar o ponteiro, clicar ou tocar em Mais. Clicado, fica aberto até clicar fora ou usar Esc. É escuro porque continua o cartão da fatura.', 'partes · aberto', amostra(P.blocos(Finny.completar(D.comMaisPessoas({ menu: { q: 'resto', id: 'resto' } }))), 'Cinco ou mais pessoas, balão aberto'));
const gastosDe = extra => P.gastos(estado({ visao: 'v', ...extra }));
secao(G, 'FaixaDeGastos', 'Fica nas abas de pessoa, sempre com as três colunas. Barra e valor disponível só na categoria com limite. A etiqueta aparece só no alerta. A terceira é Outros cartões e Pix, com o que é da pessoa em cartões de outras pessoas e fora do cartão. Ver rola até o grupo na lista, que acende em ouro. Na Geral, Pix e outros fica no card ao lado da fatura.', 'categorias · gasto · limite', amostra(gastosDe({ limites: {} }), 'Sem limite') + amostra(gastosDe(), 'Dentro do limite') + amostra(gastosDe({ limites: { v: { fixos: 50000, mes: 68000 } } }), 'Estourou e quase no limite') + amostra(gastosDe({ limites: { v: { fixos: 60000, mes: 160000 } }, contaDoLimite: { fixos: { outros: 6000, estornos: -8920 } }, menu: { q: 'limite', id: 'fixos' } }), 'Conta do limite aberta'));
secao(G, 'TabelaDeTotais', 'Fica só na Geral. Só aparecem as colunas que têm valor. Pix e outros fica separado por uma linha, porque não soma no total das faturas.', 'linhas · colunas · rodape', amostra(P.quadroTotais(geral)));
secao(G, 'UltimasParcelas', 'Fica nas abas de pessoa, entre a faixa de gastos e a lista. Diz quanto as duas próximas faturas aliviam, só com a parte da pessoa. Some quando nenhuma parcela termina nesses dois meses ou quando tudo já fechou.', 'grupos · aberta · aoAlternar', amostra(P.ultimasParcelas(estado({ visao: 'v' })), 'Fechada') + amostra(P.ultimasParcelas(estado({ visao: 'v', ultimas: true })), 'Aberta') + amostra(P.ultimasParcelas(estado({ visao: 'g' })), 'Só na segunda fatura'));
/* ---------- Lista de lançamentos ---------- */
const T = 'Lista de lançamentos';
secao(T, 'BarraDeRevisao', 'A barra em ouro só aparece quando há compras marcadas na lista. Serve para atribuir várias a uma pessoa de uma vez.', 'categoria · busca · origem · selecao', amostra(`<div class="col" style="gap: 20px">${P.ferramentas(estado({ cat: 'fixos', sel: ['plano', 'academia'] }))}</div>`));
const naLista = (id, extra) => Finny.completar(D.emFoco(id, D.dezembro(extra)));
const gabiSoVe = Finny.completar(D.contaCompartilhada('Gabi', { it1234: 'le' }, [{ id: 'v', n: 'Bruno' }, { id: 'g', n: 'Gabi (você)' }]));
secao(T, 'PainelDoBanco', 'Um painel por banco, que abre e fecha. O banco com maior total vem primeiro, e todos começam fechados. O topo tem um fundo claro na cor do banco. Embaixo do nome fica a quantidade de cartões, e cada cartão é um bloco dentro do painel, mesmo quando o banco tem um só. Cartão sem lançamentos não aparece. O topo do cartão fica preso enquanto a lista rola. Com busca ou filtro, abrem todos os que têm resultado. Quando o banco fecha a fatura, aparecem a data e o botão para o mês seguinte.', 'banco · cartoes · aberto · fechouEm · aoAbrir', [
  [painel(Finny.completar(D.comFechados(['Nubank'])), 'Nubank', false), 'O banco fechou a fatura'],
  [painel(geral, 'Itaú', false), 'Fechado'], [painel(naLista('livraria'), 'Itaú'), 'Dois cartões, o primeiro aberto'], [painel(estado({ recorte: ['nu6120'] }), 'Nubank'), 'Um cartão, no mesmo formato'], [painel(Finny.completar(D.listaLonga()), 'Nubank'), 'Mais de 10 lançamentos'],
  [painel(naLista('aurora'), 'Nubank'), 'Cartão novo, ainda sem responsável'], [painel(Finny.completar(D.semResposta(D.dezembro({ paineis: { sa4021: true } }), ['sa4021'])), 'Santander'), 'O banco não entregou um dos cartões'], [painel(Finny.completar(D.semResposta(D.dezembro(), ['in3456'])), 'Inter'), 'O banco não entregou o único cartão'],
  [painel(gabiSoVe, 'Itaú'), 'Somente leitura: texto no lugar dos seletores']].map(([html, legenda]) => amostra(html, legenda)).join(''));
const bloco = (s, id, aberto = false) => `<div class="b-itau">${P.blocoDoCartao(s, cartao(s, id), aberto)}</div>`, estornoPendente = estado(); estornoPendente.lancs.push(Finny.completar({ lancs: [D.lancamento('loja', 'it1234', 'Loja', '08/10/2026', 1500, 'est', { itens: [{ falta: true }] })] }).lancs[0]);
const naoChegou = Finny.completar(D.semResposta(D.dezembro(), ['it1234']));
secao(T, 'BlocoDoCartao', 'Um para cada cartão do banco. O topo é branco, com o final na cor do banco e a bolinha do responsável. O primeiro começa aberto e cada um abre e fecha sozinho. A lista começa com 10 lançamentos, e Mostrar mais traz o resto. O título das colunas some no celular.', 'cartao · aberto · pendente · aoAbrir', amostra(bloco(geral, 'it2345', true), 'Aberto') + grade(2, amostra(bloco(geral, 'it1234'), 'Fechado'), amostra(bloco(geral, 'it1234').replace('cartao-abre', 'cartao-abre ds-foco-bloco'), 'Foco'), amostra(bloco(naoChegou, 'it1234'), 'Não chegou'), amostra(bloco(estornoPendente, 'it1234'), 'Estorno a confirmar')));
const oculta = Finny.completar(D.alterar(D.dezembro(), 'livraria', { oculto: true }));
const exemplos = linhas => `<div class="cardsec"><ul class="lancs" aria-label="Exemplos de lançamento">${linhas}</ul></div>`;
const linha = (s, id) => P.linhaLancamento(s, lancamento(s, id), P.dataEmDestaque(s, new Date(2026, 11, Number(lancamento(s, id).q.slice(0, 2)))));
secao(T, 'DataEmDestaque', 'Aparece uma vez por dia, à esquerda da primeira compra. Nas parcelas, é a data da compra. Quando a compra é de outro ano, o ano acompanha o mês.', 'data', lado(amostra(P.dataEmDestaque(geral, new Date(2026, 11, 18)), 'Dia'), amostra(P.dataEmDestaque(geral, new Date(2025, 8, 5)), 'De outro ano')));
secao(T, 'LinhaDoLancamento', 'Data, nome, valor, tipo e responsável. Na compra comum, o tipo é um botão com menu. Parcela, estorno e encargo têm só etiqueta. A bolinha mostra de quem é a compra. No celular, tipo e responsável ficam lado a lado embaixo do nome, e a compra dividida diz só Dividida. O lançamento oculto fica riscado e apagado, fora do total, e só Mostrar tem destaque.', 'lancamento · data · selecionado · editavel', amostra(exemplos([linha(geral, 'livraria'), linha(geral, 'plano'), linha(geral, 'farmacia'), linha(geral, 'notebook'), linha(geral, 'estorno'), linha(geral, 'iof'), linha(geral, 'praca'), linha(oculta, 'livraria').replace(/data-k="[^"]*"/g, '')].join('')), 'Inteira, dividida, de outra pessoa, parcelada, estorno, encargo, manual e oculta') + amostra(exemplos(linha(estado({ aberta: 'mercado' }), 'mercado')), 'Aberta, com detalhe') + `<div class="ds-celular">${amostra(exemplos(['livraria', 'farmacia', 'plano', 'notebook'].map(id => linha(geral, id)).join('')), 'Em 375 px')}</div>`);
const menuDaCompra = (id, t) => { const s = estado({ menu: { q: 'resp', id, t } }); return P.menuResponsavel(s, lancamento(s, id)); };
const menuDoTipo = id => recortar(P.celulaTipo(estado({ menu: { q: 'tipo', id } }), lancamento(geral, id)), '<div class="quem-menu"');
secao(T, 'MenuDoTipo', 'Troca entre compra do mês e recorrente, e já salva. A escolha vale só para a compra. Parcela, estorno e encargo não têm menu.', 'tipo · aoEscolher', grade(3, amostra(menuDoTipo('livraria'), 'Compra do mês'), amostra(menuDoTipo('academia'), 'Recorrente')));
secao(T, 'MenuDoResponsavel', 'Escolher uma pessoa, criar ou dividir. Digitar filtra a lista. O nome que ainda não existe vira Criar, que cadastra a pessoa e já atribui a compra. Dividir separa em duas metades e já salva. Na compra parcelada, abre antes a JanelaDoAlcance.', 'responsaveis · partes', grade(3, amostra(menuDaCompra('academia'), 'Compra inteira'), amostra(menuDaCompra('academia', 'Joana'), 'Nome que ainda não existe'), amostra(menuDaCompra('plano'), 'Compra dividida')));
/* ---------- Janelas e Configurações ---------- */
const J = 'Janelas e Configurações';
const alcance = (acao, id) => recortar(P.janelaAlcance(estado({ sel: id ? [] : ['notebook', 'fone'], modal: { q: 'alcance', acao, id, v: 'g' } })), '<div class="dialog"');
secao(J, 'JanelaDoAlcance', 'Só na compra parcelada, ao atribuir ou dividir. A escolha já salva. Todas alcança as parcelas que já estão em faturas abertas.', 'acao · lancamento · aoEscolher', grade(2, amostra(alcance('dividir', 'notebook'), 'Uma compra'), amostra(alcance('atribuir-lote'), 'Seleção com compras parceladas')));
const divisao = (id, valor, extra) => recortar(P.janelaDividir(estado({ modal: { q: 'dividir', id, a: 'v', b: 'g', va: valor, ...extra } })), '<div class="dialog"');
secao(J, 'JanelaEditarDivisao', 'O segundo valor é sempre o que resta. Metade para cada divide por igual. Vale só para a parcela aberta.', 'lancamento · partes · salvando · erro', grade(2, amostra(divisao('plano', '60,00'), 'Normal'), amostra(divisao('plano', '120,00'), 'Valor inválido: Aplicar leva de volta ao campo'), amostra(divisao('plano', '60,00', { salvando: true }), 'Salvando')));
const adicionar = campos => recortar(P.janelaLancar(Finny.completar(D.adicionando(campos))), '<div class="dialog"');
secao(J, 'JanelaAdicionarLancamento', 'Para o que não chegou do banco ou foi pago sem cartão.', 'onde · tipo · valores · erro', grade(2, amostra(adicionar({ t: 'parc', desc: 'Cadeira de escritório', valor: '150,00', cartao: 'nu5530' }), 'Cartão, parcelado'), amostra(adicionar({ onde: 'fora', desc: 'Presente de aniversário', valor: '90,00' }), 'Pix e outros'), amostra(adicionar({ desc: 'Feira do livro', valor: '0,00', tocado: true }), 'Com erro')));

const faixa = (id, extra) => P.faixaCartao(config(extra), cartao(ajustes, id));
const noAr = recortar(P.faixaNoAr(ajustes, cartao(ajustes, 'nu5530'), { x: 0, y: 0, w: 0 }), '<div class="faixa arrastando');
secao(J, 'FaixaDoCartao', 'Arraste a faixa inteira. No toque, segure os pontinhos. No teclado, Enter abre Mover para.', 'cartao · arrastando · aoMover', grade(3,
  amostra(faixa('it2345'), 'Parada'), amostra(faixa('it2345').replace('class="faixa ', 'class="faixa ds-foco-faixa '), 'Foco'), amostra(faixa('it1234'), 'Sem bandeira confirmada'),
  amostra(noAr, 'No ar, seguindo o ponteiro'), amostra(P.vaga('Gabi'), 'Vaga: mostra onde o cartão cai'), amostra(faixa('sa7788', { menu: { q: 'mover', id: 'sa7788' } }), 'Mover para')));
const acesso = (extra, id = 'g') => { const s = config(extra); return P.acessoDaColuna(s, s.pessoas.find(p => p.id === id)); };
secao(J, 'CampoDeAcesso', 'O acesso é da conta Google. Digite o e-mail para liberar alguém novo. Quem já está no Finny também aparece pelo nome.', 'usuarios · acessos · aoLiberar · aoRemover', grade(3,
  amostra(acesso({ acessos: {} }), 'Ninguém além de você'), amostra(acesso({ digitando: { p: 'g', t: 'raf' } }), 'Quem já está no Finny'), amostra(acesso({ digitando: { p: 'g', t: 'joana@exemplo.com' } }), 'E-mail novo'), amostra(acesso(), 'Com acesso'), amostra(acesso(D.comPendente()), 'Liberado, ainda não entrou'), amostra(acesso({ digitando: { p: 'g', t: 'joana' } }), 'E-mail incompleto')));
const coluna = (id, extra) => { const s = config(extra); return P.colunaResponsavel(s, s.pessoas.find(p => p.id === id)); };
secao(J, 'ColunaDoResponsavel', 'A bolinha tem a mesma cor da lista. Total, quem acessa, cartões e limites em um lugar só. A engrenagem abre nome e limites.', 'responsavel · cartoes · acessos · limites', grade(3,
  amostra(coluna('g'), 'Normal'), amostra(coluna('g', { arrasto: { id: 'it2345', origem: 'v', dono: 'g', antes: 'in3456' } }), 'Recebendo um cartão'), amostra(coluna('m', { cards: [] }), 'Sem cartões')));
secao(J, 'CartoesSemResponsavel', 'Some quando todos os cartões têm responsável.', 'cartoes · aoMover', amostra(P.semResponsavel(ajustes)));
secao(J, 'GavetaDoResponsavel', 'Abre pela engrenagem.', 'responsavel · limites · erro', grade(2, amostra(recortar(P.gavetaDono(config({ modal: { q: 'dono', p: 'g', nome: 'Gabi', lf: '200,00', lc: '' } })), '<aside class="drawer"'), 'Normal'), amostra(recortar(P.gavetaDono(config({ modal: { q: 'dono', p: 'g', nome: 'Mãe', lf: '2,0,0', lc: '' } })), '<aside class="drawer"'), 'Com erro')));
secao(J, 'JanelaExcluirResponsavel', 'Mostra o que está ligado à pessoa. O que fazer com o histórico ainda precisa ser decidido.', 'responsavel · cartoes · compras', grade(2, amostra(recortar(P.janelaExcluir(config({ modal: { q: 'excluir', p: 'g' } })), '<div class="dialog"'), 'Decisão pendente')));

/* ---------- Login ---------- */
const L = 'Login';
secao(L, 'BotaoGoogle', 'O botão escuro com o G nas cores do Google. É a única forma de entrar.', 'esperando · aoEntrar', lado(
  amostra(P.botaoGoogle(false), 'Normal'), amostra(P.botaoGoogle(false).replace('google"', 'google ds-foco"'), 'Foco'), amostra(P.botaoGoogle(true), 'Aguardando')));
secao(L, 'TelaDeEntrada', 'Texto e botão de um lado, PilhaDeCartoes do outro. No celular, a pilha sobe e o botão fica perto do polegar.', 'esperando · aviso · aoEntrar · aoCancelar', amostra(`<div class="ds-entrada">${P.blocoEntrada({})}</div>`, 'Normal') + amostra(`<div class="ds-entrada">${P.blocoEntrada({ esperando: true })}</div>`, 'Aguardando o Google'));
secao(L, 'PilhaDeCartoes', 'Quatro cartões nas cores dos bancos. Atrás, um cartão ouro e um preto inclinados e contornos que se abrem pela página. É ilustração fixa: nada da pessoa aparece antes de entrar.', '', grade(2, amostra(`<div class="ds-entrada">${P.pilhaDeCartoes()}</div>`)));
secao(L, 'AvisoDeEntrada', 'O componente Aviso, logo acima do botão. Some quando a pessoa tenta de novo.', 'motivo: cancelado · falha · expirado', grade(3, ...Object.values(P.AVISOS_LOGIN).map(aviso => amostra(aviso()))));
secao(L, 'SemCartoesLiberados', 'O EstadoVazio de quem entrou e ainda não recebeu acesso. Mostra o e-mail que precisa ser liberado em Configurações.', 'usuario · verificando · aoVerificar · aoTrocarConta', amostra(P.semCartoes({ email: 'gabi@exemplo.com' })));

/* ---------- Quadros ---------- */
const FOCO = 'box-shadow:0 0 0 3px #F2F2F7,0 0 0 5px #B39049';
/* A amostra de 375 px usa as mesmas regras de celular do finny.css, sem depender da largura da janela. */
const estilo = require('fs').readFileSync(require.resolve('../finny-canvas/project/finny.css'), 'utf8');
const LINHA_NO_CELULAR = estilo.split('@media(max-width:700px){\n')[1].split('\n}')[0].split('\n').filter(l => l.startsWith('.lanc'))
  .join('').split('}').filter(Boolean).map(regra => '.ds-celular ' + regra + '}').join('');
const css = `
.ds{min-height:100vh;padding:64px 64px 80px;display:flex;flex-direction:column;gap:32px}
.ds-grupo{margin:0;font-size:40px;font-weight:600;line-height:1.15}
.ds-indice{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:24px;padding:24px 28px}
.ds-indice strong{display:block;margin-bottom:8px}
.ds-indice a{display:inline-block;margin:0 14px 6px 0;font-size:13px;color:var(--cor-texto);text-decoration:none}.ds-indice a:hover{color:var(--cor-forte);text-decoration:underline}
.ds-sec{padding:28px;display:flex;flex-direction:column;gap:24px;min-width:0;scroll-margin-top:16px}
.ds-topo{display:flex;align-items:flex-start;justify-content:space-between;gap:8px 24px;flex-wrap:wrap}
.ds-topo h3{margin:0;font-size:20px;line-height:1.2;font-weight:600}.ds-topo p{margin:4px 0 0;font-size:14px;color:var(--cor-cinza);max-width:620px}
.ds-topo code{padding:5px 9px;border-radius:6px;background:#F2F2F7;font:500 12px/1.4 ui-monospace,Consolas,monospace;color:var(--cor-texto)}
.ds-cap{display:block;font:500 12px/1.4 Inter,sans-serif;color:var(--cor-cinza)}
.ds-ex{display:flex;flex-direction:column;gap:10px;min-width:0}
.ds-linha{display:flex;flex-wrap:wrap;align-items:center;gap:16px 24px}
.ds-grade{display:grid;grid-template-columns:repeat(var(--n),minmax(0,1fr));gap:24px;align-items:start}
.ds-cor{font-size:13px}.ds-cor i{display:block;height:60px;margin-bottom:8px;border-radius:8px;border:1px solid rgba(14,14,16,.08)}
.ds-banco{height:76px;border-radius:8px;background:var(--b);color:var(--bt);padding:12px 14px;font-weight:600}
.ds-cores{display:grid;gap:12px}.ds-cores h4{margin:0;font-size:15px;line-height:1.2;font-weight:600}
.ds-banco-claro{display:flex;align-items:center;gap:12px;min-height:52px;padding:0 14px;border:1px solid var(--cor-linha);border-radius:8px;background:var(--bf)}
.ds-cabecalhos>div{display:grid;grid-template-columns:minmax(0,1.5fr) minmax(0,1fr) minmax(0,1fr);gap:24px;align-items:center;padding:16px 0;border-top:1px solid var(--cor-divisoria);font-size:14px}.ds-cabecalhos>div:first-child{border:0}.ds-cabecalhos p{margin:0;font-size:13px;color:var(--cor-texto)}
.ds-cabecalhos .banco-topo{border-radius:8px;border:1px solid var(--cor-linha)}.ds-cabecalhos .cartao-abre{cursor:default}.ds-coluna{border-radius:8px 8px 0 0;overflow:hidden}.ds-coluna .colunas-da-lista{grid-template-columns:40px minmax(0,1fr) auto 60px 90px}
.ds-textos>div{display:grid;grid-template-columns:120px 200px minmax(0,1fr);gap:16px;align-items:baseline;padding:14px 0;border-top:1px solid var(--cor-divisoria);font-size:14px}.ds-textos>div:first-child{border:0}
.ds-barra{display:block;height:16px;border-radius:2px;background:#B39049}.ds-forma{display:block;height:64px;background:#FFF;border:1px solid #DCDCE1}
.ds-icones{display:grid;grid-template-columns:repeat(auto-fill,minmax(84px,1fr));gap:20px 8px;text-align:center}.ds-icones .ic{margin:0 auto 6px;display:block}
.ds-matriz{border-collapse:collapse;width:100%;font-size:13px}.ds-matriz th{padding:0 12px 12px 0;text-align:left;font-weight:500;color:var(--cor-cinza);white-space:nowrap}.ds-matriz td{padding:0 12px 14px 0}
.ds-escuro{display:inline-block;padding:10px;border-radius:8px;background:#0E0E10;width:fit-content}
.ds .quem-menu,.ds .cal-pop{position:static;width:100%}
.ds .ds-ex:has(.resto.aberto){padding-bottom:130px}
.ds .faixa-caixa .quem-menu,.ds .sugestoes{margin-top:6px}
.ds .toast,.ds .drawer{position:static;transform:none;animation:none;width:fit-content;max-width:100%}
.ds .drawer{width:100%;border:1px solid var(--cor-linha);border-radius:8px;box-shadow:none}
.ds .dialog{border:1px solid var(--cor-linha);box-shadow:none;animation:none}.ds .dialog-cabeca,.ds .gaveta-cabeca{padding-top:18px}
.ds .lote,.ds .banco-topo{position:static}.ds .cartao-topo{position:relative;top:0}
.ds-entrada{padding:72px 64px;border-radius:8px;background:#F2F2F7;overflow:hidden}
.ds .topo{padding:0}.ds .topo .wrap{padding:0}
.ds-foco{${FOCO}}.ds-foco-campo{border-color:#0E0E10;box-shadow:0 0 0 4px rgba(201,165,90,.3)}.ds-foco-caixa{box-shadow:0 0 0 4px rgba(201,165,90,.35)}
.ds-foco-bloco::after{outline:2px solid #B39049;outline-offset:-2px}.ds-celular{width:347px;max-width:100%}${LINHA_NO_CELULAR}
.ds-foco-tab{outline:2px solid #B39049;outline-offset:4px;border-radius:4px}.ds-foco-faixa{box-shadow:0 0 0 2px #FFF,0 0 0 4px #B39049}
.ds-sobre{background:#F2F2F7}
.ds-parcial{background:#B39049;border-color:#B39049}.ds-parcial::after{content:'';width:10px;height:2px;border-radius:2px;background:#FFF}
.cb:disabled{opacity:.42;cursor:not-allowed}
@media(max-width:900px){.ds{padding:28px 14px 40px}.ds-sec{padding:20px 14px}.ds-grade,.ds-indice,.ds-cabecalhos>div{grid-template-columns:minmax(0,1fr)}.ds-textos>div{grid-template-columns:minmax(0,1fr);gap:2px}.ds-rolagem{overflow-x:auto}}`;

/* Um quadro por grupo: o canvas aceita até 8.000 px de altura. */
const QUADROS = [
  { grupo: F, arquivo: 'Main' },
  { grupo: B, arquivo: 'Finny-DS-Base' },
  { grupo: G, arquivo: 'Finny-DS-Geral' },
  { grupo: T, arquivo: 'Finny-DS-Lista' },
  { grupo: J, arquivo: 'Finny-DS-Janelas-E-Configuracoes' },
  { grupo: L, arquivo: 'Finny-DS-Login' }
];
const doGrupo = grupo => secoes.filter(s => s.grupo === grupo);
const indice = `<nav class="card ds-indice" aria-label="Componentes">${QUADROS.map(q => `<div><strong>${q.grupo}</strong>${doGrupo(q.grupo).map(s => `<a href="${q.arquivo === 'Main' ? '' : q.arquivo + '.dc.html'}#ds-${s.id}">${s.nome}</a>`).join('')}</div>`).join('')}</nav>`;
const abertura = `<header><span class="row"><span class="logo" style="width: 44px; height: 44px">${ic('cartao')}</span><span class="dsp" style="font-size: 26px; font-weight: 700">Finny</span></span>
<h1 class="dsp" style="margin: 16px 0 0; font-size: clamp(38px, 5vw, 52px); line-height: 1.04; font-weight: 600">Folha de estilo</h1>
<p style="margin: 14px 0 0; max-width: 640px; font-size: 16px; color: var(--cor-texto)">Cinza nos textos, névoa no fundo e ouro fosco só onde há ação. A cor aparece onde ajuda a reconhecer: o banco, o tipo da compra e a pessoa. Tudo o que o Finny mostra sai desta folha. Cada bloco é um componente, com o nome e as props para o React.</p></header>
${indice}`;
const quadros = QUADROS.map(({ grupo, arquivo }) => ({
  arquivo, titulo: grupo,
  corpo: `<div class="f ds">\n${arquivo === 'Main' ? abertura + `\n<h2 class="dsp ds-grupo">${grupo}</h2>` : `<h1 class="dsp ds-grupo">${grupo}</h1>`}\n${doGrupo(grupo).map(s => s.html).join('\n')}\n</div>`
}));

module.exports = { quadros, css };
