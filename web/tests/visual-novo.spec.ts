import { expect, test, type Locator, type Page } from '@playwright/test';
import { fatura, gabi, instalar, voce } from './fatura-do-canvas';
import { abrirPrimeiroBanco } from './grupos';

// Os casos levam o número do critério no plano da Spec 07.1, S3. As cores são as de finny.css, a folha de estilo do canvas.
test.beforeEach(({ page }) => abrirPrimeiroBanco(page));

const corDe = (alvo: Locator, propriedade: 'color' | 'backgroundColor' | 'backgroundImage') =>
  alvo.evaluate((elemento, nome) => getComputedStyle(elemento)[nome], propriedade);
const banco = (page: Page, nome: string) => page.getByRole('region', { name: nome, exact: true });
const compra = (page: Page, nome: string) => page.locator('.lanc').filter({ has: page.getByText(nome, { exact: true }) });
/** As bolinhas como "V1": as letras e o número da cor. */
const bolinhas = async (alvo: Locator) => {
  await alvo.first().waitFor();
  return alvo.locator('.bolinha').evaluateAll(itens => itens.map(item => (item as HTMLElement).dataset.inicial! + /pessoa-(\d)/.exec(item.className)![1]));
};

test('VIS-02 cada banco tem fundo, nome, amostra e final na própria cor, e C6 e desconhecido usam o cinza', async ({ page }) => {
  await instalar(page);
  const casos = [
    ['Itaú', 'rgb(244, 247, 253)', 'rgb(61, 90, 156)', 'rgb(134, 165, 222), rgb(74, 107, 179)'],
    ['Nubank', 'rgb(249, 245, 254)', 'rgb(122, 69, 174)', 'rgb(195, 155, 232), rgb(145, 89, 198)'],
    ['Santander', 'rgb(254, 246, 246)', 'rgb(176, 58, 72)', 'rgb(238, 159, 166), rgb(210, 92, 105)'],
    ['Inter', 'rgb(255, 248, 241)', 'rgb(163, 87, 27)', 'rgb(255, 199, 147), rgb(249, 154, 76)'],
    ['C6', 'rgb(247, 247, 250)', 'rgb(92, 92, 101)', 'rgb(165, 165, 175), rgb(113, 113, 123)'],
    ['Banco Exemplo', 'rgb(247, 247, 250)', 'rgb(92, 92, 101)', 'rgb(165, 165, 175), rgb(113, 113, 123)'],
  ];
  for (const [nome, fundo, texto, amostra] of casos) {
    expect(await corDe(banco(page, nome).locator('.banco-topo'), 'backgroundColor'), nome).toBe(fundo);
    expect(await corDe(banco(page, nome).locator('.banco-nome'), 'color'), nome).toBe(texto);
    expect(await corDe(banco(page, nome).locator('.icone-cartao'), 'backgroundImage'), nome).toBe(`linear-gradient(135deg, ${amostra})`);
  }
  expect(await corDe(page.getByRole('button', { name: 'Final 2345' }), 'color')).toBe('rgb(61, 90, 156)');
});

test('VIS-03 o tipo tem a mesma cor no botão e na etiqueta, com o texto à vista', async ({ page }) => {
  await instalar(page);
  await page.getByRole('button', { name: 'Loja Exemplo', exact: true }).click();
  const casos = [
    ['Restaurante da Praça', 'Compra do mês', 'rgb(29, 82, 132)', 'rgb(230, 240, 251)'],
    ['Plano de celular', 'Recorrente', 'rgb(85, 60, 154)', 'rgb(239, 234, 251)'],
    ['Notebook', 'Parcela 4/10', 'rgb(138, 44, 86)', 'rgb(251, 234, 241)'],
    ['Estorno de compra dividida', 'Estorno', 'rgb(33, 99, 67)', 'rgb(227, 243, 234)'],
    ['IOF de compra internacional', 'Encargo', 'rgb(74, 74, 83)', 'rgb(237, 237, 242)'],
  ];
  for (const [nome, tipo, texto, fundo] of casos) {
    const controle = compra(page, nome).locator('.tipo-botao, .etiqueta');
    await expect(controle).toHaveText(tipo);
    expect(await corDe(controle, 'color'), nome).toBe(texto);
    expect(await corDe(controle, 'backgroundColor'), nome).toBe(fundo);
  }
  await expect(page.locator('.item-compra .tipo-parcela')).toHaveText('Parcela 3/4');
  await expect(page.locator('.item-compra .tipo-estorno')).toHaveText(['Estorno 1/4', 'Estorno 2/4']);
});

test('VIS-04 a bolinha acompanha o responsável na lista, no cartão, nos menus e em Totais', async ({ page }) => {
  await instalar(page);
  const responsavel = (nome: string) => compra(page, nome).locator('.lanc-resp').first();
  expect(await bolinhas(responsavel('Livraria Central'))).toEqual(['G5']);
  expect(await bolinhas(responsavel('Plano de celular'))).toEqual(['V1', 'G5']);
  expect(await bolinhas(responsavel('Estorno de compra dividida'))).toEqual(['V1', 'G5']);
  await expect(responsavel('Loja Exemplo')).toHaveText('Vários responsáveis');
  expect(await bolinhas(responsavel('Loja Exemplo'))).toEqual([]);

  const dono = page.locator('.cartao-dono');
  await expect(dono).toHaveText([/^Seu cartão/, /^Cartão de Gabi/, /^Vence\sem/]);
  expect(await bolinhas(dono)).toEqual(['V1', 'G5']);

  // A letra não entra no nome lido pelo leitor de tela.
  await expect(page.getByRole('rowheader', { name: 'Gabi', exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Responsável por Livraria Central: Gabi', exact: true }).click();
  const opcao = page.getByRole('menuitemradio', { name: 'Gabi', exact: true });
  expect(await bolinhas(opcao)).toEqual(['G5']);
  expect(await bolinhas(page.getByRole('menuitem', { name: 'Dividir com Você' }))).toEqual([]);
  await page.keyboard.press('Escape');
  await page.getByRole('button', { name: /^Responsável por Plano de celular/ }).click();
  expect(await bolinhas(page.getByRole('menu'))).toEqual(['V1', 'G5']);
});

test('VIS-04 um nome que serve para uma pessoa e para uma divisão fica sem bolinha', async ({ page }) => {
  await instalar(page);
  await page.route('**/api/faturas/aberta*', route => route.fulfill({
    json: { ...fatura(), responsaveis: [voce, gabi, { id: 'homonima', nome: 'Você e Gabi' }] } }));
  await page.reload();
  const responsavel = compra(page, 'Estorno de compra dividida').locator('.lanc-resp');
  await expect(responsavel).toHaveText('Você e Gabi');
  expect(await bolinhas(responsavel)).toEqual([]);
  expect(await bolinhas(compra(page, 'Livraria Central').locator('.lanc-resp'))).toEqual(['G2']);
});

test('VIS-05 as cores seguem a ordem, repetem na sétima pessoa e são as mesmas nas três telas', async ({ page }) => {
  const todas = ['V1', 'Ad2', 'Ân3', 'B4', 'G5', 'M6', 'R1'];
  await instalar(page);
  expect(await bolinhas(page.locator('.totais'))).toEqual(todas);
  await instalar(page, '/?responsavel=' + gabi.id);
  expect(await bolinhas(compra(page, 'Feira de sábado').locator('.lanc-resp'))).toEqual(['G5']);
  await instalar(page, '/configuracoes');
  await expect(page.locator('.dono-topo')).toHaveCount(7);
  expect(await bolinhas(page.locator('.dono-topo'))).toEqual(todas);
  await page.getByRole('button', { name: /Final 2345/ }).click();
  expect(await bolinhas(page.getByRole('menu'))).toEqual(todas);
  await expect(page.getByRole('menuitemradio', { name: 'Sem responsável', exact: true })).toBeVisible();
});

test('VIS-06 o título de coluna é igual em Totais e na lista', async ({ page }) => {
  await instalar(page);
  for (const titulo of [page.locator('.totais thead th').first(), page.locator('.colunas-da-lista').first()]) {
    await expect(titulo).toHaveCSS('height', '40px');
    await expect(titulo).toHaveCSS('font-size', '12px');
    await expect(titulo).toHaveCSS('font-weight', '600');
    await expect(titulo).toHaveCSS('background-color', 'rgb(244, 244, 248)');
  }
});

for (const width of [1280, 375])
  test(`VIS-07 VIS-08 em ${width} px, Totais mantém linhas, colunas e zeros, e a página não rola de lado`, async ({ page }) => {
    await page.setViewportSize({ width, height: 844 });
    await instalar(page);
    const linhas = page.locator('.totais tr');
    await expect(linhas).toHaveCount(9);
    await expect(linhas.first().locator('th')).toHaveText(['Responsável', 'Parcelados e recorrentes', 'Compras do mês', 'Estornos e encargos', 'Total das faturas']);
    await expect(linhas.nth(5).locator('th, td')).toHaveText(['Gabi', 'R$ 0,00', 'R$ 50,00', 'R$ 0,00', 'R$ 50,00']);
    await expect(linhas.nth(5).locator('td').first()).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(width);
  });

test('VIS-08 em 375 px, tipo e responsável ficam lado a lado com 44 px', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 844 });
  await instalar(page);
  const linha = compra(page, 'Plano de celular');
  await expect(linha.locator('.responsavel-botao')).toHaveText('Você e Gabi');
  const [tipo, responsavel] = [await linha.locator('.tipo-botao').boundingBox(), await linha.locator('.responsavel-botao').boundingBox()];
  expect([tipo!.height, responsavel!.height]).toEqual([44, 44]);
  expect(tipo!.y).toBe(responsavel!.y);
  expect(tipo!.x + tipo!.width).toBeLessThanOrEqual(responsavel!.x);
});

test('VIS-08 em 375 px, as categorias ficam em uma linha que rola e recebem o foco inteiras', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 844 });
  await instalar(page);
  const categorias = page.locator('.categorias button');
  await expect(categorias).toHaveCount(4);
  const alturas = await categorias.evaluateAll(itens => itens.map(item => item.getBoundingClientRect().top));
  expect(new Set(alturas).size).toBe(1);
  await categorias.last().focus();
  // A rolagem para em pixels inteiros e pode deixar uma fração de fora.
  await expect(categorias.last()).toBeInViewport({ ratio: .99 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(375);
});
