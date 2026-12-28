import type { Page } from '@playwright/test';
import { agrupar, dinheiro, emBancos, novembro } from './grupos';
import { resumoPessoal } from './resumo-pessoal';

const pessoa = (numero: number, nome: string) => ({ id: `${numero}0000000-0000-0000-0000-00000000000${numero}`, nome });
export const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
export const gabi = pessoa(4, 'Gabi');
/** Na ordem do servidor: Você e depois a ordem alfabética. Adilson e Ângela dividem a inicial, e Rui é a sétima pessoa. */
export const pessoas = [voce, pessoa(1, 'Adilson'), pessoa(2, 'Ângela'), pessoa(3, 'bruno'), gabi, pessoa(5, 'Mãe'), pessoa(6, 'Rui')];

const linha = (id: string, descricao: string, data: string, tipo: string, centavos: number, dono = voce, extra = {}) => ({
  id, descricao, data, tipo, valor: dinheiro(centavos), responsavel: dono.nome, versaoTipo: ['Compra do mês', 'Recorrente'].includes(tipo) ? 0 : null,
  atribuicao: { responsavelId: dono.id, versao: 0 } as object | null, divisao: null as object | null, ...extra });
const fixa = { atribuicao: null };
const parcelada = 'Compra 08/10/2026';

const cartoes = [
  { nome: 'Itaú · Final 2345', dono: 'Você', linhas: [
    linha('restaurante', 'Restaurante da Praça', '19/12/2026', 'Compra do mês', 8000),
    linha('livraria', 'Livraria Central', '18/12/2026', 'Compra do mês', 6450, gabi),
    linha('celular', 'Plano de celular', '10/12/2026', 'Recorrente', 10000, voce, { responsavel: 'Você e Gabi', atribuicao: null,
      divisao: { versao: 0, categoria: 'Parcelados e recorrentes', partes: [
        { responsavelId: voce.id, nome: 'Você', valor: dinheiro(6000) }, { responsavelId: gabi.id, nome: 'Gabi', valor: dinheiro(4000) }] } }),
    linha('iof', 'IOF de compra internacional', '07/12/2026', 'Encargo', 587, voce, fixa),
    linha('estorno', 'Estorno de compra dividida', '05/12/2026', 'Estorno', -1000, voce, { ...fixa, responsavel: 'Você e Gabi' }),
    linha('notebook', 'Notebook', 'Compra 05/09/2026', 'Parcela 4/10', 32000, pessoas[1]),
    linha('loja', 'Loja Exemplo', parcelada, '1 parcela · 1 estorno', 500, voce, { ...fixa, responsavel: 'Vários responsáveis', itens: [
      linha('loja-3', 'Loja Exemplo 03/04', parcelada, 'Parcela 3/4', 1500, gabi, fixa),
      linha('loja-e', 'Est Loja Exemplo 01/04', parcelada, 'Estorno 1/4', -1000, voce, fixa),
      linha('loja-s', 'Estorno Loja Exemplo 02/04', parcelada, 'Estorno 2/4', -1500, voce, { ...fixa, responsavel: null, sugestao: true })] }),
  ] },
  { nome: 'Itaú · Final 1234', dono: 'Gabi', linhas: [linha('feira', 'Feira de sábado', '13/12/2026', 'Compra do mês', 8000, gabi)] },
  { nome: 'Itaú · Final 6120', dono: null, linhas: [linha('papelaria', 'Papelaria Aurora', '16/12/2026', 'Compra do mês', 7200)] },
  ...[['Nubank · Final 5530', 'Você'], ['Santander · Final 4021', 'Mãe'], ['Inter · Final 3456', 'Gabi'], ['C6 · Final 7001', 'Você'], ['Banco Exemplo · Final 8002', 'Rui']]
    .map(([nome, dono]) => ({ nome, dono, linhas: [linha('de-' + nome, 'Mercado da Vila', '17/12/2026', 'Compra do mês', 5000)] })),
];
const soma = (linhas: { valor: { decimal: string } }[]) => dinheiro(linhas.reduce((total, item) => total + Math.round(Number(item.valor.decimal) * 100), 0));

export function fatura(responsavelId?: string | null) {
  const dono = pessoas.find(({ id }) => id === responsavelId)?.nome;
  const daVisao = cartoes.filter(cartao => !dono || cartao.dono === dono);
  const linhas = daVisao.flatMap(cartao => cartao.linhas);
  const categorias = (centavos: number) => ['Parcelados e recorrentes', 'Compras do mês', 'Encargos']
    .map((nome, posicao) => ({ nome, valor: dinheiro(posicao === 1 ? centavos : 0) }));
  return {
    situacao: 'completa', vencimento: '2026-12', mes: novembro, cobertura: [], coberturaExibicao: '14 lançamentos em 8 de 8 cartões',
    ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
    abas: [voce, gabi], abaAtiva: responsavelId ?? null, responsaveis: pessoas,
    cartoesDaVisao: daVisao.map(({ nome }) => ({ id: nome, nome, selecionado: true })),
    total: soma(linhas), categorias: categorias(49000),
    totaisPorResponsavel: pessoas.map((responsavel, posicao) => ({ responsavel, categorias: categorias(posicao ? 5000 : 49000), valor: dinheiro(posicao ? 5000 : 49000) })),
    resumoPessoal: resumoPessoal(responsavelId, [{ responsavel: voce, centavos: 40000 }, { responsavel: gabi, centavos: 8000 }], dinheiro),
    outrosCartoes: responsavelId ? { mesExibicao: 'dezembro', total: dinheiro(0), totalVisivel: dinheiro(0), totalComPix: dinheiro(0),
      totalVisivelComPix: dinheiro(0), quantidadeTotal: 0, quantidadeVisivel: 0, lancamentos: [], partes: [] } : null,
    revisao: { quantidadeTotal: 14, quantidadeVisivel: 14, subtotalVisivel: soma(linhas), categorias: [
      { chave: 'parcelados-e-recorrentes', nome: 'Parcelados e recorrentes', quantidade: 3 }, { chave: 'compras-do-mes', nome: 'Compras do mês', quantidade: 9 },
      { chave: 'estornos-e-encargos', nome: 'Estornos e encargos', quantidade: 2 }] },
    ...emBancos(daVisao.map(({ nome, dono, linhas }) => ({ id: nome, nome, dono, bandeira: 'Mastercard', subtotal: soma(linhas), subtotalVisivel: soma(linhas),
      quantidadeTotal: linhas.length, quantidadeVisivel: linhas.length, situacao: 'completa', vencimentoExibicao: '28/12', semResponsavel: !dono, ...agrupar(linhas) }))),
  };
}

/** O mesmo recorte em Configurações. */
export function catalogo() {
  const configurar = ({ nome, dono, linhas }: typeof cartoes[number]) => ({ id: nome, nome, instituicao: nome.split(' · ')[0], final: nome.split('Final ')[1],
    bandeira: 'Mastercard', versao: 0, responsavelId: pessoas.find(item => item.nome === dono)?.id ?? null, quantidade: linhas.length, subtotal: soma(linhas) });
  return {
    semResponsavel: cartoes.filter(cartao => !cartao.dono).map(configurar),
    responsaveis: pessoas.map(responsavel => {
      const dela = cartoes.filter(cartao => cartao.dono === responsavel.nome);
      return { responsavel, total: soma(dela.flatMap(cartao => cartao.linhas)), totalParcial: false, cartoesNaFatura: dela.length, cartoes: dela.map(configurar) };
    }),
  };
}

export async function instalar(page: Page, caminho = '/') {
  await page.route('**/api/auth/sessao', route => route.fulfill({
    json: { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: fatura(new URL(route.request().url()).searchParams.get('responsavelId')) }));
  await page.route('**/api/configuracoes/cartoes', route => route.fulfill({ json: catalogo() }));
  await page.route('**/api/acessos', route => route.fulfill({ json: { liberados: [], entraram: [] } }));
  await page.goto(caminho);
}
