import { expect, test, type Page } from '@playwright/test';
import { abrirPrimeiroBanco, agrupar, emBancos, novembro } from './grupos';

test.beforeEach(({ page }) => abrirPrimeiroBanco(page));

const valor = { decimal: '64.50', formatado: 'R$ 64,50' };
const fatura = {
  situacao: 'completa', vencimento: '2026-12', mes: novembro,
  ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
  cobertura: [], total: valor,
  ...emBancos([{
    id: 'cartao-1', nome: 'Banco Exemplo · Final 2345', bandeira: 'VISA', subtotal: valor, situacao: 'completa',
    vencimentoExibicao: null,
    ...agrupar([{ id: 'lancamento-1', descricao: 'Livraria Central', data: '18/12/2026', tipo: 'Compra', valor }]),
  }]),
};

/** API controlada pelo teste. `tentativa` é o estado que o servidor devolve à aba. */
async function servidor(page: Page) {
  const api = { sessao: 'ausente', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), tentativa: 'aguardando', privadas: 0, abertas: 0, sairFalha: false, fatura, atualizacao: undefined as Promise<unknown> | undefined,
    token: undefined as Promise<unknown> | undefined, conclusao: undefined as Promise<unknown> | undefined, saida: undefined as Promise<unknown> | undefined };
  await page.context().route(url => url.pathname.startsWith('/api/'), async route => {
    const caminho = new URL(route.request().url()).pathname;
    const escrita = route.request().method() === 'POST';
    if (escrita && route.request().headers()['x-finny-antifalsificacao'] !== `token-${api.sessao}`)
      return route.fulfill({ status: 400 });
    if (caminho === '/api/auth/sessao' && api.tentativa === 'autorizada') await api.token;
    if (caminho === '/api/auth/sessao') return route.fulfill({
      json: { estado: api.sessao, expiraEm: api.sessao === 'autenticada' ? api.expiraEm : null, antifalsificacao: `token-${api.sessao}`,
        papel: api.sessao === 'autenticada' ? 'adm' : null },
    });
    if (caminho === '/api/auth/tentativas') {
      const id = `t${++api.abertas}`;
      return route.fulfill({ json: { id, janela: `/api/auth/tentativas/${id}/google`, expiraEm: api.expiraEm } });
    }
    if (caminho.endsWith('/google')) return route.fulfill({ contentType: 'text/html', body: '<h1>Google de teste</h1>' });
    if (caminho.endsWith('/concluir')) {
      if (api.tentativa !== 'autorizada') return route.fulfill({ status: 409 });
      api.sessao = 'autenticada';
      api.tentativa = 'concluida';
      await api.conclusao;
      return route.fulfill({ status: 204 });
    }
    if (caminho === '/api/auth/sair') {
      if (api.sairFalha) return route.abort();
      await api.saida;
      api.sessao = 'ausente';
      return route.fulfill({ status: 204 });
    }
    if (caminho.endsWith('/cancelar')) {
      if (api.tentativa === 'aguardando' || api.tentativa === 'autorizada') api.tentativa = 'cancelada';
      return route.fulfill({ json: { estado: api.tentativa } });
    }
    if (caminho.startsWith('/api/auth/tentativas/')) return route.fulfill({ json: { estado: api.tentativa } });
    api.privadas++;
    if (api.sessao !== 'autenticada') return route.fulfill({ status: 401 });
    const resposta = { json: api.fatura };
    if (escrita) await api.atualizacao;
    return route.fulfill(resposta).catch(() => {});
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

test('AUTH-06 a espera mantém Cancelar e deixa o botão de entrada indisponível', async ({ page }) => {
  await servidor(page);
  await page.goto('/');
  await abrirJanela(page);
  await expect(page.getByRole('button', { name: 'Aguardando o Google…' })).toBeDisabled();
  await expect(page.getByRole('status')).toContainText('Termine na janela que abriu.');
  await expect(page.getByRole('button', { name: 'Cancelar' })).toBeEnabled();
});

test('AUTH-07 Cancelar fecha a janela, avisa e ignora a autorização tardia', async ({ page }) => {
  const api = await servidor(page);
  await page.goto('/');
  const janela = await abrirJanela(page);
  await page.getByRole('button', { name: 'Cancelar' }).click();
  await expect(page.getByRole('status')).toHaveText('Você não entrou. A janela do Google foi fechada antes do fim.');
  await expect(botaoEntrar(page)).toBeEnabled();
  await expect.poll(() => janela.isClosed()).toBe(true);
  await expect.poll(() => api.tentativa).toBe('cancelada');
  api.tentativa = 'autorizada';
  await page.waitForTimeout(1_500);
  expect(api.sessao).toBe('ausente');
  expect(api.privadas).toBe(0);
});

test('AUTH-07 fechar a janela antes do fim cancela a tentativa no servidor', async ({ page }) => {
  const api = await servidor(page);
  await page.goto('/');
  await (await abrirJanela(page)).close();
  await expect(page.getByRole('status')).toContainText('Você não entrou.');
  expect(api.tentativa).toBe('cancelada');
  await expect(botaoEntrar(page)).toBeEnabled();
});

test('AUTH-08 a falha do Google aparece na entrada e permite nova tentativa', async ({ page }) => {
  const api = await servidor(page);
  await page.goto('/');
  await abrirJanela(page);
  api.tentativa = 'falha';
  await expect(page.getByRole('alert')).toHaveText('O Google não respondeu. Confira a internet e tente de novo.');
  api.tentativa = 'aguardando';
  await abrirJanela(page);
  await expect(page.getByRole('alert')).toHaveCount(0);
  api.tentativa = 'autorizada';
  await expect(page.getByText('Livraria Central')).toBeVisible();
});

async function abrirGeral(page: Page) {
  const api = await servidor(page);
  api.sessao = 'autenticada';
  await page.goto('/');
  await expect(page.getByText('Livraria Central')).toBeVisible();
  return api;
}

/** Deixa uma atualização da fatura pendente e devolve quem a libera. */
async function atualizarSemResposta(page: Page, api: Awaited<ReturnType<typeof servidor>>) {
  let liberar!: () => void;
  api.atualizacao = new Promise<void>(resolver => { liberar = resolver; });
  const antes = api.privadas;
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect.poll(() => api.privadas).toBe(antes + 1);
  return liberar;
}

const comDescricao = (descricao: string) => {
  const copia = structuredClone(fatura);
  copia.cartoes[0].lancamentos[0].descricao = descricao;
  return copia;
};

test('AUTH-11 Sair volta à entrada nesta e na outra aba e permite entrar de novo', async ({ page, context }) => {
  const api = await abrirGeral(page);
  const outra = await context.newPage();
  await outra.goto('/');
  await expect(outra.getByText('Livraria Central')).toBeVisible();

  await page.getByRole('banner').getByRole('button', { name: 'Sair' }).click();
  for (const aba of [page, outra]) {
    await expect(botaoEntrar(aba)).toBeVisible();
    await expect(aba.getByText('Livraria Central')).toHaveCount(0);
    await expect(aba.getByText('Sua sessão terminou.')).toHaveCount(0);
  }
  expect(api.sessao).toBe('ausente');
  await abrirJanela(page);
  api.tentativa = 'autorizada';
  await expect(page.getByText('Livraria Central')).toBeVisible();
});

test('AUTH-11 Sair sem resposta do servidor não confirma a saída e pode ser repetido', async ({ page }) => {
  const api = await abrirGeral(page);
  api.sairFalha = true;
  await page.getByRole('button', { name: 'Sair' }).click();
  await expect(page.getByText('Livraria Central')).toBeVisible();
  await expect(botaoEntrar(page)).toHaveCount(0);
  api.sairFalha = false;
  await page.getByRole('button', { name: 'Sair' }).click();
  await expect(botaoEntrar(page)).toBeVisible();
});

test('AUTH-13 a resposta pendente não volta à tela depois de Sair', async ({ page }) => {
  const api = await abrirGeral(page);
  api.fatura = comDescricao('Resposta atrasada');
  const liberar = await atualizarSemResposta(page, api);
  await page.getByRole('button', { name: 'Sair' }).click();
  await expect(botaoEntrar(page)).toBeVisible();
  liberar();
  await page.waitForTimeout(300);
  await expect(page.getByText(/Resposta atrasada|Livraria Central|R\$/)).toHaveCount(0);
  await expect(botaoEntrar(page)).toBeVisible();
});

test('AUTH-13 a troca de sessão descarta os dados e as respostas da anterior', async ({ page, context }) => {
  const api = await abrirGeral(page);
  api.fatura = comDescricao('Resposta atrasada');
  const liberar = await atualizarSemResposta(page, api);

  api.sessao = 'ausente';
  const outra = await context.newPage();
  await outra.goto('/');
  api.fatura = comDescricao('Padaria Nova');
  api.expiraEm = new Date(Date.now() + 7_200_000).toISOString();
  await abrirJanela(outra);
  api.tentativa = 'autorizada';
  await expect(page.getByText('Padaria Nova')).toBeVisible();
  liberar();
  await page.waitForTimeout(300);
  await expect(page.getByText(/Resposta atrasada|Livraria Central/)).toHaveCount(0);
  await expect(page.getByText('Padaria Nova')).toBeVisible();
});

test('AUTH-13 a expiração limpa os dados e ignora a resposta pendente', async ({ page }) => {
  const api = await servidor(page);
  api.sessao = 'autenticada';
  api.expiraEm = new Date(Date.now() + 3_000).toISOString();
  await page.goto('/');
  await expect(page.getByText('Livraria Central')).toBeVisible();
  api.fatura = comDescricao('Resposta atrasada');
  const liberar = await atualizarSemResposta(page, api);
  api.sessao = 'expirada';
  await expect(page.getByRole('status')).toHaveText('Sua sessão terminou. Suas edições estão salvas. Entre de novo para continuar.');
  liberar();
  await page.waitForTimeout(300);
  await expect(page.getByText(/Resposta atrasada|Livraria Central|R\$/)).toHaveCount(0);
});

test('AUTH-14 a chamada recusada por sessão expirada leva à entrada com o aviso', async ({ page }) => {
  const api = await abrirGeral(page);
  api.sessao = 'expirada';
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(page.getByRole('status')).toHaveText('Sua sessão terminou. Suas edições estão salvas. Entre de novo para continuar.');
  await expect(botaoEntrar(page)).toBeEnabled();
  await expect(page.getByText('Livraria Central')).toHaveCount(0);
});

for (const momento of ['token', 'conclusao'] as const) {
  test(`AUTH-07 cancelar durante a conclusão (${momento}) não deixa sessão aberta`, async ({ page }) => {
    const api = await servidor(page);
    await page.goto('/');
    await abrirJanela(page);
    let liberar!: () => void;
    api[momento] = new Promise<void>(resolver => { liberar = resolver; });
    const pedido = page.waitForRequest(item => item.url().endsWith(momento === 'token' ? '/api/auth/sessao' : '/concluir'));
    api.tentativa = 'autorizada';
    await pedido;
    await page.getByRole('button', { name: 'Cancelar' }).click();
    await expect(page.getByRole('status')).toContainText('Você não entrou.');
    await page.waitForTimeout(200);
    liberar();
    await page.waitForTimeout(500);
    expect(api.sessao).toBe('ausente');
    expect(api.privadas).toBe(0);
    await expect(page.getByRole('status')).toContainText('Você não entrou.');
  });
}

test('AUTH-13 voltar à aba enquanto Sair aguarda não mostra os dados', async ({ page }) => {
  const api = await abrirGeral(page);
  let liberar!: () => void;
  api.saida = new Promise<void>(resolver => { liberar = resolver; });
  await page.getByRole('button', { name: 'Sair' }).click();
  await expect(page.getByText('Saindo…')).toBeVisible();
  const consultas = api.privadas;
  await page.evaluate(() => document.dispatchEvent(new Event('visibilitychange')));
  await page.waitForTimeout(300);
  await expect(page.getByText('Saindo…')).toBeVisible();
  expect(api.privadas).toBe(consultas);
  liberar();
  await expect(botaoEntrar(page)).toBeVisible();
});
