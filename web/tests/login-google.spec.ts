import { expect, test, type Page } from '@playwright/test';

const valor = { decimal: '64.50', formatado: 'R$ 64,50' };
const fatura = {
  situacao: 'completa', vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026',
  ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
  cobertura: [], total: valor,
  cartoes: [{
    id: 'cartao-1', nome: 'Banco Exemplo •• 2345', bandeira: 'VISA', subtotal: valor, situacao: 'completa',
    vencimentoExibicao: null,
    lancamentos: [{ id: 'lancamento-1', descricao: 'Livraria Central', data: '18/12/2026', tipo: 'Compra', valor }],
  }],
};

/** API controlada pelo teste. `tentativa` é o estado que o servidor devolve à aba. */
async function servidor(page: Page) {
  const api = { sessao: 'ausente', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), tentativa: 'aguardando', privadas: 0, abertas: 0 };
  await page.context().route(url => url.pathname.startsWith('/api/'), async route => {
    const caminho = new URL(route.request().url()).pathname;
    const escrita = route.request().method() === 'POST';
    if (escrita && route.request().headers()['x-finny-antifalsificacao'] !== `token-${api.sessao}`)
      return route.fulfill({ status: 400 });
    if (caminho === '/api/auth/sessao') return route.fulfill({
      json: { estado: api.sessao, expiraEm: api.sessao === 'autenticada' ? api.expiraEm : null, antifalsificacao: `token-${api.sessao}` },
    });
    if (caminho === '/api/auth/tentativas') {
      const id = `t${++api.abertas}`;
      return route.fulfill({ json: { id, janela: `/api/auth/tentativas/${id}/google`, expiraEm: api.expiraEm } });
    }
    if (caminho.endsWith('/google')) return route.fulfill({ contentType: 'text/html', body: '<h1>Google de teste</h1>' });
    if (caminho.endsWith('/concluir')) {
      if (api.tentativa !== 'autorizada') return route.fulfill({ status: 409 });
      api.sessao = 'autenticada';
      return route.fulfill({ status: 204 });
    }
    if (caminho.startsWith('/api/auth/tentativas/')) return route.fulfill({ json: { estado: api.tentativa } });
    api.privadas++;
    return api.sessao === 'autenticada' ? route.fulfill({ json: fatura }) : route.fulfill({ status: 401 });
  });
  return api;
}

const botaoEntrar = (page: Page) => page.getByRole('button', { name: 'Entrar com o Google' });

async function abrirJanela(page: Page) {
  const [janela] = await Promise.all([page.waitForEvent('popup'), botaoEntrar(page).click()]);
  await expect(janela.getByText('Google de teste')).toBeVisible();
  return janela;
}

test('AUTH-01 a entrada oferece só Entrar com o Google', async ({ page }) => {
  await servidor(page);
  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Quanto deu a fatura?' })).toBeVisible();
  await expect(botaoEntrar(page)).toBeEnabled();
  await expect(page.getByRole('button')).toHaveCount(1);
  await expect(page.getByRole('textbox')).toHaveCount(0);
  await expect(page.getByRole('link')).toHaveCount(0);
});

test('AUTH-03 a janela do Google autoriza a ADM e a Geral abre', async ({ page }) => {
  const api = await servidor(page);
  await page.goto('/');
  const janela = await abrirJanela(page);
  expect(api.privadas).toBe(0);
  api.tentativa = 'autorizada';
  await expect(page.getByText('Livraria Central')).toBeVisible();
  await expect.poll(() => janela.isClosed()).toBe(true);
});

test('AUTH-10 a visita direta sem sessão mostra a entrada e não pede a fatura', async ({ page }) => {
  const api = await servidor(page);
  await page.goto('/');
  await expect(botaoEntrar(page)).toBeVisible();
  await expect(page.getByRole('navigation')).toHaveCount(0);
  await page.waitForLoadState('networkidle');
  expect(api.privadas).toBe(0);
});

test('AUTH-04 a conta recusada vê o aviso e tenta com outra conta', async ({ page }) => {
  const api = await servidor(page);
  await page.goto('/');
  const janela = await abrirJanela(page);
  api.tentativa = 'recusada';
  await expect(page.getByRole('alert')).toContainText('Esta conta Google não tem acesso ao Finny');
  await expect.poll(() => janela.isClosed()).toBe(true);
  expect(api.privadas).toBe(0);
  api.tentativa = 'aguardando';
  await abrirJanela(page);
  await expect(page.getByRole('alert')).toHaveCount(0);
  api.tentativa = 'autorizada';
  await expect(page.getByText('Livraria Central')).toBeVisible();
});
