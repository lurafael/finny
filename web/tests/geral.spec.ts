import { expect, test } from '@playwright/test';

const valor = { decimal: '64.50', formatado: 'R$ 64,50' };
const fatura = {
  situacao: 'completa',
  vencimento: '2026-12',
  vencimentoExibicao: 'Dezembro de 2026',
  ultimaLeituraUtil: '2026-12-21T17:02:00Z',
  ultimaLeituraExibicao: '21/12/2026 às 14:02',
  cobertura: [{ origem: 'Banco Exemplo', situacao: 'completa', motivo: null }],
  total: valor,
  cartoes: [{
    id: 'cartao-1',
    nome: 'Banco Exemplo •• 2345',
    bandeira: 'VISA',
    subtotal: valor,
    situacao: 'completa',
    vencimentoExibicao: null,
    lancamentos: [{ id: 'lancamento-1', descricao: 'Livraria Central', data: '18/12/2026', tipo: 'Compra', valor }],
  }],
};
const primeiraLeitura = {
  situacao: 'primeiraLeitura',
  vencimento: null,
  vencimentoExibicao: null,
  ultimaLeituraUtil: null,
  ultimaLeituraExibicao: null,
  cobertura: [],
  total: null,
  cartoes: [],
};

test.beforeEach(({ page }) => page.route('**/api/auth/sessao', route => route.fulfill({
  json: { estado: 'autenticada', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' },
})));

test('FAT-01 apresenta primeira leitura e abre a fatura quando a atualização conclui', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: primeiraLeitura }));
  await page.route('**/api/pluggy/atualizacoes', async route => {
    expect(route.request().method()).toBe('POST');
    await expect(page.getByRole('status')).toHaveText('Buscando a fatura em aberto no banco…');
    await expect(page.getByRole('heading', { name: 'Primeira leitura dos seus cartões' })).toBeVisible();
    await route.fulfill({ json: fatura });
  });
  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Faturas em aberto' })).toBeVisible();
  await expect(page.getByText('Livraria Central')).toBeVisible();
});

test('FAT-04 apresenta vencimento, cobertura, totais e lançamentos agrupados', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura }));
  await page.goto('/');
  await expect(page.getByText('Dezembro de 2026')).toBeVisible();
  await expect(page.getByText('Dados do banco: 21/12/2026 às 14:02')).toBeVisible();
  await expect(page.getByRole('region', { name: 'Totais' }).getByRole('row', { name: 'Você R$ 64,50' })).toBeVisible();
  const cartao = page.getByRole('region', { name: 'Banco Exemplo •• 2345' });
  await expect(cartao.getByRole('row', { name: /Livraria Central.*R\$ 64,50/ })).toBeVisible();
});

test('FAT-08 mantém os dados enquanto Atualizar dados do banco aguarda', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura }));
  await page.route('**/api/pluggy/atualizacoes', async route => {
    await expect(page.getByRole('status')).toHaveText('Atualizando dados do banco…');
    await expect(page.getByRole('button', { name: 'Atualizar dados do banco' })).toBeDisabled();
    await expect(page.getByText('Livraria Central')).toBeVisible();
    await route.fulfill({ json: { ...fatura, ultimaLeituraExibicao: '21/12/2026 às 15:02' } });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(page.getByText('Dados do banco: 21/12/2026 às 15:02')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Atualizar dados do banco' })).toBeEnabled();
});

test('FAT-24 empilha a lista em largura estreita sem rolagem lateral', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 560 });
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura }));
  await page.goto('/');
  const cartao = page.getByRole('region', { name: 'Banco Exemplo •• 2345' });
  const compra = cartao.getByText('Livraria Central');
  const valor = cartao.locator('td').getByText('R$ 64,50');
  await expect(compra).toBeVisible();
  expect((await valor.boundingBox())!.y).toBeGreaterThan((await compra.boundingBox())!.y);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  await expect(compra).toBeInViewport();
});

test('FAT-15 expõe o motivo da cobertura e o subtotal parcial', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: {
    ...fatura, situacao: 'parcial',
    cobertura: [...fatura.cobertura, { origem: 'Outro Banco', situacao: 'parcial', motivo: 'A origem não retornou uma página.' }],
  } }));
  await page.goto('/');
  await expect(page.getByRole('alert')).toContainText('Outro Banco');
  await expect(page.getByRole('alert')).toContainText('A origem não retornou uma página.');
  await expect(page.getByRole('region', { name: 'Totais' }).getByRole('row', { name: 'Subtotal parcial R$ 64,50' })).toBeVisible();
  await expect(page.getByText('Livraria Central')).toBeVisible();
});

test('FAT-16 apresenta zero confirmado e lista vazia', async ({ page }) => {
  const zero = { decimal: '0.00', formatado: 'R$ 0,00' };
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: {
    ...fatura, total: zero, cartoes: [{ ...fatura.cartoes[0], subtotal: zero, lancamentos: [] }],
  } }));
  await page.goto('/');
  await expect(page.getByRole('region', { name: 'Faturas em aberto' }).getByText('R$ 0,00')).toBeVisible();
  await expect(page.getByRole('region', { name: 'Banco Exemplo •• 2345' }).getByText('Sem lançamentos neste vencimento.')).toBeVisible();
});

const falha = {
  ...primeiraLeitura,
  situacao: 'indisponivel',
  cobertura: [{ origem: 'Pluggy', situacao: 'indisponivel', motivo: 'A Pluggy não respondeu no prazo.' }],
};

test('FAT-18 informa Total indisponível e oferece nova tentativa sem leitura anterior', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: falha }));
  await page.goto('/');
  await expect(page.getByText('Total indisponível', { exact: true })).toBeVisible();
  await expect(page.getByRole('alert')).toContainText('A Pluggy não respondeu no prazo.');
  await expect(page.getByRole('button', { name: 'Tentar de novo' })).toBeVisible();
  await expect(page.getByText('R$ 0,00')).toHaveCount(0);
});

test('FAT-19 mostra valores e data da última leitura útil após falha total', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura }));
  await page.route('**/api/pluggy/atualizacoes', route => route.fulfill({
    json: { ...fatura, situacao: 'falhaComDados', cobertura: falha.cobertura },
  }));
  await page.goto('/');
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(page.getByRole('alert')).toContainText('Última leitura útil: 21/12/2026 às 14:02');
  await expect(page.getByRole('region', { name: 'Faturas em aberto' }).getByText('R$ 64,50')).toBeVisible();
  await expect(page.getByText('Livraria Central')).toBeVisible();
});

test('FAT-20 Tentar de novo recupera a fatura e retira o aviso anterior', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: falha }));
  await page.route('**/api/pluggy/atualizacoes', async route => {
    expect(route.request().method()).toBe('POST');
    await route.fulfill({ json: fatura });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(page.getByText('Livraria Central')).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});
