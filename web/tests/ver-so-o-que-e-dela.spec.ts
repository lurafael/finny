import { expect, test, type Page } from '@playwright/test';
import { faturaDaGabi, semCartoes } from './fatura-da-convidada';
import { gabi, voce } from './fatura-do-canvas';
import { abrirBancos, novembro } from './grupos';

// Spec 09 · S2. Os casos levam o número do critério no plano. O recorte tem testes próprios no servidor.
const mesSemCartao = { ...novembro, inicial: false, proximo: { id: '2027-01', nome: 'dezembro' } };

/** Uma sessão de convidada. Qualquer rota além da sessão e da fatura responde 403 e fica registrada em `recusadas`. */
async function entrar(page: Page, ler: (consulta: URLSearchParams) => object | number = faturaDaGabi, endereco = '/') {
  const recusadas: string[] = [], consultas: string[] = [];
  await page.route(url => url.pathname.startsWith('/api/'), route => {
    recusadas.push(`${route.request().method()} ${new URL(route.request().url()).pathname}`);
    return route.fulfill({ status: 403 });
  });
  await page.route('**/api/auth/sessao', route => route.fulfill({ json: { estado: 'autenticada', papel: 'convidada', nome: 'Gabi', email: 'gabi@exemplo.com',
    expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
  await page.route('**/api/faturas/aberta*', route => {
    const { search, searchParams } = new URL(route.request().url());
    consultas.push(search);
    const resposta = ler(searchParams);
    return route.fulfill(typeof resposta === 'number' ? { status: resposta } : { json: resposta });
  });
  await page.goto(endereco);
  return { recusadas, consultas };
}

const semRolagemLateral = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);

for (const [largura, altura] of [[1280, 900], [375, 812]])
  test(`9 10 17 em ${largura} px, a pessoa abre direto na aba dela, com o nome dela e o de Lucas`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const { recusadas, consultas } = await entrar(page);
    await expect(page.getByRole('button', { name: 'Gabi', exact: true }).first()).toHaveAttribute('aria-current', 'true');
    await expect(page.getByRole('button', { name: 'Geral', exact: true })).toHaveCount(0);
    await expect(page.getByRole('button', { name: 'Lucas', exact: true })).toHaveCount(0);
    await expect(page.getByRole('navigation').getByRole('link')).toHaveText(['Fatura']);
    await expect(page.getByText('Conta de Gabi', { exact: true })).toBeVisible();
    await expect(page.getByRole('region', { name: 'Gastos de Gabi' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Somente meus lançamentos' })).toBeVisible();
    await abrirBancos(page);
    await expect(page.getByText('Feira de sábado')).toBeVisible();
    await expect(page.getByText(/\bVocê\b|\(você\)/)).toHaveCount(0);
    expect(await semRolagemLateral(page)).toBe(0);
    expect(consultas[0]).not.toContain('responsavelId');
    expect(recusadas).toEqual([]);
  });

test('15 a aba é só leitura e não mostra nada que grava', async ({ page }) => {
  const { recusadas } = await entrar(page);
  await abrirBancos(page);
  await expect(page.getByText('Feira de sábado')).toBeVisible();
  await expect(page.getByRole('checkbox')).toHaveCount(0);
  for (const nome of [/^Novo/, /Atualizar/, /^Responsável por/, /^Tipo d/, /Remover/, /Desfazer/, /Confirmar/])
    await expect(page.getByRole('button', { name: nome })).toHaveCount(0);
  await expect(page.locator('.lanc').first()).toContainText('Compra do mês');
  await expect(page.locator('.lanc').first()).toContainText('Gabi');
  expect(recusadas).toEqual([]);
});

test('14 o endereço da aba de outra pessoa e o das Configurações voltam para a aba dela', async ({ page }) => {
  const { recusadas } = await entrar(page, consulta => consulta.get('responsavelId') === voce.id ? 404 : faturaDaGabi(), '/?responsavel=' + voce.id);
  const aba = page.getByRole('button', { name: 'Gabi', exact: true }).first();
  await expect(aba).toHaveAttribute('aria-current', 'true');
  await expect(page).not.toHaveURL(/responsavel=0000/);
  await page.goto('/configuracoes');
  await expect(aba).toHaveAttribute('aria-current', 'true');
  expect(recusadas).toEqual([]);
});

for (const [largura, altura] of [[1280, 900], [375, 812]])
  test(`13 em ${largura} px, o mês sem cartão dela mostra o aviso, e a seta leva ao mês seguinte`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    await entrar(page, consulta => consulta.get('mes') === novembro.id ? semCartoes(mesSemCartao) : faturaDaGabi(), `/?mes=${novembro.id}&responsavel=${gabi.id}`);
    await expect(page.getByText('Nenhum cartão seu em novembro')).toBeVisible();
    await expect(page.getByText('R$')).toHaveCount(0);
    await expect(page.getByRole('button', { name: /Todos os cartões/ })).toHaveCount(0);
    expect(await semRolagemLateral(page)).toBe(0);
    await page.getByRole('button', { name: /^Próximo mês|^Mês seguinte/ }).click();
    await expect(page.getByRole('region', { name: 'Gastos de Gabi' })).toBeVisible();
  });

test('13 antes da primeira leitura, o aviso aparece sem mês e nada é pedido ao banco', async ({ page }) => {
  const { recusadas } = await entrar(page, () => semCartoes(null));
  await expect(page.getByText('Nenhum cartão seu por enquanto')).toBeVisible();
  expect(recusadas).toEqual([]);
});

test('15 quando a consulta falha, Tentar de novo consulta outra vez, sem atualizar pelo banco', async ({ page }) => {
  let falha = true;
  const { recusadas } = await entrar(page, () => falha ? 500 : faturaDaGabi());
  await expect(page.getByRole('alert')).toContainText('Não deu para consultar a fatura.');
  falha = false;
  await page.getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(page.getByRole('region', { name: 'Gastos de Gabi' })).toBeVisible();
  expect(recusadas).toEqual([]);
});
