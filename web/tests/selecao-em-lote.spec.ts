import { expect, test } from '@playwright/test';
import { agrupar, dinheiro, emBancos, novembro } from './grupos';

const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: '10000000-0000-0000-0000-000000000000', nome: 'Gabi' };
const compras = [
  { id: 'mercado', nome: 'Mercado da Vila', centavos: 31240, cartao: 'Nubank · Final 5530' },
  { id: 'farmacia', nome: 'Farmácia Popular', centavos: 4870, cartao: 'Nubank · Final 5530' },
  { id: 'livraria', nome: 'Livraria Central', centavos: 6450, cartao: 'Inter · Final 3456' },
];

function fatura(selecionados: string[], ocultos: string[] = [], busca = '', recorte: string[] = [], categoria = '') {
  const nomes = [...new Set(compras.map(item => item.cartao))];
  const soma = (itens: typeof compras) => dinheiro(itens.filter(item => !ocultos.includes(item.id))
    .reduce((total, item) => total + item.centavos, 0));
  const doRecorte = compras.filter(item => recorte.length === 0 || recorte.includes(item.cartao));
  const visiveis = doRecorte.filter(item => item.nome.toLowerCase().includes(busca.toLowerCase())
    && (categoria !== 'ocultos' || ocultos.includes(item.id)));
  const fora = visiveis.filter(item => ocultos.includes(item.id));
  const cartoes = [...new Set(compras.map(item => item.cartao))].map(nome => {
    const itens = visiveis.filter(item => item.cartao === nome);
    const subtotal = soma(doRecorte.filter(item => item.cartao === nome));
    return { id: nome, nome, subtotal, situacao: 'completa', subtotalVisivel: soma(itens),
      ...agrupar(itens.map(({ id, nome: descricao, centavos }) => {
        const pessoa = selecionados.includes(id) ? gabi : voce;
        const versao = pessoa === gabi ? 1 : 0;
        const ocultaDoTotal = ocultos.includes(id);
        return { id, descricao, ocultaDoTotal, valor: dinheiro(centavos), data: '17/12/2026', tipo: 'Compra do mês',
          selecao: { versao, centavos, versaoTipo: 0, ehCompra: true, ocultaDoTotal }, versaoTipo: 0,
          atribuicao: { responsavelId: pessoa.id, versao }, responsavel: pessoa.nome };
      })) };
  });
  return {
    situacao: 'completa', vencimento: '2026-12', mes: novembro, cobertura: [],
    total: soma(doRecorte), totalDaVisao: soma(compras), responsaveis: [voce, gabi],
    cartoesDaVisao: nomes.map(nome => ({ id: nome, nome, selecionado: recorte.length === 0 || recorte.includes(nome) })),
    ...emBancos(cartoes.filter(cartao => cartao.lancamentos.length > 0)),
    revisao: { quantidadeTotal: doRecorte.length, quantidadeVisivel: visiveis.length, subtotalVisivel: soma(visiveis),
      ocultos: fora.length ? { quantidade: fora.length, valor: dinheiro(fora.reduce((total, item) => total + item.centavos, 0)) } : null,
      categorias: [
      { chave: 'compras-do-mes', nome: 'Compras do mês', quantidade: 3 },
      ...ocultos.length ? [{ chave: 'ocultos', nome: 'Ocultos', quantidade: ocultos.length }] : [],
    ] },
  };
}

for (const viewport of [{ width: 1280, height: 900 }, { width: 375, height: 844 }]) {
  test(`07.4 S1 seleção por cartão, teclado e atribuição em ${viewport.width} × ${viewport.height}`, async ({ page }) => {
    await page.setViewportSize(viewport);
    let atribuidas: string[] = [];
    await page.route('**/api/auth/sessao', route => route.fulfill({
      json: { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3600000).toISOString(), antifalsificacao: 'token' },
    }));
    await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: fatura(atribuidas) }));
    await page.route('**/api/faturas/aberta/lancamentos/lote/previa', route => {
      const pedido = route.request().postDataJSON();
      expect(pedido.itens.map(({ id }: { id: string }) => id)).toEqual(['mercado', 'farmacia']);
      expect(pedido.responsavelId).toBe(gabi.id);
      return route.fulfill({ json: { nesteMes: { referencia: 'mes' }, exigeConfirmacao: false } });
    });
    await page.route('**/api/faturas/aberta/lancamentos/lote*', route => {
      expect(route.request().postDataJSON().referencia).toBe('mes');
      atribuidas = ['mercado', 'farmacia'];
      return route.fulfill({ json: { operacaoId: 'lote', fatura: fatura(atribuidas) } });
    });
    await page.route('**/lote/lote/desfazer*', route => {
      atribuidas = [];
      return route.fulfill({ json: { operacaoId: 'lote', fatura: fatura(atribuidas) } });
    });
    await page.goto('/');
    await page.getByRole('button', { name: 'Nubank', exact: true }).click();
    const mercado = page.getByRole('checkbox', { name: 'Selecionar Mercado da Vila' });
    await mercado.focus();
    await mercado.press('Space');
    const barra = page.getByRole('region', { name: 'Ações da seleção' });
    await expect(barra).toContainText('1 selecionado');
    const banco = page.getByRole('checkbox', { name: 'Selecionar Nubank', exact: true });
    const cartao = page.getByRole('checkbox', { name: 'Selecionar Final 5530', exact: true });
    await expect(banco).toHaveJSProperty('indeterminate', true);
    await expect(cartao).toHaveJSProperty('indeterminate', true);
    await expect(page.getByRole('region', { name: 'Nubank', exact: true })).toContainText('1 de 2');
    await cartao.check();
    await expect(banco).toBeChecked();
    // A caixa não abre nem fecha o cartão.
    await expect(mercado).toBeVisible();
    await expect(barra).toContainText('2 selecionados');
    const todos = page.getByRole('checkbox', { name: 'Selecionar todos', exact: true });
    await todos.check();
    await expect(barra).toContainText('3 selecionados');
    await todos.uncheck();
    await expect(barra).toHaveCount(0);
    await mercado.press('Space');
    await banco.check();
    await expect(barra).toContainText('361,10');
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(viewport.width);
    if (process.env.FINNY_CAPTURAS_TEMP) {
      await barra.scrollIntoViewIfNeeded();
      await page.screenshot({ path: `${process.env.FINNY_CAPTURAS_TEMP}/selecao-${viewport.width}.png` });
      await barra.screenshot({ path: `${process.env.FINNY_CAPTURAS_TEMP}/barra-${viewport.width}.png` });
    }
    await barra.getByRole('button', { name: 'Atribuir a' }).click();
    const busca = page.getByRole('textbox', { name: 'Buscar ou criar responsável' });
    await expect(busca).toBeFocused();
    await busca.fill('gabi');
    await busca.press('Enter');
    await expect(barra).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Responsável por Mercado da Vila: Gabi' })).toBeVisible();
    await page.getByRole('button', { name: 'Desfazer', exact: true }).click();
    await expect(page.getByRole('button', { name: 'Responsável por Mercado da Vila: Você' })).toBeVisible();
  });
}

for (const viewport of [{ width: 1280, height: 900 }, { width: 375, height: 844 }]) {
  test(`07.4 S2 ocultar e restaurar com cartão e busca ativos em ${viewport.width} × ${viewport.height}`, async ({ page }) => {
    await page.setViewportSize(viewport);
    let ocultos = ['livraria'];
    let confirmar: () => void = () => {};
    let liberarBusca: () => void = () => {};
    const aguardarBusca = new Promise<void>(resolve => { liberarBusca = resolve; });
    await page.route('**/api/auth/sessao', route => route.fulfill({
      json: { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3600000).toISOString(), antifalsificacao: 'token' },
    }));
    await page.route('**/api/faturas/aberta*', async route => {
      const parametros = new URL(route.request().url()).searchParams;
      if (parametros.get('busca')) await aguardarBusca;
      return route.fulfill({ json: fatura([], ocultos, parametros.get('busca') ?? '', parametros.getAll('cartaoId')) });
    });
    await page.route('**/api/faturas/aberta/lancamentos/lote/previa', route => {
      const { itens, acao, filtros } = route.request().postDataJSON();
      const ids = itens.map(({ id }: { id: string }) => id);
      if (acao === 'ocultar') {
        expect(ids).toEqual(['mercado', 'farmacia']);
        confirmar = () => { ocultos = [...ocultos, ...ids]; };
      } else if (filtros.busca) {
        expect(filtros.cartoes).toEqual(['Nubank · Final 5530']);
        expect(filtros.busca).toBe('mercado');
        expect(ids).toEqual(['mercado']);
        confirmar = () => { ocultos = ocultos.filter(id => id !== 'mercado'); };
      } else {
        expect(ids).toEqual(['farmacia']);
        confirmar = () => { ocultos = ocultos.filter(id => id !== 'farmacia'); };
      }
      return route.fulfill({ json: { nesteMes: { referencia: 'mes' }, exigeConfirmacao: false } });
    });
    await page.route('**/api/faturas/aberta/lancamentos/lote*', route => {
      confirmar();
      return route.fulfill({ json: { operacaoId: 'lote', fatura: fatura([], ocultos) } });
    });

    await page.goto('/');
    await page.getByRole('button', { name: 'Nubank', exact: true }).click();
    await page.getByRole('checkbox', { name: 'Selecionar Mercado da Vila' }).check();
    const barra = page.getByRole('region', { name: 'Ações da seleção' });
    await page.getByRole('checkbox', { name: 'Selecionar Final 5530', exact: true }).check();
    await barra.getByRole('button', { name: 'Ocultar do total' }).click();
    const mercado = page.getByRole('button', { name: 'Mostrar Mercado da Vila no total' });
    const resumo = page.getByRole('region', { name: 'Faturas em aberto' });
    const todos = resumo.getByRole('button', { name: 'Mostrar todos', exact: true });
    await expect(mercado).toBeVisible();
    await expect(mercado).toHaveClass('desfazer-ajuste');
    await expect(resumo).toContainText(/3 ocultos.*425,60 fora do total/);
    if (process.env.FINNY_CAPTURAS_TEMP) {
      await resumo.screenshot({ path: `${process.env.FINNY_CAPTURAS_TEMP}/resumo-ocultos-${viewport.width}.png` });
      await mercado.scrollIntoViewIfNeeded();
      await page.screenshot({ path: `${process.env.FINNY_CAPTURAS_TEMP}/ocultacao-${viewport.width}.png` });
    }

    const filtro = page.getByRole('button', { name: 'Todos os cartões', exact: true });
    await filtro.click();
    await page.getByRole('checkbox', { name: 'Inter · Final 3456' }).uncheck();
    await expect(resumo).toContainText(/2 ocultos.*361,10 fora do total/);
    await page.keyboard.press('Escape');
    await page.getByRole('searchbox').fill('mercado');
    await expect(todos).toBeDisabled();
    liberarBusca();
    await expect(resumo).toContainText(/1 oculto.*312,40 fora do total/);
    await todos.click();
    await expect(todos).toHaveCount(0);
    await expect(resumo).toContainText('R$ 312,40');
    expect(ocultos).toEqual(['livraria', 'farmacia']);

    await page.getByRole('button', { name: 'Limpar filtros', exact: true }).click();
    const farmacia = page.getByRole('button', { name: 'Mostrar Farmácia Popular no total' });
    await farmacia.click();
    await expect(resumo).toContainText('R$ 361,10');
    expect(ocultos).toEqual(['livraria']);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(viewport.width);
  });
}

for (const viewport of [{ width: 1280, height: 900 }, { width: 375, height: 844 }]) {
  test(`07.4 com estorno marcado, a barra separa os tipos, desmarca cada um e atribui todos em ${viewport.width} × ${viewport.height}`, async ({ page }) => {
    await page.setViewportSize(viewport);
    const dados = fatura([]);
    const estorno = dados.cartoes.flatMap(cartao => cartao.lancamentos).find(item => item.id === 'farmacia')!;
    Object.assign(estorno, { tipo: 'Estorno', atribuicao: null, versaoTipo: null, valor: dinheiro(-4870),
      selecao: { ...estorno.selecao, centavos: -4870, ehCompra: false } });
    let enviados: string[] = [];
    await page.route('**/api/auth/sessao', route => route.fulfill({
      json: { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3600000).toISOString(), antifalsificacao: 'token' },
    }));
    await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: dados }));
    await page.route('**/api/faturas/aberta/lancamentos/lote/previa', route => {
      enviados = route.request().postDataJSON().itens.map(({ id }: { id: string }) => id);
      return route.fulfill({ json: { nesteMes: { referencia: 'mes' }, exigeConfirmacao: false } });
    });
    await page.route('**/api/faturas/aberta/lancamentos/lote*', route => route.fulfill({ json: { operacaoId: 'lote', fatura: dados } }));

    await page.goto('/');
    // O banco fechado também pode ser marcado.
    await page.getByRole('checkbox', { name: 'Selecionar Nubank', exact: true }).check();
    await expect(page.getByRole('button', { name: 'Nubank', exact: true })).toHaveAttribute('aria-expanded', 'false');
    const barra = page.getByRole('region', { name: 'Ações da seleção' });
    await expect(barra).toContainText(/2 selecionados.*263,70/);
    await expect(barra).toContainText(/1 compra ·.*312,40/);
    await expect(barra).toContainText(/1 estorno ou encargo ·.*48,70/);
    await expect(barra).not.toContainText('Farmácia Popular');
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(viewport.width);
    if (process.env.FINNY_CAPTURAS_TEMP) {
      await page.getByRole('button', { name: 'Nubank', exact: true }).click();
      await barra.scrollIntoViewIfNeeded();
      await page.screenshot({ path: `${process.env.FINNY_CAPTURAS_TEMP}/separada-${viewport.width}.png`, fullPage: true });
    }

    const nubank = page.getByRole('checkbox', { name: 'Selecionar Nubank', exact: true });
    await barra.getByRole('button', { name: 'Desmarcar 1 estorno ou encargo' }).click();
    await expect(barra).toContainText(/1 selecionado ·.*312,40/);
    await expect(barra).not.toContainText('estorno');
    await nubank.check();
    await barra.getByRole('button', { name: 'Desmarcar 1 compra' }).click();
    // Sem compra marcada, a barra volta a uma linha e ainda atribui.
    await expect(barra).toContainText(/1 selecionado ·.*48,70/);
    await expect(barra.getByRole('button', { name: /^Desmarcar/ })).toHaveCount(0);
    await expect(barra.getByRole('button', { name: 'Atribuir a' })).toBeVisible();
    await nubank.check();
    await barra.getByRole('button', { name: 'Atribuir a' }).click();
    await page.getByRole('textbox', { name: 'Buscar ou criar responsável' }).fill('gabi');
    await page.keyboard.press('Enter');
    await expect(barra).toHaveCount(0);
    expect(enviados).toEqual(['mercado', 'farmacia']);
  });
}

/** A compra com 2 parcelas, 1 estorno manual, 1 estorno do banco e 1 crédito a confirmar, com a pessoa e a ocultação de tudo. */
function comCompraEstornada({ dono = voce, oculta = false } = {}) {
  const dados = fatura([]);
  const item = (id: string, descricao: string, tipo: string, centavos: number, extra = {}) => ({
    id, descricao, tipo, valor: dinheiro(centavos), data: 'Compra 19/10/2026', responsavel: dono.nome, atribuicao: null, versaoTipo: null, ocultaDoTotal: oculta,
    selecao: { versao: 0, versaoTipo: 0, centavos, ehCompra: centavos > 0, ocultaDoTotal: oculta }, ...extra });
  const itens = [
    item('loja-3', 'Loja 03/04', 'Parcela 3/4', 2230, { atribuicao: { responsavelId: dono.id, versao: 0 }, parcelamento: { numero: 3, total: 4 } }),
    item('loja-4', 'Loja 04/04', 'Parcela 4/4', 2230, { atribuicao: { responsavelId: dono.id, versao: 0 }, parcelamento: { numero: 4, total: 4 } }),
    item('estorno-1', 'Estorno Loja 01/04', 'Estorno 1/4', -2230, { manual: true }),
    item('estorno-2', 'EST PCJ Loja -02/04', 'Estorno 2/4', -2230),
    item('estorno-3', 'EST PCJ Loja -03/04', 'Estorno 3/4', -2230),
    item('estorno-4', 'Estorno Loja 04/04', 'Estorno 4/4', -2230, { sugestao: true, selecao: null, responsavel: null, ocultaDoTotal: false }),
  ];
  const compra = { ...item('loja-3', 'Loja', '2 parcelas · 3 estornos', -2230), selecao: null, itens };
  const cartoes = dados.cartoes.map(cartao => cartao.nome.startsWith('Nubank') ? { ...cartao, ...agrupar([...cartao.lancamentos, compra]) } : cartao);
  return { ...dados, ...emBancos(cartoes), revisao: { ...dados.revisao, quantidadeTotal: 4, quantidadeVisivel: 4,
    ocultos: oculta ? { quantidade: 1, valor: dinheiro(-2230) } : null } };
}

for (const viewport of [{ width: 1280, height: 900 }, { width: 375, height: 844 }]) {
  test(`07.4 a compra com estorno é marcada, trocada e ocultada inteira em ${viewport.width} × ${viewport.height}`, async ({ page }) => {
    await page.setViewportSize(viewport);
    const daCompra = ['loja-3', 'loja-4', 'estorno-1', 'estorno-2', 'estorno-3'];
    let atual = comCompraEstornada();
    let proxima = atual;
    let pedido: { acao: string; itens: { id: string }[]; responsavelId?: string } | undefined;
    await page.route('**/api/auth/sessao', route => route.fulfill({
      json: { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3600000).toISOString(), antifalsificacao: 'token' },
    }));
    await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: atual }));
    await page.route('**/api/faturas/aberta/lancamentos/lote/previa', route => {
      pedido = route.request().postDataJSON();
      const alvos = pedido!.itens.map(({ id }) => ({ id, estado: { divisao: null } }));
      const opcao = { referencia: 'mes', alvos, recorrencias: 0 };
      return route.fulfill({ json: pedido!.acao === 'atribuir' ? { nesteMes: opcao, completa: { ...opcao, referencia: 'completa' }, exigeConfirmacao: true }
        : { nesteMes: opcao, exigeConfirmacao: false } });
    });
    await page.route('**/api/faturas/aberta/lancamentos/lote*', route => { atual = proxima; return route.fulfill({ json: { operacaoId: 'lote', fatura: atual } }); });

    await page.goto('/');
    await page.getByRole('button', { name: 'Nubank', exact: true }).click();
    const compra = page.locator('.compra-agrupada');
    await compra.getByRole('button', { name: 'Loja', exact: true }).click();
    // Uma caixa e um menu para a compra inteira. Dentro, só a sugestão e o desfazer do ajuste.
    await expect(compra.getByRole('checkbox')).toHaveCount(1);
    await expect(compra.getByRole('button', { name: /^Responsável por/ })).toHaveCount(1);
    await expect(compra.locator('.item-compra').getByRole('button')).toHaveText(['Desfazer', 'Confirmar']);

    const barra = page.getByRole('region', { name: 'Ações da seleção' });
    await compra.getByRole('checkbox', { name: 'Selecionar Loja', exact: true }).check();
    await expect(barra).toContainText(/1 selecionado ·.*-R\$.22,30/);
    await page.getByRole('checkbox', { name: 'Selecionar Mercado da Vila' }).check();
    // Com dois do mesmo tipo, a linha com Desmarcar continua.
    await expect(barra.getByRole('button', { name: 'Desmarcar 2 compras' })).toBeVisible();
    await expect(barra).toContainText(/2 compras ·.*290,10/);
    await expect(barra).not.toContainText('estorno');
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(viewport.width);
    if (process.env.FINNY_CAPTURAS_TEMP)
      await page.screenshot({ path: `${process.env.FINNY_CAPTURAS_TEMP}/compra-${viewport.width}.png`, fullPage: true });

    const dono = compra.getByRole('button', { name: /^Responsável por Loja:/ });
    await dono.click();
    await expect(page.getByRole('menuitem', { name: /^Dividir/ })).toHaveCount(0);
    await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
    const janela = page.getByRole('dialog', { name: 'Atribuir lançamentos' });
    await janela.getByRole('button', { name: 'Cancelar' }).click();
    await expect(dono).toBeFocused();
    await dono.click();
    await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
    proxima = comCompraEstornada({ dono: gabi });
    await janela.getByRole('button', { name: 'Confirmar' }).click();
    await expect(dono).toHaveText('Gabi');
    expect(pedido!.itens.map(({ id }) => id)).toEqual(daCompra);
    expect(pedido!.responsavelId).toBe(gabi.id);
    // Só a compra editada sai da seleção.
    await expect(barra).toContainText(/1 selecionado ·.*312,40/);

    await barra.getByRole('button', { name: 'Limpar seleção' }).click();
    await compra.getByRole('checkbox').check();
    proxima = comCompraEstornada({ dono: gabi, oculta: true });
    await barra.getByRole('button', { name: 'Ocultar do total' }).click();
    const mostrar = page.getByRole('button', { name: /^Mostrar .* no total$/ });
    await expect(mostrar).toHaveCount(1);
    expect(pedido!.itens.map(({ id }) => id)).toEqual(daCompra);
    await expect(compra.getByRole('checkbox')).toHaveCount(0);
    if (process.env.FINNY_CAPTURAS_TEMP)
      await page.screenshot({ path: `${process.env.FINNY_CAPTURAS_TEMP}/compra-oculta-${viewport.width}.png`, fullPage: true });
    proxima = comCompraEstornada({ dono: gabi });
    await mostrar.click();
    await expect(compra.getByRole('checkbox')).toHaveCount(1);
    expect(pedido!.acao).toBe('mostrar');
    expect(pedido!.itens.map(({ id }) => id)).toEqual(daCompra);
  });
}

for (const viewport of [{ width: 1280, height: 900 }, { width: 375, height: 844 }]) {
  test(`07.4 S3 o filtro Ocultos marca e devolve ao total em ${viewport.width} × ${viewport.height}`, async ({ page }) => {
    await page.setViewportSize(viewport);
    let ocultos = ['mercado', 'farmacia', 'livraria'];
    let pedido: { acao: string; itens: { id: string }[]; filtros: { categoria: string } } | undefined;
    await page.route('**/api/auth/sessao', route => route.fulfill({
      json: { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3600000).toISOString(), antifalsificacao: 'token' },
    }));
    await page.route('**/api/faturas/aberta*', route => {
      const parametros = new URL(route.request().url()).searchParams;
      return route.fulfill({ json: fatura([], ocultos, parametros.get('busca') ?? '', [], parametros.get('categoria') ?? '') });
    });
    await page.route('**/api/faturas/aberta/lancamentos/lote/previa', route => {
      pedido = route.request().postDataJSON();
      return route.fulfill({ json: { nesteMes: { referencia: 'mes' }, exigeConfirmacao: false } });
    });
    await page.route('**/api/faturas/aberta/lancamentos/lote*', route => {
      ocultos = ocultos.filter(id => !pedido!.itens.some(item => item.id === id));
      return route.fulfill({ json: { operacaoId: 'lote', fatura: fatura([], ocultos) } });
    });

    await page.goto('/');
    await page.getByRole('button', { name: 'Nubank', exact: true }).click();
    // Fora do filtro, a linha oculta continua sem caixa.
    await expect(page.getByRole('button', { name: 'Mostrar Mercado da Vila no total' })).toBeVisible();
    await expect(page.getByRole('checkbox')).toHaveCount(0);

    const filtro = page.getByRole('button', { name: /^Ocultos/ });
    await expect(filtro).toHaveText('Ocultos 3');
    await filtro.click();
    const barra = page.getByRole('region', { name: 'Ações da seleção' });
    await page.getByRole('checkbox', { name: 'Selecionar Mercado da Vila' }).check();
    await page.getByRole('checkbox', { name: 'Selecionar Farmácia Popular' }).check();
    await expect(barra).toContainText(/2 selecionados ·.*361,10/);
    await expect(barra.getByRole('button', { name: 'Atribuir a' })).toHaveCount(0);
    await expect(barra.getByRole('button', { name: 'Ocultar do total' })).toHaveCount(0);
    await expect(page.getByText('Mostrando 3 de 3 lançamentos')).toContainText(/425,60 fora do total/);
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(viewport.width);
    if (process.env.FINNY_CAPTURAS_TEMP)
      await page.screenshot({ path: `${process.env.FINNY_CAPTURAS_TEMP}/ocultos-${viewport.width}.png`, fullPage: true });

    await barra.getByRole('button', { name: 'Mostrar no total' }).click();
    await expect(filtro).toHaveText('Ocultos 1');
    expect(pedido).toMatchObject({ acao: 'mostrar', filtros: { categoria: 'ocultos' } });
    expect(pedido!.itens.map(({ id }) => id)).toEqual(['mercado', 'farmacia']);
    await expect(barra).toHaveCount(0);

    // Sem nenhum oculto, o filtro some e a lista volta para Todos.
    await page.getByRole('checkbox', { name: 'Selecionar todos', exact: true }).check();
    await barra.getByRole('button', { name: 'Mostrar no total' }).click();
    await expect(filtro).toHaveCount(0);
    await expect(page.getByRole('button', { name: /^Todos \d/ })).toHaveAttribute('aria-pressed', 'true');
    expect(ocultos).toEqual([]);
    await expect(page.getByRole('button', { name: 'Inter', exact: true })).toBeVisible();
  });
}
