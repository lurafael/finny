import { expect, test } from '@playwright/test';
import { abrirPrimeiroBanco, agrupar, emBancos, novembro } from './grupos';

test.beforeEach(({ page }) => abrirPrimeiroBanco(page));

const valor = { decimal: '64.50', formatado: 'R$ 64,50' };
const fatura = {
  situacao: 'completa',
  vencimento: '2026-12',
  mes: novembro,
  ultimaLeituraUtil: '2026-12-21T17:02:00Z',
  ultimaLeituraExibicao: '21/12/2026 às 14:02',
  cobertura: [{ origem: 'Banco Exemplo', situacao: 'completa', motivo: null }],
  total: valor,
  responsaveis: [{ id: 'voce', nome: 'Você' }],
  totaisPorResponsavel: [{ responsavel: { id: 'voce', nome: 'Você' }, categorias: [], valor }],
  ...emBancos([{
    id: 'cartao-1',
    nome: 'Banco Exemplo · Final 2345',
    bandeira: 'VISA',
    subtotal: valor,
    situacao: 'completa',
    vencimentoExibicao: null,
    ...agrupar([{ id: 'lancamento-1', descricao: 'Livraria Central', data: '18/12/2026', tipo: 'Compra', valor }]),
  }]),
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
  json: { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' },
})));

test('FAT-01 apresenta primeira leitura e abre a fatura quando a atualização conclui', async ({ page }) => {
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: primeiraLeitura }));
  await page.route('**/api/pluggy/atualizacoes*', async route => {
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
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: fatura }));
  await page.goto('/');
  await expect(page.getByRole('group', { name: 'Mês das compras' })).toHaveText('Novembro vence em dezembro');
  await expect(page.getByText('Dados do banco: 21/12/2026 às 14:02')).toBeVisible();
  await expect(page.getByText('Os valores podem mudar até o fechamento.')).toBeVisible();
  await expect(page.getByRole('region', { name: 'Totais' }).getByRole('row', { name: 'Você R$ 64,50' })).toBeVisible();
  const cartao = page.getByRole('region', { name: 'Banco Exemplo · Final 2345' });
  await expect(cartao.getByRole('listitem').filter({ hasText: /Livraria Central.*R\$ 64,50/ })).toBeVisible();
});

test('FAT-08 mantém os dados enquanto Atualizar dados do banco aguarda', async ({ page }) => {
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: fatura }));
  await page.route('**/api/pluggy/atualizacoes*', async route => {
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

const parcela = { id: 'parcela-4', descricao: 'Loja Teste 04/04', data: 'Compra 08/10/2026',
  tipo: 'Parcela 4/4', valor: { decimal: '10.00', formatado: 'R$ 10,00' } };
const estorno = { id: 'estorno-1', descricao: 'Estorno Loja Teste 01/04', data: 'Compra 08/10/2026',
  tipo: 'Estorno 1/4', responsavel: 'Você', valor: { decimal: '-10.00', formatado: '-R$ 10,00' } };
const comCompra = (ajuste: object, pendente: boolean) => ({ ...fatura, cartoes: [{ ...fatura.cartoes[0],
  ...agrupar([...fatura.cartoes[0].lancamentos, { ...parcela, descricao: 'Loja Teste', tipo: '1 parcela · 1 estorno',
    valor: { decimal: '0.00', formatado: 'R$ 0,00' }, pendente, itens: [parcela, { ...estorno, ...ajuste }] }]) }] });

test('EST-04 EST-06 EST-12 a compra pendente abre sozinha, confirma e desfaz o ajuste', async ({ page }) => {
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: comCompra({ sugestao: true }, true) }));
  const escritas: string[] = [];
  await page.route('**/estornos-sugeridos/estorno-1*', route => {
    const pedido = route.request();
    expect(pedido.headers()['x-finny-antifalsificacao']).toBe('token');
    escritas.push(pedido.method());
    return route.fulfill({
      json: pedido.method() === 'DELETE' ? comCompra({ sugestao: true }, true) : comCompra({ manual: true }, false),
    });
  });
  await page.goto('/');
  const compra = page.getByRole('button', { name: 'Loja Teste', exact: true });
  const linha = page.locator('.item-compra', { hasText: 'Estorno Loja Teste' });
  await expect(compra).toHaveAttribute('aria-expanded', 'true');
  await expect(linha).toHaveCSS('outline-style', 'dashed');
  await expect(linha.getByText('O banco ainda não enviou este crédito.', { exact: false })).toBeVisible();
  await linha.getByRole('button', { name: 'Confirmar' }).click();
  await expect(linha.getByText('Manual', { exact: true })).toBeVisible();
  await linha.getByRole('button', { name: 'Desfazer' }).click();
  await expect(linha.getByRole('button', { name: 'Confirmar' })).toBeVisible();
  expect(escritas).toEqual(['POST', 'DELETE']);
});

test('AUTH-13 a sessão encerrada ao confirmar estorno remove a fatura da tela', async ({ page }) => {
  let sessaoEncerrada = false;
  await page.route('**/api/auth/sessao', route => route.fulfill({
    json: sessaoEncerrada
      ? { estado: 'encerrada', antifalsificacao: 'token' }
      : { estado: 'autenticada', papel: 'adm', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' },
  }));
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: comCompra({ sugestao: true }, true) }));
  await page.route('**/estornos-sugeridos/estorno-1*', route => {
    sessaoEncerrada = true;
    return route.fulfill({ status: 401 });
  });
  await page.goto('/');
  await expect(page.getByText('Loja Teste', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Confirmar', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Entrar com o Google' })).toBeVisible();
  await expect(page.getByText('Loja Teste', { exact: true })).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Confirmar', exact: true })).toHaveCount(0);
});

test('EST-12 a compra sem pendência começa fechada e abre no clique', async ({ page }) => {
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: comCompra({}, false) }));
  await page.goto('/');
  const linha = page.locator('.item-compra', { hasText: 'Estorno Loja Teste' });
  await expect(page.getByRole('button', { name: 'Loja Teste', exact: true })).toBeVisible();
  await expect(linha).toHaveCount(0);
  await page.getByRole('button', { name: 'Loja Teste', exact: true }).click();
  await expect(linha).toBeVisible();
});

test('EST-04 pede para recarregar quando a sugestão deixou de existir', async ({ page }) => {
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: comCompra({ sugestao: true }, true) }));
  await page.route('**/estornos-sugeridos/estorno-1*', route => route.fulfill({ status: 409 }));
  await page.goto('/');
  await page.getByRole('button', { name: 'Confirmar', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('Recarregue a página');
});

test('EST-08 EST-11 mostra estorno verde e ajuste em conferência sem rolagem lateral', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 800 });
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: { ...fatura, cartoes: [{ ...fatura.cartoes[0],
    ...agrupar([{ ...estorno, manual: true, emConferencia: true }, { ...estorno, id: 'sugerido', sugestao: true }]) }] } }));
  await page.goto('/');
  const linha = page.getByRole('listitem').filter({ hasText: 'Em conferência.' });
  await expect(linha.getByRole('button', { name: 'Desfazer' })).toBeVisible();
  await expect(linha.locator('.lanc-resp')).toHaveText('Você');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

test('FAT-24 mostra a compra em largura estreita sem rolagem lateral', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 560 });
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: fatura }));
  await page.goto('/');
  const cartao = page.getByRole('region', { name: 'Banco Exemplo · Final 2345' });
  const compra = cartao.getByText('Livraria Central');
  const valor = cartao.locator('.lanc-valor');
  await expect(compra).toBeVisible();
  await valor.scrollIntoViewIfNeeded();
  await expect(valor).toBeInViewport({ ratio: 1 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(390);
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  await expect(compra).toBeInViewport();
});

test('FAT-15 expõe o motivo da cobertura no aviso, sem rótulo no total (AD-061)', async ({ page }) => {
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: {
    ...fatura, situacao: 'parcial',
    cobertura: [...fatura.cobertura, { origem: 'Outro Banco', situacao: 'parcial', motivo: 'A origem não retornou uma página.' }],
  } }));
  await page.goto('/');
  await expect(page.getByRole('alert')).toContainText('Outro Banco');
  await expect(page.getByRole('alert')).toContainText('A origem não retornou uma página.');
  await expect(page.getByRole('region', { name: 'Totais' }).getByRole('row', { name: 'Total R$ 64,50', exact: true })).toBeVisible();
  await expect(page.getByText('Subtotal parcial')).toHaveCount(0);
  await expect(page.getByText('Livraria Central')).toBeVisible();
});

test('FAT-16 apresenta zero confirmado e lista vazia', async ({ page }) => {
  const zero = { decimal: '0.00', formatado: 'R$ 0,00' };
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: {
    ...fatura, total: zero, ...emBancos([{ ...fatura.cartoes[0], subtotal: zero, ...agrupar([]) }]),
  } }));
  await page.goto('/');
  await expect(page.getByRole('region', { name: 'Faturas em aberto' }).getByText('R$ 0,00')).toBeVisible();
  await expect(page.getByRole('status').getByText('Sem lançamentos neste vencimento')).toBeVisible();
  await expect(page.getByRole('region', { name: 'Banco Exemplo' })).toHaveCount(0);
});

const falha = {
  ...primeiraLeitura,
  situacao: 'indisponivel',
  cobertura: [{ origem: 'Pluggy', situacao: 'indisponivel', motivo: 'A Pluggy não respondeu no prazo.' }],
};

test('FAT-18 informa Total indisponível e oferece nova tentativa sem leitura anterior', async ({ page }) => {
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: falha }));
  await page.goto('/');
  await expect(page.getByText('Total indisponível', { exact: true })).toBeVisible();
  await expect(page.getByRole('alert')).toContainText('A Pluggy não respondeu no prazo.');
  await expect(page.getByRole('button', { name: 'Tentar de novo' })).toBeVisible();
  await expect(page.getByText('R$ 0,00')).toHaveCount(0);
});

test('FAT-19 mostra valores e data da última leitura útil após falha total', async ({ page }) => {
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: fatura }));
  await page.route('**/api/pluggy/atualizacoes*', route => route.fulfill({
    json: { ...fatura, situacao: 'falhaComDados', cobertura: falha.cobertura },
  }));
  await page.goto('/');
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(page.getByRole('alert')).toContainText('Última leitura útil: 21/12/2026 às 14:02');
  await expect(page.getByRole('region', { name: 'Faturas em aberto' }).getByText('R$ 64,50')).toBeVisible();
  await expect(page.getByText('Livraria Central')).toBeVisible();
});

test('FAT-20 Tentar de novo recupera a fatura e retira o aviso anterior', async ({ page }) => {
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: falha }));
  await page.route('**/api/pluggy/atualizacoes*', async route => {
    expect(route.request().method()).toBe('POST');
    await route.fulfill({ json: fatura });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(page.getByText('Livraria Central')).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});
