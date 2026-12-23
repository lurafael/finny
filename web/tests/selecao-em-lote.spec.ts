import { expect, test } from '@playwright/test';
import { agrupar, dinheiro, emBancos } from './grupos';

const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: '10000000-0000-0000-0000-000000000000', nome: 'Gabi' };
const compras = [
  { id: 'mercado', nome: 'Mercado da Vila', centavos: 31240, cartao: 'Nubank · Final 5530' },
  { id: 'farmacia', nome: 'Farmácia Popular', centavos: 4870, cartao: 'Nubank · Final 5530' },
  { id: 'livraria', nome: 'Livraria Central', centavos: 6450, cartao: 'Inter · Final 3456' },
];

function fatura(selecionados: string[]) {
  const cartoes = [...new Set(compras.map(item => item.cartao))].map(nome => {
    const itens = compras.filter(item => item.cartao === nome);
    const subtotal = dinheiro(itens.reduce((soma, item) => soma + item.centavos, 0));
    return { id: nome, nome, subtotal, situacao: 'completa',
      ...agrupar(itens.map(({ id, nome: descricao, centavos }) => {
        const pessoa = selecionados.includes(id) ? gabi : voce;
        const versao = pessoa === gabi ? 1 : 0;
        return { id, descricao, valor: dinheiro(centavos), data: '17/12/2026', tipo: 'Compra do mês',
          selecao: { versao, centavos, versaoTipo: 0, podeAtribuir: true }, versaoTipo: 0,
          atribuicao: { responsavelId: pessoa.id, versao }, responsavel: pessoa.nome };
      })) };
  });
  return {
    situacao: 'completa', vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026', cobertura: [],
    total: dinheiro(42560), responsaveis: [voce, gabi], ...emBancos(cartoes),
    revisao: { quantidadeTotal: 3, quantidadeVisivel: 3, subtotalVisivel: dinheiro(42560), categorias: [
      { chave: 'compras-do-mes', nome: 'Compras do mês', quantidade: 3 },
    ] },
  };
}

for (const viewport of [{ width: 1280, height: 900 }, { width: 375, height: 844 }]) {
  test(`07.4 S1 seleção por cartão, teclado e atribuição em ${viewport.width} × ${viewport.height}`, async ({ page }) => {
    await page.setViewportSize(viewport);
    let atribuidas: string[] = [];
    await page.route('**/api/auth/sessao', route => route.fulfill({
      json: { estado: 'autenticada', expiraEm: new Date(Date.now() + 3600000).toISOString(), antifalsificacao: 'token' },
    }));
    await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura(atribuidas) }));
    await page.route('**/api/faturas/aberta/lancamentos/lote/previa', route => {
      const pedido = route.request().postDataJSON();
      expect(pedido.itens.map(({ id }: { id: string }) => id)).toEqual(['mercado', 'farmacia']);
      expect(pedido.responsavelId).toBe(gabi.id);
      return route.fulfill({ json: { nesteMes: { referencia: 'mes' }, exigeConfirmacao: false } });
    });
    await page.route('**/api/faturas/aberta/lancamentos/lote', route => {
      expect(route.request().postDataJSON().referencia).toBe('mes');
      atribuidas = ['mercado', 'farmacia'];
      return route.fulfill({ json: { operacaoId: 'lote', fatura: fatura(atribuidas) } });
    });
    await page.route('**/lote/lote/desfazer', route => {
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
    await expect(barra.getByRole('checkbox')).toHaveJSProperty('indeterminate', true);
    await barra.getByRole('checkbox').check();
    await expect(barra).toContainText('2 selecionados');
    const todos = page.getByRole('checkbox', { name: 'Selecionar todos', exact: true });
    await todos.check();
    await expect(barra).toContainText('3 selecionados');
    await todos.uncheck();
    await expect(barra).toHaveCount(0);
    await mercado.press('Space');
    await barra.getByRole('checkbox').check();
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
