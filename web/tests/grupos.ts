import type { Page } from '@playwright/test';

interface Linha { id: string; data: string; valor: { decimal: string; formatado: string } }
interface Cartao { id: string; nome: string; lancamentos?: unknown[]; subtotal: Valor | null; subtotalVisivel?: Valor }
type Valor = Linha['valor'];

export const dinheiro = (centavos: number): Valor => ({
  decimal: (centavos / 100).toFixed(2),
  formatado: `${centavos < 0 ? '-' : ''}R$ ${(Math.abs(centavos) / 100).toFixed(2).replace('.', ',')}`,
});
const somar = (valores: Valor[]) => dinheiro(valores.reduce((soma, valor) => soma + Math.round(Number(valor.decimal) * 100), 0));

/** Monta `lancamentos` e `partes` como o servidor. As linhas chegam na ordem de exibição, e "Compra 08/10/2026" indica uma parcela. */
export function agrupar<Item extends Linha>(linhas: Item[]) {
  const lancamentos = linhas.map(item => ({ ...item, dia: item.data.replace('Compra ', '').split('/').reverse().join('-') }));
  const partes = ['compras', 'parcelas'].flatMap(tipo => {
    const daParte = lancamentos.filter(item => item.data.startsWith('Compra') === (tipo === 'parcelas'));
    return daParte.length ? [{ tipo, quantidade: daParte.length, totalVisivel: somar(daParte.map(item => item.valor)), lancamentoIds: daParte.map(item => item.id) }] : [];
  });
  return { lancamentos, partes };
}

/**
 * Monta `cartoes` e `bancos` a partir de nomes como "Itaú •• 2345". Os bancos seguem a ordem dos cartões recebidos e
 * deixam fora os cartões sem lançamentos, como no servidor.
 * Com busca, `daVisao` traz também os cartões sem resultado, que contam no total do banco.
 */
export function emBancos<Item extends Cartao>(recebidos: Item[], daVisao: Cartao[] = recebidos) {
  const cartoes = recebidos.map(cartao => ({ dono: null, ...cartao, banco: cartao.nome.split(' •• ')[0], final: cartao.nome.split(' •• ')[1] }));
  const naLista = cartoes.filter(({ subtotal, lancamentos }) => !subtotal || lancamentos?.length !== 0);
  const bancos = [...new Set(naLista.map(cartao => cartao.banco))].map(nome => {
    const doBanco = naLista.filter(cartao => cartao.banco === nome);
    const integrais = daVisao.filter(cartao => cartao.nome.startsWith(nome + ' ')).flatMap(cartao => cartao.subtotal ?? []);
    return { nome, total: integrais.length ? somar(integrais) : null, cartaoIds: doBanco.map(cartao => cartao.id),
      totalVisivel: somar(doBanco.flatMap(cartao => cartao.subtotalVisivel ?? cartao.subtotal ?? [])) };
  });
  return { cartoes, bancos };
}

/** Só o primeiro banco começa aberto. */
export async function abrirBancos(page: Page) {
  const fechados = page.locator('.banco-abre[aria-expanded="false"]');
  await page.locator('.banco-abre').first().waitFor();
  while (await fechados.count()) await fechados.first().click();
}
