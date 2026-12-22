/* Dados fictícios dos quadros. Valores em centavos.
   Cada função devolve o estado inicial de uma tela, no formato que o finny.js lê. */
const Finny = require('../finny-canvas/project/finny.js');

const copiar = valor => JSON.parse(JSON.stringify(valor));

/* ---------- Cartões, pessoas e lançamentos de dezembro ---------- */
const cartao = (id, banco, nome, final, bandeira, dono, extra = {}) =>
  ({ id, b: banco, n: nome, f: final, m: bandeira, dono, ...extra });
const CARTOES = [
  cartao('nu6120', 'nubank', 'Nubank', '6120', 'mc', null, { novo: true }),
  cartao('it2345', 'itau', 'Itaú', '2345', 'mc', 'v'),
  cartao('nu5530', 'nubank', 'Nubank', '5530', 'mc', 'v'),
  cartao('sa4021', 'santander', 'Santander', '4021', 'visa', 'v'),
  cartao('it1234', 'itau', 'Itaú', '1234', '', 'g'),
  cartao('in3456', 'inter', 'Inter', '3456', 'mc', 'g'),
  cartao('sa7788', 'santander', 'Santander', '7788', 'visa', 'm'),
  cartao('c69012', 'outro', 'C6', '9012', 'elo', 'v')
];
const USUARIOS = [
  { id: 'gabi', n: 'Gabi', email: 'gabi@exemplo.com' },
  { id: 'rafael', n: 'Rafael', email: 'rafael@exemplo.com' }
];
/* Quem acessa os cartões de cada responsável. 'le' é Pode ver, 'edita' é Pode editar. */
const ACESSOS = { v: { gabi: 'le' }, g: { gabi: 'edita' }, m: { rafael: 'le' } };
/* Conta liberada pelo e-mail antes de entrar pela primeira vez. */
const comPendente = () => ({ usuarios: USUARIOS.concat({ id: 'joana@exemplo.com', n: 'joana@exemplo.com', email: 'joana@exemplo.com', pendente: true }), acessos: { ...ACESSOS, g: { gabi: 'edita', 'joana@exemplo.com': 'le' } } });
const LIMITES = { v: { fixos: 160000, mes: 160000 } };

/* Sem atribuição, a compra é inteira de Você. Os pares abaixo são edições já salvas. */
const lancamento = (id, cartaoId, descricao, data, valor, tipo, extra = {}) =>
  ({ id, c: cartaoId, d: descricao, q: data, v: valor, t: tipo, ...extra });
const atribuida = (pessoa, valor) => ({ r: [[pessoa, valor]], ed: true });
const comGabi = (deVoce, deGabi) => ({ r: [['v', deVoce], ['g', deGabi]], ed: true, antes: 'v' });
const parcela = (posicao, total) => ({ p: posicao, info: 'total ' + Finny.reais(total) });

const LANCAMENTOS = [
  lancamento('aurora', 'nu6120', 'Papelaria Aurora', '16/12', 7200, 'mes'),
  lancamento('praca', 'it2345', 'Restaurante da Praça', '19/12', 8000, 'mes', { manual: true }),
  lancamento('livraria', 'it2345', 'Livraria Central', '18/12', 6450, 'mes'),
  lancamento('plano', 'it2345', 'Plano de celular', '10/12', 10000, 'rec', comGabi(6000, 4000)),
  lancamento('academia', 'it2345', 'Academia', '10/12', 8990, 'rec'),
  lancamento('mercado', 'nu5530', 'Mercado da Vila', '17/12', 31240, 'mes'),
  lancamento('farmacia', 'nu5530', 'Farmácia Popular', '14/12', 4870, 'mes', atribuida('m', 4870)),
  lancamento('notebook', 'nu5530', 'Notebook', '05/09/2026', 32000, 'parc', parcela('4/10', 320000)),
  lancamento('iof', 'nu5530', 'IOF de compra internacional', '07/12', 587, 'enc'),
  lancamento('posto', 'sa4021', 'Posto Avenida', '12/12', 18000, 'mes'),
  lancamento('curso', 'sa4021', 'Curso online', '02/02/2026', 14990, 'parc', parcela('11/12', 179880)),
  lancamento('estorno', 'sa4021', 'Estorno Loja Online', '11/12', -4460, 'est'),
  lancamento('fone', 'it1234', 'Fone de ouvido', '20/11/2026', 8000, 'parc', { ...parcela('2/3', 24000), ...comGabi(3000, 5000) }),
  lancamento('padaria', 'in3456', 'Padaria do Bairro', '15/12', 3000, 'mes', atribuida('g', 3000)),
  lancamento('feira', 'sa7788', 'Feira de sábado', '13/12', 9530, 'mes', atribuida('m', 9530)),
  lancamento('fogao', 'sa7788', 'Fogão', '08/10/2026', 21000, 'parc', { ...parcela('3/6', 126000), ...atribuida('m', 21000), alcance: 'todas' }),
  lancamento('bicicleta', null, 'Conserto da bicicleta', 'Pix · gasto em 18/12', 6000, 'mes', { manual: true, ...atribuida('g', 6000) }),
  lancamento('streaming', null, 'Streaming no cartão do Rafael', 'Sua parte · vence em 28/12', 2500, 'rec', { manual: true })
];

/* ---------- Estados da Geral ---------- */
const dezembro = (extra = {}) => copiar({ cards: CARTOES, lancs: LANCAMENTOS, limites: LIMITES, ...extra });

/* Muda um lançamento do estado e devolve o próprio estado. */
function alterar(estado, id, mudanca) {
  Object.assign(estado.lancs.find(l => l.id === id), copiar(mudanca));
  return estado;
}
/* Deixa aberto na lista o banco e o cartão de um lançamento. */
const emFoco = (id, estado) => {
  const lista = Finny.partes.mostrar({ paineis: {}, escolhido: {}, inteira: {}, mes: estado.mes || '2026-12', cards: estado.cards, lancs: estado.lancs }, id);
  return { ...estado, paineis: lista.paineis, escolhido: lista.escolhido, inteira: lista.inteira };
};
/* Cartão com muitas compras, para o corte de 8, com as parcelas no fim. */
function listaLonga(extra = {}) {
  const lojas = ['Mercado da Vila', 'Farmácia Popular', 'Posto Avenida', 'Padaria do Bairro', 'Restaurante da Praça', 'Livraria Central', 'Papelaria Aurora', 'Café Jardim', 'Feira de sábado', 'Cinema'];
  const itens = ['Geladeira', 'Bicicleta', 'Sofá', 'Óculos', 'Colchão'], estado = dezembro(extra);
  for (let i = 0; i < 16; i++) estado.lancs.push(lancamento('longa' + i, 'nu5530', lojas[i % 10], String(19 - Math.floor(i * 0.8)).padStart(2, '0') + '/12', 2300 + (i * 3770) % 21000, 'mes'));
  itens.forEach((nome, i) => estado.lancs.push(lancamento('parcelada' + i, 'nu5530', nome, `${String(4 + i * 5).padStart(2, '0')}/0${5 + i}/2026`, 21000 - i * 3150, 'parc', parcela(`${8 - i}/10`, 210000 - i * 31500))));
  return emFoco('mercado', estado);
}
/* Seis pessoas nos cartões de Você. O total da fatura é o mesmo de dezembro(). */
function comMaisPessoas(extra = {}) {
  const estado = dezembro({ visao: 'v', pessoas: [['v', 'Você'], ['g', 'Gabi'], ['m', 'Mãe'], ['a', 'Adilson'], ['j', 'João'], ['n', 'Ana']].map(([id, n]) => ({ id, n })), ...extra });
  alterar(estado, 'posto', atribuida('a', 18000));
  alterar(estado, 'livraria', atribuida('j', 6450));
  return alterar(estado, 'academia', { r: [['v', 4490], ['n', 4500]], ed: true, antes: 'v' });
}
/* Edição recém-salva: o aviso com Desfazer guarda o estado anterior. */
const comAviso = (estado, anterior, texto) =>
  ({ ...estado, salvo: 'às 14:20', toast: { t: texto, volta: Finny.foto(Finny.completar(anterior)) } });

const PARCELAS_FUTURAS = {
  '2027-01': { fone: '3/3', curso: '12/12', notebook: '5/10', fogao: '4/6' },
  '2027-02': { notebook: '6/10', fogao: '5/6' },
  '2027-03': { notebook: '7/10', fogao: '6/6' }
};
function previsao(mes) {
  const posicoes = PARCELAS_FUTURAS[mes], numeroMes = mes.slice(5);
  const lancs = LANCAMENTOS.filter(l => ['plano', 'academia'].includes(l.id) || posicoes[l.id]).map(l => {
    const posicao = posicoes[l.id];
    const futuro = { id: l.id, c: l.c, d: l.d, v: l.v, t: l.t, q: posicao ? l.q : l.q.slice(0, 3) + numeroMes };
    if (posicao) Object.assign(futuro, { p: posicao, info: l.info });
    /* O Fogão foi atribuído à Mãe em todas as parcelas. As outras voltam a Você. */
    if (l.id === 'fogao') Object.assign(futuro, atribuida('m', l.v), { alcance: 'todas' });
    return futuro;
  });
  lancs.push(lancamento('streaming', null, 'Streaming no cartão do Rafael', 'Sua parte · vence em 28/' + numeroMes, 2500, 'rec', { manual: true }));
  return copiar({ cards: CARTOES, lancs, mes, situacao: 'prevista', hora: 'hoje às 14:02' });
}

/* Santander 4021 tem R$ 12,00 a mais no valor oficial do que no detalhamento. */
function novembroFechado() {
  const oficial = { it2345: 24590, nu5530: 59835, sa4021: 32190, it1234: 8000, in3456: 0, sa7788: 21000, c69012: 0 };
  return copiar({
    mes: '2026-11', situacao: 'fechada', hora: '03/12 às 09:10',
    cards: CARTOES.filter(c => c.id !== 'nu6120').map(c => ({ ...c, oficial: oficial[c.id] })),
    lancs: [
      lancamento('cinema', 'it2345', 'Cinema', '22/11', 5600, 'mes'),
      lancamento('plano', 'it2345', 'Plano de celular', '10/11', 10000, 'rec', comGabi(6000, 4000)),
      lancamento('academia', 'it2345', 'Academia', '05/11', 8990, 'rec'),
      lancamento('super', 'nu5530', 'Supermercado', '19/11', 27835, 'mes'),
      lancamento('notebook', 'nu5530', 'Notebook', '05/09/2026', 32000, 'parc', parcela('3/10', 320000)),
      lancamento('posto', 'sa4021', 'Posto Avenida', '14/11', 16000, 'mes'),
      lancamento('curso', 'sa4021', 'Curso online', '02/02/2026', 14990, 'parc', parcela('10/12', 179880)),
      lancamento('fone', 'it1234', 'Fone de ouvido', '20/11/2026', 8000, 'parc', { ...parcela('1/3', 24000), ...atribuida('g', 8000) }),
      lancamento('fogao', 'sa7788', 'Fogão', '08/10/2026', 21000, 'parc', { ...parcela('2/6', 126000), ...atribuida('m', 21000) })
    ]
  });
}

/* Janeiro já aberto: sugestões e lembrete esperam resposta, edição salva já conta. */
function janeiroAberto() {
  const s = previsao('2027-01');
  s.situacao = 'aberta';
  s.hora = 'hoje às 09:30';
  s.cards[0] = { ...s.cards[0], dono: 'v' };
  delete s.cards[0].novo;
  alterar(s, 'plano', comGabi(6000, 4000));
  alterar(s, 'notebook', { ...comGabi(16000, 16000), alcance: 'uma' });
  s.lancs = s.lancs.filter(l => l.id !== 'academia');
  s.lancs.splice(1, 0,
    lancamento('aurorast', 'it2345', 'Aurora Streaming', '14/01', 3990, 'mes', { sug: {
      t: 'Parece uma compra que se repete. Marcar como Recorrente?',
      op: [{ r: 'Marcar', ef: { t: 'rec' }, ok: 'Aurora Streaming agora é recorrente' }, { r: 'Agora não' }]
    } }),
    lancamento('revista', 'it2345', 'Revista Digital', '08/01', 2490, 'rec'));
  s.lancs.push(lancamento('padaria', 'in3456', 'Padaria do Bairro', '12/01', 2800, 'mes', { sug: {
    t: 'Em dezembro ficou com Gabi. Repetir aqui?',
    op: [{ r: 'Atribuir a Gabi', ef: { r: [['g', 2800]] }, ok: 'Padaria do Bairro: agora com Gabi' }, { r: 'Manter com Você' }]
  } }));
  s.ausentes = [{ id: 'academia', c: 'it2345', d: 'Academia', info: 'Veio em dezembro e ainda não apareceu em janeiro', sug: {
    lembrete: true, t: 'Pode chegar até o fechamento.', op: [{ r: 'Dispensar lembrete', ok: 'Lembrete dispensado' }]
  } }];
  return s;
}

/* Cartões que o banco não entregou. Sem lista, falham todos e sobra o que está em Pix e outros. */
function semResposta(estado, ids) {
  estado.cards.filter(c => !ids || ids.includes(c.id)).forEach(c => { c.falhou = true; });
  estado.lancs = estado.lancs.filter(l => ids ? !ids.includes(l.c) : !l.c);
  return estado;
}

/* ---------- Configurações, compartilhamento e lançamento manual ---------- */
const configuracoes = (extra = {}) => copiar({ tela: 'config', cards: CARTOES, lancs: LANCAMENTOS, usuarios: USUARIOS, acessos: ACESSOS, limites: LIMITES, ...extra });

/* permissoes: { idDoCartao: 'edita' | 'le' }. Quem entra só recebe esses cartões. */
function contaCompartilhada(nome, permissoes, pessoas) {
  const ids = Object.keys(permissoes);
  return copiar({
    conta: { nome, dono: 'Bruno' }, pessoas,
    cards: CARTOES.filter(c => ids.includes(c.id)).map(c => ({ ...c, perm: permissoes[c.id] })),
    lancs: LANCAMENTOS.filter(l => ids.includes(l.c))
  });
}

const adicionando = campos => dezembro({ modal: {
  q: 'lancar', onde: 'cartao', t: 'mes', desc: '', valor: '', cartao: 'it2345', venc: 'dez', data: '20/12/2026',
  base: 'parcela', qtd: '3', freq: 'mes', resp: 'v', volta: 'lancar', ...campos
} });

const login = (campos = {}) => ({ login: campos });

module.exports = { comMaisPessoas, emFoco, listaLonga,
  copiar, lancamento, atribuida, comGabi, LIMITES, dezembro, alterar, comAviso, previsao,
  novembroFechado, janeiroAberto, semResposta, configuracoes, contaCompartilhada, adicionando, comPendente, login
};
