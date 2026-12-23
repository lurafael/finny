import { expect, test, type Page, type Route } from '@playwright/test';
import { catalogo, fatura, gabi, instalar as instalarPadrao, voce } from './fatura-do-canvas';
import { dinheiro } from './grupos';

// Os casos levam o número do critério no plano da Spec 08. Quem fecha, em que mês e o que soma têm testes próprios no servidor.
type Resposta = ReturnType<typeof fatura>;
const DEZEMBRO = '2027-01', JANEIRO = '2027-02';
const meses = {
  [DEZEMBRO]: { id: DEZEMBRO, nome: 'Dezembro', nomeComAno: 'Dezembro de 2026', vencimento: 'janeiro', anterior: null,
    proximo: { id: JANEIRO, nome: 'janeiro' }, inicial: true, todasFechadas: false },
  [JANEIRO]: { id: JANEIRO, nome: 'Janeiro', nomeComAno: 'Janeiro de 2027', vencimento: 'fevereiro', anterior: { id: DEZEMBRO, nome: 'dezembro' },
    proximo: null, inicial: false, todasFechadas: false },
};

/** Dezembro, com o Nubank fechado, e janeiro, em que só Você tem cartão. */
class Servidor {
  falharMes?: string;
  /** Segura as respostas de um mês até o teste liberar. */
  espera?: Promise<void>;
  ajustar: (dados: Resposta) => object = dados => dados;
  consultas: URLSearchParams[] = [];

  ler(mes: keyof typeof meses, responsavelId: string | null, cartaoIds: string[]) {
    const base = fatura(responsavelId);
    const dezembro = mes === DEZEMBRO;
    const fechado = (nome: string) => dezembro && nome.startsWith('Nubank') ? { data: '30/12' } : null;
    return this.ajustar({ ...base, vencimento: mes, mes: meses[mes], abas: dezembro ? [voce, gabi] : [voce],
      total: dezembro ? base.total : dinheiro(12345),
      cartoesDaVisao: base.cartoesDaVisao.map(cartao => ({ ...cartao, selecionado: !cartaoIds.length || cartaoIds.includes(cartao.id) })),
      cartoes: base.cartoes.map((cartao: { nome: string }) => ({ ...cartao, fechada: fechado(cartao.nome) })),
      bancos: base.bancos.map((banco: { nome: string }) => ({ ...banco, fechada: fechado(banco.nome) })) } as unknown as Resposta);
  }

  async responder(route: Route) {
    const consulta = new URL(route.request().url()).searchParams;
    this.consultas.push(consulta);
    const mes = consulta.get('mes') ?? DEZEMBRO;
    const pessoa = consulta.get('responsavelId');
    if (!(mes in meses)) return route.fulfill({ status: 404, json: { detail: 'Este mês não pode ser aberto.' } });
    if (mes === JANEIRO && pessoa === gabi.id) return route.fulfill({ status: 404, json: { title: 'Not Found' } });
    if (mes === JANEIRO) await this.espera;
    if (mes === this.falharMes) return route.fulfill({ status: 500, json: {} });
    return route.fulfill({ json: this.ler(mes as keyof typeof meses, pessoa, consulta.getAll('cartaoId')) });
  }

  async instalar(page: Page, caminho = '/') {
    await instalarPadrao(page, '/configuracoes');
    await page.route('**/api/configuracoes/cartoes', route => route.fulfill({ json: catalogo() }));
    await page.route('**/api/faturas/aberta*', route => this.responder(route));
    await page.goto(caminho);
  }
}

const mesAtual = (page: Page) => page.getByRole('group', { name: 'Mês das compras' });
const seta = (page: Page, nome: string) => mesAtual(page).getByRole('button', { name: nome });
const aba = (page: Page, nome: string) => page.getByRole('group', { name: 'Visão dos cartões' }).getByRole('button', { name: nome, exact: true });
const banco = (page: Page, nome: string) => page.getByRole('region', { name: nome, exact: true });
const valor = (page: Page) => page.locator('.fatura-valor .valor');
const parametros = (page: Page) => Object.fromEntries(new URL(page.url()).searchParams);

test('4 as setas trocam o mês no endereço, mantêm a aba e voltam a todos os cartões, sem busca', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/?responsavel=' + voce.id);
  await expect(mesAtual(page)).toHaveText('Dezembro vence em janeiro');
  await expect(seta(page, 'Mês anterior')).toBeDisabled();
  await page.getByRole('button', { name: 'Todos os cartões' }).click();
  await page.locator('.filtro-lista input').first().click();
  await expect(page.getByText(/^Você está vendo/)).toBeVisible();
  await page.keyboard.press('Escape');
  await page.getByRole('searchbox').fill('mercado');
  await expect.poll(() => servidor.consultas.at(-1)!.get('busca')).toBe('mercado');

  await seta(page, 'Próximo mês: janeiro').click();
  await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
  expect(parametros(page)).toEqual({ responsavel: voce.id, mes: JANEIRO });
  await expect(aba(page, 'Você')).toHaveAttribute('aria-current', 'true');
  await expect(page.getByRole('button', { name: 'Todos os cartões' })).toBeVisible();
  await expect(page.getByRole('searchbox')).toHaveValue('');
  const ultima = servidor.consultas.at(-1)!;
  expect([ultima.get('mes'), ultima.get('busca'), ultima.getAll('cartaoId')]).toEqual([JANEIRO, null, []]);
  await expect(seta(page, 'Próximo mês')).toBeDisabled();

  await page.reload();
  await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
  await aba(page, 'Geral').click();
  await expect(valor(page)).toHaveText('R$ 123,45');
  expect(parametros(page)).toEqual({ mes: JANEIRO });
  await seta(page, 'Mês anterior: dezembro').click();
  await expect(mesAtual(page)).toHaveText('Dezembro vence em janeiro');
  expect(parametros(page)).toEqual({ mes: DEZEMBRO });
});

test('4 a busca consulta o mês da tela', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/?mes=' + JANEIRO);
  await page.getByRole('searchbox').fill('mercado');
  await expect.poll(() => servidor.consultas.at(-1)!.get('busca')).toBe('mercado');
  expect(servidor.consultas.every(consulta => consulta.get('mes') === JANEIRO)).toBe(true);
});

test('5 a pessoa sem cartão no mês leva à Geral dele, e o mês indisponível leva ao inicial', async ({ page }) => {
  await new Servidor().instalar(page, '/?responsavel=' + gabi.id);
  await seta(page, 'Próximo mês: janeiro').click();
  await expect(valor(page)).toHaveText('R$ 123,45');
  await expect(aba(page, 'Geral')).toHaveAttribute('aria-current', 'true');
  expect(parametros(page)).toEqual({ mes: JANEIRO });

  await page.goto(`/?responsavel=${gabi.id}&mes=2031-01`);
  await expect(mesAtual(page)).toHaveText('Dezembro vence em janeiro');
  await expect(aba(page, 'Gabi')).toHaveAttribute('aria-current', 'true');
  expect(parametros(page)).toEqual({ responsavel: gabi.id });
});

test('6 durante uma atualização, as setas e Ver janeiro ficam bloqueados', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  let liberar = () => {};
  const espera = new Promise<void>(resolver => { liberar = resolver; });
  await page.route('**/api/pluggy/atualizacoes', async route => { await espera; await route.fulfill({ json: servidor.ler(DEZEMBRO, null, []) }); });
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(seta(page, 'Próximo mês: janeiro')).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Ver janeiro' })).toBeDisabled();
  await seta(page, 'Próximo mês: janeiro').click({ force: true });
  expect(parametros(page)).toEqual({});
  liberar();
  await expect(seta(page, 'Próximo mês: janeiro')).toBeEnabled();
});

test('6 atualizar em outro mês continua nele', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/?mes=' + JANEIRO);
  await page.route('**/api/pluggy/atualizacoes', route => route.fulfill({ json: servidor.ler(DEZEMBRO, null, []) }));
  await expect(valor(page)).toHaveText('R$ 123,45');
  const antes = servidor.consultas.length;
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect.poll(() => servidor.consultas.length).toBeGreaterThan(antes);
  await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
  await expect(valor(page)).toHaveText('R$ 123,45');
});

test('6 a falha do mês mostra o aviso sem valores de outro mês, e dá para voltar', async ({ page }) => {
  const servidor = new Servidor();
  servidor.falharMes = JANEIRO;
  let liberar = () => {};
  servidor.espera = new Promise<void>(resolver => { liberar = resolver; });
  await servidor.instalar(page);
  await expect(valor(page)).toBeVisible();
  await seta(page, 'Próximo mês: janeiro').click();
  await expect(page.getByText('Abrindo a fatura…')).toBeVisible();
  await expect(valor(page)).toHaveCount(0);
  liberar();
  await expect(page.getByRole('alert')).toContainText('Não deu para consultar a fatura.');
  await expect(page.getByRole('alert').getByRole('button', { name: 'Tentar de novo' })).toBeVisible();
  await expect(page.getByText(/R\$/)).toHaveCount(0);
  await expect(mesAtual(page)).toContainText('Janeiro');
  await seta(page, 'Mês anterior: dezembro').click();
  await expect(mesAtual(page)).toHaveText('Dezembro vence em janeiro');
  await expect(valor(page)).toBeVisible();
});

test('7 o banco fechado mostra a data e leva ao mês seguinte', async ({ page }) => {
  await new Servidor().instalar(page);
  await expect(banco(page, 'Nubank').locator('.banco-topo')).toContainText('Fechada em 30/12');
  await expect(page.getByText(/^Fechada/)).toHaveCount(1);
  await banco(page, 'Nubank').getByRole('button', { name: 'Nubank' }).click();
  // O cartão não repete o que a linha do banco já diz.
  await expect(page.getByText(/^Fechada/)).toHaveCount(1);
  await page.getByRole('button', { name: 'Ver janeiro' }).click();
  await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
  await expect(page.getByText(/^Fechada/)).toHaveCount(0);
});

test('7 sem data mostra só Fechada, e com uma conta aberta a etiqueta fica no cartão', async ({ page }) => {
  const servidor = new Servidor();
  servidor.ajustar = dados => ({ ...dados,
    bancos: dados.bancos.map((item: { nome: string }) => ({ ...item, fechada: item.nome === 'Nubank' ? { data: null } : null })),
    cartoes: dados.cartoes.map((item: { nome: string }) => ({ ...item, fechada: item.nome.startsWith('Nubank') ? { data: null } : item.nome === 'Itaú · Final 1234' ? { data: '28/12' } : null })) });
  await servidor.instalar(page);
  await expect(banco(page, 'Nubank').getByText('Fechada', { exact: true })).toBeVisible();
  await expect(banco(page, 'Itaú').getByText(/^Fechada/)).toHaveCount(0);
  await banco(page, 'Itaú').getByRole('button', { name: 'Itaú' }).click();
  await expect(banco(page, 'Itaú').locator('.cartao-bloco').filter({ hasText: '1234' }).getByText('Fechada em 28/12')).toBeVisible();
  await expect(banco(page, 'Itaú').getByText(/^Fechada/)).toHaveCount(1);
  await expect(banco(page, 'Itaú').getByRole('button', { name: /^Ver / })).toHaveCount(0);
});

test('7 e 12 com tudo fechado, o título muda, e sem mês seguinte não há botão', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await expect(page.getByRole('heading', { name: 'Faturas em aberto' })).toBeVisible();
  await expect(page.getByText('Os valores podem mudar até o fechamento.')).toBeVisible();
  servidor.ajustar = dados => ({ ...dados, mes: { ...dados.mes, proximo: null, todasFechadas: true } });
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Faturas fechadas' })).toBeVisible();
  await expect(page.getByText('Os valores podem mudar até o fechamento.')).toHaveCount(0);
  await expect(page.getByText('Fechada em 30/12')).toBeVisible();
  await expect(page.getByRole('button', { name: /^Ver / })).toHaveCount(0);
});

test('fora do mês inicial, as compras ficam só para consulta', async ({ page }) => {
  await new Servidor().instalar(page, '/?mes=' + JANEIRO);
  await banco(page, 'Itaú').getByRole('button', { name: 'Itaú' }).click();
  const linha = page.locator('.lanc').filter({ hasText: 'Restaurante da Praça' });
  for (const botao of await linha.getByRole('button').all()) await expect(botao).toBeDisabled();
  await expect(linha.getByRole('button')).not.toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Novo' })).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Atualizar dados do banco' })).toBeEnabled();
});

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`4 e 7 em ${largura} px, o mês e o banco fechado cabem na tela`, async ({ page }, info) => {
    await page.setViewportSize({ width: largura, height: altura });
    await new Servidor().instalar(page);
    await expect(page.getByRole('button', { name: 'Ver janeiro' })).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
    const caixa = (await mesAtual(page).boundingBox())!;
    expect(Math.round(caixa.width)).toBe(largura === 375 ? 347 : 224);
    const lado = largura === 375 ? 44 : 36;
    expect(await seta(page, 'Próximo mês: janeiro').boundingBox()).toMatchObject({ width: lado, height: lado });
    await page.screenshot({ path: info.outputPath(`mes-${largura}.png`), fullPage: true });
  });
