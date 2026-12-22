import { expect, test, type Page } from '@playwright/test';
import { abrirPrimeiroBanco, agrupar, emBancos } from './grupos';

test.beforeEach(({ page }) => abrirPrimeiroBanco(page));

// Os casos levam o número do critério no plano da Spec 07. Os valores são os do quadro de seis pessoas.
const dinheiro = (centavos: number) => ({ decimal: (centavos / 100).toFixed(2),
  formatado: (centavos / 100).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' }).replace(/\u00a0/g, ' ') });
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const parte = (nome: string, centavos: number) => ({ responsavelId: 'id-' + nome, nome, valor: dinheiro(centavos) });
const seis = {
  distribuicao: [parte('Você', 92847), parte('Adilson', 18000), parte('João', 6450)],
  restante: { quantidade: 3, valor: dinheiro(13370), pessoas: [parte('Mãe', 4870), parte('Ana', 4500), parte('Gabi', 4000)] },
  gastos: [{ nome: 'Parcelados e recorrentes', valor: dinheiro(57480) }, { nome: 'Compras do mês', valor: dinheiro(39240) }] as
    { nome: string; valor: ReturnType<typeof dinheiro> | null }[],
};
type Resumo = Omit<typeof seis, 'restante'> & { restante: typeof seis.restante | null };

async function abrir(page: Page, resumo: Resumo = seis, situacao = 'completa', endereco = '/?responsavel=' + voce.id) {
  await page.route('**/api/auth/sessao', route => route.fulfill({ json: { estado: 'autenticada',
    expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
  await page.route('**/api/faturas/aberta*', route => {
    const consulta = new URL(route.request().url()).searchParams;
    const pessoal = consulta.has('responsavelId');
    const visivel = !consulta.get('busca');
    return route.fulfill({ json: {
      situacao, vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026', total: dinheiro(130667),
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02', cobertura: [], coberturaExibicao: '1 lançamento em 1 de 1 cartão',
      abas: [voce], abaAtiva: pessoal ? voce.id : null, responsaveis: [voce],
      cartoesDaVisao: [{ id: 'nubank', nome: 'Nubank · Final 5530', selecionado: true }], totalDaVisao: dinheiro(130667), situacaoDaVisao: situacao,
      categorias: [{ nome: 'Compras do mês', valor: dinheiro(130667) }],
      totaisPorResponsavel: [{ responsavel: voce, categorias: [{ nome: 'Compras do mês', valor: dinheiro(130667) }], valor: dinheiro(130667) }],
      resumoPessoal: pessoal ? resumo : null,
      revisao: { quantidadeTotal: 1, quantidadeVisivel: visivel ? 1 : 0, subtotalVisivel: dinheiro(visivel ? 130667 : 0),
        categorias: [{ chave: 'compras-do-mes', nome: 'Compras do mês', quantidade: 1 }] },
      ...emBancos(visivel ? [{ id: 'nubank', nome: 'Nubank · Final 5530', bandeira: 'Mastercard', subtotal: dinheiro(130667), subtotalVisivel: dinheiro(130667),
        quantidadeTotal: 1, quantidadeVisivel: 1, situacao: 'completa', vencimentoExibicao: null, semResponsavel: false,
        ...agrupar([{ id: 'mercado', descricao: 'Mercado', data: '18/12/2026', tipo: 'Compra do mês', valor: dinheiro(130667),
          responsavel: 'Você', atribuicao: { responsavelId: voce.id, versao: 0 }, divisao: null }]) }] : []),
    } });
  });
  await page.goto(endereco);
}

const fatura = (page: Page) => page.getByRole('region', { name: 'Faturas em aberto' });
const totais = (page: Page) => fatura(page).getByRole('group', { name: 'Totais' });
const mais = (page: Page) => page.getByRole('button', { name: 'Mais 3 pessoas: R$ 133,70' });
const balao = (page: Page) => page.locator('.balao');
const gastos = (page: Page) => page.getByRole('region', { name: 'Gastos de Você' });
const semRolagemLateral = (page: Page) =>
  expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);

for (const [largura, altura, porLinha] of [[1280, 900, 4], [375, 844, 2]])
  test(`RESP-20 RESP-22 RESP-23 em ${largura} px, seis pessoas no cartão da fatura e Mais 3 com o restante`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    await abrir(page);
    await expect(totais(page).locator('dl > div')).toHaveText(
      [/^Você\s*R\$ 928,47$/, /^Adilson\s*R\$ 180,00$/, /^João\s*R\$ 64,50$/, /^Mais 3\s*R\$ 133,70$/]);
    const topos = await totais(page).locator('dl > div').evaluateAll(itens => itens.map(item => Math.round(item.getBoundingClientRect().top)));
    expect(topos.filter(topo => topo === topos[0])).toHaveLength(porLinha);
    await expect(page.getByRole('table', { name: 'Totais' })).toHaveCount(0);
    await expect(page.locator('.painel-totais')).toHaveCount(0);

    await expect(balao(page)).toHaveCount(0);
    await mais(page).click();
    await expect(balao(page).getByRole('listitem')).toHaveText([/Mãe\s*R\$ 48,70/, /Ana\s*R\$ 45,00/, /Gabi\s*R\$ 40,00/]);
    await expect(balao(page)).toBeInViewport({ ratio: 1 });
    await semRolagemLateral(page);
    await expect(gastos(page).locator('.gasto')).toHaveText([/Parcelados e recorrentes\s*R\$ 574,80$/, /Compras do mês\s*R\$ 392,40$/]);
  });

test('RESP-22 o ponteiro abre o balão, e o clique o mantém aberto até clicar fora', async ({ page }) => {
  await abrir(page);
  await mais(page).hover();
  await expect(balao(page)).toBeVisible();
  await fatura(page).getByRole('heading').hover();
  await expect(balao(page)).toHaveCount(0);
  await mais(page).click();
  await fatura(page).getByRole('heading').hover();
  await expect(balao(page)).toBeVisible();
  await fatura(page).getByRole('heading').click();
  await expect(balao(page)).toHaveCount(0);
});

test('RESP-22 o teclado abre o balão, e Escape fecha com o foco no controle', async ({ page }) => {
  await abrir(page);
  await mais(page).focus();
  await page.keyboard.press('Enter');
  await expect(mais(page)).toHaveAttribute('aria-expanded', 'true');
  await expect(balao(page)).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(balao(page)).toHaveCount(0);
  await expect(mais(page)).toBeFocused();
  await expect(mais(page)).toHaveAttribute('aria-expanded', 'false');
  await page.keyboard.press('Space');
  await expect(balao(page)).toBeVisible();
  await page.keyboard.press('Tab');
  await expect(balao(page)).toHaveCount(0);
});

test.describe('com toque', () => {
  test.use({ hasTouch: true, viewport: { width: 375, height: 844 } });
  test('RESP-22 um toque abre o balão e outro fecha', async ({ page }) => {
    await abrir(page);
    await mais(page).tap();
    await expect(balao(page)).toBeVisible();
    await mais(page).tap();
    await expect(balao(page)).toHaveCount(0);
  });
});

test('RESP-21 sem distribuição, o cartão mantém o valor e a cobertura', async ({ page }) => {
  await abrir(page, { ...seis, distribuicao: [], restante: null }, 'parcial');
  await expect(fatura(page)).toContainText('R$ 1.306,67');
  await expect(fatura(page)).toContainText('Subtotal parcial');
  await expect(totais(page)).toHaveCount(0);
});

test('RESP-23 com leitura parcial, o valor avisa que é parcial e a categoria sem evidência fica indisponível', async ({ page }) => {
  await abrir(page, { ...seis, gastos: [{ nome: 'Parcelados e recorrentes', valor: null }, seis.gastos[1]] }, 'parcial');
  await expect(gastos(page).locator('.gasto')).toHaveText([/recorrentes\s*Indisponível$/, /R\$ 392,40\s*Subtotal parcial$/]);
});

test('RESP-20 RESP-23 a busca preserva o resumo, e a Geral mantém a tabela Totais sem a faixa', async ({ page }) => {
  await abrir(page);
  await page.getByRole('searchbox').fill('nada parecido');
  await expect(page.getByText('Nenhum lançamento encontrado')).toBeVisible();
  await expect(gastos(page)).toContainText('R$ 392,40');
  await expect(totais(page)).toContainText('R$ 928,47');
  await page.getByRole('button', { name: 'Geral', exact: true }).click();
  await expect(page.getByRole('region', { name: 'Totais' }).getByRole('table')).toBeVisible();
  await expect(fatura(page)).toContainText('Dados do banco: 21/12/2026 às 14:02');
  await expect(page.locator('.gastos, .totais-no-cartao')).toHaveCount(0);
});
