import { expect, test, type Page } from '@playwright/test';
import { fatura, instalar as instalarPadrao, pessoas, voce } from './fatura-do-canvas';
import { dinheiro } from './grupos';

// Os casos levam o número do critério no plano da Spec 07.5. As contas das partes têm testes próprios no servidor.
const mae = pessoas[5];
interface Parte { id: string; descricao: string; dia: string | null; centavos: number; inteira?: number; cartao: string; responsavel?: string; tipo?: string }
const mercado: Parte = { id: 'mercado', descricao: 'Mercado do Bairro', dia: '2026-12-12', centavos: 6000, inteira: 12000, cartao: 'Nubank · Final 5530' };
const farmacia: Parte = { id: 'farmacia', descricao: 'Farmácia Popular', dia: '2026-12-15', centavos: 4985, inteira: 9970, cartao: 'Inter · Final 3456' };
const padaria: Parte = { id: 'padaria', descricao: 'Padaria Pão Quente', dia: '2026-12-14', centavos: 4870, cartao: 'Nubank · Final 5530', responsavel: 'Mãe' };
const presente = { id: 'presente', descricao: 'Presente', centavos: 5000 };

/** A aba da Mãe. O cartão dela tem uma compra de R$ 50,00, que é de Você. */
class Servidor {
  partes = [farmacia, mercado];
  pix: typeof presente[] | null = [presente];
  semLeitura = false;
  semTotalDaMae = false;

  /** A busca encontra o nome, a parte ou o valor da compra. */
  ler(responsavelId?: string | null, busca = '', origem = 'tudo', categoria = 'todos') {
    const base = fatura(responsavelId);
    const mostra = (item: { descricao: string; centavos: number; inteira?: number }) => origem !== 'cartoes' && categoria !== 'estornos-e-encargos' &&
      (item.descricao.toLowerCase().includes(busca.toLowerCase()) || [item.centavos, item.inteira ?? item.centavos].some(valor => dinheiro(valor).formatado.startsWith('R$ ' + busca)));
    const daPessoa = responsavelId === mae.id;
    const soma = (itens: { centavos: number }[]) => itens.reduce((total, item) => total + item.centavos, 0);
    const pix = this.pix ?? [], partes = daPessoa ? this.partes : [];
    const pixVisivel = pix.filter(mostra), partesVisiveis = partes.filter(mostra);
    const conhecido = partes.length > 0 || !this.semLeitura;
    const pixEOutros = this.pix && { mes: '2026-12', mesExibicao: 'dezembro', total: dinheiro(soma(pix)), totalVisivel: dinheiro(soma(pixVisivel)),
      quantidadeTotal: pix.length, quantidadeVisivel: pixVisivel.length, lancamentos: pixVisivel.map(item => ({ id: item.id, descricao: item.descricao, data: '20/12/2026', dia: '2026-12-20',
        tipo: 'Compra do mês', valor: dinheiro(item.centavos), manual: true, versaoTipo: 1, selecao: { versao: 1, centavos: item.centavos, ehCompra: true }, responsavel: 'Mãe', divisao: null, atribuicao: { responsavelId: mae.id, versao: 1 } })) };
    const outrosCartoes = daPessoa ? { mesExibicao: 'janeiro', total: conhecido ? dinheiro(soma(partes)) : null, totalVisivel: dinheiro(soma(partesVisiveis)),
      totalComPix: conhecido || pix.length ? dinheiro(soma(partes) + soma(pix)) : null, totalVisivelComPix: dinheiro(soma(partesVisiveis) + soma(pixVisivel)),
      quantidadeTotal: partes.length, quantidadeVisivel: partesVisiveis.length,
      lancamentos: partesVisiveis.map(({ id, descricao, dia, centavos, inteira, cartao, responsavel = 'Você e Mãe', tipo = 'Compra do mês' }) => ({ id, descricao, dia, cartao, responsavel, tipo,
        data: dia ? dia.split('-').reverse().join('/') : 'Data da compra não informada', valor: dinheiro(centavos), valorDaCompra: inteira ? dinheiro(inteira) : null })),
      partes: [{ tipo: 'compras', quantidade: partesVisiveis.length, totalVisivel: dinheiro(soma(partesVisiveis)), lancamentoIds: partesVisiveis.map(({ id }) => id) }] } : null;
    const comCartoes = !busca && origem !== 'pix-e-outros' && categoria === 'todos' && !this.semTotalDaMae;
    const doCartao = this.semTotalDaMae ? 0 : daPessoa ? 1 : 14;
    const revisao = { ...base.revisao, quantidadeTotal: doCartao + pix.length + partes.length,
      quantidadeVisivel: (comCartoes ? doCartao : 0) + pixVisivel.length + partesVisiveis.length, subtotalVisivel: comCartoes ? base.revisao.subtotalVisivel : dinheiro(0) };
    const resumoPessoal = base.resumoPessoal && { ...base.resumoPessoal, total: this.semTotalDaMae ? null : dinheiro(5000 + soma(partes) + soma(pix)) };
    return { ...base, resumoPessoal, abas: [voce, mae], pixEOutros, outrosCartoes, revisao, ...(!comCartoes && { cartoes: [], bancos: [] }),
      ...(this.semTotalDaMae && { situacao: 'indisponivel', total: null, cartoes: [], bancos: [] }) };
  }

  async instalar(page: Page, responsavel = mae.id) {
    await instalarPadrao(page, '/configuracoes');
    await page.route('**/api/faturas/aberta*', route => {
      const consulta = new URL(route.request().url()).searchParams;
      return route.fulfill({ json: this.ler(consulta.get('responsavelId'), consulta.get('busca') ?? '', consulta.get('origem') ?? 'tudo', consulta.get('categoria') ?? 'todos') });
    });
    await page.goto(responsavel ? '/?responsavel=' + responsavel : '/');
  }
}

const coluna = (page: Page) => page.getByRole('region', { name: 'Gastos de Mãe' }).locator('.gasto').nth(2);
const ver = (page: Page) => page.getByRole('button', { name: 'Ver os lançamentos de Outros cartões e Pix' });
const grupo = (page: Page) => page.locator('.grupo-pix');
const bloco = (page: Page, nome: string) => grupo(page).locator('.cartao-bloco').filter({ has: page.getByRole('button', { name: nome, exact: true }) });
const linha = (page: Page, nome: string) => grupo(page).locator('.lanc').filter({ hasText: nome });
const semRolagemLateral = async (page: Page) =>
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`1, 4, 5 e 11 em ${largura} px, a coluna soma os dois, e Ver abre o grupo com um bloco para cada mês`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    servidor.partes = [farmacia, padaria, mercado, { ...mercado, id: 'loja', descricao: 'Loja Azul', centavos: 0, inteira: undefined, tipo: '10 parcelas · 10 estornos' }];
    await servidor.instalar(page);
    await expect(coluna(page)).toHaveText(/^Outros cartões e Pix\s*Ver\s*R\$ 208,55$/);
    await ver(page).click();
    await expect(grupo(page)).toBeFocused();
    await expect(grupo(page).locator('.banco-topo')).toContainText('Somado ao total da aba');
    await expect(grupo(page).locator('.banco-topo')).toContainText('R$ 208,55');
    await expect(bloco(page, 'Em outros cartões').locator('.cartao-topo')).toHaveText(/Em outros cartões\s*Fatura de janeiro\s*R\$ 158,55/);
    await expect(bloco(page, 'Pix e outros').locator('.cartao-topo')).toHaveText(/Pix e outros\s*Gastos de dezembro\s*R\$ 50,00/);

    await expect(linha(page, 'Mercado do Bairro').locator('.lancamento-info')).toHaveText(['Compra de R$ 120,00', 'Nubank · Final 5530']);
    await expect(linha(page, 'Mercado do Bairro').locator('.lancamento-info strong')).toHaveCSS('font-weight', '600');
    await expect(linha(page, 'Mercado do Bairro').locator('.lanc-valor')).toHaveText('R$ 60,00');
    await expect(linha(page, 'Mercado do Bairro').locator('.data')).toContainText('12');
    await expect(linha(page, 'Mercado do Bairro').locator('.lanc-campos')).toContainText(/Compra do mês\s*Lucas e Mãe/);
    await expect(linha(page, 'Mercado do Bairro').locator('.nome-curto')).toBeVisible({ visible: largura < 700 });
    const [nome, lista] = await Promise.all([linha(page, 'Mercado do Bairro').locator('.lancamento-nome').boundingBox(), linha(page, 'Mercado do Bairro').boundingBox()]);
    expect(Math.round(nome!.x - lista!.x)).toBe(largura < 700 ? 54 : 82);
    if (largura > 700) expect(Math.abs(lista!.height - 80)).toBeLessThanOrEqual(1);
    await expect(linha(page, 'Padaria').locator('.lancamento-info')).toHaveText(['Nubank · Final 5530']);
    await expect(linha(page, 'Padaria').locator('.lanc-valor')).toHaveText('R$ 48,70');
    const [tipo, responsavel] = await Promise.all(['.etiqueta', '.lanc-resp'].map(parte => linha(page, 'Loja Azul').locator(parte).boundingBox()));
    expect(tipo!.x + tipo!.width).toBeLessThanOrEqual(responsavel!.x);
    await semRolagemLateral(page);
  });

test('1 e 4 sem Pix no mês, a coluna e o bloco de outros cartões continuam', async ({ page }) => {
  const servidor = new Servidor();
  servidor.pix = null;
  await servidor.instalar(page);
  await expect(coluna(page)).toContainText('R$ 109,85');
  await ver(page).click();
  await expect(grupo(page).locator('.cartao-bloco')).toHaveCount(1);
  await expect(grupo(page).getByRole('checkbox')).toHaveCount(0);
});

test('1 sem nada nos dois, a coluna mostra R$ 0,00, sem Ver e sem o grupo', async ({ page }) => {
  const servidor = new Servidor();
  Object.assign(servidor, { partes: [], pix: null });
  await servidor.instalar(page);
  await expect(coluna(page)).toHaveText(/^Outros cartões e Pix\s*R\$ 0,00$/);
  await expect(grupo(page)).toHaveCount(0);
});

test('4 cada bloco abre e fecha sozinho, e só com Pix o outro bloco não aparece', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await ver(page).click();
  await page.getByRole('button', { name: 'Em outros cartões' }).click();
  await expect(linha(page, 'Mercado do Bairro')).toHaveCount(0);
  await expect(linha(page, 'Presente')).toBeVisible();
  servidor.partes = [];
  await page.reload();
  await ver(page).click();
  await expect(grupo(page).locator('.cartao-bloco')).toHaveText([/^Pix e outros/]);
});

test('4 depois de dez linhas, o bloco oferece Mostrar mais', async ({ page }) => {
  const servidor = new Servidor();
  servidor.partes = Array.from({ length: 12 }, (_, posicao) => ({ ...mercado, id: 'compra-' + posicao, descricao: 'Compra ' + posicao }));
  await servidor.instalar(page);
  await ver(page).click();
  const lista = bloco(page, 'Em outros cartões').locator('.lanc');
  await expect(lista).toHaveCount(10);
  await page.getByRole('button', { name: 'Mostrar mais 2' }).click();
  await expect(lista).toHaveCount(12);
});

test('6 sem valor conhecido e com um cartão sem leitura, a coluna mostra Indisponível, e com Pix mostra o que se sabe', async ({ page }) => {
  const servidor = new Servidor();
  Object.assign(servidor, { partes: [], pix: null, semLeitura: true });
  await servidor.instalar(page);
  await expect(coluna(page)).toHaveText(/^Outros cartões e Pix\s*Indisponível$/);
  servidor.pix = [presente];
  await page.reload();
  await expect(coluna(page)).toContainText('R$ 50,00');
});

test('7 e 19 os bancos ficam só com o cartão da Mãe, e o cartão preto soma Outros cartões e Pix', async ({ page }) => {
  await new Servidor().instalar(page);
  await expect(page.locator('.banco:not(.grupo-pix) .banco-nome')).toHaveText(['Santander']);
  await expect(page.getByRole('region', { name: 'Faturas em aberto' }).locator('.valor')).toHaveText('R$ 209,85');
});

test('9 a Geral continua com Pix e outros', async ({ page }) => {
  await new Servidor().instalar(page, '');
  await expect(page.locator('.resumo-pix')).toContainText('1 lançamento de dezembro, à parte da fatura');
  await page.getByRole('button', { name: 'Ver os lançamentos de Pix e outros' }).click();
  await expect(grupo(page).locator('.banco-topo')).toContainText('Gastos de dezembro, à parte da fatura');
  await expect(grupo(page).locator('.cartao-bloco')).toHaveCount(0);
  await expect(page.getByRole('group', { name: 'Origem' }).getByRole('button')).toHaveText(['Tudo', 'Cartões', 'Pix e outros']);
  await expect(page.getByRole('columnheader', { name: 'Pix e outros' })).toBeVisible();
  await expect(page.locator('body')).not.toContainText('Outros cartões e Pix');
});

test('18 sem o total da Mãe e sem Pix de ninguém, a lista, a busca e Ver continuam', async ({ page }) => {
  const servidor = new Servidor();
  Object.assign(servidor, { partes: [mercado], pix: null, semTotalDaMae: true });
  await servidor.instalar(page);
  await expect(coluna(page)).toContainText('R$ 60,00');
  await expect(page.getByRole('searchbox')).toBeVisible();
  await ver(page).click();
  await expect(linha(page, 'Mercado do Bairro')).toBeVisible();
});

test('12 a linha de outro cartão não tem menu, caixa nem botão, e o Pix mantém os dele', async ({ page }) => {
  await new Servidor().instalar(page);
  await ver(page).click();
  await expect(linha(page, 'Mercado do Bairro')).toBeVisible();
  await expect(bloco(page, 'Em outros cartões').locator('.lancs').getByRole('button')).toHaveCount(0);
  await expect(bloco(page, 'Em outros cartões').getByRole('checkbox')).toHaveCount(0);
  await expect(linha(page, 'Presente').getByRole('checkbox', { name: 'Selecionar Presente' })).toBeVisible();
  await expect(linha(page, 'Presente').getByRole('button', { name: 'Responsável por Presente' })).toBeVisible();
  await expect(linha(page, 'Presente').getByRole('button', { name: 'Remover Presente' })).toBeVisible();
});

test('13 Selecionar todos e a caixa do grupo marcam só o que pode ser editado', async ({ page }) => {
  await new Servidor().instalar(page);
  const doGrupo = page.getByRole('checkbox', { name: 'Selecionar Outros cartões e Pix' });
  const barra = page.locator('.barra-lote');
  await doGrupo.check();
  await expect(barra).toContainText('1 selecionado');
  await expect(barra).toContainText('R$ 50,00');
  await doGrupo.uncheck();
  await page.getByRole('checkbox', { name: 'Selecionar todos' }).check();
  await expect(barra).toContainText('1 selecionado');
  await expect(doGrupo).toBeChecked();
});

for (const busca of ['60', '120'])
  test(`14 e 15 buscar ${busca} encontra o Mercado, e a coluna não muda`, async ({ page }) => {
    await new Servidor().instalar(page);
    await page.getByRole('searchbox').fill(busca);
    await expect(grupo(page).locator('.lancamento-nome')).toHaveText(['Mercado do Bairro']);
    await expect(grupo(page).locator('.banco-total')).toHaveText(/R\$ 60,00\s*de R\$ 159,85/);
    await expect(bloco(page, 'Em outros cartões').locator('.cartao-total')).toHaveText(/R\$ 60,00\s*de R\$ 109,85/);
    await expect(page.locator('.situacao-revisao')).toContainText('Mostrando 1 de 4 lançamentos · Outros cartões e Pix R$ 60,00');
    await expect(page.locator('.situacao-revisao')).not.toContainText('subtotal visível na fatura');
    await expect(coluna(page)).toContainText('R$ 159,85');
  });

test('14 a categoria sem linhas esconde o grupo, e Ver limpa o filtro', async ({ page }) => {
  await new Servidor().instalar(page);
  await page.getByRole('button', { name: /^Estornos e encargos/ }).click();
  await expect(grupo(page)).toHaveCount(0);
  await ver(page).click();
  await expect(linha(page, 'Mercado do Bairro')).toBeVisible();
  await expect(page.getByRole('group', { name: 'Categoria' }).getByRole('button', { name: /^Todos/ })).toHaveAttribute('aria-pressed', 'true');
});

test('15 a origem Outros cartões e Pix aparece sem Pix no mês e separa as linhas', async ({ page }) => {
  const servidor = new Servidor();
  servidor.pix = null;
  await servidor.instalar(page);
  const origens = page.getByRole('group', { name: 'Origem' }).getByRole('button');
  await expect(origens).toHaveText(['Tudo', 'Cartões', 'Outros cartões e Pix']);
  await origens.nth(2).click();
  await expect(page.locator('.situacao-revisao')).toContainText('Mostrando 2 de 3 lançamentos · Outros cartões e Pix R$ 109,85');
  await expect(page.locator('.banco:not(.grupo-pix)')).toHaveCount(0);
  await origens.nth(1).click();
  await expect(page.locator('.situacao-revisao')).toContainText('Mostrando 1 de 3 lançamentos · subtotal visível na fatura R$ 50,00');
  await expect(grupo(page)).toHaveCount(0);
});

test('15 a fatura zerada da pessoa continua com o estilo de zerada quando só há compras em outros cartões', async ({ page }) => {
  const servidor = new Servidor();
  servidor.semTotalDaMae = true;
  await servidor.instalar(page);
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: { ...servidor.ler(mae.id), situacao: 'completa', total: dinheiro(0) } }));
  await page.reload();
  await expect(coluna(page)).toContainText('R$ 159,85');
  await expect(page.locator('.fatura-zerada')).toBeVisible();
});
