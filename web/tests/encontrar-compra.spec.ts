import { expect, test, type Page, type Route } from '@playwright/test';
import { abrirPrimeiroBanco, abrirBancos, agrupar, emBancos, novembro } from './grupos';

test.beforeEach(({ page }) => abrirPrimeiroBanco(page));

const dinheiro = (centavos: number) => ({
  decimal: (centavos / 100).toFixed(2),
  formatado: `${centavos < 0 ? '-' : ''}R$ ${(Math.abs(centavos) / 100).toFixed(2).replace('.', ',').replace(/\B(?=(\d{3})+,)/g, '.')}`,
});
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Gabi' };
const categorias = [
  { chave: 'parcelados-e-recorrentes', nome: 'Parcelados e recorrentes' },
  { chave: 'compras-do-mes', nome: 'Compras do mês' },
  { chave: 'estornos-e-encargos', nome: 'Estornos e encargos' },
];

/** Dados do canvas que cabem nesta entrega. */
const compras = [
  { id: 'mercado', cartao: 0, descricao: 'Mercado do Bairro', centavos: 6450, categoria: 1 },
  { id: 'restaurante', cartao: 0, descricao: 'Restaurante da Praça', centavos: 8000, categoria: 1 },
  { id: 'notebook', cartao: 1, descricao: 'Notebook', centavos: 32000, categoria: 0 },
  { id: 'estorno', cartao: 1, descricao: 'Estorno da loja', centavos: -6450, categoria: 2 },
  { id: 'fone', cartao: 2, descricao: 'Fone de ouvido', centavos: 8000, categoria: 0 },
];
const cartoes = ['Itaú · Final 2345', 'Nubank · Final 5530', 'Santander · Final 4021'];
type Compra = typeof compras[number];
const soma = (itens: Compra[]) => itens.reduce((total, item) => total + item.centavos, 0);

/** Imita a resposta do servidor. As regras da correspondência são provadas em EncontrarCompraTests. */
function fatura({ busca = '', categoria = 'todos', itens = compras, dono = voce, versao = 0 } = {}) {
  const termo = busca.trim().toLowerCase();
  const filtrada = termo !== '' || categoria !== 'todos';
  const visiveis = itens.filter(item => (categoria === 'todos' || categorias[item.categoria].chave === categoria) &&
    (!termo || item.descricao.toLowerCase().includes(termo) || dinheiro(Math.abs(item.centavos)).formatado.slice(3).startsWith(termo)));
  const colunas = categorias.map((item, indice) => ({ nome: item.nome, valor: dinheiro(soma(itens.filter(linha => linha.categoria === indice))) }));
  return {
    situacao: 'completa', vencimento: '2026-12', mes: novembro,
    ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02', cobertura: [],
    coberturaExibicao: `${itens.length} lançamentos em 3 de 3 cartões`,
    total: dinheiro(soma(itens)), categorias: colunas, responsaveis: [voce, gabi],
    totaisPorResponsavel: [{ responsavel: voce, categorias: colunas, valor: dinheiro(soma(itens)) }],
    revisao: {
      quantidadeTotal: itens.length, quantidadeVisivel: visiveis.length, subtotalVisivel: dinheiro(soma(visiveis)),
      categorias: categorias.map((item, indice) => ({ ...item, quantidade: itens.filter(linha => linha.categoria === indice).length })),
    },
    ...emBancos(cartoes.map((nome, indice) => {
      const todas = itens.filter(item => item.cartao === indice);
      const linhas = visiveis.filter(item => item.cartao === indice);
      return {
        id: nome, nome, bandeira: 'VISA', situacao: 'completa', vencimentoExibicao: null, subtotal: dinheiro(soma(todas)),
        quantidadeTotal: todas.length, quantidadeVisivel: linhas.length, subtotalVisivel: dinheiro(soma(linhas)),
        ...agrupar(linhas.map(({ id, descricao, centavos, categoria: tipo }) => ({
          id, descricao, data: '18/12/2026', tipo: ['Parcela 4/10', 'Compra do mês', 'Estorno'][tipo], valor: dinheiro(centavos),
          responsavel: id === 'mercado' ? dono.nome : 'Você',
          atribuicao: tipo === 2 ? null : { responsavelId: id === 'mercado' ? dono.id : voce.id, versao: id === 'mercado' ? versao : 0 },
        }))),
      };
    }).filter(cartao => !filtrada || cartao.lancamentos.length)),
  };
}

/** A leitura do mês, sem busca nem categoria. */
const LEITURA_INTEGRAL = /\/api\/faturas\/aberta(\?mes=[^&]*)?$/;
const criterios = (route: Route) => {
  const { mes: _, ...pedidos } = Object.fromEntries(new URL(route.request().url()).searchParams);
  return pedidos;
};
const busca = (page: Page) => page.getByRole('searchbox', { name: 'Buscar por valor ou lançamento' });
const categoria = (page: Page, nome: string) => page.getByRole('group', { name: 'Categoria' }).getByRole('button', { name: nome });
const lancamentos = (page: Page) => page.getByRole('region', { name: 'Lançamentos', exact: true });
const linhas = (page: Page) => lancamentos(page).locator('.lancamento-nome:visible');
const totalDaFatura = (page: Page) => page.getByRole('region', { name: 'Faturas em aberto' }).getByText('R$ 480,00');

/** Responde a todas as consultas e devolve os critérios pedidos depois da abertura. */
async function abrir(page: Page, responder = (route: Route) => route.fulfill({ json: fatura(criterios(route)) })) {
  const pedidos: Record<string, string>[] = [];
  await page.route('**/api/faturas/aberta?*', route => { pedidos.push(criterios(route)); return responder(route); });
  await page.route(LEITURA_INTEGRAL, route => route.fulfill({ json: fatura() }));
  await page.goto('/');
  await abrirBancos(page);
  await expect(linhas(page)).toHaveCount(5);
  return pedidos;
}

test.beforeEach(({ page }) => page.route('**/api/auth/sessao', route => route.fulfill({
  json: { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' },
})));

test('BUS-01 BUS-11 a Geral abre sem filtro, com as contagens, abaixo de Totais', async ({ page }) => {
  await abrir(page);
  await expect(busca(page)).toHaveValue('');
  await expect(page.getByRole('group', { name: 'Categoria' }).getByRole('button'))
    .toHaveText(['Todos 5', 'Parcelados e recorrentes 2', 'Compras do mês 2', 'Estornos e encargos 1']);
  await expect(categoria(page, 'Todos')).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByRole('button', { name: 'Limpar filtros' })).toHaveCount(0);
  const topo = async (alvo: ReturnType<typeof busca>) => (await alvo.boundingBox())!.y;
  expect(await topo(busca(page))).toBeGreaterThan(await topo(page.getByRole('region', { name: 'Totais' })));
  expect(await topo(busca(page))).toBeLessThan(await topo(page.getByRole('region', { name: cartoes[0] })));

  await busca(page).fill('mercado');
  await expect(linhas(page)).toHaveCount(1);
  await page.reload();
  await abrirBancos(page);
  await expect(linhas(page)).toHaveCount(5);
  await expect(busca(page)).toHaveValue('');
});

test('BUS-02 BUS-04 BUS-07 a busca reduz a lista e mantém os valores integrais', async ({ page }) => {
  await abrir(page);
  await busca(page).fill('80');
  await expect(linhas(page)).toHaveText([/^Restaurante da Praça/, /^Fone de ouvido/]);
  await expect(lancamentos(page).getByRole('status')).toHaveText('Mostrando 2 de 5 lançamentos · subtotal visível na fatura R$ 160,00');
  await expect(totalDaFatura(page)).toBeVisible();
  await expect(page.getByRole('region', { name: 'Totais' }).getByRole('row', { name: /^Total .*R\$ 480,00$/ })).toBeVisible();
  await expect(page.locator('.banco-total')).toHaveText(['R$ 80,00de R$ 144,50', 'R$ 80,00']);
  // Quando tudo do banco está visível, a referência seria o mesmo valor.
  await expect(page.getByRole('region', { name: cartoes[1] })).toHaveCount(0);
});

test('BUS-10 a categoria se combina com a busca e Todos remove só a categoria', async ({ page }) => {
  const pedidos = await abrir(page);
  await busca(page).fill('80');
  await expect(linhas(page)).toHaveCount(2);
  await categoria(page, 'Parcelados e recorrentes').click();
  await expect(linhas(page)).toHaveText([/^Fone de ouvido/]);
  await expect(categoria(page, 'Parcelados e recorrentes')).toHaveAttribute('aria-pressed', 'true');
  await categoria(page, 'Todos').click();
  await expect(linhas(page)).toHaveCount(2);
  await expect(busca(page)).toHaveValue('80');
  expect(pedidos.map(item => item.categoria)).toEqual(['todos', 'parcelados-e-recorrentes', 'todos']);
});

test('BUS-05 BUS-06 sem correspondência, descreve a consulta e Limpar filtros restaura a lista com o foco na busca', async ({ page }) => {
  await abrir(page);
  await categoria(page, 'Compras do mês').click();
  await busca(page).fill('padoca');
  await expect(lancamentos(page).getByRole('status')).toHaveText(
    'Nenhum lançamento encontradoNada com “padoca” em Compras do mês neste vencimento. O total da fatura não muda.');
  await expect(totalDaFatura(page)).toBeVisible();
  await expect(page.getByText('Nenhum lançamento neste vencimento')).toHaveCount(0);
  const limpar = page.getByRole('button', { name: 'Limpar filtros' });
  await limpar.focus();
  await page.keyboard.press('Enter');
  await expect(linhas(page)).toHaveCount(5);
  await expect(busca(page)).toBeFocused();
  await expect(busca(page)).toHaveValue('');
  await expect(categoria(page, 'Todos')).toHaveAttribute('aria-pressed', 'true');

  await busca(page).fill('mercado');
  await expect(linhas(page)).toHaveCount(1);
  await limpar.click();
  await expect(linhas(page)).toHaveCount(5);
  await expect(busca(page)).toBeFocused();
});

test('BUS-13 digitar em rajada envia uma consulta, 300 ms depois da última tecla', async ({ page }) => {
  await page.clock.install();
  const pedidos = await abrir(page);
  await page.clock.pauseAt(Date.now() + 60_000);
  for (const letra of 'mercado') {
    await page.keyboard.press('Tab').then(() => busca(page).focus());
    await page.keyboard.press(letra);
    await page.clock.runFor(200);
  }
  await expect(lancamentos(page).getByRole('status')).toHaveText('Buscando lançamentos…');
  await page.clock.runFor(99);
  expect(pedidos).toEqual([]);
  await page.clock.runFor(1);
  await expect(linhas(page)).toHaveText([/^Mercado do Bairro/]);
  expect(pedidos).toEqual([{ busca: 'mercado', categoria: 'todos' }]);
});

test('BUS-08 a resposta de uma busca superada não substitui a atual', async ({ page }) => {
  let liberar = () => {};
  const espera = new Promise<void>(resolve => { liberar = resolve; });
  await abrir(page, async route => {
    const pedido = criterios(route);
    if (pedido.busca === 'fone') await espera;
    await route.fulfill({ json: fatura(pedido) }).catch(() => { /* A tela cancelou a consulta. */ });
  });
  const superada = page.waitForRequest('**/aberta?busca=fone*');
  const cancelada = page.waitForEvent('requestfailed');
  await busca(page).fill('fone');
  await superada;
  await expect(lancamentos(page).getByRole('status')).toHaveText('Buscando lançamentos…');
  await busca(page).fill('mercado');
  expect((await cancelada).url()).toContain('busca=fone');
  await expect(linhas(page)).toHaveText([/^Mercado do Bairro/]);
  liberar();
  await page.waitForTimeout(200);
  await expect(linhas(page)).toHaveText([/^Mercado do Bairro/]);
});

test('BUS-06 limpar durante a consulta descarta a resposta', async ({ page }) => {
  let liberar = () => {};
  const espera = new Promise<void>(resolve => { liberar = resolve; });
  await abrir(page, async route => { await espera; await route.fulfill({ json: fatura(criterios(route)) }).catch(() => {}); });
  await categoria(page, 'Compras do mês').click();
  await page.getByRole('button', { name: 'Limpar filtros' }).click();
  liberar();
  await page.waitForTimeout(200);
  await expect(linhas(page)).toHaveCount(5);
  await expect(lancamentos(page).getByRole('status')).toHaveCount(0);
});

test('BUS-08 a falha preserva os critérios, esconde a lista antiga e permite tentar de novo', async ({ page }) => {
  let falhar = true;
  await abrir(page, route => falhar ? route.fulfill({ status: 500 }) : route.fulfill({ json: fatura(criterios(route)) }));
  await categoria(page, 'Compras do mês').click();
  await expect(page.getByRole('alert')).toContainText('Não deu para buscar os lançamentos.');
  await busca(page).fill('mercado');
  await expect(page.getByRole('alert')).toContainText('Não deu para buscar os lançamentos.');
  await expect(linhas(page)).toHaveCount(0);
  await expect(totalDaFatura(page)).toBeVisible();
  falhar = false;
  await page.getByRole('button', { name: 'Tentar de novo' }).press('Enter');
  await expect(busca(page)).toBeFocused();
  await expect(linhas(page)).toHaveText([/^Mercado do Bairro/]);
  await expect(busca(page)).toHaveValue('mercado');
  await expect(categoria(page, 'Compras do mês')).toHaveAttribute('aria-pressed', 'true');
});

test('BUS-08 perder a sessão na busca leva à entrada', async ({ page }) => {
  let encerrada = false;
  await page.route('**/api/auth/sessao', route => route.fulfill({ json: encerrada ? { estado: 'expirada', antifalsificacao: 'token' }
    : { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
  await abrir(page, route => { encerrada = true; return route.fulfill({ status: 401 }); });
  await busca(page).fill('mercado');
  await expect(page.getByRole('button', { name: 'Entrar com o Google' })).toBeVisible();
  await expect(page.getByText('Mercado do Bairro')).toHaveCount(0);
});

test('BUS-09 atribuir com filtro ativo reaplica os critérios aos dados novos', async ({ page }) => {
  let dono = voce;
  const estado = () => ({ dono, versao: dono === voce ? 0 : 1 });
  const pedidos = await abrir(page, route => route.fulfill({ json: fatura({ ...criterios(route), ...estado() }) }));
  await page.route(LEITURA_INTEGRAL, route => route.fulfill({ json: fatura(estado()) }));
  await page.route('**/lancamentos/mercado/atribuicao*', route => { dono = gabi; return route.fulfill({ json: fatura(estado()) }); });
  await busca(page).fill('mercado');
  await expect(linhas(page)).toHaveCount(1);
  const responsavel = page.getByRole('button', { name: 'Responsável por Mercado do Bairro' });
  await responsavel.click();
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await expect(responsavel).toHaveText('Gabi');
  await expect(responsavel).toBeFocused();
  await expect(linhas(page)).toHaveCount(1);
  expect(pedidos).toEqual([{ busca: 'mercado', categoria: 'todos' }, { busca: 'mercado', categoria: 'todos' }]);
  await page.getByRole('button', { name: 'Limpar filtros' }).click();
  await expect(linhas(page)).toHaveCount(5);
  await expect(responsavel).toHaveText('Gabi');
});

test('BUS-09 a atribuição sem resposta é conferida na fatura integral, mesmo com a compra fora do filtro', async ({ page }) => {
  let gravada = false;
  const estado = () => gravada ? { dono: gabi, versao: 1 } : {};
  let liberar = () => {};
  const espera = new Promise<void>(resolve => { liberar = resolve; });
  await abrir(page, route => route.fulfill({ json: fatura({ ...criterios(route), ...estado() }) }));
  await page.route(LEITURA_INTEGRAL, route => route.fulfill({ json: fatura(estado()) }));
  await page.route('**/lancamentos/mercado/atribuicao*', async route => { gravada = true; await espera; await route.abort(); });
  const responsavel = page.getByRole('button', { name: 'Responsável por Mercado do Bairro' });
  await responsavel.click();
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await busca(page).fill('fone');
  await expect(linhas(page)).toHaveText([/^Fone de ouvido/]);
  liberar();
  await expect(page.getByRole('button', { name: 'Atualizar dados do banco' })).toBeEnabled();
  await expect(page.getByText('A compra saiu desta fatura.')).toHaveCount(0);
  await expect(linhas(page)).toHaveText([/^Fone de ouvido/]);
  await page.getByRole('button', { name: 'Limpar filtros' }).click();
  await expect(responsavel).toHaveText('Gabi');
  await expect(page.getByRole('alert')).toHaveCount(0);
});

test('BUS-09 atualizar os dados do banco mantém o filtro e mostra a compra nova', async ({ page }) => {
  const nova = [...compras, { id: 'mercado-2', cartao: 1, descricao: 'Mercado Novo', centavos: 1000, categoria: 1 }];
  let itens = compras;
  await abrir(page, route => route.fulfill({ json: fatura({ ...criterios(route), itens }) }));
  await page.route('**/api/pluggy/atualizacoes*', route => { itens = nova; return route.fulfill({ json: fatura({ itens }) }); });
  await busca(page).fill('mercado');
  await expect(linhas(page)).toHaveCount(1);
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(linhas(page)).toHaveText([/^Mercado do Bairro/, /^Mercado Novo/]);
  await expect(page.getByRole('region', { name: 'Faturas em aberto' }).getByText('R$ 490,00')).toBeVisible();
  await expect(categoria(page, 'Todos')).toHaveText('Todos 6');
});

test('BUS-11 o grupo encontrado pelos detalhes abre, inclusive depois de fechado em outra busca', async ({ page }) => {
  const [parcela, credito] = [fatura().cartoes[1].lancamentos[0], fatura().cartoes[1].lancamentos[1]];
  const comGrupo = (abertoPelaBusca: boolean) => {
    const base = fatura();
    return { ...base, ...emBancos([{ ...base.cartoes[1], ...agrupar([{ ...parcela, descricao: 'Loja Teste', atribuicao: null, abertoPelaBusca,
      itens: [parcela, credito] }]) }]) };
  };
  await page.route('**/api/faturas/aberta?*', route => route.fulfill({ json: comGrupo(!criterios(route).busca.startsWith('loja')) }));
  await page.route(LEITURA_INTEGRAL, route => route.fulfill({ json: comGrupo(false) }));
  await page.goto('/');
  const grupo = page.getByRole('button', { name: 'Loja Teste' });
  await expect(grupo).toHaveAttribute('aria-expanded', 'false');
  await busca(page).fill('64');
  await expect(grupo).toHaveAttribute('aria-expanded', 'true');
  await expect(page.getByRole('listitem').filter({ hasText: /^Estorno da loja/ })).toBeVisible();
  await grupo.click();
  await expect(grupo).toHaveAttribute('aria-expanded', 'false');
  await busca(page).fill('64,5');
  await expect(grupo).toHaveAttribute('aria-expanded', 'true');
  await busca(page).fill('loja');
  await expect(grupo).toHaveAttribute('aria-expanded', 'false');
});

test('BUS-14 em 375 px a busca, as categorias e a limpeza funcionam pelo teclado sem rolagem lateral', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 844 });
  await abrir(page);
  const cabe = () => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth);
  expect(await cabe()).toBe(true);
  await categoria(page, 'Todos').focus();
  for (let passo = 0; passo < 3; passo++) await page.keyboard.press('Tab');
  await page.keyboard.press('Space');
  await expect(linhas(page)).toHaveText([/^Estorno da loja/]);
  await page.keyboard.press('Tab');
  await expect(page.getByRole('button', { name: 'Novo', exact: true })).toBeFocused();
  await page.keyboard.press('Tab');
  await page.keyboard.type('um termo bem comprido que não existe em nenhum lançamento');
  await expect(page.getByText('Nenhum lançamento encontrado')).toBeVisible();
  expect(await cabe()).toBe(true);
  await page.keyboard.press('Tab');
  await page.keyboard.press('Enter');
  await expect(linhas(page)).toHaveCount(5);
  await busca(page).fill('mercado');
  await expect(linhas(page)).toHaveCount(1);
  await page.getByRole('button', { name: 'Responsável por Mercado do Bairro' }).focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('menuitemradio', { name: 'Gabi' })).toBeVisible();
  expect(await cabe()).toBe(true);
});

test.describe('toque', () => {
  test.use({ hasTouch: true, viewport: { width: 375, height: 844 } });
  test('BUS-14 em 375 px a jornada funciona por toque', async ({ page }) => {
    await abrir(page);
    await categoria(page, 'Compras do mês').tap();
    await expect(linhas(page)).toHaveCount(2);
    await busca(page).tap();
    await page.keyboard.type('mercado');
    await expect(linhas(page)).toHaveCount(1);
    await page.getByRole('button', { name: 'Responsável por Mercado do Bairro' }).tap();
    await expect(page.getByRole('menuitemradio', { name: 'Gabi' })).toBeVisible();
    await page.getByRole('button', { name: 'Limpar filtros' }).tap();
    await expect(linhas(page)).toHaveCount(5);
  });
});

const comMercadoNovo = [...compras, { id: 'mercado-2', cartao: 1, descricao: 'Mercado Novo', centavos: 1000, categoria: 1 }];

test('BUS-06 limpar não volta a uma fatura anterior à que a busca mostrou', async ({ page }) => {
  let itens = compras;
  await abrir(page, route => route.fulfill({ json: fatura({ ...criterios(route), itens }) }));
  await page.route(LEITURA_INTEGRAL, route => route.fulfill({ json: fatura({ itens }) }));
  itens = comMercadoNovo;
  await busca(page).fill('mercado');
  await expect(linhas(page)).toHaveCount(2);
  await page.getByRole('button', { name: 'Limpar filtros' }).click();
  await expect(linhas(page)).toHaveCount(6);
  await expect(page.getByRole('region', { name: 'Faturas em aberto' }).getByText('R$ 490,00')).toBeVisible();
});

test('BUS-09 a falha de uma alteração escondida pelo filtro aparece acima da lista', async ({ page }) => {
  let liberar = () => {};
  const espera = new Promise<void>(resolve => { liberar = resolve; });
  await abrir(page);
  await page.route('**/lancamentos/mercado/atribuicao*', async route => { await espera; await route.fulfill({ status: 404 }); });
  await page.getByRole('button', { name: 'Responsável por Mercado do Bairro' }).click();
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await busca(page).fill('fone');
  await expect(linhas(page)).toHaveText([/^Fone de ouvido/]);
  await expect(page.getByRole('alert')).toHaveCount(0);
  liberar();
  await expect(page.getByRole('alert')).toContainText('Não deu para concluir a alteração em Mercado do Bairro.');
  await page.getByRole('button', { name: 'Mostrar lançamento' }).click();
  await expect(page.locator('.lanc', { hasText: 'Mercado do Bairro' }).getByRole('alert')).toContainText('Não deu para salvar.');
  await expect(page.getByRole('alert')).toHaveCount(1);
});

test('BUS-11 as contagens acompanham a atualização mesmo quando a busca falha', async ({ page }) => {
  let falhar = false;
  await abrir(page, route => falhar ? route.fulfill({ status: 500 }) : route.fulfill({ json: fatura(criterios(route)) }));
  await page.route('**/api/pluggy/atualizacoes*', route => { falhar = true; return route.fulfill({ json: fatura({ itens: comMercadoNovo }) }); });
  await busca(page).fill('mercado');
  await expect(linhas(page)).toHaveCount(1);
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(page.getByRole('alert')).toContainText('Não deu para buscar os lançamentos.');
  await expect(categoria(page, 'Todos')).toHaveText('Todos 6');
});

test('BUS-13 uma atualização que termina durante a digitação respeita a pausa', async ({ page }) => {
  await page.clock.install();
  const pedidos = await abrir(page);
  let liberar = () => {};
  const espera = new Promise<void>(resolve => { liberar = resolve; });
  await page.route('**/api/pluggy/atualizacoes*', async route => { await espera; await route.fulfill({ json: fatura({ itens: comMercadoNovo }) }); });
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await page.clock.pauseAt(Date.now() + 60_000);
  await busca(page).fill('mer');
  liberar();
  await expect(categoria(page, 'Todos')).toHaveText('Todos 6');
  await page.clock.runFor(200);
  await busca(page).fill('mercado');
  await page.clock.runFor(300);
  await expect(linhas(page)).toHaveText([/^Mercado do Bairro/]);
  expect(pedidos).toEqual([{ busca: 'mercado', categoria: 'todos' }]);
});

test('BUS-09 confirmar um estorno sugerido com filtro ativo reaplica os critérios', async ({ page }) => {
  let confirmado = false;
  const comSugestao = (pedido = {}) => {
    const base = fatura(pedido);
    return { ...base, cartoes: base.cartoes.map(cartao => ({ ...cartao, lancamentos: cartao.lancamentos.map(item =>
      item.id === 'estorno' ? { ...item, sugestao: !confirmado, manual: confirmado } : item) })) };
  };
  const pedidos = await abrir(page, route => route.fulfill({ json: comSugestao(criterios(route)) }));
  await page.route('**/estornos-sugeridos/estorno*', route => { confirmado = true; return route.fulfill({ json: comSugestao() }); });
  await categoria(page, 'Estornos e encargos').click();
  await page.getByRole('button', { name: 'Confirmar', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Desfazer' })).toBeEnabled();
  await expect(linhas(page)).toHaveCount(1);
  expect(pedidos).toHaveLength(2);
});
