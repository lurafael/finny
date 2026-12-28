/* Lista dos quadros, na ordem do canvas: grupo > fileiras > [arquivo, título, estado, altura].
   Sem altura, vale a de alturas.json. Janelas usam altura fixa porque cobrem só a área visível. */
const D = require('./dados.cjs');
const { dezembro, alterar, comGabi, configuracoes, adicionando, emFoco } = D;

const JANELA = 938, GAVETA = 1010;
const menuDe = (id, extra) => ({ menu: { q: 'resp', id, ...extra } });
const dividindo = (id, valor) => ({ modal: { q: 'dividir', id, a: 'v', b: 'g', va: valor, volta: 'resp-' + id } });

/* O Plano de celular de R$ 100,00 percorre os quadros de divisão: R$ 60,00 de Você e R$ 40,00 de Gabi. */
const planoMeioAMeio = extra => alterar(dezembro(extra), 'plano', comGabi(5000, 5000));

function semLancamentos() {
  const s = dezembro();
  s.lancs = [];
  s.cards = s.cards.filter(c => c.id !== 'nu6120');
  return s;
}
function feiraAdicionada() {
  const depois = dezembro();
  depois.lancs.unshift(D.lancamento('livro', 'it2345', 'Feira do livro', '20/12', 4200, 'mes', { manual: true, novo: true }));
  return D.comAviso(emFoco('livro', depois), dezembro(), 'Feira do livro adicionado em Itaú · Final 2345');
}
const divisaoAplicada = D.comAviso(emFoco('plano', dezembro(menuDe('plano'))), planoMeioAMeio(), 'Divisão salva');
const falhaAoSalvar = emFoco('plano', planoMeioAMeio({
  erroSalvar: 'Plano de celular continua em R$ 50,00 para Você e R$ 50,00 para Gabi. Os 60/40 que você aplicou estão guardados para tentar de novo.',
  pendente: { id: 'plano', t: 'Divisão salva', r: [['v', 6000], ['g', 4000]] }
}));

/* O banco mostra quatro estornos e a Pluggy enviou três. */
function compraComEstorno(falta) {
  const item = (id, d, p, v, t, extra = {}) => ({ id, d, p, v, t, ...extra });
  const estado = dezembro({ aberta: falta ? null : 'loja' });
  estado.cards = estado.cards.filter(c => c.id === 'it2345');
  estado.lancs = estado.lancs.filter(l => l.c === 'it2345');
  const itens = [item('p3', 'Loja Exemplo 03/04', '3/4', 1500, 'parc'), item('p4', 'Loja Exemplo 04/04', '4/4', 1500, 'parc'),
    item('e1', 'Estorno Loja Exemplo 01/04', '1/4', -1500, 'est', { falta, manual: !falta }),
    ...[2, 3, 4].map(n => item('e' + n, `Est PCJ Loja Exemplo -0${n}/04`, n + '/4', -1500, 'est'))];
  estado.lancs.unshift(D.lancamento('loja', 'it2345', 'Loja Exemplo', '08/10/2026', falta ? -1500 : -3000, 'est', { itens }));
  return emFoco('loja', estado);
}

/* Três ocultos, com dois marcados para voltar ao total. */
function emOcultos() {
  const estado = dezembro({ cat: 'ocultos', sel: ['mercado', 'farmacia'] });
  ['mercado', 'farmacia', 'livraria'].forEach(id => alterar(estado, id, { oculto: true }));
  return emFoco('mercado', estado);
}

const BRUNO = { id: 'v', n: 'Bruno' }, MAE = { id: 'm', n: 'Mãe' };

module.exports = [
  { id: 'g', titulo: 'Geral e meses', fileiras: [
    [
      ['Finny-3-Geral', '3 · Geral, fatura em aberto', dezembro()],
      ['Finny-3d-Fatura-Fechada', '3d · Nubank fechou, os outros continuam em aberto', D.comFechados(['Nubank'])],
      ['Finny-3b-Proxima-Fatura', '3b · Janeiro, com as compras depois do fechamento', D.janeiro({ paineis: { Nubank: true } })],
      ['Finny-3c-Tudo-Fechado', '3c · De volta a dezembro para pagar, tudo fechado', D.comFechados(['Nubank', 'Itaú', 'Santander', 'Inter', 'C6'])]
    ], [
      ['Finny-3-Dois-Limites', '3 · Visão Você, dois limites', dezembro({ visao: 'v' })],
      ['Finny-3-Conta-Do-Limite', '3 · Visão Você, conta do limite aberta', dezembro({ visao: 'v', menu: { q: 'limite', id: 'mes' } })],
      ['Finny-3-Ultimas-Parcelas', '3 · Visão Você, Últimas parcelas aberta', dezembro({ visao: 'v', ultimas: true })],
      ['Finny-3-Somente-Meus', '3 · Visão Você, Somente meus lançamentos', dezembro({ visao: 'v', origem: 'pessoa' })],
      ['Finny-3-Somente-Da-Gabi', '3 · Visão Gabi, Somente de Gabi', dezembro({ visao: 'g', origem: 'pessoa' })],
      ['Finny-3-Mais-Pessoas', '3 · Visão Você, seis pessoas e balão aberto', D.comMaisPessoas({ menu: { q: 'resto', id: 'resto' } })],
      ['Finny-3-Um-Limite', '3 · Visão Gabi, um limite', dezembro({ visao: 'g', limites: { ...D.LIMITES, g: { fixos: 20000 } } })],
      ['Finny-3-Sem-Limite', '3 · Visão Gabi, compra dividida em outro cartão e Pix', dezembro({ visao: 'g', paineis: { 'Pix e outros': true } })],
      ['Finny-3-Mae', '3 · Visão Mãe, compra em outro cartão e sem Pix', dezembro({ visao: 'm', paineis: { 'Pix e outros': true } })],
      ['Finny-3-Geral-Parcial', '3 · Recorte de cartões', dezembro({ recorte: ['nu6120', 'sa4021', 'c69012'] })]
    ], [
      ['Finny-3-Geral-Incompleta', '3 · Leitura parcial, faltam cartões', D.semResposta(dezembro(), ['sa4021', 'in3456'])],
      ['Finny-3e-Indisponivel', '3e · Falha ao carregar, total indisponível', D.semResposta(dezembro({ hora: 'hoje às 14:02' }))],
      ['Finny-3f-Primeira-Leitura', '3f · Primeira leitura', { leitura: 'primeira' }],
      ['Finny-3g-Atualizando', '3g · Atualizando com dados na tela', dezembro({ leitura: 'atualizando' })],
      ['Finny-3h-Sem-Lancamentos', '3h · Fatura zerada e lista vazia', semLancamentos()]
    ], [
      ['Finny-3i-Estorno-A-Confirmar', '3i · Compra agrupada, estorno a confirmar', compraComEstorno(true)],
      ['Finny-3j-Ajuste-Manual', '3j · Compra agrupada, ajuste confirmado', compraComEstorno(false)],
      ['Finny-3k-Sem-Vencimento', '3k · Compras sem vencimento, esperando resposta', D.semVencimento()]
    ]
  ] },
  { id: 'r', titulo: 'Revisão na Geral', fileiras: [
    [
      ['Finny-2-Revisao', '2 · Filtro por Parcelados e recorrentes', dezembro({ cat: 'fixos' })],
      ['Finny-2i-Busca-Por-Valor', '2i · Busca por valor', dezembro({ busca: '80' })],
      ['Finny-2m-Busca-Vazia', '2m · Busca sem resultado', dezembro({ busca: 'padoca' })],
      ['Finny-2n-Selecao-Em-Lote', '2n · Filtro com seleção em lote', dezembro({ cat: 'mes', sel: ['livraria', 'mercado'] })],
      ['Finny-2w-Selecao-Com-Estornos', '2w · Seleção com estornos e encargos', dezembro({ paineis: { Nubank: true, Santander: true }, sel: ['mercado', 'farmacia', 'notebook', 'iof', 'estorno'] })],
      ['Finny-2x-Compra-Com-Estornos', '2x · Compra com estornos selecionada inteira', { ...compraComEstorno(false), sel: ['loja', 'livraria'] }],
      ['Finny-2t-Lista-Longa', '2t · Cartão com muitos lançamentos', D.listaLonga()],
      ['Finny-2u-Fora-Do-Total', '2u · Lançamento oculto, fora do total', emFoco('mercado', alterar(dezembro(), 'mercado', { oculto: true }))],
      ['Finny-2y-Filtro-Ocultos', '2y · Filtro Ocultos com seleção', emOcultos()]
    ], [
      ['Finny-2f-Menu-Pessoa', '2f · Menu aberto, dividir com alguém', emFoco('academia', dezembro(menuDe('academia')))],
      ['Finny-2v-Criar-Responsavel', '2v · Criar responsável ao digitar', emFoco('academia', dezembro(menuDe('academia', { t: 'Joana' })))],
      ['Finny-2g-Menu-Dividida', '2g · Menu aberto, compra dividida', emFoco('plano', dezembro(menuDe('plano')))],
      ['Finny-2s-Menu-Tipo', '2s · Menu aberto, compra do mês ou recorrente', emFoco('livraria', dezembro({ menu: { q: 'tipo', id: 'livraria' } }))],
      ['Finny-2b-Dividir', '2b · Editar divisão', emFoco('plano', dezembro(dividindo('plano', '60,00'))), JANELA],
      ['Finny-2e-Valor-Invalido', '2e · Valor inválido na divisão', emFoco('plano', dezembro(dividindo('plano', '120,00'))), JANELA],
      ['Finny-2o-Divisao-Aplicada', '2o · Divisão salva', divisaoAplicada],
      ['Finny-2p-Falha-Ao-Salvar', '2p · Falha ao salvar a edição', falhaAoSalvar]
    ], [
      ['Finny-2q-Escolher-Parcelas', '2q · Só esta parcela ou todas as parcelas', emFoco('notebook', dezembro({ modal: { q: 'alcance', acao: 'dividir', id: 'notebook', v: 'g', volta: 'resp-notebook' } })), JANELA]
    ]
  ] },
  { id: 'c', titulo: 'Configurações e acesso', fileiras: [
    [
      ['Finny-1-Cartoes', '1 · Configurações', configuracoes()],
      ['Finny-1f-Dar-Acesso', '1f · Digitando o e-mail de quem vai acessar', configuracoes({ digitando: { p: 'g', t: 'joana@exemplo.com' } })],
      ['Finny-1j-Ainda-Nao-Entrou', '1j · Acesso liberado, ainda não entrou', configuracoes(D.comPendente())],
      ['Finny-1g-Arrastando', '1g · Arrastando um cartão', configuracoes({ arrasto: { id: 'nu5530', origem: 'v', dono: 'g', antes: 'in3456', w: 293, x: 540, y: 690 } })],
      ['Finny-1h-Mover-Para', '1h · Mover sem arrastar', configuracoes({ menu: { q: 'mover', id: 'sa7788' } })],
      ['Finny-1b-Responsavel', '1b · Editar responsável', configuracoes({ modal: { q: 'dono', p: 'g', nome: 'Gabi', lf: '200,00', lc: '', volta: 'editar-g' } }), GAVETA],
      ['Finny-1e-Excluir', '1e · Excluir responsável, decisão pendente', configuracoes({ modal: { q: 'excluir', p: 'g', volta: 'editar-g' } }), JANELA]
    ], [
      ['Finny-1c-Carregando', '1c · Carregando Configurações', configuracoes({ leitura: 'carregando' })],
      ['Finny-1d-Dados-Parciais', '1d · Acessos não carregaram', configuracoes({ semAcessos: true })],
      ['Finny-1i-Falha', '1i · Configurações não abriram', configuracoes({ leitura: 'falha' })]
    ], [
      ['Finny-5-Conta-Da-Gabi', '5 · Conta da Gabi, só a aba dela', D.contaDaGabi()],
      ['Finny-5a-Editando', '5a · Conta da Gabi, mudando o responsável', emFoco('padaria', D.contaDaGabi(menuDe('padaria')))],
      ['Finny-5b-Configuracoes-Da-Gabi', '5b · Conta da Gabi, Configurações', D.contaDaGabi({ tela: 'config' })],
      ['Finny-5c-Limites-Da-Gabi', '5c · Conta da Gabi, definindo os limites', D.contaDaGabi({ tela: 'config', modal: { q: 'dono', p: 'g', nome: 'Gabi', lf: '200,00', lc: '', volta: 'editar-g' } }), GAVETA]
    ]
  ] },
  { id: 'm', titulo: 'Lançamentos manuais', fileiras: [
    [
      ['Finny-4h-Novo', '4h · Novo, lançamento ou responsável', dezembro({ menu: { q: 'novo', id: 'novo' } })],
      ['Finny-4-Lancamento-Cartao', '4 · Cartão, compra do mês', adicionando({ desc: 'Feira do livro', valor: '42,00' }), JANELA],
      ['Finny-4b-Lancamento-Parcelado', '4b · Cartão, parcelado', adicionando({ t: 'parc', desc: 'Cadeira de escritório', valor: '150,00', cartao: 'nu5530' }), JANELA],
      ['Finny-4c-Lancamento-Pix', '4c · Pix e outros, gasto por Pix', adicionando({ onde: 'fora', desc: 'Presente de aniversário', valor: '90,00' }), JANELA],
      ['Finny-4d-Lancamento-Recorrente', '4d · Pix e outros, recorrente', adicionando({ onde: 'fora', t: 'rec', desc: 'Aula de violão', valor: '120,00', data: '27/12/2026' }), JANELA],
      ['Finny-4e-Lancamento-Invalido', '4e · Valor inválido, Adicionar bloqueado', adicionando({ desc: 'Feira do livro', valor: '0,00', tocado: true }), JANELA],
      ['Finny-4f-Salvando', '4f · Salvando', adicionando({ desc: 'Feira do livro', valor: '42,00', salvando: true }), JANELA],
      ['Finny-4g-Adicionado', '4g · De volta à lista, lançamento inserido', feiraAdicionada()]
    ]
  ] },
  { id: 'l', titulo: 'Login', fileiras: [
    [
      ['Finny-6-Entrar', '6 · Entrar com o Google', D.login()],
      ['Finny-6b-Aguardando', '6b · Aguardando o Google', D.login({ esperando: true })],
      ['Finny-6c-Cancelado', '6c · Janela do Google fechada', D.login({ aviso: 'cancelado' })],
      ['Finny-6d-Falha', '6d · Google não respondeu', D.login({ aviso: 'falha' })],
      ['Finny-6e-Sessao-Terminou', '6e · Sessão terminou', D.login({ aviso: 'expirado' })],
      ['Finny-6f-Sem-Cartoes', '6f · Entrou, mas ninguém liberou cartões', D.login({ dentro: true, email: 'gabi@exemplo.com' })]
    ]
  ] }
];
