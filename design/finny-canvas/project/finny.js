/* Finny · comportamento do protótipo.
   Cada quadro já traz a tela pronta em HTML e o cenário em data-estado. Este arquivo só redesenha a tela quando alguém interage.
   Valores em centavos. A lista e Totais saem sempre do mesmo conjunto de lançamentos.
   Ordem de leitura: contas, partes da tela, janelas, Configurações, telas, ações. */
(function () {
'use strict';

/* ---------- Contas ---------- */
const soma = (xs, f) => xs.reduce((t, x) => t + f(x), 0);
/* O lançamento oculto continua na lista e não soma em lugar nenhum. */
const noTotal = l => l.oculto ? 0 : l.v;
const reais = c => (c < 0 ? '-' : '') + 'R$\u00a0' + String(Math.floor(Math.abs(c) / 100)).replace(/\B(?=(\d{3})+$)/g, '.') + ',' + String(Math.abs(c) % 100).padStart(2, '0');
const campo = c => reais(c).slice(3);
function centavos(texto) {
  const t = String(texto).trim();
  if (!/^(\d{1,3}(\.\d{3})+|\d+)(,\d{1,2})?$/.test(t)) return NaN;
  const [i, d = ''] = t.replace(/\./g, '').split(',');
  return Number(i) * 100 + Number(d.padEnd(2, '0'));
}
const plural = (n, um, varios) => n + ' ' + (n === 1 ? um : varios);
const lancs = n => plural(n, 'lançamento', 'lançamentos');
const esc = t => String(t ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
const lista = xs => xs.length < 2 ? xs.join('') : xs.slice(0, -1).join(', ') + ' e ' + xs[xs.length - 1];

const TIPOS = { mes: 'Compra do mês', parc: 'Parcelado', rec: 'Recorrente', est: 'Estorno ou crédito', enc: 'Encargo' };
const CATEGORIAS = [['todos', 'Todos'], ['fixos', 'Parcelados e recorrentes'], ['mes', 'Compras do mês'], ['outros', 'Estornos e encargos']];
/* Nos filtros, o estorno tem lugar próprio. Nos valores, ele desconta do gasto: o parcelado em fixos e o à vista em mes. */
const categoriaDoGasto = l => l.t === 'est' ? (l.p ? 'fixos' : 'mes') : categoria(l);
const categoria = l => l.t === 'mes' ? 'mes' : l.t === 'parc' || l.t === 'rec' ? 'fixos' : 'outros';
const MESES = ['janeiro', 'fevereiro', 'março', 'abril', 'maio', 'junho', 'julho', 'agosto', 'setembro', 'outubro', 'novembro', 'dezembro'];
/* Os meses que o Finny abre: do primeiro com dados até o seguinte ao aberto. O mês é o das compras, e a fatura vence no seguinte. */
const QUADROS = { '2026-12': 'Finny-3-Geral.dc.html', '2027-01': 'Finny-3b-Proxima-Fatura.dc.html' };
const GERAL = QUADROS['2026-12'], CONFIG = 'Finny-1-Cartoes.dc.html';
const somarMes = (mes, n) => { const i = Number(mes.slice(0, 4)) * 12 + Number(mes.slice(5)) - 1 + n; return Math.floor(i / 12) + '-' + String(i % 12 + 1).padStart(2, '0'); };
const nomeDoMes = mes => MESES[Number(mes.slice(5)) - 1];
const mesDe = s => nomeDoMes(s.mes);
const maiuscula = t => t[0].toUpperCase() + t.slice(1);

const PADRAO = {
  tela: 'geral', mes: '2026-12', leitura: 'ok', hora: 'hoje às 14:02', visao: 'geral', recorte: [], cards: [], lancs: [], semVencimento: [],
  pessoas: [{ id: 'v', n: 'Você' }, { id: 'g', n: 'Gabi' }, { id: 'm', n: 'Mãe' }], limites: {}, usuarios: [], acessos: {},
  busca: '', cat: 'todos', origem: 'tudo', sel: [], menu: null, aberta: null, modal: null, toast: null, ultimas: false, conta: null,
  digitando: null, arrasto: null, login: null
};
/* completar também cria o estado da lista: bancos e cartões abertos ou fechados à mão, fora e dentro da busca, e lista completa por cartão. */
/* Sem atribuição salva, a compra é inteira de Você. */
const completar = s => { const e = Object.assign({}, PADRAO, { paineis: {}, naBusca: {}, inteira: {} }, s); e.lancs = e.lancs.map(l => Object.assign({ r: [['v', l.v]] }, l)); return e; };

const pessoa = (s, id) => (s.pessoas.find(p => p.id === id) || { n: '?' }).n;
/* Inicial e cor do responsável. A cor segue a ordem das pessoas. Quem divide a inicial com outra pessoa mostra duas letras. */
const CORES_DE_PESSOA = 6;
function bolinha(s, id) {
  const i = s.pessoas.findIndex(p => p.id === id), n = pessoa(s, id), igual = s.pessoas.some(p => p.id !== id && semAcento(p.n[0]) === semAcento(n[0]));
  return `<span class="pessoa p-${Math.max(0, i) % CORES_DE_PESSOA + 1}" aria-hidden="true">${esc(igual ? n.slice(0, 2) : n[0].toUpperCase())}</span>`;
}
const bolinhas = (s, ids) => `<span class="gente">${ids.map(id => bolinha(s, id)).join('')}</span>`;
const comPessoa = (s, id) => `<span class="com-pessoa">${bolinha(s, id)}<span>${esc(pessoa(s, id))}</span></span>`;
const nomeCartao = c => c.n + ' · Final ' + c.f;
const cartao = (s, id) => s.cards.find(c => c.id === id);
/* Cartões por banco e, no mesmo banco, por responsável: Você primeiro, Sem responsável por último. */
const ordemDoDono = (s, c) => { const i = s.pessoas.findIndex(p => p.id === c.dono); return i < 0 ? s.pessoas.length : i; };
const ordenarCartoes = (s, cards) => cards.slice().sort((a, b) => a.n.localeCompare(b.n, 'pt-BR') || ordemDoDono(s, a) - ordemDoDono(s, b) || a.f.localeCompare(b.f));
const cartoesDaVisao = s => ordenarCartoes(s, s.cards.filter(c => s.visao === 'geral' || c.dono === s.visao));
const cartoesVisiveis = s => cartoesDaVisao(s).filter(c => !s.recorte.includes(c.id));
const daFatura = s => { const ids = cartoesVisiveis(s).filter(c => !c.falhou).map(c => c.id); return s.lancs.filter(l => l.c && ids.includes(l.c)); };
const deFora = s => s.lancs.filter(l => !l.c && (s.visao === 'geral' || l.r.some(p => p[0] === s.visao)));
/* Na aba de uma pessoa, o que é dela em cartões de outras pessoas ou sem responsável. A linha leva só a parte dela, e `inteiro` é o valor da compra. Aqui é só consulta. */
const emOutrosCartoes = s => s.visao === 'geral' || s.conta ? [] : s.lancs.filter(l => { const c = l.c && cartao(s, l.c); return c && c.dono !== s.visao && !c.falhou && !l.oculto && l.r.some(p => p[0] === s.visao); })
  .map(l => Object.assign({}, l, { v: soma(l.r.filter(p => p[0] === s.visao), p => p[1]), inteiro: l.v, itens: undefined, consulta: true }));
/* O grupo à parte da fatura: Pix e outros na Geral e, na aba de uma pessoa, também os outros cartões. */
const PIX = 'Pix e outros';
const grupoDeFora = s => emOutrosCartoes(s).concat(deFora(s));
const nomeDeFora = s => s.visao === 'geral' || s.conta ? PIX : 'Outros cartões e Pix';
const daLista = s => daFatura(s).concat(grupoDeFora(s));
const foraDaFatura = l => !l.c || !!l.consulta;
const filtrando = s => !!(s.busca.trim() || s.cat !== 'todos' || s.origem !== 'tudo');
const semAcento = t => t.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
/* A busca aceita nome ou valor: "64", "64,5" e "R$ 64,50" acham a compra de R$ 64,50. */
function combina(l, busca) {
  const texto = semAcento(busca.trim());
  if (semAcento(l.d).includes(texto)) return true;
  const valor = texto.replace(/r\$|\s/g, '').replace(/^-/, '').replace(/\.(\d{1,2})$/, ',$1').replace(/\./g, '');
  return /^\d+(,\d{0,2})?$/.test(valor) && [l.v, l.inteiro ?? l.v].some(v => campo(Math.abs(v)).replace(/\./g, '').startsWith(valor));
}
/* Na aba de uma pessoa, o filtro deixa só os lançamentos em que ela tem parte. A linha e os subtotais levam a parte dela, e a edição continua na compra inteira. */
const daPessoa = s => s.origem === 'pessoa';
const nomeDoFiltro = s => pessoa(s, s.visao) === 'Você' ? 'Somente meus lançamentos' : 'Somente de ' + pessoa(s, s.visao);
const naLista = (s, l) => !daPessoa(s) || l.consulta ? l : Object.assign({}, l, { v: soma(l.r.filter(p => p[0] === s.visao), p => p[1]), inteiro: l.v });
const somaNaLista = (s, ls) => soma(ls.filter(l => passa(s, l)), l => noTotal(naLista(s, l)));
const passaNaOrigem = (s, l) => daPessoa(s) ? l.r.some(p => p[0] === s.visao) : s.origem === 'tudo' || (s.origem === 'fora') === foraDaFatura(l);
const passa = (s, l) => (s.cat === 'todos' || (s.cat === 'ocultos' ? !!l.oculto : categoria(l) === s.cat)) && passaNaOrigem(s, l) && combina(naLista(s, l), s.busca);
const editavel = (s, l) => !l.consulta && (!s.conta || !!(l.c && cartao(s, l.c).perm === 'edita'));
const podeEditar = (s, l) => !l.oculto && editavel(s, l);
/* A linha oculta só ganha caixa no filtro Ocultos, para nunca se misturar com as visíveis. */
const marcavel = (s, l) => s.cat === 'ocultos' ? !!l.oculto && editavel(s, l) : podeEditar(s, l);
const filtroVazio = { busca: '', cat: 'todos', origem: 'tudo' };

function totais(s) {
  const t = {}, linha = id => t[id] || (t[id] = { fixos: 0, mes: 0, outros: 0, fora: 0 });
  daFatura(s).filter(l => !l.oculto).forEach(l => l.r.forEach(([p, v]) => { linha(p)[categoriaDoGasto(l)] += v; }));
  deFora(s).filter(l => !l.oculto).forEach(l => l.r.forEach(([p, v]) => { linha(p).fora += v; }));
  return s.pessoas.filter(p => t[p.id]).map(p => Object.assign({ id: p.id, n: p.n, total: t[p.id].fixos + t[p.id].mes + t[p.id].outros }, t[p.id]));
}

/* Regra da divisão: partes positivas, em centavos, que somam o valor e ficam com responsáveis distintos. */
function conferirDivisao(m, valor) {
  const a = centavos(m.va), valida = a >= 1 && a <= valor - 1;
  return {
    a, b: valida ? valor - a : null,
    erroValor: valida ? '' : 'Informe um valor entre R$ 0,01 e ' + reais(valor - 1) + '.',
    erroPessoa: m.a === m.b ? 'Escolha duas pessoas diferentes.' : ''
  };
}
/* No parcelado, o valor digitado pode ser o da parcela ou o da compra inteira. Centavos que sobram ficam na primeira parcela. */
function conferirLancamento(m) {
  const v = centavos(m.valor), q = Number(m.qtd), parc = m.onde === 'cartao' && m.t === 'parc', r = {};
  if (!m.desc.trim()) r.erroDesc = 'Escreva uma descrição.';
  if (!(v > 0)) r.erroValor = 'Informe um valor maior que zero.';
  if (parc && !(Number.isInteger(q) && q >= 2 && q <= 48)) r.erroQtd = 'Informe de 2 a 48 parcelas.';
  r.ok = !r.erroDesc && !r.erroValor && !r.erroQtd;
  if (r.ok && parc) {
    r.parcela = m.base === 'total' ? Math.floor(v / q) : v;
    r.total = m.base === 'total' ? v : v * q;
    r.valor = r.total - r.parcela * (q - 1);
  } else if (r.ok) r.valor = v;
  return r;
}

/* ---------- Partes da tela ---------- */
const D = {
  cartao: 'M3 6h18v12H3z M3 10h18 M7 15h4', cal: 'M4 6h16v14H4z M4 10h16 M8 3v4 M16 3v4', atualizar: 'M20 11a8 8 0 0 0-14.9-3 M4 4v4h4 M4 13a8 8 0 0 0 14.9 3 M20 20v-4h-4',
  parcelas: 'M3 10h13v9H3z M3 13.5h13 M6 7h13v9 M9 4h12v9', copiar: 'M9 9h11v11H9z M5 15H4V4h11v1', aviso: 'M12 3l10 18H2z M12 10v4 M12 17.5v.5', mais: 'M12 5v14 M5 12h14', busca: 'M11 4a7 7 0 1 0 0 14a7 7 0 1 0 0-14 M20 20l-4-4',
  filtro: 'M4 6h16 M7 12h10 M10 18h4', fechar: 'M6 6l12 12 M18 6L6 18', ok: 'M5 12l5 5 9-10', chev: 'M6 9l6 6 6-6', desce: 'M12 5v14 M6 13l6 6 6-6', antes: 'M15 6l-6 6 6 6', depois: 'M9 6l6 6-6 6', info: 'M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M12 11v5 M12 8v.5',
  mostrar: 'M2.5 12S6 5 12 5s9.5 7 9.5 7-3.5 7-9.5 7-9.5-7-9.5-7z M12 9a3 3 0 1 0 0 6a3 3 0 1 0 0-6', oculto: 'M3 3l18 18 M10.5 5.2A10 10 0 0 1 12 5c6 0 9.5 7 9.5 7a16 16 0 0 1-3 3.8 M6.5 6.7A15.5 15.5 0 0 0 2.5 12s3.5 7 9.500 7a9.5 9.5 0 0 0 4.5-1.200 M10 10a3 3 0 0 0 4 4', recibo: 'M5 3h14v18l-3-2-2 2-2-2-2 2-2-2-3 2z M9 8h6 M9 12h6',
  lapis: 'M4 20l1-4L16 5l3 3L8 19z M14 7l3 3', olho: 'M2 12s4-6 10-6 10 6 10 6-4 6-10 6S2 12 2 12z M12 9a3 3 0 1 0 0 6a3 3 0 1 0 0-6', carteira: 'M4 7h15v12H4z M4 7l11-3v3 M15 13h4', erro: 'M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M15 9l-6 6 M9 9l6 6',
  config: 'M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z M12 9a3 3 0 1 0 0 6a3 3 0 1 0 0-6', pessoa: 'M10 4a4 4 0 1 0 0 8a4 4 0 1 0 0-8 M3 20c0-4 3-6 7-6 1.5 0 2.8.3 4 .9 M18 14v6 M15 17h6'
};
const ic = (n, cls = 'ic') => `<svg class="${cls}" viewBox="0 0 24 24" aria-hidden="true"><path d="${D[n]}"></path></svg>`;
const at = (nome, v) => v ? ` ${nome}=""` : '';
const dados = o => Object.entries(o).map(([k, v]) => v === undefined ? '' : ` data-${k}="${esc(v)}"`).join('');
const botao = (cls, acao, d, dentro, extra = '') => `<button class="${cls.trim()}" type="button"${dados(Object.assign({ acao }, d))}${extra}>${dentro}</button>`;
const marca = m => m === 'mc' ? '<span class="marca" role="img" aria-label="Mastercard"><svg width="24" height="15" viewBox="0 0 24 15" aria-hidden="true"><circle cx="8.5" cy="7.5" r="6.5" fill="#EB001B"></circle><circle cx="15.5" cy="7.5" r="6.5" fill="#F79E1B" fill-opacity=".88"></circle></svg></span>'
  : m === 'visa' ? '<span class="marca marca-visa">VISA</span>' : m === 'elo' ? '<span class="marca marca-elo">elo</span>' : '';
const escolha = (id, opcoes, atual, d = {}, extra = '') => `<select class="selb" id="${id}"${dados(Object.assign({ k: id }, d))}${extra}>${opcoes.map(([v, r]) => `<option value="${esc(v)}"${at('selected', v === atual)}>${esc(r)}</option>`).join('')}</select>`;
const erro = (id, t) => t ? `<p class="msg err" id="${id}" role="alert">${ic('erro')}<span>${esc(t)}</span></p>` : '';
const invalido = (id, t) => t ? ` aria-invalid="true" aria-describedby="${id}"` : '';
const b = t => `<b style="font-weight: 600">${t}</b>`;
const giro = '<span class="spin"></span>';

function cabecalho(s) {
  const geral = s.tela === 'geral';
  const conta = s.conta ? `<span class="chip chip-topo">${ic('olho')}Conta de ${esc(s.conta.nome)}</span>` : '';
  return `<header class="topo"${at('inert', s.modal)}><div class="wrap">
  <span class="row"><span class="logo">${ic('cartao')}</span><strong class="dsp" style="font-size: 21px">Finny</strong></span>
  <nav class="menu-topo" aria-label="Principal"><a href="${s.conta ? '#conteudo' : GERAL}"${geral ? ' aria-current="page"' : ''}>Geral</a>${s.conta ? '' : `<a href="${CONFIG}"${geral ? '' : ' aria-current="page"'}>Configurações</a>`}</nav>
  <div class="topo-conta">${conta}${botao('btn line sm', 'sair', { k: 'sair' }, 'Sair')}</div>
</div></header>`;
}

/* Setas com o mês das compras no meio. Sem mês para abrir, a seta fica desabilitada. */
function trocaDeMes(s) {
  const seta = (n, rotulo) => {
    const mes = somarMes(s.mes, n), quadro = !s.conta && QUADROS[mes], nome = `${rotulo}${quadro ? ': ' + nomeDoMes(mes) : ''}`, icone = ic(n < 0 ? 'antes' : 'depois');
    return quadro ? `<a class="btn sm" href="${quadro}" aria-label="${nome}" title="${nome}">${icone}</a>` : `<button class="btn sm" type="button" disabled="" aria-label="${nome}">${icone}</button>`;
  };
  return `<div class="mes-atual" role="group" aria-label="Mês das compras">${seta(-1, 'Mês anterior')}<span class="mes-nome"><strong>${maiuscula(mesDe(s))}</strong><span class="mut">vence em ${nomeDoMes(somarMes(s.mes, 1))}</span></span>${seta(1, 'Próximo mês')}</div>`;
}

function navegacao(s) {
  const donos = s.pessoas.filter(p => s.cards.some(c => c.dono === p.id));
  const ligados = cartoesDaVisao(s), vis = cartoesVisiveis(s), aberto = !!(s.menu && s.menu.q === 'cartoes');
  const pop = !aberto ? '' : `<div class="quem-menu cartoes-menu" role="group" aria-label="Cartões que aparecem">${ligados.map(c => `<label class="opt"><input class="cb" type="checkbox" data-muda="recorte" data-id="${c.id}" data-k="rec-${c.id}"${at('checked', !s.recorte.includes(c.id))}${at('disabled', vis.length === 1 && vis[0] === c)}><span class="mini-b b-${c.b}"></span><span class="tn">${nomeCartao(c)}</span></label>`).join('')}<div class="quem-linha"></div>${botao('opt nova', 'todos-cartoes', { k: 'todos-cartoes' }, 'Mostrar todos os cartões', at('disabled', vis.length === ligados.length))}</div>`;
  const recorte = `<div class="cartoes-filtro">${botao('btn sm', 'menu', { q: 'cartoes', id: 'cartoes', k: 'cartoes' }, `${ic('filtro')}${vis.length === ligados.length ? 'Todos os cartões' : `${vis.length} de ${ligados.length} cartões`}`, ` aria-expanded="${aberto}"${at('disabled', ligados.length < 2)}`)}${pop}</div>`;
  return `<div class="resumo-navegacao"><div class="resumo-filtro resumo-filtro-mes"><span class="resumo-filtro-label">Mês</span>${trocaDeMes(s)}</div><div class="resumo-filtro resumo-filtro-visao"><span class="resumo-filtro-label" id="rot-visao">Visão dos cartões</span><div class="resumo-abas" role="group" aria-labelledby="rot-visao">${[{ id: 'geral', n: 'Geral' }].concat(donos).map(p => botao('btn sm', 'visao', { v: p.id, k: 'visao-' + p.id }, esc(p.n), s.visao === p.id ? ' aria-current="true"' : '')).join('')}${recorte}</div></div></div>`;
}

/* Na aba de uma pessoa com todos os cartões, Outros cartões e Pix entra no total e na parte dela. Com só alguns cartões, o total fica com eles. */
const somaDeFora = s => s.visao === 'geral' || s.conta || cartoesVisiveis(s).length !== cartoesDaVisao(s).length || cartoesVisiveis(s).every(c => c.falhou) ? 0
  : soma(grupoDeFora(s).filter(l => !l.oculto), l => soma(l.r.filter(p => p[0] === s.visao), p => p[1]));
/* Na visão de uma pessoa, o cartão da fatura mostra só o essencial: título, hora da leitura, valor e quanto é de cada um. */
function blocos(s) {
  const aParte = somaDeFora(s);
  const focada = s.visao !== 'geral';
  const f = daFatura(s), fora = deFora(s), cards = cartoesVisiveis(s), faltam = cards.filter(c => c.falhou), total = soma(f, noTotal), ocultos = f.concat(fora).filter(l => l.oculto);
  const parcial = faltam.length > 0, nada = parcial && faltam.length === cards.length, recorte = cartoesDaVisao(s).length !== cards.length;
  const fechada = cards.length > 0 && cards.every(c => c.fechou);
  const comLanc = new Set(f.map(l => l.c)).size;
  const titulo = fechada ? 'Faturas fechadas' : 'Faturas em aberto';
  const chip = nada ? '' : parcial ? '<span class="chip">Subtotal parcial</span>' : recorte ? '<span class="chip">Recorte de cartões</span>' : '';
  const sinc = s.leitura === 'atualizando' ? giro + 'Atualizando dados do banco…' : nada ? 'Última tentativa ' + s.hora : 'Dados do banco: ' + s.hora;
  const daVisao = soma(s.lancs.filter(l => l.c && cartoesDaVisao(s).some(c => c.id === l.c && !c.falhou)), noTotal);
  const pe = nada ? 'Nenhum lançamento recebido do banco'
    : parcial ? `${lancs(f.length)} · recebidos ${cards.length - faltam.length} de ${cards.length} cartões`
    : recorte ? `${lancs(f.length)} em ${plural(cards.length, 'cartão', 'cartões')}<br>${reais(daVisao)} em todos os cartões`
    : `${lancs(f.length)} em ${comLanc} de ${plural(cards.length, 'cartão', 'cartões')}`;
  const atualizar = s.conta ? '' : botao('btn hghost ib', 'atualizar', { k: 'atualizar' }, ic('atualizar'), ` aria-label="Atualizar dados do banco" title="Atualizar dados do banco"${at('disabled', s.leitura === 'atualizando')}`);
  const leitura = focada && !nada && s.leitura !== 'atualizando' ? `<span class="tn" title="${sinc}"><span class="vis">${sinc}</span><span aria-hidden="true">${s.hora}</span></span>` : sinc;
  const detalhe = !focada ? pe : recorte ? reais(daVisao) + ' em todos os cartões' : '';
  const nota = `<p class="gasto-limite">${lancs(fora.length)}, à parte da fatura</p>`;
  const blocoFora = focada || !fora.length ? '' : `<section class="card gastos" aria-label="Pix e outros">${gastoComPix(PIX, fora, soma(fora, noTotal), nota)}</section>`;
  return `<div class="blocos${blocoFora ? '' : ' um'}"><section class="hero bloco${focada ? ' da-pessoa' : ''}" aria-label="${titulo}"><div class="bl-topo"><h2>${titulo}</h2>${chip}<div class="bl-dados"><p class="bl-sinc" role="status">${leitura}${atualizar}</p>${detalhe ? `<span>${detalhe}</span>` : ''}</div></div><div class="bl-pe"><span class="dsp tn bl-valor${nada ? ' bl-texto' : ''}">${nada ? 'Total indisponível' : reais(total + aParte)}</span>${nada ? '' : botao('btn gold', 'copiar', { k: 'copiar' }, ic('copiar') + 'Copiar resumo', ` title="Copia a fatura, os totais e ${nomeDeFora(s)}"`)}</div>${ocultos.length ? `<p class="bl-ocultos tn">${plural(ocultos.length, 'oculto', 'ocultos')} · ${reais(soma(ocultos, l => l.v))} fora do total ${botao('ver', 'mostrar-ocultos', { k: 'mostrar-ocultos' }, 'Mostrar todos')}</p>` : ''}${focada ? totaisNoCartao(s) : ''}</section>${blocoFora}</div>`;
}

/* Quanto é de cada um, dentro do cartão da fatura. Primeiro a pessoa da visão, depois do maior valor para o menor.
   Cabem quatro colunas. Com mais gente, a última soma o resto e abre um balão com o ponteiro ou com um toque. */
const COLUNAS_NO_CARTAO = 4;
function totaisNoCartao(s) {
  const t = totais(s).map(x => x.id === s.visao ? { ...x, total: x.total + somaDeFora(s) } : x).filter(x => x.total).sort((a, b) => (b.id === s.visao) - (a.id === s.visao) || b.total - a.total);
  if (t.length < 2) return '';
  const visiveis = t.length <= COLUNAS_NO_CARTAO ? t : t.slice(0, COLUNAS_NO_CARTAO - 1), resto = t.slice(visiveis.length);
  const coluna = x => `<div><dt>${esc(x.n)}</dt><dd class="tn">${reais(x.total)}</dd></div>`;
  return `<div class="totais-no-cartao" id="totais" role="group" aria-label="Totais"><dl class="c${Math.min(t.length, COLUNAS_NO_CARTAO)}">${visiveis.map(coluna).join('')}${resto.length ? totaisDoResto(s, resto) : ''}</dl></div>`;
}
function totaisDoResto(s, resto) {
  const aberto = !!(s.menu && s.menu.q === 'resto'), total = reais(soma(resto, x => x.total));
  const abrir = botao('resto-botao', 'menu', { q: 'resto', id: 'resto', k: 'resto' }, `Mais ${resto.length}${ic('chev', 'chev')}`, ` aria-expanded="${aberto}" aria-controls="balao-resto" aria-label="Mais ${plural(resto.length, 'pessoa', 'pessoas')}: ${total}"`);
  return `<div class="resto${aberto ? ' aberto' : ''}"><dt>${abrir}</dt><dd class="tn">${total}</dd><dd class="balao" id="balao-resto"><ul>${resto.map(x => `<li><span>${esc(x.n)}</span><strong class="tn">${reais(x.total)}</strong></li>`).join('')}</ul></dd></div>`;
}

const alerta = (cls, texto, acao = '', papel = 'status') => `<div class="alert a-${cls}" role="${papel}">${ic(cls === 'info' ? 'info' : cls === 'ok' ? 'ok' : 'aviso')}<span class="grow">${texto}</span>${acao}</div>`;

function avisos(s) {
  const x = [], cards = cartoesVisiveis(s), faltam = cards.filter(c => c.falhou), todos = cartoesDaVisao(s);
  const novo = cards.find(c => !c.dono && c.novo), lendo = s.leitura === 'atualizando';
  if (s.erroSalvar) x.push(alerta('err', `${b('A edição não foi salva.')} ${esc(s.erroSalvar)}`, botao('btn line sm', 'tentar-salvar', { k: 'tentar-salvar' }, 'Tentar de novo'), 'alert'));
  if (faltam.length) {
    const nada = faltam.length === cards.length, tentar = s.conta ? '' : botao('btn line sm', 'atualizar', { k: 'tentar' }, lendo ? giro + 'Tentando…' : 'Tentar de novo', at('disabled', lendo));
    x.push(nada ? alerta('err', `${b('Não deu para carregar a fatura de ' + mesDe(s) + '.')} O banco não respondeu. Isso não quer dizer fatura zerada. As edições que você já salvou continuam guardadas.`, tentar, 'alert')
      : alerta('warn', `${b('Faltam lançamentos de ' + lista(faltam.map(nomeCartao)) + '.')} O banco não entregou ${faltam.length === 1 ? 'esse cartão' : 'esses cartões'}. O que já chegou continua na lista, com suas edições.`, tentar, 'alert'));
  }
  if (todos.length !== cards.length) x.push(alerta('info', `${b(`Você está vendo ${cards.length} de ${todos.length} cartões.`)} ${lista(todos.filter(c => !cards.includes(c)).map(nomeCartao))} ${todos.length - cards.length === 1 ? 'ficou' : 'ficaram'} fora do recorte. ${s.visao === 'geral' ? 'A lista e Totais' : 'Os valores e a lista'} usam só os cartões marcados.`, botao('btn line sm', 'todos-cartoes', { k: 'voltar-todos' }, 'Mostrar todos os cartões')));
  if (novo && !s.conta && !faltam.length) x.push(alerta('warn', `${b('Cartão novo: ' + nomeCartao(novo) + '.')} As compras dele já entram como ${b('Você')}. Falta dizer quem é o responsável pelo cartão.`, `<a class="btn line sm" href="${CONFIG}">Definir em Configurações</a>`));
  if (s.conta) { const ed = cards.filter(c => c.perm === 'edita'); x.push(alerta('info', `${b(plural(s.cards.length, 'cartão compartilhado', 'cartões compartilhados') + ' por ' + s.conta.dono + '.')} ${ed.length ? `Você pode ajustar os lançamentos de ${lista(ed.map(nomeCartao))}. ${ed.length < cards.length ? 'O resto é somente leitura.' : ''}` : 'Seu acesso é somente leitura: dá para consultar e filtrar, sem alterar.'}`)); }
  return x.join('');
}

/* Um gasto com nome, valor e, se houver, uma ação ao lado do nome e um detalhe embaixo. */
function gasto(nome, valor, aoLado = '', detalhe = '') {
  return `<div class="gasto"><div class="gasto-topo"><h2>${nome}</h2>${aoLado}</div><span class="dsp tn gasto-valor">${reais(valor)}</span>${detalhe}</div>`;
}
/* Pix e outros na Geral, Outros cartões e Pix nas abas de pessoa. O Ver desce até o grupo na lista. */
function gastoComPix(nome, fora, valor, detalhe) {
  const ver = fora.length ? botao('ver', 'ver-pix', { k: 'ver-pix' }, 'Ver' + ic('desce'), ` aria-label="Ver os lançamentos de ${nome}"`) : '';
  return gasto(nome, valor, ver, detalhe);
}
/* O que a coluna não mostra por categoria: os estornos já descontados e a parte em outros cartões. */
function contasDoLimite(s) {
  const c = { fixos: { outros: 0, estornos: 0 }, mes: { outros: 0, estornos: 0 } };
  daFatura(s).filter(l => !l.oculto && l.t === 'est').forEach(l => l.r.filter(([p]) => p === s.visao).forEach(([, v]) => { c[categoriaDoGasto(l)].estornos += v; }));
  emOutrosCartoes(s).filter(l => c[categoriaDoGasto(l)]).forEach(l => { c[categoriaDoGasto(l)].outros += l.v; });
  return c;
}
/* Os gastos da pessoa em uma faixa só. Barra e valor disponível aparecem na categoria que tem limite. */
function gastos(s) {
  if (s.visao === 'geral') return '';
  const lim = s.limites[s.visao] || {}, fora = grupoDeFora(s), outros = soma(emOutrosCartoes(s), l => l.v);
  const eu = totais(s).find(t => t.id === s.visao) || { fixos: 0, mes: 0, fora: 0 };
  const conta = contasDoLimite(s), categoria = (nome, valor, limite, id) => limite ? gasto(nome, valor, ...usoDoLimite(s, nome, valor, limite, id, conta[id])) : gasto(nome, valor);
  return `<section class="card gastos" aria-label="Gastos de ${pessoa(s, s.visao)}">${categoria('Parcelados e recorrentes', eu.fixos, lim.fixos, 'fixos')}${categoria('Compras do mês', eu.mes, lim.mes, 'mes')}${gastoComPix(nomeDeFora(s), fora, eu.fora + outros)}</section>`;
}
const contaDoLimite = (nome, saldo, id, aberto, linhas) => `<div class="conta-limite${aberto ? ' aberto' : ''}">${botao('resto-botao', 'menu', { q: 'limite', id, k: 'limite-' + id }, saldo + ic('chev', 'chev'), ` aria-expanded="${aberto}" aria-controls="conta-${id}"`)}<div class="balao" id="conta-${id}"><dl>${linhas.map(([r, v]) => `<div><dt>${r}</dt><dd class="${v < 0 ? 'neg' : ''}">${reais(v)}</dd></div>`).join('')}</dl></div></div>`;
/* Etiqueta só no alerta, barra e quanto sobra. Com estornos ou compras em outros cartões, a conta abre em um balão. */
function usoDoLimite(s, nome, coluna, limite, id, { outros = 0, estornos = 0 } = {}) {
  const valor = coluna + outros, explica = outros || estornos, aberto = !!(s.menu && s.menu.q === 'limite' && s.menu.id === id);
  const pct = Math.round(valor / limite * 100), cheia = Math.min(100, pct), passou = valor > limite;
  const [estado, etiqueta] = passou ? ['estourou', '<span class="chip c-err">Estourou</span>'] : pct >= 90 ? ['quase', '<span class="chip c-warn">Quase no limite</span>'] : ['dentro', ''];
  const saldo = `<strong>${reais(Math.abs(limite - valor))} ${passou ? 'acima' : 'disponível'}</strong>`;
  return [etiqueta, `<div class="bar" role="meter" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${cheia}" aria-label="${nome}: ${pct}% do limite"><div style="width: ${cheia}%"></div></div><div class="gasto-limite ${estado} tn">${explica ? contaDoLimite(nome, saldo, id, aberto, [['Compras', coluna - estornos], estornos && ['Estornos', estornos], outros && ['Em outros cartões', outros], ['Conta no limite', valor]].filter(Boolean)) : saldo}<span>de ${reais(limite)}</span></div>`];
}

function quadroTotais(s) {
  const t = totais(s), cards = cartoesVisiveis(s), parcial = cards.some(c => c.falhou), nada = parcial && cards.every(c => c.falhou), recorte = cards.length !== cartoesDaVisao(s).length;
  const cols = [['fixos', 'Parcelados e recorrentes'], ['mes', 'Compras do mês'], ['outros', 'Encargos']].filter(([k]) => t.some(x => x[k])).concat(nada ? [] : [['total', 'Total das faturas']], t.some(x => x.fora) ? [['fora', 'Pix e outros']] : []);
  const cel = (k, r, v) => `<td role="cell" class="valor${k === 'fora' ? ' col-fora' : ''}${v < 0 ? ' neg' : ''}${v || k === 'total' ? '' : ' nada'}" data-r="${r}">${v ? (k === 'total' || k === 'fora' ? `<strong>${reais(v)}</strong>` : reais(v)) : k === 'total' ? reais(0) : '—'}</td>`;
  const rodape = nada ? 'Total' : parcial ? 'Subtotal parcial' : recorte ? 'Total do recorte' : 'Total';
  const semBase = 'Sem lançamentos recebidos, não dá para calcular quanto cabe a cada um nas faturas.';
  const corpo = t.length ? `${nada ? `<p class="resumo-vazio mut">${semBase}</p>` : ''}<table class="resumo-tabela empilha" role="table" aria-label="Totais por responsável"><thead role="rowgroup"><tr role="row"><th role="columnheader" scope="col">Responsável</th>${cols.map(([k, r]) => `<th role="columnheader" scope="col" class="valor${k === 'fora' ? ' col-fora' : ''}">${r}</th>`).join('')}</tr></thead><tbody role="rowgroup">${t.map(x => `<tr role="row" data-k="tot-${x.id}"><th role="rowheader" scope="row">${comPessoa(s, x.id)}</th>${cols.map(([k, r]) => cel(k, r, x[k])).join('')}</tr>`).join('')}</tbody><tfoot role="rowgroup"><tr role="row"><th role="rowheader" scope="row">${rodape}</th>${cols.map(([k, r]) => cel(k, r, soma(t, x => x[k]))).join('')}</tr></tfoot></table>`
    : `<p class="resumo-vazio mut">${parcial ? semBase : 'Nenhum lançamento neste vencimento. Total de R$ 0,00.'}</p>`;
  return `<section class="card resumo-secao" id="totais" aria-label="Totais"><div class="row resumo-titulo"><h2 class="dsp titulo-secao grow">Totais</h2></div>${corpo}</section>`;
}

/* Quanto as duas próximas faturas aliviam. Conta só a parte da pessoa, também em cartões de outras pessoas. Some com tudo fechado. */
function ultimasParcelas(s) {
  const cards = cartoesVisiveis(s), recorte = cards.length !== cartoesDaVisao(s).length;
  if (s.visao === 'geral' || cards.every(c => c.fechou)) return '';
  const visiveis = new Set((recorte ? cards : s.cards).filter(c => !c.falhou).map(c => c.id));
  const minhas = s.lancs.filter(l => l.t === 'parc' && !l.oculto && visiveis.has(l.c)).map(l => {
    const [n, de] = l.p.split('/').map(Number);
    return { l, faltam: de - n, v: soma(l.r.filter(p => p[0] === s.visao), p => p[1]) };
  }).filter(x => x.v > 0);
  const grupos = [0, 1].map(n => ({ termina: nomeDoMes(somarMes(s.mes, n)), alivia: nomeDoMes(somarMes(s.mes, n + 1)), itens: minhas.filter(x => x.faltam === n).sort((a, z) => z.v - a.v) })).filter(g => g.itens.length);
  if (!grupos.length) return '';
  const total = g => `<strong class="tn">${reais(soma(g.itens, x => x.v))}</strong>`;
  const frase = grupos.map((g, i) => i ? `${g.alivia} mais ${total(g)}` : `${g.alivia} alivia ${total(g)}`).join(', ');
  const corpo = !s.ultimas ? '' : `<div class="ultimas-grupos" id="ultimas-grupos">${grupos.map(g => `<section aria-label="Terminam em ${g.termina}"><h3>Terminam em ${g.termina}</h3><ul>${g.itens.map(x => `<li><span>${esc(x.l.d)}</span><span class="tn">${reais(x.v)}</span></li>`).join('')}</ul></section>`).join('')}</div>`;
  return `<section class="card ultimas" aria-label="Últimas parcelas">${botao('ultimas-abre', 'ultimas', { k: 'ultimas' }, `<span><b>Últimas parcelas:</b> ${frase}</span>${ic('chev', 'chev')}`, ` aria-expanded="${!!s.ultimas}"${s.ultimas ? ' aria-controls="ultimas-grupos"' : ''}`)}${corpo}</section>`;
}


/* Digitar no menu filtra as pessoas. O nome que ainda não existe vira Criar “nome”, que cadastra e já atribui. */
const campoDePessoa = texto => `<input class="inp menu-busca" data-k="menu-busca" data-muda="menu-busca" placeholder="Buscar ou criar" aria-label="Buscar ou criar responsável" autocomplete="off" value="${esc(texto)}">`;
const pessoasQueCombinam = (s, texto) => s.pessoas.filter(p => semAcento(p.n).includes(semAcento(texto.trim())));
const criarPessoa = (s, texto, acao, d) => {
  const nome = texto.trim();
  return !nome || s.conta || s.pessoas.some(p => semAcento(p.n) === semAcento(nome)) ? '' : botao('opt criar', acao, { ...d, v: nome, k: 'criar-dono' }, `${ic('mais')}<span>Criar “${esc(nome)}”</span>`, ' role="menuitem"');
};
/* Menu da célula Responsável: escolher, criar, dividir, editar e desfazer. */
function menuResponsavel(s, l) {
  const item = (acao, d, r, cls = '') => botao('opt ' + cls, acao, Object.assign({ id: l.id, k: acao + '-' + (d.v || '') }, d), r, ' role="menuitem"');
  const linha = '<div class="quem-linha" role="separator"></div>';
  if (l.r.length === 2) return `<div class="quem-menu" role="menu" aria-label="Divisão de ${esc(l.d)}"><div class="quem-partes" role="presentation">${l.r.map(([p, v]) => `<div>${comPessoa(s, p)}<strong class="tn">${reais(v)}</strong></div>`).join('')}</div>${linha}${item('editar-divisao', {}, 'Editar divisão')}${item('desfazer-divisao', {}, 'Desfazer divisão', 'desfazer')}</div>`;
  const dono = l.r[0][0], texto = s.menu && s.menu.t || '', achadas = pessoasQueCombinam(s, texto);
  return `<div class="quem-menu" role="menu" aria-label="Responsável por ${esc(l.d)}">${campoDePessoa(texto)}${achadas.map(p => botao('opt', 'atribuir', { id: l.id, v: p.id, k: 'atribuir-' + p.id }, comPessoa(s, p.id) + (p.id === dono ? ic('ok', 'ck') : ''), ` role="menuitemradio" aria-checked="${p.id === dono}"`)).join('')}${criarPessoa(s, texto, 'criar-dono', { id: l.id })}${!l.itens && l.v > 1 && achadas.some(p => p.id !== dono) ? linha + achadas.filter(p => p.id !== dono).map(p => item('dividir', { v: p.id }, 'Dividir com ' + esc(p.n === 'Você' ? 'você' : p.n))).join('') : ''}</div>`;
}

/* Quem paga: a bolinha de cada pessoa e o nome. No celular a compra dividida diz só Dividida, e o nome completo fica no rótulo do botão. */
function celulaResponsavel(s, l) {
  const ids = l.r.map(p => p[0]), nomes = lista(ids.map(id => pessoa(s, id)));
  const texto = ids.length > 1 ? `<span class="so-largo">${esc(nomes)}</span><span class="so-celular">Dividida</span>` : esc(nomes);
  if (!podeEditar(s, l)) return soLeitura(s, ids, texto);
  const aberto = !!(s.menu && s.menu.q === 'resp' && s.menu.id === l.id);
  return `<div class="quem">${botao('selb', 'menu', { q: 'resp', id: l.id, k: 'resp-' + l.id }, `${bolinhas(s, ids)}<span class="v">${texto}</span>${ic('chev', 'chev')}`, ` aria-haspopup="menu" aria-expanded="${aberto}" aria-label="Responsável por ${esc(l.d)}: ${esc(nomes)}"`)}${aberto ? menuResponsavel(s, l) : ''}</div>`;
}
const soLeitura = (s, ids, texto) => `<span class="so-le">${bolinhas(s, ids)}<span>${texto}</span></span>`;
const ALCANCE_DO_TIPO = l => l.c ? 'Vale só para esta compra.' : 'Vale só para este lançamento.';
const rotuloTipo = l => l.t === 'parc' ? 'Parcela ' + l.p : l.t === 'est' ? 'Estorno' + (l.p ? ' ' + l.p : '') : TIPOS[l.t];
/* Coluna do tipo: botão com menu na compra comum e etiqueta em parcela, estorno, encargo ou somente leitura. */
const etiquetaTipo = l => `<span class="chip tipo tipo-${l.t}">${rotuloTipo(l)}</span>`;
function celulaTipo(s, l) {
  if (!podeEditar(s, l) || !['mes', 'rec'].includes(l.t)) return etiquetaTipo(l);
  const aberto = !!(s.menu && s.menu.q === 'tipo' && s.menu.id === l.id);
  return `<div class="quem quem-tipo tipo tipo-${l.t}">${botao('selb', 'menu', { q: 'tipo', id: l.id, k: 'tipo-' + l.id }, `<span class="v">${TIPOS[l.t]}</span>${ic('chev', 'chev')}`, ` aria-haspopup="menu" aria-expanded="${aberto}" aria-label="Tipo de ${esc(l.d)}: ${TIPOS[l.t]}"`)}${aberto ? `<div class="quem-menu" role="menu" aria-label="Tipo de ${esc(l.d)}">${['mes', 'rec'].map(t => botao('opt', 'mudar-tipo', { id: l.id, v: t, k: 'mudar-' + t }, TIPOS[t] + (t === l.t ? ic('ok', 'ck') : ''), ` role="menuitemradio" aria-checked="${t === l.t}"`)).join('')}<div class="quem-linha" role="separator"></div><div class="alcance" role="presentation"><span class="mut">${ALCANCE_DO_TIPO(l)}</span></div></div>` : ''}</div>`;
}
/* Tipo e responsável: duas colunas na tela larga, lado a lado embaixo do nome no celular. */
const campos = (tipo, resp, cls = '') => `<div class="lanc-campos"><div class="lanc-tipo">${tipo}</div><div class="lanc-resp${cls}">${resp}</div></div>`;

function menuLote(s) {
  return `<div class="quem-menu" role="menu" aria-label="Atribuir a seleção">${campoDePessoa(s.menu.t || '')}${pessoasQueCombinam(s, s.menu.t || '').map(p => botao('opt', 'atribuir-lote', { v: p.id, k: 'lote-' + p.id }, comPessoa(s, p.id), ' role="menuitem"')).join('')}${criarPessoa(s, s.menu.t || '', 'criar-dono', {})}</div>`;
}

/* A data já está em destaque à esquerda. A linha só repete o texto quando ele diz algo a mais. */
const meta = l => [/^\d{2}\/\d{2}(\/\d{4})?$/.test(l.q) ? '' : l.q, l.info].filter(Boolean).join(' · ');

/* Compra com parcelas e estornos no mesmo vencimento. Abre sozinha enquanto há um estorno a confirmar. */
/* A seleção, o responsável e a ocultação valem para a compra inteira e ficam na linha principal. */
const estornoAConfirmar = l => l.itens.some(i => i.falta);
function compraAgrupada(s, l, data) {
  const aberta = estornoAConfirmar(l) ? s.aberta !== 'fechada-' + l.id : s.aberta === l.id, contam = l.itens.filter(i => !i.falta), est = contam.filter(i => i.t === 'est').length;
  const item = i => `<li class="lanc item-compra${i.falta ? ' estorno-a-confirmar' : ''}" data-k="i-${i.id}"><div class="lanc-nome"><span class="lancamento-nome">${esc(i.d)}</span>${i.manual ? ' <span class="chip chip-mini">Manual</span>' : ''}<div class="mut lancamento-info">${i.falta ? 'O banco ainda não enviou este crédito. Se ele já aparece na sua fatura, confirme para descontar do total.' : 'Compra ' + l.q}</div>${i.manual ? botao('btn ghost sm', 'desfazer-ajuste', { id: l.id, v: i.id, k: 'ajuste-' + i.id }, 'Desfazer') : ''}</div><span class="lanc-valor tn${i.v < 0 && !i.falta ? ' neg' : ''}">${reais(i.v)}</span>${campos(etiquetaTipo(i), i.falta ? botao('btn dark sm', 'confirmar-ajuste', { id: l.id, v: i.id, k: 'ajuste-' + i.id }, 'Confirmar') : soLeitura(s, l.r.map(p => p[0]), esc(lista(l.r.map(p => pessoa(s, p[0]))))))}</li>`;
  return `<li class="lanc compra-agrupada${l.oculto ? ' oculto' : ''}" data-k="l-${l.id}">${data}${caixaDaLinha(s, l)}<div class="lanc-nome">${botao('lancamento-nome', 'abrir-compra', { id: l.id, k: 'nome-' + l.id }, ic('chev', 'chev') + esc(l.d), ` aria-expanded="${aberta}"`)}<div class="mut lancamento-info">${plural(contam.length - est, 'parcela', 'parcelas')} · ${plural(est, 'estorno', 'estornos')}</div>${foraDoTotal(l)}</div><span class="lanc-valor tn${l.v < 0 ? ' neg' : ''}">${reais(l.v)}</span>${campos('', celulaResponsavel(s, l))}${aberta ? `<ul class="itens-compra">${l.itens.map(item).join('')}</ul>` : ''}</li>`;
}
function ajustarEstorno(s, d, falta) {
  const l = achar(s, d.id), i = l.itens.find(x => x.id === d.v);
  i.falta = falta; i.manual = !falta; l.v += falta ? -i.v : i.v; l.r = [[l.r[0][0], l.v]]; s.aberta = l.id;
  return 'ajuste-' + i.id;
}

const caixaDaLinha = (s, l) => marcavel(s, l) ? `<label class="cb-area"><input class="cb" type="checkbox" data-muda="sel" data-id="${l.id}" data-k="sel-${l.id}"${at('checked', s.sel.includes(l.id))} aria-label="Selecionar ${esc(l.d)}"></label>` : '';
const foraDoTotal = l => l.oculto ? `<div class="lancamento-info fora-do-total">${ic('oculto')}<span>Fora do total</span>${botao('btn line sm', 'mostrar-ocultos', { id: l.id, k: 'mostrar-' + l.id }, 'Mostrar', ` aria-label="Mostrar ${esc(l.d)} no total"`)}</div>` : '';

/* A compra em outro cartão diz o valor inteiro, quando a pessoa só tem uma parte, e de qual cartão ela é. */
const compraInteira = l => (l.inteiro ?? l.v) === l.v ? '' : `<div class="mut lancamento-info tn"><span>Compra de <strong style="font-weight: 600; color: var(--cor-forte)">${reais(l.inteiro)}</strong></span></div>`;
const origemDaParte = (s, l) => `${compraInteira(l)}<div class="mut lancamento-info tn">${nomeCartao(cartao(s, l.c))}</div>`;
/* `data` é a data em destaque, vazia quando a linha de cima já mostra o mesmo dia. */
function linhaLancamento(s, l, data = '') {
  if (l.itens) return compraAgrupada(s, l, data);
  const classes = ['lanc', l.oculto && 'oculto', l.novo && 'recem'].filter(Boolean).join(' ');
  return `<li class="${classes}" data-k="l-${l.id}">${data}${caixaDaLinha(s, l)}<div class="lanc-nome"><span class="lancamento-nome">${esc(l.d)}</span>${l.manual ? ' <span class="chip chip-mini">Manual</span>' : ''}${l.consulta ? origemDaParte(s, l) : compraInteira(l)}${l.consulta ? '' : meta(l) ? `<div class="mut lancamento-info tn">${esc(meta(l))}</div>` : ''}${foraDoTotal(l)}${l.confirmada && !l.consulta ? `<div class="mut lancamento-info">Você confirmou que é desta fatura. ${botao('btn ghost sm', 'responder-vencimento', { id: l.id, v: '', k: 'venc-' + l.id }, 'Desfazer')}</div>` : ''}</div><span class="lanc-valor tn${l.v < 0 ? ' neg' : ''}">${reais(l.v)}</span>${campos(celulaTipo(s, l), celulaResponsavel(s, l))}</li>`;
}

/* Compras que o banco enviou sem dizer em qual fatura entram. Ficam fora do total até a resposta. */
function perguntas(s) {
  const cards = cartoesVisiveis(s), xs = s.semVencimento.filter(x => cards.some(c => c.id === x.c)).sort((a, z) => !!a.outra - !!z.outra);
  if (!xs.length) return '';
  const falta = xs.some(x => !x.outra), responder = (x, v, r, cls, k) => botao(cls + ' sm', 'responder-vencimento', { id: x.id, v, k: k || undefined }, r);
  const linha = x => `<li class="pergunta${x.outra ? ' respondida' : ''}" data-k="p-${x.id}"><div class="grow"><strong>${esc(x.d)}</strong><span class="mut tn">${[x.q, nomeCartao(cartao(s, x.c)), x.p && 'Parcela ' + x.p].filter(Boolean).join(' · ')}</span></div><strong class="tn">${reais(x.v)}</strong><div class="respostas" role="group" aria-label="${esc(x.d)}">${x.outra ? `<span class="mut">De outra fatura</span>${responder(x, '', 'Desfazer', 'btn line', 'resposta-' + x.id)}` : responder(x, '1', 'É desta fatura', 'btn dark', 'resposta-' + x.id) + responder(x, '0', 'É de outra', 'btn line')}</div></li>`;
  return `<section class="card perguntas" aria-label="Compras sem vencimento"><h2 class="dsp titulo-secao">${falta ? `Entram na fatura de ${mesDe(s)} de ${s.mes.slice(0, 4)}?` : 'Compras de outra fatura'}</h2><p class="mut">${falta ? 'O banco não informou o vencimento destas compras. Elas ficam fora do total até você responder.' : 'Você marcou estas compras como de outra fatura. Elas estão fora do total.'}</p><ul>${xs.map(linha).join('')}</ul></section>`;
}

/* ---------- Data em destaque ---------- */
/* Dia da compra. Da compra antiga, de outro ano, o mês leva o ano junto. */
function dataDoLancamento(s, l) {
  const data = /(\d{2})\/(\d{2})(?:\/(\d{4}))?/.exec(l.q || '');
  if (!data) return null;
  const mes = Number(data[2]), [ano, mesDaFatura] = s.mes.split('-').map(Number);
  return new Date(data[3] ? Number(data[3]) : ano - (mes > mesDaFatura ? 1 : 0), mes - 1, Number(data[1]));
}
function dataEmDestaque(s, dia) {
  if (!dia) return '<span class="data"></span>';
  const mes = MESES[dia.getMonth()], ano = dia.getFullYear();
  return `<span class="data" title="${dia.getDate()} de ${mes} de ${ano}"><b class="tn">${dia.getDate()}</b><span>${mes.slice(0, 3)}${ano === Number(s.mes.slice(0, 4)) ? '' : ' ' + String(ano).slice(2)}</span></span>`;
}
/* Da segunda parcela em diante a compra é antiga, então ela fica no fim da lista. A primeira fica no dia da compra. */
const ehParcela = l => !!(l.c && (l.itens || (l.p && !l.p.startsWith('1/'))));
/* Uma lista só. Compras primeiro, do dia mais recente ao mais antigo e, no mesmo dia, do maior valor para o menor. Parcelas no fim, na mesma ordem, pela data da compra. Sem data, por último. */
function ordenarLancamentos(s, ls) {
  const dia = l => { const d = dataDoLancamento(s, l); return d ? d.getTime() : 0; };
  return ls.slice().sort((a, z) => ehParcela(a) - ehParcela(z) || dia(z) - dia(a) || z.v - a.v);
}
/* A data aparece uma vez por dia nas compras e em toda parcela. */
function linhasDaLista(s, ls) {
  let anterior;
  return ls.map(l => {
    const d = dataDoLancamento(s, l), repete = !ehParcela(l) && d && anterior === d.getTime();
    anterior = d && d.getTime();
    const linha = linhaLancamento(s, l, repete ? '' : dataEmDestaque(s, d));
    return repete ? linha.replace('class="lanc', 'class="lanc mesmo-dia') : linha;
  });
}

/* ---------- Painel do banco ---------- */
const NO_COMECO = 10;
const lancsDoCartao = (s, c) => c.falhou ? [] : s.lancs.filter(l => l.c === c.id);
const aConfirmar = ls => ls.filter(l => l.itens && estornoAConfirmar(l)).length;
const valorDoCartao = (s, c) => soma(lancsDoCartao(s, c), noTotal);
/* O cartão sem lançamentos fica só no filtro e em Configurações. O que o banco não entregou continua na lista. */
const temLista = (s, c) => !!(c.falhou || lancsDoCartao(s, c).length);
/* O banco com maior total vem primeiro. Dentro dele, os cartões ficam juntos por responsável, a partir de quem tem o cartão de maior valor. */
function bancosDaVisao(s) {
  const bancos = new Map();
  cartoesVisiveis(s).filter(c => temLista(s, c)).forEach(c => bancos.set(c.n, (bancos.get(c.n) || []).concat(c)));
  const total = cs => soma(cs, c => valorDoCartao(s, c));
  const maiorDoDono = (cs, dono) => Math.max(...cs.filter(c => c.dono === dono).map(c => valorDoCartao(s, c)));
  return [...bancos].map(([nome, cs]) => ({ nome, cards: cs.slice().sort((a, b) => maiorDoDono(cs, b.dono) - maiorDoDono(cs, a.dono) || ordemDoDono(s, a) - ordemDoDono(s, b) || valorDoCartao(s, b) - valorDoCartao(s, a)) }))
    .sort((a, b) => total(b.cards) - total(a.cards) || a.nome.localeCompare(b.nome, 'pt-BR'));
}
/* Vale para o banco, pelo nome, e para o cartão, pelo id. Os bancos começam fechados e, em cada um, só o primeiro cartão começa aberto.
   Com busca ou filtro, abre tudo o que tem resultado, e limpar volta ao que estava. */
const painelAberto = (s, id, noComeco = false) => filtrando(s) ? s.naBusca[id] !== false : s.paineis[id] ?? noComeco;

/* Abre o painel e o cartão em que o lançamento está. Se ele vem depois do corte, abre a lista inteira. */
function mostrar(s, id) {
  const l = s.lancs.find(x => x.id === id), c = l.c && cartao(s, l.c);
  s.paineis[c ? c.n : PIX] = true;
  if (c) { s.paineis[c.id] = true; if (ordenarLancamentos(s, lancsDoCartao(s, c)).indexOf(l) >= NO_COMECO) s.inteira[c.id] = true; }
  return s;
}
/* Bloco do cartão, igual para o banco com um ou com vários. Cada um abre e fecha sem mexer nos outros. */
function blocoDoCartao(s, c, primeiro, bancoFechado) {
  const todas = lancsDoCartao(s, c), total = valorDoCartao(s, c), visivel = somaNaLista(s, todas), aberto = painelAberto(s, c.id, primeiro), pendentes = aConfirmar(todas);
  const selos = (bancoFechado ? '' : seloFechada(s, [c])) + (c.falhou ? '<span class="chip c-warn">Não chegou</span>' : '') + (pendentes ? `<span class="chip c-warn">${pendentes} a confirmar</span>` : '') + selosDoCartao(s, c);
  const valor = c.falhou ? 'Indisponível' : reais(filtrando(s) ? visivel : total), sub = !c.falhou && filtrando(s) && visivel !== total ? 'de ' + reais(total) : '';
  return `<div class="cartao-bloco"><div class="cartao-topo">${caixaDoGrupo(s, [c.id], 'Final ' + c.f)}<h4>${botao('cartao-abre tn', 'abrir-painel', { id: c.id, v: aberto ? '' : '1', k: 'cartao-' + c.id }, 'Final ' + c.f, ` aria-expanded="${aberto}"`)}</h4><span class="mut cartao-dono">${c.dono ? bolinha(s, c.dono) : ''}<span>${donoDoCartao(s, c)}</span>${marcadosNoGrupo(s, [c.id])}</span>${selos ? `<span class="banco-selos">${selos}</span>` : ''}<span class="cartao-total tn"><strong>${valor}</strong>${sub ? `<span class="mut">${sub}</span>` : ''}</span>${ic('chev', 'chev')}</div>${aberto ? listaDoCartao(s, c, todas) : ''}</div>`;
}
/* Dono e vencimento do cartão. Ficam no bloco dele. */
const DIA_DO_VENCIMENTO = '07';
function donoDoCartao(s, c) {
  const texto = [c.dono && (pessoa(s, c.dono) === 'Você' ? 'Seu cartão' : 'Cartão de ' + pessoa(s, c.dono)), `vence<span class="em">\u00a0em</span>\u00a0${DIA_DO_VENCIMENTO}/${somarMes(s.mes, 1).slice(5)}`].filter(Boolean).join(' · ');
  return maiuscula(texto);
}
/* Etiquetas do cartão, no mesmo lugar do dono. */
const selosDoCartao = (s, c) => s.conta ? `<span class="chip${c.perm === 'edita' ? ' c-gold' : ''}">${ic(c.perm === 'edita' ? 'lapis' : 'olho')}${c.perm === 'edita' ? 'Você pode editar' : 'Somente leitura'}</span>`
  : c.dono ? '' : `<a class="chip c-warn" href="${CONFIG}" title="Definir em Configurações">Sem responsável</a>`;
const COLUNAS = '<div class="colunas-da-lista" aria-hidden="true"><span>Data</span><span>Compra</span><span>Valor</span><span>Tipo</span><span>Responsável</span></div>';
/* Lista de um cartão. Mostra 10 no começo e nunca esconde um estorno a confirmar. */
function listaDoCartao(s, c, todas, bloco = 'fora') {
  const id = c ? c.id : bloco, nome = c ? nomeCartao(c) : bloco === 'em-outros' ? 'Em outros cartões' : PIX, f = filtrando(s);
  if (c && c.falhou) return '<p class="sec-vazio mut">Os lançamentos deste cartão ainda não chegaram. O valor dele está fora do subtotal.</p>';
  const ls = ordenarLancamentos(s, todas.filter(l => passa(s, l))).map(l => naLista(s, l));
  const corta = !f && ls.length > NO_COMECO, inteira = !!s.inteira[id];
  const vis = corta && !inteira ? ls.filter((l, i) => i < NO_COMECO || aConfirmar([l])) : ls, compras = vis.filter(l => !ehParcela(l)).length, linhas = linhasDaLista(s, vis);
  const mais = corta && (inteira || vis.length < ls.length) ? botao('mostrar-mais', 'mostrar-mais', { id, k: 'mais-' + id }, inteira ? 'Mostrar menos' : 'Mostrar mais ' + (ls.length - vis.length), ` aria-expanded="${inteira}"`) : '';
  return `${COLUNAS}<ul class="lancs" aria-label="Lançamentos de ${nome}">${linhas.slice(0, compras).join('')}${linhas.slice(compras).join('')}</ul>${mais}`;
}
/* O botão do nome cobre o cabeçalho inteiro. A etiqueta com link fica por cima dele. */
function moldura(s, { id, nome, detalhe, icone, classe, aberto, total, sub, selos, corpo }) {
  const ids = id === 'fora' ? ['fora'] : s.cards.filter(c => c.n === nome).map(c => c.id);
  return `<section class="cardsec banco ${classe}${id === 'fora' ? '' : ' varios'}" id="${id}" data-k="g-${id}" aria-label="${nome}" tabindex="-1"><div class="banco-topo"><div class="banco-cabeca">${caixaDoGrupo(s, ids, nome)}${icone}<div class="banco-quem"><h3>${botao('banco-abre', 'abrir-painel', { id: id === 'fora' ? PIX : nome, v: aberto ? '' : '1', k: 'banco-' + nome }, `<span class="dsp banco-nome">${nome}</span>`, ` aria-expanded="${aberto}"`)}</h3><span class="mut banco-dono">${detalhe}${marcadosNoGrupo(s, ids)}</span></div>${selos ? `<span class="banco-selos">${selos}</span>` : ''}<span class="banco-total"><strong class="dsp tn">${total}</strong>${sub ? `<span class="mut tn">${sub}</span>` : ''}</span>${ic('chev', 'chev')}</div></div>${aberto ? corpo : ''}</section>`;
}
/* Fatura que o banco já fechou: a data e a passagem para o mês seguinte. Fica no banco quando todos os cartões fecharam. */
function seloFechada(s, cards) {
  if (!cards.every(c => c.fechou)) return '';
  const mes = somarMes(s.mes, 1), quadro = !s.conta && QUADROS[mes];
  return `<span class="chip">Fechada em ${cards[0].fechou}</span>${quadro ? `<a class="btn line sm ver-mes" href="${quadro}">Ver ${nomeDoMes(mes)}</a>` : ''}`;
}
function painelDoBanco(s, { nome, cards }) {
  const f = filtrando(s), mostra = f ? cards.filter(c => lancsDoCartao(s, c).some(l => passa(s, l))) : cards;
  if (!mostra.length) return '';
  const aberto = painelAberto(s, nome), chegou = cards.filter(c => !c.falhou), pendentes = soma(cards, c => aConfirmar(lancsDoCartao(s, c)));
  const total = soma(chegou, c => valorDoCartao(s, c)), visivel = soma(chegou, c => somaNaLista(s, lancsDoCartao(s, c)));
  const selos = seloFechada(s, cards) + (chegou.length < cards.length ? '<span class="chip c-warn">Não chegou</span>' : '') + (pendentes ? `<span class="chip c-warn">${pendentes} a confirmar</span>` : '');
  return moldura(s, { id: 'banco-' + nome.toLowerCase().normalize('NFD').replace(/[^a-z0-9]/g, ''), nome, detalhe: plural(mostra.length, 'cartão', 'cartões'), icone: '<span class="mini-b"></span>', classe: 'b-' + cards[0].b, aberto, selos,
    total: !chegou.length ? 'Indisponível' : reais(f ? visivel : total), sub: f && visivel !== total ? 'de ' + reais(total) : '',
    corpo: `<div class="cartoes-do-banco">${mostra.map((c, i) => blocoDoCartao(s, c, i === 0, cards.every(x => x.fechou))).join('')}</div>` });
}
/* Cada parte do grupo na aba de uma pessoa, com o próprio mês e subtotal. Usa o mesmo bloco do cartão. */
function blocoDeFora(s, { id, nome, detalhe, itens }) {
  const vis = itens.filter(l => passa(s, l)), total = soma(itens, noTotal), visivel = somaNaLista(s, itens), aberto = painelAberto(s, id, true);
  if (!vis.length) return '';
  return `<div class="cartao-bloco"><div class="cartao-topo"><h4>${botao('cartao-abre', 'abrir-painel', { id, v: aberto ? '' : '1', k: 'bloco-' + id }, nome, ` aria-expanded="${aberto}"`)}</h4><span class="mut cartao-dono"><span>${detalhe}</span></span><span class="cartao-total tn"><strong>${reais(visivel)}</strong>${filtrando(s) && visivel !== total ? `<span class="mut">de ${reais(total)}</span>` : ''}</span>${ic('chev', 'chev')}</div>${aberto ? listaDoCartao(s, null, itens, id) : ''}</div>`;
}
function painelDeFora(s, fora) {
  const f = filtrando(s), vis = fora.filter(l => passa(s, l)), total = soma(fora, noTotal), visivel = somaNaLista(s, fora), pix = deFora(s);
  if (!vis.length) return '';
  const data = pix.map(l => dataDoLancamento(s, l)).find(Boolean), mesDoGasto = data ? MESES[data.getMonth()] : mesDe(s);
  const corpo = nomeDeFora(s) === PIX ? listaDoCartao(s, null, fora)
    : `<div class="cartoes-do-banco">${blocoDeFora(s, { id: 'em-outros', nome: 'Em outros cartões', detalhe: 'Fatura de ' + mesDe(s), itens: emOutrosCartoes(s) })}${blocoDeFora(s, { id: 'pix', nome: PIX, detalhe: 'Gastos de ' + mesDoGasto, itens: pix })}</div>`;
  return moldura(s, { id: 'fora', nome: nomeDeFora(s), detalhe: 'À parte da fatura', icone: `<span class="tile" style="width: 40px; height: 32px">${ic('carteira')}</span>`, classe: 'fora', aberto: painelAberto(s, PIX), selos: '',
    total: reais(visivel), sub: f && visivel !== total ? 'de ' + reais(total) : '', corpo });
}

const ehCompra = l => !!l.itens || ['mes', 'parc', 'rec'].includes(l.t);
const editaveis = s => daLista(s).filter(l => passa(s, l) && marcavel(s, l));
/* A caixa no cabeçalho do banco, do cartão ou de Pix e outros. Marca o que está visível nele, mesmo fechado. */
const doGrupo = (s, ids) => { const deles = editaveis(s).filter(l => ids.includes(l.c || 'fora')); return { deles, marcados: deles.filter(l => s.sel.includes(l.id)).length }; };
function caixaDoGrupo(s, ids, nome) {
  const { deles, marcados } = doGrupo(s, ids);
  return deles.length ? `<label class="cb-area cb-grupo"><input class="cb" type="checkbox" data-muda="sel-grupo" data-id="${ids.join(' ')}" data-k="sel-g-${ids.join('-')}"${at('checked', marcados === deles.length)}${marcados && marcados < deles.length ? ' data-meio="1"' : ''} aria-label="Selecionar ${esc(nome)}"></label>` : '';
}
function marcadosNoGrupo(s, ids) {
  const { deles, marcados } = doGrupo(s, ids);
  return marcados ? ` <span class="chip c-gold tn">${marcados} de ${deles.length}</span>` : '';
}

/* As ações valem para tudo o que está marcado. Com mais de um marcado, cada tipo ganha uma linha com Desmarcar. A compra com estornos conta como uma compra. */
function barraDaSelecao(s, marc) {
  const aberto = !!(s.menu && s.menu.q === 'lote'), compras = marc.filter(ehCompra), outros = marc.filter(l => !ehCompra(l));
  const conta = (texto, xs) => `${texto} · <span class="tn">${reais(soma(xs, l => l.v))}</span>`;
  const atribuir = `<div class="quem">${botao('btn line sm', 'menu', { q: 'lote', id: 'lote', k: 'lote' }, 'Atribuir a' + ic('chev', 'chev'), ` aria-haspopup="menu" aria-expanded="${aberto}"`)}${aberto ? menuLote(s) : ''}</div>`;
  const ocultar = !s.conta ? botao('btn line sm', 'ocultar', { k: 'ocultar' }, ic('oculto') + 'Ocultar do total') : '';
  const separada = marc.length > 1;
  const linhaDoTipo = (tipo, nome, xs) => `<div class="lote-linha"><span class="grow">${conta(nome, xs)}</span>${botao('btn line sm', 'desmarcar-tipo', { v: tipo, k: 'desmarcar-' + tipo }, 'Desmarcar', ` aria-label="Desmarcar ${nome}"`)}</div>`;
  const porTipo = separada ? (compras.length ? linhaDoTipo('compras', plural(compras.length, 'compra', 'compras'), compras) : '') + (outros.length ? linhaDoTipo('outros', plural(outros.length, 'estorno ou encargo', 'estornos e encargos'), outros) : '') : '';
  return `<div class="lote${separada ? ' separada' : ''}" role="region" aria-label="Ações da seleção"><div class="lote-linha"><span class="grow" role="status">${conta(b(plural(marc.length, 'selecionado', 'selecionados')), marc)}</span>${s.cat === 'ocultos' ? botao('btn line sm', 'mostrar-marcados', { k: 'mostrar-marcados' }, ic('mostrar') + 'Mostrar no total') : atribuir + ocultar}${botao('btn line sm', 'limpar-selecao', { k: 'limpar-selecao' }, 'Limpar seleção')}</div>${porTipo}</div>`;
}

/* Tudo o que se cria à mão começa aqui. */
function menuNovo(s) {
  const aberto = !!(s.menu && s.menu.q === 'novo');
  const item = (acao, icone, r) => botao('opt', acao, { k: 'novo-' + acao, volta: 'novo' }, ic(icone) + r, ' role="menuitem"');
  return `<div class="quem novo">${botao('btn line', 'menu', { q: 'novo', id: 'novo', k: 'novo' }, ic('mais') + 'Novo' + ic('chev', 'chev'), ` aria-haspopup="menu" aria-expanded="${aberto}"`)}${aberto ? `<div class="quem-menu" role="menu" aria-label="Novo">${item('lancar', 'recibo', 'Adicionar lançamento')}${item('novo-dono', 'pessoa', 'Adicionar responsável')}</div>` : ''}</div>`;
}

function ferramentas(s) {
  const todos = daLista(s), vis = todos.filter(l => passa(s, l)), f = filtrando(s), temFora = grupoDeFora(s).length > 0, naAba = s.visao !== 'geral' && !s.conta;
  const ed = vis.filter(l => marcavel(s, l)), marc = ed.filter(l => s.sel.includes(l.id));
  const naFatura = vis.filter(l => !foraDaFatura(l)), fora = vis.filter(foraDaFatura);
  const barra = marc.length ? barraDaSelecao(s, marc) : '';
  const conta = `${b(`${vis.length} de ${lancs(todos.length)}`)}${naFatura.length ? ` · subtotal visível na fatura ${b(`<span class="tn">${reais(somaNaLista(s, naFatura))}</span>`)}` : ''}${fora.length ? ` · ${nomeDeFora(s)} ${b(`<span class="tn">${reais(somaNaLista(s, fora))}</span>`)}` : ''}`;
  const foraDaConta = `${b(`${vis.length} de ${lancs(todos.length)}`)} · ${b(`<span class="tn">${reais(soma(vis, l => l.v))}</span>`)} fora do total`;
  /* O filtro Ocultos só existe enquanto há algum. */
  const categorias = CATEGORIAS.concat(todos.some(l => l.oculto) ? [['ocultos', 'Ocultos']] : []);
  const resumo = f && vis.length ? `<div class="filtro-estado" role="status"><span class="grow">Mostrando ${s.cat === 'ocultos' ? foraDaConta : conta}</span>${botao('btn line sm', 'limpar-filtros', { k: 'limpar-filtros' }, 'Limpar filtros')}</div>` : '';
  const podeAdicionar = !s.conta && s.cards.length > 0;
  return `<div class="revisao-topo"><h2 class="vis" id="lancamentos" tabindex="-1">Lançamentos</h2><div class="tabs" role="group" aria-label="Categoria">${categorias.map(([v, r]) => botao('tab', 'categoria', { v, k: 'cat-' + v }, `<span>${r}</span><span class="conta tn">${v === 'todos' ? todos.length : v === 'ocultos' ? todos.filter(l => l.oculto).length : todos.filter(l => categoria(l) === v).length}</span>`, ` aria-pressed="${s.cat === v}"`)).join('')}</div>${podeAdicionar ? menuNovo(s) : ''}</div>
<div class="filtros"><div class="busca">${ic('busca', 'ic bandeira')}<input class="inp" type="search" id="busca" data-k="busca" data-muda="busca" placeholder="Buscar por valor ou lançamento" aria-label="Buscar por valor ou lançamento" value="${esc(s.busca)}"></div>${temFora || naAba ? `<div class="revisao-escopo-opcoes" role="group" aria-label="${naAba ? 'Lançamentos na lista' : 'Origem'}">${(naAba ? [['tudo', 'Tudo'], ['pessoa', nomeDoFiltro(s)]] : [['tudo', 'Tudo'], ['cartoes', 'Cartões'], ['fora', nomeDeFora(s)]]).map(([v, r]) => botao('btn sm', 'origem', { v, k: 'origem-' + v }, r, ` aria-pressed="${s.origem === v}"`)).join('')}</div>` : ''}${ed.length ? `<label class="marcar"><input class="cb" type="checkbox" data-muda="sel-tudo" data-k="sel-tudo"${at('checked', marc.length === ed.length)}${marc.length && marc.length < ed.length ? ' data-meio="1"' : ''}>Selecionar ${f && s.cat !== 'ocultos' ? 'visíveis' : 'todos'}</label>` : ''}</div>${resumo}${barra}`;
}

const SEM_LANCAMENTOS = '<div class="card vazio" role="status"><strong class="dsp titulo-secao">Sem lançamentos neste vencimento</strong><span class="mut">Os lançamentos aparecem aqui quando chegarem do banco.</span></div>';
function lancamentos(s) {
  const cards = cartoesVisiveis(s), fora = grupoDeFora(s), f = filtrando(s);
  const nada = cards.length > 0 && cards.every(c => c.falhou);
  if (nada && !fora.length) return '';
  const bancos = nada ? [] : bancosDaVisao(s);
  const grupos = bancos.map(b => painelDoBanco(s, b)).join('') + (fora.length ? painelDeFora(s, fora) : '');
  return `<section class="col revisao" aria-labelledby="lancamentos">${ferramentas(s)}${f && !grupos ? `<div class="card vazio" role="status"><strong class="dsp titulo-secao">Nenhum lançamento encontrado</strong><span class="mut">${s.busca.trim() ? `Nada com “${esc(s.busca.trim())}” neste vencimento e nesta visão.` : 'Nada com esses filtros neste vencimento e nesta visão.'} O total da fatura não muda.</span>${botao('btn line', 'limpar-filtros', { k: 'limpar-vazio' }, 'Limpar filtros')}</div>` : grupos || SEM_LANCAMENTOS}</section>`;
}

const osso = (w, h) => `<span class="sk" style="display: block; max-width: 100%; width: ${w}; height: ${h}px"></span>`;
const primeiraLeitura = () => `<div class="blocos um"><section class="hero bloco" aria-label="Primeira leitura"><div class="bl-topo"><h2>Primeira leitura dos seus cartões</h2></div><p class="bl-sinc" role="status" style="margin: 14px 0">${giro}Buscando a fatura em aberto no banco…</p><div class="bl-pe"><span>O total aparece quando os lançamentos chegarem.</span></div></section></div><section class="card resumo-secao" aria-label="Totais" aria-busy="true"><div class="row resumo-titulo"><h2 class="dsp titulo-secao grow">Totais</h2></div><div class="col" style="gap: 14px; padding: 8px 18px 20px">${osso('100%', 16)}${osso('86%', 16)}</div></section>${[1, 2].map(() => `<section class="card" aria-hidden="true"><div class="row" style="padding: 16px 18px">${osso('40px', 26)}<div class="grow">${osso('180px', 16)}</div>${osso('90px', 20)}</div><div class="col" style="gap: 14px; padding: 8px 18px 20px">${osso('100%', 14)}${osso('92%', 14)}${osso('96%', 14)}</div></section>`).join('')}`;

/* ---------- Janelas ---------- */
const janela = (rotulo, sub, corpo, acoes, papel = 'dialog') => `<div class="scrim"${papel === 'dialog' ? ' data-acao="fechar"' : ''}></div><div class="modal"><div class="dialog" role="${papel}" aria-modal="true" aria-labelledby="janela-titulo"><div class="row dialog-cabeca"><div class="grow"><h2 class="dsp titulo-secao" id="janela-titulo">${rotulo}</h2>${sub ? `<p class="mut" style="margin: 4px 0 0; font-size: 14px">${sub}</p>` : ''}</div>${botao('btn ghost ib', 'fechar', { k: 'fechar' }, ic('fechar'), ' aria-label="Fechar"')}</div><div class="col dialog-corpo">${corpo}</div><div class="row dialog-acoes">${acoes}</div></div></div>`;
const cancelar = m => botao('btn line', 'fechar', { k: 'cancelar' }, 'Cancelar', at('disabled', m && m.salvando));
const confirmar = (m, acao, r, pode) => botao('btn gold', acao, { k: 'confirmar' }, m.salvando ? giro + 'Salvando…' : m.falhou ? 'Tentar de novo' : r, `${at('disabled', !pode || m.salvando)}${m.salvando ? ' aria-busy="true"' : ''} style="min-width: 132px"`);
const falhaSalvar = m => m.falhou ? alerta('err', `${b('Não foi salvo.')} O que você preencheu continua aqui.`, '', 'alert') : '';

function janelaDividir(s) {
  const m = s.modal, l = s.lancs.find(x => x.id === m.id), c = l.c && cartao(s, l.c), r = conferirDivisao(m, l.v), erroAtual = r.erroValor || r.erroPessoa;
  const op = s.pessoas.map(p => [p.id, p.n]), destino = CATEGORIAS.find(x => x[0] === categoria(l))[1];
  return janela('Editar divisão', 'A compra continua no cartão em que foi cobrada.', `${falhaSalvar(m)}<div class="row dialog-lancamento${c ? ' b-' + c.b : ''}">${c ? '<span class="mini-b"></span>' : ''}<div class="grow"><strong style="font-weight: 600">${esc(l.d)}</strong><div class="mut" style="font-size: 13px">${c ? nomeCartao(c) : 'Pix e outros'} · ${TIPOS[l.t]}${l.p ? ' ' + l.p : ''}</div></div><strong class="dsp tn" style="font-size: 20px; font-weight: 600">${reais(l.v)}</strong></div>
<div class="partes par"><div><div class="fld"><label class="lab" for="pa">Uma parte com</label>${escolha('pa', op, m.a, { muda: 'div-a' })}</div><div class="fld"><label class="lab" for="p0">Valor</label><div class="money"><span>R$</span><input id="p0" data-k="p0" data-muda="div-valor" class="inp tn" inputmode="decimal" autocomplete="off" value="${esc(m.va)}"${invalido('erro-parte', r.erroValor)}></div></div></div><div><div class="fld"><label class="lab" for="pb">Outra parte com</label>${escolha('pb', op, m.b, { muda: 'div-b' }, invalido('erro-parte', r.erroPessoa))}</div><div class="fld"><label class="lab" for="p1">Valor restante</label><div class="money"><span>R$</span><input id="p1" class="inp tn" value="${r.b === null ? '' : campo(r.b)}" readonly="" style="background: var(--cor-suave)"></div></div></div></div>${erro('erro-parte', erroAtual)}
<div class="row dica-divisao"><span class="mut">As duas partes entram em ${destino}.</span>${botao('btn line sm', 'metade', { k: 'metade' }, 'Metade para cada')}</div>`,
    `${botao('btn ghost red', 'desfazer-divisao', { id: l.id, k: 'desfazer' }, 'Desfazer divisão', `${at('disabled', m.salvando)} style="margin-right: auto"`)}${cancelar(m)}${confirmar(m, 'aplicar-divisao', 'Aplicar', true)}`);
}

/* Atribuir ou dividir uma compra parcelada pergunta antes. A escolha já grava. */
function janelaAlcance(s) {
  const m = s.modal, l = m.id && s.lancs.find(x => x.id === m.id), n = s.sel.filter(id => (s.lancs.find(x => x.id === id) || {}).t === 'parc').length;
  const opcao = (alcance, icone, nome, detalhe) => botao('opcao-alcance', m.acao, { id: m.id, v: m.v, alcance, k: 'alcance-' + alcance }, `${ic(icone)}<span><strong>${nome}</strong><span class="mut">${detalhe}</span></span>`);
  const compra = l ? `<div class="grow"><strong>${esc(l.d)}</strong><div class="mut">Parcela ${l.p}</div></div><strong class="tn">${reais(l.v)}</strong>` : `<strong>A seleção tem ${plural(n, 'compra parcelada', 'compras parceladas')}</strong>`;
  return janela((m.acao === 'dividir' ? 'Dividir com ' : 'Atribuir a ') + esc(pessoa(s, m.v)), '', `<div class="row dialog-lancamento">${compra}</div>${opcao('uma', 'cartao', 'Só esta parcela', 'As outras ficam como estão')}${opcao('todas', 'parcelas', 'Todas as parcelas', 'As que já estão em faturas abertas')}`, cancelar());
}

function janelaLancar(s) {
  const m = s.modal, r = conferirLancamento(m), fora = m.onde === 'fora', parc = !fora && m.t === 'parc', rec = m.t === 'rec';
  const seg = (nome, rot, op, atual) => `<fieldset class="fld segmento"><legend class="lab">${rot}</legend><div>${op.map(([v, t]) => `<label><input class="vis" type="radio" name="${nome}" data-muda="lan-${nome}" data-k="${nome}-${v}" value="${v}"${at('checked', v === atual)}>${t}</label>`).join('')}</div></fieldset>`;
  const txt = (id, rot, extra = '', er = '') => `<div class="fld"><label class="lab" for="${id}">${rot}</label><input id="${id}" data-k="${id}" data-muda="lan-${id}" class="inp tn" autocomplete="off" value="${esc(m[id])}"${extra}${invalido('erro-' + id, er)}>${erro('erro-' + id, er)}</div>`;
  const [eValor, eDesc, eQtd] = m.tocado ? [r.erroValor, r.erroDesc, r.erroQtd] : [];
  const conta = parc && r.ok ? `<p class="conta-parcelas tn" role="status">${r.valor !== r.parcela ? `1ª parcela de ${b(reais(r.valor))} e ${m.qtd - 1} de ${b(reais(r.parcela))}` : `${m.qtd} parcelas de ${b(reais(r.parcela))}`} · compra de ${b(reais(r.total))}. Em ${m.venc === 'jan' ? 'janeiro' : 'dezembro'} entra só a parcela 1/${esc(m.qtd)}.</p>` : '';
  return janela('Adicionar lançamento', 'Para o que ainda não chegou do banco ou foi pago sem cartão.', `${falhaSalvar(m)}${seg('onde', 'Onde foi', [['cartao', 'Cartão'], ['fora', 'Pix e outros']], m.onde)}${seg('t', 'Tipo', fora ? [['mes', 'Gasto por Pix'], ['rec', 'Recorrente']] : [['mes', 'Compra do mês'], ['parc', 'Parcelado'], ['rec', 'Recorrente']], m.t)}
<div class="partes"><div class="desc-valor">${txt('desc', 'Descrição', '', eDesc)}<div class="fld"><label class="lab" for="valor">${parc ? (m.base === 'total' ? 'Valor da compra' : 'Valor da parcela') : rec ? 'Valor de cada vez' : 'Valor'}</label><div class="money"><span>R$</span><input id="valor" data-k="valor" data-muda="lan-valor" class="inp tn" inputmode="decimal" autocomplete="off" value="${esc(m.valor)}"${invalido('erro-valor', eValor)}></div>${erro('erro-valor', eValor)}</div></div></div>
${parc ? `<div class="partes"><div>${seg('base', 'O valor digitado é', [['parcela', 'Por parcela'], ['total', 'Da compra']], m.base)}${txt('qtd', 'Quantidade de parcelas', ' inputmode="numeric"', eQtd)}</div></div>${conta}` : ''}
${fora ? `<div class="partes"><div>${txt('data', rec ? 'Próxima data' : 'Data do gasto', ' inputmode="numeric"')}${rec ? `<div class="fld"><label class="lab" for="freq">Frequência</label>${escolha('freq', [['mes', 'Todo mês'], ['ano', 'Todo ano']], m.freq, { muda: 'lan-freq' })}</div>` : ''}</div></div>` : `<div class="partes"><div><div class="fld"><label class="lab" for="cartao">Cartão</label>${escolha('cartao', s.cards.map(c => [c.id, nomeCartao(c)]), m.cartao, { muda: 'lan-cartao' })}</div><div class="fld"><label class="lab" for="venc">Fatura</label>${escolha('venc', [['dez', 'dezembro de 2026'], ['jan', 'janeiro de 2027']], m.venc, { muda: 'lan-venc' })}</div></div></div>`}
<div class="fld"><label class="lab" for="resp">Responsável</label>${escolha('resp', s.pessoas.map(p => [p.id, p.n]), m.resp, { muda: 'lan-resp' })}</div>
<p class="mut dica-periodo" style="margin: 0">${fora ? 'Fica à parte e não soma no total da fatura.' : 'Entra no grupo do cartão escolhido, com o selo Manual.'}</p>`, cancelar(m) + confirmar(m, 'adicionar', 'Adicionar', r.ok));
}

/* ---------- Configurações ---------- */
const PERM = { le: 'Pode ver', edita: 'Pode editar' };
const usuario = (s, id) => s.usuarios.find(u => u.id === id);
const pega = '<svg class="pega" viewBox="0 0 14 22" aria-hidden="true"><circle cx="4" cy="4" r="1.6"></circle><circle cx="10" cy="4" r="1.6"></circle><circle cx="4" cy="11" r="1.6"></circle><circle cx="10" cy="11" r="1.6"></circle><circle cx="4" cy="18" r="1.6"></circle><circle cx="10" cy="18" r="1.6"></circle></svg>';
const avatar = nome => `<span class="avatar" aria-hidden="true">${esc(nome[0].toUpperCase())}</span>`;

/* Faixa do cartão: arrasta inteira. Clique ou teclado abrem Mover para. */
function dentroDaFaixa(s, c) {
  const ls = s.lancs.filter(l => l.c === c.id);
  return `${pega}<span class="faixa-linha"><strong>${c.n}</strong>${marca(c.m)}</span><span class="faixa-linha"><span class="faixa-final tn">Final ${c.f}<span>${lancs(ls.length)}</span></span><span class="faixa-valor dsp tn">${reais(soma(ls, l => l.v))}</span></span>`;
}
function menuMover(s, c) {
  const destinos = s.pessoas.concat(c.dono ? [{ id: '', n: 'Sem responsável' }] : []);
  return `<div class="quem-menu" role="menu" aria-label="Mover ${nomeCartao(c)} para"><span class="menu-rotulo" role="presentation">Mover para</span>${destinos.map(p => botao('opt', 'mover', { id: c.id, v: p.id, k: 'mover-' + c.id + '-' + p.id }, (p.id ? comPessoa(s, p.id) : esc(p.n)) + (p.id === (c.dono || '') ? ic('ok', 'ck') : ''), ` role="menuitemradio" aria-checked="${p.id === (c.dono || '')}"`)).join('')}</div>`;
}
function faixaCartao(s, c) {
  const aberto = !!(s.menu && s.menu.q === 'mover' && s.menu.id === c.id);
  return `<div class="faixa-caixa" data-k="faixa-${c.id}" data-cartao="${c.id}">${botao('faixa b-' + c.b, 'menu', { q: 'mover', id: c.id, k: 'mover-' + c.id, arrasta: c.id }, dentroDaFaixa(s, c) + '<span class="vis">Mover cartão</span>', ` aria-haspopup="menu" aria-expanded="${aberto}"`)}${aberto ? menuMover(s, c) : ''}</div>`;
}
const vaga = nome => `<div class="vaga" data-k="vaga">Soltar em ${esc(nome)}</div>`;
const faixaNoAr = (s, c, a) => `<div class="voando" data-k="voando" aria-hidden="true" style="left: ${a.x}px; top: ${a.y}px; width: ${a.w}px"><div class="faixa arrastando b-${c.b}">${dentroDaFaixa(s, c)}</div></div>`;
/* Faixas de um responsável. Durante o arraste, o cartão sai daqui e a vaga mostra onde ele cai. */
function faixasDe(s, dono, desenha) {
  const a = s.arrasto, cs = s.cards.filter(c => (c.dono || '') === dono && !(a && a.id === c.id)), itens = cs.map(desenha);
  if (a && a.dono === dono) { const i = cs.findIndex(c => c.id === a.antes); itens.splice(i < 0 ? itens.length : i, 0, vaga(dono ? pessoa(s, dono) : 'Sem responsável')); }
  return itens.join('');
}

/* Quem acessa: digite o nome, escolha e pronto. Vale para todos os cartões da coluna. */
const quemAcha = (s, p, texto) => { const t = semAcento(texto.trim()); return !t ? [] : s.usuarios.filter(u => !(s.acessos[p] || {})[u.id] && (semAcento(u.n).includes(t) || u.email.includes(t))); };
/* O acesso é da conta Google. E-mail completo que ainda não está no Finny pode ser liberado antes da primeira entrada. */
const EMAIL = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;
const emailNovo = (s, texto) => { const t = texto.trim().toLowerCase(); return EMAIL.test(t) && !s.usuarios.some(u => u.email === t) ? t : ''; };
function acessoDaColuna(s, p) {
  const quem = Object.entries(s.acessos[p.id] || {}), texto = s.digitando && s.digitando.p === p.id ? s.digitando.t : '', id = 'acesso-' + p.id, achados = quemAcha(s, p.id, texto), novo = emailNovo(s, texto), aberto = !!texto.trim();
  const jaTem = aberto && !achados.length && quem.some(([u]) => [usuario(s, u).n, usuario(s, u).email].some(x => semAcento(x).includes(semAcento(texto.trim()))));
  const opcao = (u, nome, detalhe) => botao('opt', 'liberar', { p: p.id, u, k: 'liberar-' + u }, `${avatar(nome)}<span class="grow"><strong>${esc(nome)}</strong><span class="mut">${esc(detalhe)}</span></span>`, ' role="option" aria-selected="false"');
  const opcoes = (novo ? opcao(novo, novo, 'Liberar antes da primeira entrada') : '') + achados.map(u => opcao(u.id, u.n, u.pendente ? 'Ainda não entrou' : u.email)).join('');
  const lista = !aberto ? '' : `<div class="quem-menu sugestoes" id="${id}-lista" role="listbox" aria-label="Usuários">${opcoes || `<p class="mut" role="status">${jaTem ? 'Já tem acesso a estes cartões.' : 'Para liberar alguém novo, digite o e-mail completo.'}</p>`}</div>`;
  const pessoas = s.semAcessos ? '' : quem.map(([u, perm]) => { const { n: nome, pendente } = usuario(s, u), n = esc(nome); return `<li data-k="acesso-${esc(u)}"${pendente ? ' class="pendente"' : ''}>${avatar(nome)}<span class="grow">${n}</span>${pendente ? '<span class="mut">Ainda não entrou</span>' : ''}${escolha(`perm-${p.id}-${esc(u)}`, Object.entries(PERM), perm, { muda: 'permissao', p: p.id, u }, ` aria-label="Permissão de ${n}"`)}${botao('btn ghost ib', 'tirar-acesso', { p: p.id, u, k: 'tirar-' + u }, ic('fechar'), ` aria-label="Tirar o acesso de ${n}" title="Tirar acesso"`)}</li>`; }).join('');
  return `<div class="acesso"><label class="lab" for="${id}">Quem acessa estes cartões</label><div class="quem">${ic('pessoa', 'ic bandeira')}<input class="inp" id="${id}" data-k="${id}" data-muda="acesso" data-p="${p.id}" role="combobox" aria-autocomplete="list" aria-expanded="${aberto}" aria-controls="${id}-lista" inputmode="email" autocapitalize="off" spellcheck="false" autocomplete="off" placeholder="${s.semAcessos ? 'Indisponível agora' : 'E-mail da conta Google'}" value="${esc(texto)}"${at('disabled', s.semAcessos)}>${lista}</div>${pessoas ? `<ul>${pessoas}</ul>` : ''}</div>`;
}

function colunaResponsavel(s, p) {
  const cs = s.cards.filter(c => c.dono === p.id), lim = s.limites[p.id] || {}, total = soma(s.lancs.filter(l => cs.some(c => c.id === l.c)), l => l.v);
  return `<section class="card dono" data-solta="${p.id}" data-k="col-${p.id}" aria-label="Cartões de ${esc(p.n)}"><div class="dono-topo">${bolinha(s, p.id)}<h2 class="dsp titulo-secao grow">${esc(p.n)}</h2>${botao('btn line ib', 'editar-dono', { id: p.id, k: 'editar-' + p.id }, ic('config'), ` aria-label="Configurar ${esc(p.n)}" title="Nome e limites"`)}</div><div class="dono-total"><span class="dsp tn">${reais(total)}</span><span class="mut">cobrados em ${plural(cs.length, 'cartão', 'cartões')}</span></div>${acessoDaColuna(s, p)}<div class="dono-cartoes">${faixasDe(s, p.id, c => faixaCartao(s, c)) || '<p class="mut sem-cartao">Arraste um cartão para cá.</p>'}</div><dl class="dono-limites"><dt>Parcelados e recorrentes</dt><dd class="tn">${lim.fixos ? reais(lim.fixos) : 'Sem limite'}</dd><dt>Compras do mês</dt><dd class="tn">${lim.mes ? reais(lim.mes) : 'Sem limite'}</dd></dl></section>`;
}
function semResponsavel(s) {
  const linhas = faixasDe(s, '', c => `<div class="sem-linha" data-k="sem-${c.id}">${faixaCartao(s, c)}</div>`);
  if (!linhas && !(s.arrasto && s.arrasto.origem === '')) return '';
  return `<section class="sem-dono" data-solta="" data-k="col-sem" aria-label="Sem responsável"><div><h2 class="dsp titulo-secao">Sem responsável</h2><p>As compras já entram como Você. Arraste o cartão para a coluna de quem costuma pagar.</p></div><div class="sem-linhas">${linhas}</div></section>`;
}
const decisao = t => `<div class="decisao"><span class="chip c-warn">Decisão de produto pendente</span><p>${t}</p></div>`;
const gaveta = (titulo, corpo, acoes) => `<div class="scrim" data-acao="fechar"></div><aside class="drawer" role="dialog" aria-modal="true" aria-labelledby="janela-titulo"><div class="row gaveta-cabeca"><h2 class="dsp titulo-secao grow" id="janela-titulo">${titulo}</h2>${botao('btn ghost ib', 'fechar', { k: 'fechar' }, ic('fechar'), ' aria-label="Fechar"')}</div><div class="col grow gaveta-corpo">${corpo}</div><div class="row gaveta-acoes">${acoes}</div></aside>`;

function janelaExcluir(s) {
  const p = s.pessoas.find(x => x.id === s.modal.p), n = esc(p.n), cs = s.cards.filter(x => x.dono === p.id);
  return janela(`Excluir ${n}?`, '', impacto([['Cartões', cs.length ? `${lista(cs.map(nomeCartao))} ${cs.length === 1 ? 'fica' : 'ficam'} Sem responsável` : 'Nenhum cartão vinculado'], ['Histórico', `Faturas fechadas continuam mostrando ${n}`], ['Compras atribuídas', `Continuam com ${n}. Nenhuma passa para outra pessoa`]]) + decisao(`Falta decidir o destino do que ${n} já tem na fatura em aberto: esperar o fechamento ou pedir outro responsável antes. Até lá, a exclusão fica bloqueada.`), cancelar() + perigo('', 'Excluir ' + n, true), 'alertdialog');
}
const impacto = xs => `<dl class="perde">${xs.map(([k, v]) => `<dt>${k}</dt><dd class="tn">${v}</dd>`).join('')}</dl>`;
const perigo = (acao, r, trava) => botao('btn perigo', acao, { k: 'confirmar' }, r, at('disabled', trava));

function gavetaDono(s) {
  const m = s.modal, nome = m.nome.trim(), ruim = v => v.trim() && !(centavos(v) > 0) ? 'Use o formato 1.600,00.' : '';
  const eF = ruim(m.lf), eC = ruim(m.lc), eN = !nome ? (m.p ? 'Escreva um nome.' : '') : s.pessoas.some(x => x.id !== m.p && semAcento(x.n) === semAcento(nome)) ? 'Já existe um responsável com esse nome.' : '';
  const din = (id, r, v, e) => `<div class="fld"><label class="lab" for="${id}">${r}</label><div class="money"><span>R$</span><input id="${id}" data-k="${id}" data-muda="cfg-${id}" class="inp tn" inputmode="decimal" autocomplete="off" placeholder="Sem limite" value="${esc(v)}"${invalido('erro-' + id, e)}></div>${erro('erro-' + id, e)}</div>`;
  return gaveta(m.p ? 'Editar responsável' : 'Novo responsável', `<div class="fld"><label class="lab" for="nome">Nome</label><input id="nome" data-k="nome" data-muda="cfg-nome" class="inp" autocomplete="off" value="${esc(m.nome)}"${at('readonly', m.p === 'v')}${invalido('erro-nome', eN)}>${erro('erro-nome', eN)}</div><div class="col" style="gap: 12px"><div><h3 class="gaveta-h3">Limites do mês</h3><p class="mut gaveta-p">Deixe em branco a categoria que não tem limite.</p></div><div class="grid2" style="gap: 12px">${din('lf', 'Parcelados e recorrentes', m.lf, eF)}${din('lc', 'Compras do mês', m.lc, eC)}</div></div>`,
    `${m.p && m.p !== 'v' ? botao('btn ghost red', 'excluir', { id: m.p, k: 'excluir' }, 'Excluir', ' style="margin-right: auto"') : ''}${cancelar()}${botao('btn gold', 'salvar-dono', { k: 'confirmar' }, 'Salvar', at('disabled', !nome || eN || eF || eC) + ' style="min-width: 132px"')}`);
}

function telaConfig(s) {
  const topo = `<div class="row cfg-topo"><div class="grow"><h1 class="h1">Configurações</h1><p class="sub">Arraste cada cartão para quem costuma pagar e diga quem pode acessar.</p></div>${s.leitura === 'ok' ? botao('btn line', 'novo-dono', { k: 'novo-dono' }, ic('mais') + 'Novo responsável') : ''}</div>`;
  if (s.leitura === 'carregando') return topo + `<p class="row mut" role="status" style="margin: 0">${giro}Abrindo cartões e acessos…</p><div class="donos" aria-hidden="true">${[3, 2, 1].map(n => `<section class="card dono">${osso('96px', 22)}<div class="dono-cartoes">${Array(n).fill(osso('100%', 88)).join('')}</div></section>`).join('')}</div>`;
  if (s.leitura === 'falha') return topo + alerta('err', `${b('Não deu para abrir as configurações.')} Os vínculos salvos continuam valendo na Geral.`, botao('btn line sm', 'recarregar', { k: 'recarregar' }, 'Tentar de novo'), 'alert');
  return topo + (s.semAcessos ? alerta('warn', `${b('Os acessos não carregaram.')} Dá para mover cartões. Para ver quem acessa, tente de novo.`, botao('btn line sm', 'recarregar', { k: 'recarregar' }, 'Tentar de novo'), 'alert') : '')
    + semResponsavel(s) + `<div class="donos">${s.pessoas.map(p => colunaResponsavel(s, p)).join('')}</div>`;
}

/* ---------- Login ----------
   Só com Google. A pilha é uma ilustração fixa: nenhum dado da pessoa aparece antes de entrar. */
const logoGoogle = '<svg class="g-logo" viewBox="0 0 48 48" aria-hidden="true"><path fill="#EA4335" d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z"></path><path fill="#4285F4" d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z"></path><path fill="#FBBC05" d="M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z"></path><path fill="#34A853" d="M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z"></path></svg>';
const botaoGoogle = esperando => botao('btn dark google', 'entrar', { k: 'entrar' }, esperando ? giro + 'Aguardando o Google…' : logoGoogle + 'Entrar com o Google', esperando ? ' aria-busy="true" disabled=""' : '');
const AVISOS_LOGIN = {
  cancelado: () => alerta('info', `${b('Você não entrou.')} A janela do Google foi fechada antes do fim.`),
  falha: () => alerta('err', `${b('O Google não respondeu.')} Confira a internet e tente de novo.`, '', 'alert'),
  expirado: () => alerta('info', `${b('Sua sessão terminou.')} Suas edições estão salvas. Entre de novo para continuar.`)
};
const PILHA = [['santander', 'Santander', 'Sonia', '4021', 'visa'], ['inter', 'Inter', 'Gabrieli', '3456', 'mc'], ['nubank', 'Nubank', 'Rivaldo', '5530', 'mc'], ['itau', 'Itaú', 'Lucas', '2345', 'mc']];
/* Contornos de cartão que se abrem a partir da pilha. */
const fundoDaEntrada = `<div class="pilha-fundo"><svg viewBox="-700 -700 1400 1400">${[0, 1, 2, 3, 4].map(n => `<rect x="${-290 - n * 80}" y="${-310 - n * 80}" width="${580 + n * 160}" height="${620 + n * 160}" rx="${40 + n * 22}"></rect>`).join('')}</svg></div><i class="pilha-ouro"></i><i class="pilha-preto"></i>`;
const pilhaDeCartoes = () => `<div class="pilha" aria-hidden="true">${fundoDaEntrada}${PILHA.map(([banco, nome, quem, final, bandeira], i) => `<div class="pilha-cartao b-${banco}" style="--i: ${i}"><div><strong>${nome}</strong><span>${quem}</span></div><div><span class="tn">Final ${final}</span>${marca(bandeira)}</div></div>`).join('')}</div>`;
const blocoEntrada = l => `<section class="entrada" aria-labelledby="entrada-titulo"><div><h1 class="dsp" id="entrada-titulo">Quanto deu a fatura?</h1><p>Entre para ver o total do mês e a parte de cada um.</p>${l.aviso ? AVISOS_LOGIN[l.aviso]() : ''}<div class="entrada-acao">${botaoGoogle(l.esperando)}${l.esperando ? `<p role="status">Termine na janela que abriu. ${botao('entrada-link', 'cancelar-login', { k: 'cancelar-login' }, 'Cancelar')}</p>` : ''}</div></div>${pilhaDeCartoes()}</section>`;
const semCartoes = l => `<section class="card vazio"><h1 class="dsp titulo-secao">Nenhum cartão liberado para você</h1><p class="mut">Você entrou com ${esc(l.email)}. Peça a quem cuida dos cartões para liberar esse e-mail.</p><div class="row vazio-acoes">${botao('btn line', 'verificar-acesso', { k: 'verificar-acesso' }, l.verificando ? giro + 'Verificando…' : 'Verificar de novo', l.verificando ? ' aria-busy="true" disabled=""' : '')}${botao('btn ghost', 'trocar-conta', { k: 'trocar-conta' }, 'Usar outra conta')}</div></section>`;
function telaLogin(s) {
  const l = s.login;
  if (!l.dentro) return `<main id="conteudo" class="grow tela-entrada"><div class="wrap">${blocoEntrada(l)}</div></main>`;
  const topo = `<header class="topo"><div class="wrap"><span class="row"><span class="logo">${ic('cartao')}</span><strong class="dsp" style="font-size: 21px">Finny</strong></span></div></header>`;
  return `${topo}<main id="conteudo" class="grow"><div class="wrap"><div class="col resumo-relatorio">${semCartoes(l)}</div></div></main>`;
}

/* ---------- Telas ---------- */
const JANELAS = { alcance: janelaAlcance, dividir: janelaDividir, lancar: janelaLancar, dono: gavetaDono, excluir: janelaExcluir };
function tela(s) {
  if (s.login) return telaLogin(s);
  const corpo = s.tela === 'config' ? `<section class="col config">${telaConfig(s)}</section>`
    : `<div class="col resumo-relatorio"><h1 class="vis">Geral</h1>${s.leitura === 'primeira' ? primeiraLeitura() : navegacao(s) + blocos(s) + avisos(s) + gastos(s) + (s.visao === 'geral' ? quadroTotais(s) : ultimasParcelas(s)) + perguntas(s) + lancamentos(s)}</div>`;
  return `${cabecalho(s)}<main id="conteudo" class="grow"${at('inert', s.modal)}><div class="wrap">${corpo}</div></main><div class="janela">${s.modal ? JANELAS[s.modal.q](s) : ''}</div><div role="status">${s.toast ? `<div class="toast"><span class="ok-dot">${ic('ok')}</span><span>${esc(s.toast.t)}</span>${s.toast.volta ? botao('btn hghost sm', 'voltar-edicao', { k: 'voltar-edicao' }, 'Desfazer') : ''}</div>` : ''}</div>${s.arrasto ? faixaNoAr(s, cartao(s, s.arrasto.id), s.arrasto) : ''}`;
}

const foto = s => JSON.stringify({ lancs: s.lancs, pessoas: s.pessoas, cards: s.cards, limites: s.limites, semVencimento: s.semVencimento, usuarios: s.usuarios, acessos: s.acessos });
const Finny = { completar, tela, foto, totais, daFatura, reais, centavos, conferirDivisao, conferirLancamento, partes: { ICONES: D, ic, marca, alerta, b, giro, cabecalho, navegacao, blocos, gastos, quadroTotais, ultimasParcelas, ferramentas, bancosDaVisao, painelDoBanco, blocoDoCartao, dataEmDestaque, mostrar, linhaLancamento, perguntas, menuNovo, menuResponsavel, celulaTipo, janelaAlcance, janelaDividir, janelaLancar, janelaExcluir, gavetaDono, faixaCartao, faixaNoAr, vaga, acessoDaColuna, colunaResponsavel, semResponsavel, avatar, osso, escolha, erro, bolinha, comPessoa, celulaResponsavel, etiquetaTipo, COLUNAS, AVISOS_LOGIN, botaoGoogle, blocoEntrada, pilhaDeCartoes, semCartoes } };
if (typeof module !== 'undefined' && module.exports) { module.exports = Finny; return; }

/* ---------- Ações (só no navegador) ---------- */
const estados = new WeakMap(), foco = new WeakMap();
const raizDe = el => el && el.closest ? el.closest('[data-estado]') : null;
const estado = raiz => { if (!estados.has(raiz)) estados.set(raiz, completar(JSON.parse(raiz.dataset.estado))); return estados.get(raiz); };
const porChave = (raiz, k) => k ? raiz.querySelector(`[data-k="${CSS.escape(k)}"]`) : null;
const agora = () => 'às ' + new Date().toTimeString().slice(0, 5);

/* Troca só o que mudou, para não perder foco, rolagem nem o texto que está sendo digitado. */
function igualar(velho, novo) {
  const chave = n => n.nodeType === 1 ? n.getAttribute('data-k') : null;
  let atual = velho.firstChild;
  for (const n of [...novo.childNodes]) {
    /* O arquivo do quadro tem quebras de linha que o redesenho não tem. */
    while (atual && atual.nodeType === 3 && !atual.nodeValue.trim() && n.nodeType !== 3) { const p = atual.nextSibling; atual.remove(); atual = p; }
    let par = atual;
    const k = chave(n);
    if (k) par = [...velho.childNodes].find(x => chave(x) === k) || null;
    else if (par && chave(par)) par = null;
    if (par && par.nodeType === n.nodeType && par.nodeName === n.nodeName) {
      if (par !== atual) velho.insertBefore(par, atual); else atual = atual.nextSibling;
      if (n.nodeType !== 1) { if (par.nodeValue !== n.nodeValue) par.nodeValue = n.nodeValue; continue; }
      for (const a of [...par.attributes]) if (!n.hasAttribute(a.name)) par.removeAttribute(a.name);
      for (const a of [...n.attributes]) if (par.getAttribute(a.name) !== a.value) par.setAttribute(a.name, a.value);
      if (par.nodeName === 'INPUT') {
        const v = n.getAttribute('value') || '';
        if (/^(checkbox|radio)$/.test(par.type)) par.checked = n.hasAttribute('checked');
        else if (par.value !== v) par.value = v;
      }
      igualar(par, n);
      if (par.nodeName === 'SELECT') par.selectedIndex = Math.max(0, [...par.options].findIndex(o => o.hasAttribute('selected')));
    } else velho.insertBefore(n, atual);
  }
  while (atual) { const p = atual.nextSibling; atual.remove(); atual = p; }
}
function desenhar(raiz) {
  const t = document.createElement('template');
  t.innerHTML = tela(estado(raiz));
  igualar(raiz, t.content);
  acertar(raiz);
}
/* Caixa meio marcada e menu que abre para cima quando não cabe embaixo. */
function acertar(raiz) {
  raiz.querySelectorAll('.cb').forEach(c => { c.indeterminate = c.dataset.meio === '1'; });
  const m = raiz.querySelector('.lanc .quem-menu, .lote .quem-menu');
  if (!m) return;
  m.classList.remove('acima');
  const r = m.getBoundingClientRect();
  if (r.bottom > raiz.getBoundingClientRect().bottom && r.top - r.height - 60 > 0) m.classList.add('acima');
}
const focar = (raiz, k) => { const el = porChave(raiz, k); if (el) el.focus(); };
const primeiro = (raiz, onde) => { const el = raiz.querySelector(onde); if (el) el.focus(); };
const depois = fn => setTimeout(fn);

function avisar(raiz, t, volta) {
  const s = estado(raiz), aviso = { t, volta };
  s.toast = aviso;
  setTimeout(() => { if (s.toast === aviso) { s.toast = null; desenhar(raiz); } }, 9000);
}
/* Toda edição passa por aqui: aplica, confirma no aviso e permite desfazer. */
function editar(raiz, texto, fn, voltarFoco) {
  const s = estado(raiz), antes = foto(s);
  fn(s);
  s.menu = s.modal = null; s.erroSalvar = '';
  foco.delete(raiz);
  avisar(raiz, texto, antes);
  desenhar(raiz);
  focar(raiz, voltarFoco);
}
/* Fecha menu, calendário ou janela sem mexer em vencimento, visão, filtros ou rolagem, e devolve o foco a quem abriu. */
function fecharTudo(raiz) {
  const s = estado(raiz), m = s.menu;
  const k = foco.get(raiz) || (m && (['resp', 'tipo', 'mover'].includes(m.q) ? m.q + '-' + m.id : m.id)) || (s.modal && s.modal.volta);
  s.menu = s.modal = s.digitando = null;
  foco.delete(raiz);
  desenhar(raiz);
  focar(raiz, k);
}
function abrirJanela(raiz, modal, volta, focoInicial) {
  const s = estado(raiz);
  s.menu = s.toast = null; s.modal = modal;
  foco.set(raiz, volta);
  depois(() => focar(raiz, focoInicial));
}
/* Sem nenhum oculto, o filtro some e a lista volta para Todos. */
const sairDeOcultos = s => { if (s.cat === 'ocultos' && !daFatura(s).concat(deFora(s)).some(l => l.oculto)) s.cat = 'todos'; };
const achar = (s, id) => s.lancs.find(l => l.id === id);
const dar = (l, partes, alcance) => { l.r = partes; l.ed = true; if (l.t === 'parc') l.alcance = alcance || 'uma'; };
/* Compra parcelada sem alcance escolhido: abre a janela Só esta parcela / Todas as parcelas e ainda não salva. */
function pedirAlcance(raiz, d, parcelada) {
  if (!parcelada || d.alcance) return false;
  abrirJanela(raiz, { q: 'alcance', acao: d.acao, id: d.id, v: d.v }, d.id ? 'resp-' + d.id : 'lote', 'alcance-uma');
  return true;
}
const noAlcance = (l, d) => l.t === 'parc' ? (d.alcance === 'todas' ? ', todas as parcelas' : `, parcela ${l.p}`) : '';

/* Rola até o grupo e, quando chega, acende a borda e as linhas em ouro. */
function irAte(grupo) {
  if (!grupo) return;
  const fundo = document.documentElement.scrollHeight - innerHeight;
  const destino = Math.max(0, Math.min(fundo, scrollY + grupo.getBoundingClientRect().top - 16));
  let chegou = false;
  const destacar = () => {
    if (chegou) return;
    chegou = true;
    grupo.focus({ preventScroll: true });
    grupo.animate([{ boxShadow: '0 0 0 0 rgba(181,146,74,0)' }, { boxShadow: '0 0 0 4px rgba(181,146,74,.55)', offset: .25 }, { boxShadow: '0 0 0 0 rgba(181,146,74,0)' }], { duration: 1600, easing: 'ease-out' });
    grupo.querySelectorAll('.lanc').forEach((linha, i) => linha.animate([{ backgroundColor: '#F6EBCF' }, { backgroundColor: 'transparent' }], { duration: 1400, delay: i * 90, easing: 'ease-out' }));
  };
  if (Math.abs(destino - scrollY) < 2) { destacar(); return; }
  addEventListener('scrollend', destacar, { once: true });
  setTimeout(destacar, 1200);
  scrollTo({ top: destino, behavior: calmo() ? 'auto' : 'smooth' });
}

const ACOES = {
  /* No app, encerra a sessão. Aqui só mostra a entrada. */
  sair(s) { s.login = {}; s.menu = s.toast = null; return 'entrar'; },
  visao(s, d) { s.visao = d.v; s.recorte = []; s.sel = []; s.menu = null; if (d.v === 'geral' ? daPessoa(s) : !daPessoa(s)) s.origem = 'tudo'; },
  categoria(s, d) { s.cat = d.v; s.naBusca = {}; },
  origem(s, d) { s.origem = d.v; s.naBusca = {}; },
  'ver-pix'(s, d, raiz) {
    if (!grupoDeFora(s).some(l => passa(s, l))) Object.assign(s, filtroVazio);
    s.paineis[PIX] = s.naBusca[PIX] = true;
    depois(() => irAte(raiz.querySelector('#fora')));
  },
  'todos-cartoes'(s) { s.recorte = []; s.menu = null; return 'cartoes'; },
  'limpar-filtros'(s) { Object.assign(s, filtroVazio); return 'busca'; },
  'abrir-painel'(s, d) { s[filtrando(s) ? 'naBusca' : 'paineis'][d.id] = !!d.v; if (!d.v) delete s.inteira[d.id]; s.menu = null; },
  'mostrar-mais'(s, d) { s.inteira[d.id] = !s.inteira[d.id]; },
  'desmarcar-tipo'(s, d) { s.sel = s.sel.filter(id => ehCompra(s.lancs.find(l => l.id === id)) !== (d.v === 'compras')); return 'lote'; },
  'limpar-selecao'(s) { s.sel = []; return 'sel-tudo'; },
  'abrir-compra'(s, d) {
    const falta = estornoAConfirmar(achar(s, d.id)), fechada = 'fechada-' + d.id;
    s.aberta = falta ? (s.aberta === fechada ? null : fechada) : s.aberta === d.id ? null : d.id;
    return 'nome-' + d.id;
  },
  'confirmar-ajuste'(s, d) { return ajustarEstorno(s, d, false); },
  'desfazer-ajuste'(s, d) { return ajustarEstorno(s, d, true); },
  ultimas(s) { s.ultimas = !s.ultimas; },
  menu(s, d, raiz) {
    const igual = s.menu && s.menu.q === d.q && s.menu.id === d.id;
    s.menu = igual ? null : { q: d.q, id: d.id };
    foco.set(raiz, d.k);
    if (!igual) depois(() => {
      const aberto = raiz.querySelector('.quem-menu');
      if (aberto) aberto.scrollIntoView({ block: 'nearest' });
      /* No toque, o teclado só abre quando a pessoa toca no campo. */
      if (matchMedia('(pointer: fine)').matches && porChave(raiz, 'menu-busca')) focar(raiz, 'menu-busca');
      else primeiro(raiz, raiz.querySelector('.quem-menu [aria-checked=true]') ? '.quem-menu [aria-checked=true]' : '.quem-menu button, .quem-menu input');
    });
  },
  atribuir(s, d, raiz) {
    const x = achar(s, d.id);
    if (pedirAlcance(raiz, d, x.t === 'parc')) return;
    editar(raiz, `${x.d}${noAlcance(x, d)}: agora com ${pessoa(s, d.v)}`, e => { const l = achar(e, d.id); dar(l, [[d.v, l.v]], d.alcance); }, 'resp-' + d.id);
  },
  'atribuir-lote'(s, d, raiz) {
    const ids = s.sel;
    if (pedirAlcance(raiz, d, s.lancs.some(l => ids.includes(l.id) && l.t === 'parc'))) return;
    editar(raiz, `${lancs(ids.length)} agora ${ids.length === 1 ? 'é' : 'são'} de ${pessoa(s, d.v)}`, e => { e.lancs.filter(l => ids.includes(l.id)).forEach(l => { dar(l, [[d.v, l.v]], d.alcance); delete l.antes; }); e.sel = []; }, 'sel-tudo');
  },
  'criar-dono'(s, d, raiz) {
    const v = 'p' + Date.now(), nova = { id: v, n: d.v }, x = d.id && achar(s, d.id), parcelada = x ? x.t === 'parc' : s.lancs.some(l => s.sel.includes(l.id) && l.t === 'parc');
    /* Na parcelada, a pessoa já fica cadastrada e falta só escolher o alcance. */
    if (parcelada) { s.pessoas = s.pessoas.concat(nova); return ACOES[x ? 'atribuir' : 'atribuir-lote'](s, { id: d.id, v }, raiz); }
    const ids = x ? [x.id] : s.sel;
    editar(raiz, x ? `${d.v} entrou na lista e ficou com ${x.d}` : `${d.v} entrou na lista e ficou com ${lancs(ids.length)}`, e => { e.pessoas = e.pessoas.concat(nova); e.lancs.filter(l => ids.includes(l.id)).forEach(l => { dar(l, [[v, l.v]]); delete l.antes; }); e.sel = []; }, x ? 'resp-' + x.id : 'sel-tudo');
  },
  ocultar(s, d, raiz) {
    const ids = s.sel, valor = soma(s.lancs.filter(l => ids.includes(l.id)), l => l.v);
    editar(raiz, `${lancs(ids.length)} fora do total. ${reais(valor)} a menos`, e => { e.lancs.filter(l => ids.includes(l.id)).forEach(l => { l.oculto = true; }); e.sel = []; }, 'mostrar-ocultos');
  },
  'mostrar-marcados'(s, d, raiz) {
    const ids = s.sel;
    editar(raiz, `${lancs(ids.length)} ${ids.length === 1 ? 'voltou' : 'voltaram'} ao total`, e => { e.lancs.filter(l => ids.includes(l.id)).forEach(l => { delete l.oculto; }); e.sel = []; sairDeOcultos(e); }, 'sel-tudo');
  },
  'mostrar-ocultos'(s, d, raiz) {
    const xs = s.lancs.filter(l => l.oculto && (!d.id || l.id === d.id)), ids = xs.map(l => l.id);
    editar(raiz, `${d.id ? xs[0].d + ' voltou' : lancs(ids.length) + (ids.length === 1 ? ' voltou' : ' voltaram')} ao total`, e => { e.lancs.filter(l => ids.includes(l.id)).forEach(l => { delete l.oculto; }); sairDeOcultos(e); }, d.id ? 'resp-' + d.id : 'sel-tudo');
  },
  /* v: 1 é desta fatura, 0 é de outra e vazio desfaz. */
  'responder-vencimento'(s, d, raiz) {
    const l = s.lancs.find(x => x.id === d.id), c = l ? l.origem : s.semVencimento.find(x => x.id === d.id);
    const texto = d.v === '1' ? `${c.d} entrou na fatura` : d.v === '0' ? `${c.d} ficou fora desta fatura` : `${c.d} espera sua resposta`;
    editar(raiz, texto, e => {
      e.lancs = e.lancs.filter(x => x.id !== d.id); e.semVencimento = e.semVencimento.filter(x => x.id !== d.id);
      if (d.v === '1') { e.lancs.push({ id: c.id, c: c.c, d: c.d, q: c.q, p: c.p, v: c.v, t: c.t, r: [['v', c.v]], confirmada: true, origem: { ...c, outra: false } }); mostrar(e, c.id); }
      else e.semVencimento.push({ ...c, outra: d.v === '0' });
    }, d.v === '1' ? 'venc-' + c.id : 'resposta-' + c.id);
  },
  dividir(s, d, raiz) {
    const x = achar(s, d.id);
    if (pedirAlcance(raiz, d, x.t === 'parc')) return;
    editar(raiz, `${x.d}${noAlcance(x, d)}: dividida com ${pessoa(s, d.v)}`, e => { const l = achar(e, d.id), metade = Math.floor(l.v / 2); l.antes = l.r[0][0]; dar(l, [[l.antes, l.v - metade], [d.v, metade]], d.alcance); }, 'resp-' + d.id);
  },
  'desfazer-divisao'(s, d, raiz) {
    const l = achar(s, d.id), dono = l.antes || l.r[0][0];
    editar(raiz, `Divisão desfeita${l.t === 'parc' ? ' nesta parcela' : ''}. ${l.d} voltou para ${pessoa(s, dono)}`, e => { e.modal = null; const x = achar(e, d.id); dar(x, [[dono, x.v]]); x.ed = dono !== 'v'; delete x.antes; }, 'resp-' + d.id);
  },
  'editar-divisao'(s, d, raiz) { const l = achar(s, d.id); abrirJanela(raiz, { q: 'dividir', id: l.id, a: l.r[0][0], b: l.r[1][0], va: campo(l.r[0][1]) }, 'resp-' + l.id, 'p0'); },
  metade(s) { const l = achar(s, s.modal.id); s.modal.va = campo(l.v - Math.floor(l.v / 2)); },
  'aplicar-divisao'(s, d, raiz) {
    const m = s.modal, r = conferirDivisao(m, achar(s, m.id).v);
    if (r.erroValor || r.erroPessoa) return r.erroValor ? 'p0' : 'pb';
    m.salvando = true; m.falhou = false;
    setTimeout(() => editar(raiz, 'Divisão salva', e => { const l = achar(e, m.id); l.antes = l.antes || l.r[0][0]; dar(l, [[m.a, r.a], [m.b, r.b]]); }, 'resp-' + m.id), 700);
  },
  'mudar-tipo'(s, d, raiz) { editar(raiz, `${achar(s, d.id).d} agora é ${TIPOS[d.v].toLowerCase()}`, e => { achar(e, d.id).t = d.v; }, 'tipo-' + d.id); },
  'voltar-edicao'(s) { Object.assign(s, JSON.parse(s.toast.volta)); s.toast = null; return s.tela === 'config' ? 'novo-dono' : 'busca'; },
  'tentar-salvar'(s, d, raiz) { const p = s.pendente; editar(raiz, p.t, e => dar(achar(e, p.id), p.r), 'resp-' + p.id); },
  copiar(s, d, raiz) {
    const outros = soma(emOutrosCartoes(s), l => l.v), t = totais(s), cards = cartoesVisiveis(s), parcial = cards.length < s.cards.length || cards.some(c => c.falhou);
    const txt = [`Finny · ${mesDe(s)} de ${s.mes.slice(0, 4)}`, `Fatura: ${reais(soma(t, x => x.total))}${parcial ? ' (parcial)' : ''}`].concat(t.map(x => { const fora = x.fora + (x.id === s.visao ? outros : 0); return `${x.n}: ${reais(x.total)}${fora ? ` + ${reais(fora)} em ${x.id === s.visao ? nomeDeFora(s) : PIX}` : ''}`; })).join('\n');
    const fim = r => { avisar(raiz, r); desenhar(raiz); };
    if (navigator.clipboard) navigator.clipboard.writeText(txt).then(() => fim('Resumo copiado'), () => fim('O navegador não deixou copiar'));
    else fim('O navegador não deixou copiar');
  },
  atualizar(s, d, raiz) {
    s.leitura = 'atualizando';
    setTimeout(() => { s.leitura = 'ok'; s.hora = 'hoje ' + agora(); s.cards.forEach(c => { delete c.falhou; }); avisar(raiz, 'Dados do banco atualizados. Suas edições continuam iguais'); desenhar(raiz); }, 1400);
  },
  lancar(s, d, raiz) { abrirJanela(raiz, { q: 'lancar', onde: 'cartao', t: 'mes', desc: '', valor: '', cartao: cartoesVisiveis(s)[0].id, venc: 'dez', data: '20/12/2026', base: 'parcela', qtd: '3', freq: 'mes', resp: 'v' }, 'novo', 'desc'); },
  adicionar(s, d, raiz) {
    const m = s.modal, r = conferirLancamento(m);
    if (!r.ok) return;
    m.salvando = true; m.falhou = false;
    const id = 'n' + Date.now(), nome = m.desc.trim(), fora = m.onde === 'fora', parc = !fora && m.t === 'parc', dia = m.data.slice(0, 5), outroMes = !fora && m.venc === 'jan';
    setTimeout(() => editar(raiz, outroMes ? `${nome} entrou na fatura de janeiro` : `${nome} adicionado em ${fora ? 'Pix e outros' : nomeCartao(cartao(s, m.cartao))}`, e => {
      e.modal = null;
      if (outroMes) return;
      e.lancs.forEach(l => { delete l.novo; });
      e.lancs.unshift({ id, c: fora ? null : m.cartao, d: nome, v: r.valor, t: m.t, manual: true, novo: true, q: fora ? (m.t === 'rec' ? `Vence em ${dia} · ${m.freq === 'ano' ? 'todo ano' : 'todo mês'}` : `Pix · gasto em ${dia}`) : parc ? m.data : dia, p: parc ? '1/' + m.qtd : undefined, info: parc ? 'total ' + reais(r.total) : undefined, r: [[m.resp, r.valor]] });
      Object.assign(e, filtroVazio);
      mostrar(e, id);
      if (fora ? !deFora(e).some(l => l.id === id) : !cartoesVisiveis(e).some(c => c.id === m.cartao)) { e.visao = 'geral'; e.recorte = []; }
    }, outroMes ? 'novo' : 'resp-' + id), 700);
  },
  fechar(s, d, raiz) { if (!(s.modal && s.modal.salvando)) fecharTudo(raiz); },
  /* No app, a resposta vem do Google. Aqui a espera é simulada e termina na Geral. */
  entrar(s, d, raiz) {
    const espera = s.login = { esperando: true };
    setTimeout(() => {
      if (s.login !== espera) return;
      const ir = document.createElement('a');
      ir.href = GERAL; raiz.append(ir); ir.click(); ir.remove();
    }, 1200);
    return 'cancelar-login';
  },
  'cancelar-login'(s) { s.login = { aviso: 'cancelado' }; return 'entrar'; },
  'trocar-conta'(s) { s.login = {}; return 'entrar'; },
  'verificar-acesso'(s, d, raiz) {
    const l = s.login;
    l.verificando = true;
    setTimeout(() => { if (s.login !== l) return; l.verificando = false; desenhar(raiz); focar(raiz, 'verificar-acesso'); }, 900);
  },
  recarregar(s) { s.leitura = 'ok'; s.semAcessos = false; return 'novo-dono'; },
  'novo-dono'(s, d, raiz) { abrirJanela(raiz, { q: 'dono', p: '', nome: '', lf: '', lc: '' }, d.volta || 'novo-dono', 'nome'); },
  'editar-dono'(s, d, raiz) { const l = s.limites[d.id] || {}; abrirJanela(raiz, { q: 'dono', p: d.id, nome: pessoa(s, d.id), lf: l.fixos ? campo(l.fixos) : '', lc: l.mes ? campo(l.mes) : '' }, 'editar-' + d.id, 'nome'); },
  'salvar-dono'(s, d, raiz) {
    const m = s.modal, id = m.p || 'p' + Date.now(), n = m.nome.trim();
    editar(raiz, `${n} ${m.p ? 'atualizado' : 'adicionado'}`, e => {
      e.pessoas = m.p ? e.pessoas.map(p => p.id === id ? Object.assign({}, p, { n }) : p) : e.pessoas.concat({ id, n });
      e.limites = Object.assign({}, e.limites, { [id]: { fixos: centavos(m.lf) || 0, mes: centavos(m.lc) || 0 } });
      e.modal = null;
    }, s.tela === 'config' ? 'editar-' + id : 'novo');
  },
  excluir(s, d, raiz) { abrirJanela(raiz, { q: 'excluir', p: d.id }, 'editar-' + d.id, 'cancelar'); },
  mover(s, d, raiz) { mudarDono(raiz, d.id, d.v); return 'mover-' + d.id; },
  liberar(s, d, raiz) {
    const conta = usuario(s, d.u) || { id: d.u, n: d.u, email: d.u, pendente: true };
    editar(raiz, conta.pendente ? `${conta.n} vai ver os cartões de ${pessoa(s, d.p)} quando entrar` : `${conta.n} já pode ver os cartões de ${pessoa(s, d.p)}`, e => { if (!usuario(e, conta.id)) e.usuarios = e.usuarios.concat(conta); e.acessos = Object.assign({}, e.acessos, { [d.p]: Object.assign({}, e.acessos[d.p], { [d.u]: 'le' }) }); e.digitando = null; }, 'acesso-' + d.p);
  },
  'tirar-acesso'(s, d, raiz) {
    editar(raiz, `${usuario(s, d.u).n} não acessa mais os cartões de ${pessoa(s, d.p)}`, e => { const quem = Object.assign({}, e.acessos[d.p]); delete quem[d.u]; e.acessos = Object.assign({}, e.acessos, { [d.p]: quem }); }, 'acesso-' + d.p);
  }
};

/* Muda o responsável e a posição. antes é o cartão que fica logo abaixo; sem ele, vai para o fim da coluna. */
function mudarDono(raiz, id, dono, antes) {
  const s = estado(raiz), c = cartao(s, id), mesmo = (c.dono || '') === dono;
  if (mesmo && antes === undefined) { s.menu = null; return; }
  const encaixar = e => {
    const x = cartao(e, id), resto = e.cards.filter(y => y !== x), i = resto.findIndex(y => y.id === antes);
    x.dono = dono || null; if (dono) delete x.novo;
    resto.splice(i < 0 ? resto.length : i, 0, x); e.cards = resto;
  };
  if (mesmo) { encaixar(s); desenhar(raiz); return; }
  editar(raiz, dono ? `${nomeCartao(c)} agora é de ${pessoa(s, dono)}` : `${nomeCartao(c)} ficou sem responsável`, encaixar, 'mover-' + id);
}
const MUDANCAS = {
  busca(s, v) { s.busca = v; s.naBusca = {}; },
  recorte(s, v, el) { s.recorte = el.checked ? s.recorte.filter(x => x !== el.dataset.id) : s.recorte.concat(el.dataset.id); s.sel = []; },
  sel(s, v, el) { s.sel = el.checked ? s.sel.concat(el.dataset.id) : s.sel.filter(x => x !== el.dataset.id); },
  'sel-grupo'(s, v, el) { const grupos = el.dataset.id.split(' '), ids = editaveis(s).filter(l => grupos.includes(l.c || 'fora')).map(l => l.id); s.sel = s.sel.filter(x => !ids.includes(x)).concat(el.checked ? ids : []); },
  'sel-tudo'(s, v, el) { s.sel = el.checked ? editaveis(s).map(l => l.id) : []; },
  'menu-busca'(s, v) { s.menu.t = v; },
  'div-a'(s, v) { s.modal.a = v; }, 'div-b'(s, v) { s.modal.b = v; }, 'div-valor'(s, v) { s.modal.va = v; },
  acesso(s, v, el) { s.digitando = { p: el.dataset.p, t: v }; },
  permissao(s, v, el) { s.acessos[el.dataset.p][el.dataset.u] = v; }
};
['nome', 'lf', 'lc'].forEach(k => { MUDANCAS['cfg-' + k] = (s, v) => { s.modal[k] = v; }; });
['onde', 't', 'desc', 'valor', 'cartao', 'venc', 'data', 'base', 'qtd', 'freq', 'resp'].forEach(k => {
  MUDANCAS['lan-' + k] = (s, v) => { const m = s.modal; m[k] = v; if (k === 'onde' && v === 'fora' && m.t === 'parc') m.t = 'mes'; if (k === 'valor' || k === 'qtd') m.tocado = true; };
});

document.addEventListener('click', e => {
  const raiz = raizDe(e.target);
  if (!raiz) return;
  const s = estado(raiz), el = e.target.closest('[data-acao]');
  if (el && !el.disabled && ACOES[el.dataset.acao]) {
    const k = ACOES[el.dataset.acao](s, el.dataset, raiz, e);
    desenhar(raiz);
    if (typeof k === 'string') focar(raiz, k);
  } else if ((s.menu || s.digitando) && !e.target.closest('.quem-menu, .acesso, .balao')) { s.menu = s.digitando = null; desenhar(raiz); }
});
function mudou(e) {
  const el = e.target, raiz = raizDe(el);
  if (!raiz || !MUDANCAS[el.dataset.muda]) return;
  const texto = el.nodeName === 'INPUT' && !/^(checkbox|radio)$/.test(el.type);
  if (texto !== (e.type === 'input')) return;
  MUDANCAS[el.dataset.muda](estado(raiz), el.value, { checked: el.checked, dataset: el.dataset }, raiz);
  /* Depois do evento, para o ambiente do canvas terminar de tratar o campo antes. */
  depois(() => desenhar(raiz));
}
document.addEventListener('input', mudou);
document.addEventListener('change', mudou);
document.addEventListener('keydown', e => {
  const raiz = raizDe(e.target) || document.querySelector('[data-estado]');
  if (!raiz) return;
  const s = estado(raiz), caixa = raiz.querySelector('.dialog, .drawer'), menu = raiz.querySelector('.quem-menu[role=menu], .quem-menu[role=listbox]');
  if (e.key === 'Escape' && arraste) { e.preventDefault(); largar(false); return; }
  if (s.digitando && e.target.id === 'acesso-' + s.digitando.p && ['Enter', 'ArrowDown'].includes(e.key)) {
    e.preventDefault();
    const primeira = menu && menu.querySelector('button');
    if (primeira && e.key === 'Enter') primeira.click(); else if (primeira) primeira.focus();
    return;
  }
  if (e.key === 'Escape' && (s.menu || s.modal || s.digitando)) { e.preventDefault(); ACOES.fechar(s, {}, raiz); return; }
  if (e.key === 'Tab' && caixa) {
    const xs = [...caixa.querySelectorAll('button, input, select, a[href]')].filter(x => !x.disabled && x.getClientRects().length), i = xs.indexOf(document.activeElement);
    if (e.shiftKey ? i <= 0 : i === xs.length - 1 || i < 0) { e.preventDefault(); xs[e.shiftKey ? xs.length - 1 : 0].focus(); }
    return;
  }
  if (!menu || !menu.contains(document.activeElement)) return;
  if (e.key === 'Tab') { e.preventDefault(); fecharTudo(raiz); return; }
  const noCampo = e.target.dataset.k === 'menu-busca';
  if (noCampo && e.key === 'Enter') { e.preventDefault(); const opcao = e.target.value.trim() && menu.querySelector('.opt'); if (opcao) opcao.click(); return; }
  if (noCampo && ['Home', 'End'].includes(e.key)) return;
  const xs = [...menu.querySelectorAll('button')], i = xs.indexOf(document.activeElement), para = { ArrowDown: i + 1, ArrowUp: i - 1, Home: 0, End: xs.length - 1 }[e.key];
  if (para !== undefined) { e.preventDefault(); xs[(para + xs.length) % xs.length].focus(); }
});

/* ---------- Arrastar cartão ----------
   A faixa sai da coluna e segue o ponteiro. A vaga anda entre as colunas e mostra onde o cartão cai.
   No toque, o arraste começa pelos pontinhos, para a página continuar rolando. */
let arraste = null;
const calmo = () => matchMedia('(prefers-reduced-motion: reduce)').matches;
const lugares = raiz => new Map([...raiz.querySelectorAll('[data-cartao], .vaga')].map(x => [x.dataset.k, x.getBoundingClientRect()]));
/* Redesenha e desliza cada faixa do lugar antigo para o novo. */
function desenharDeslizando(raiz) {
  const antes = lugares(raiz);
  desenhar(raiz);
  if (calmo()) return;
  raiz.querySelectorAll('[data-cartao]').forEach(x => {
    const a = antes.get(x.dataset.k), b = x.getBoundingClientRect();
    if (a && (a.left !== b.left || a.top !== b.top)) x.animate([{ transform: `translate(${a.left - b.left}px, ${a.top - b.top}px)` }, { transform: 'none' }], { duration: 200, easing: 'cubic-bezier(.2,.8,.2,1)' });
  });
}
function levantar() {
  const { raiz, id } = arraste, s = estado(raiz), dono = cartao(s, id).dono || '', cs = s.cards.filter(c => (c.dono || '') === dono);
  s.menu = s.digitando = s.toast = null;
  s.arrasto = { id, origem: dono, dono, antes: (cs[cs.findIndex(c => c.id === id) + 1] || {}).id, w: arraste.w, x: 0, y: 0 };
  arraste.ativo = true;
  try { raiz.setPointerCapture(arraste.ponteiro); } catch (e) { /* ponteiro já solto */ }
  raiz.classList.add('arrastando-cartao');
}
function acompanhar(e) {
  const { raiz, dx, dy } = arraste, a = estado(raiz).arrasto, r = raiz.getBoundingClientRect();
  a.x = Math.round(e.clientX - dx - r.left); a.y = Math.round(e.clientY - dy - r.top);
  const alvo = document.elementFromPoint(e.clientX, e.clientY), coluna = alvo && alvo.closest('[data-solta]');
  let mudou = !raiz.querySelector('.voando');
  if (coluna && raiz.contains(coluna)) {
    const meio = e.clientY - dy + 44, abaixo = [...coluna.querySelectorAll('[data-cartao]')].find(x => { const q = x.getBoundingClientRect(); return q.top + q.height / 2 > meio; });
    const antes = abaixo ? abaixo.dataset.cartao : undefined, dono = coluna.dataset.solta;
    if (a.dono !== dono || a.antes !== antes) { a.dono = dono; a.antes = antes; mudou = true; }
  }
  if (mudou) desenharDeslizando(raiz);
  Object.assign(raiz.querySelector('.voando').style, { left: a.x + 'px', top: a.y + 'px' });
  if (e.clientY < 70) scrollBy(0, -14); else if (e.clientY > innerHeight - 70) scrollBy(0, 14);
}
/* Solta na vaga ou, ao cancelar, devolve o cartão ao lugar de onde saiu. */
function largar(vale) {
  const { raiz, ativo } = arraste;
  arraste = null;
  if (!ativo) return;
  const s = estado(raiz), a = s.arrasto, voando = raiz.querySelector('.voando'), vazio = raiz.querySelector('.vaga');
  const fim = () => {
    if (s.arrasto !== a) return;
    s.arrasto = null;
    raiz.classList.remove('arrastando-cartao');
    if (vale) mudarDono(raiz, a.id, a.dono, a.antes || null); else desenharDeslizando(raiz);
  };
  if (!vale || calmo() || !voando || !vazio) { fim(); return; }
  const v = voando.getBoundingClientRect(), z = vazio.getBoundingClientRect();
  voando.classList.add('pousando');
  voando.animate([{ transform: 'none' }, { transform: `translate(${z.left - v.left}px, ${z.top - v.top}px)` }], { duration: 180, easing: 'cubic-bezier(.2,.8,.2,1)', fill: 'forwards' });
  setTimeout(fim, 180);
}
document.addEventListener('pointerdown', e => {
  const raiz = raizDe(e.target), faixa = raiz && e.target.closest('[data-arrasta]');
  if (raiz && !arraste && estado(raiz).arrasto && !raiz.querySelector('.pousando')) { estado(raiz).arrasto = null; desenhar(raiz); }
  if (!faixa || arraste || e.button !== 0 || (e.pointerType !== 'mouse' && !e.target.closest('.pega'))) return;
  const r = faixa.getBoundingClientRect();
  arraste = { raiz, id: faixa.dataset.arrasta, ponteiro: e.pointerId, x0: e.clientX, y0: e.clientY, dx: e.clientX - r.left, dy: e.clientY - r.top, w: Math.round(r.width) };
});
document.addEventListener('pointermove', e => {
  if (!arraste || e.pointerId !== arraste.ponteiro) return;
  if (!arraste.ativo) { if (Math.hypot(e.clientX - arraste.x0, e.clientY - arraste.y0) < 6) return; levantar(); }
  acompanhar(e);
});
document.addEventListener('pointerup', e => { if (arraste && e.pointerId === arraste.ponteiro) largar(true); });
document.addEventListener('pointercancel', e => { if (arraste && e.pointerId === arraste.ponteiro) largar(false); });

/* Quadro que já nasce com janela aberta: leva o foco para ela, menos quando está dentro do canvas. */
function iniciar(tentativas) {
  const raiz = document.querySelector('[data-estado]');
  /* No canvas o quadro é montado depois do carregamento. */
  if (!raiz || !raiz.getClientRects().length) { if (tentativas) setTimeout(() => iniciar(tentativas - 1), 50); return; }
  acertar(raiz);
  if (window.top !== window) return;
  const m = estado(raiz).modal;
  if (m && m.salvando) { m.salvando = false; ACOES.adicionar(estado(raiz), {}, raiz); }
  primeiro(raiz, '.janela [aria-invalid=true], .dialog-corpo input:not([type=radio]), .gaveta-corpo input, .janela [data-k=cancelar], .janela [data-k=fechar]');
}
window.addEventListener('load', () => iniciar(60));
})();
