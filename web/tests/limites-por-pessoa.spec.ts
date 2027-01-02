import { expect, test, type Page, type Route } from '@playwright/test';
import { abrirPrimeiroBanco, agrupar, emBancos, novembro } from './grupos';

test.beforeEach(({ page }) => abrirPrimeiroBanco(page));

// Os casos levam o número do critério no plano da Spec 08. Os valores são os dos quadros do canvas.
const dinheiro = (centavos: number) => ({ decimal: (centavos / 100).toFixed(2),
  formatado: (centavos / 100).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' }).replace(/\u00a0/g, ' ') });
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Gabi' };
const mae = { id: 'b0000000-0000-0000-0000-000000000002', nome: 'Mãe' };
const pessoas = [voce, gabi, mae];

interface Limites { parcelados: number | null; comprasDoMes: number | null; versao: number }
const uso = (situacao: string, porcentagem: number, diferenca: number, valor: number, outros = 0, estornos = 0) =>
  {
  const gasto = situacao === 'estourou' ? valor + diferenca : valor - diferenca;
  return { situacao, porcentagem, diferenca: dinheiro(diferenca), valor: dinheiro(valor), gasto: dinheiro(gasto),
    compras: dinheiro(gasto - outros - estornos), estornos: estornos ? dinheiro(estornos) : null, outrosCartoes: outros ? dinheiro(outros) : null };
};

/** Guarda os limites como o servidor. Você e Gabi têm um cartão cada, e a Mãe não tem nenhum. */
class Servidor {
  limites: Record<string, Limites> = {
    [voce.id]: { parcelados: 160000, comprasDoMes: 160000, versao: 1 }, [gabi.id]: { parcelados: 20000, comprasDoMes: null, versao: 3 } };
  donos: Record<string, string> = { itau: voce.id, inter: gabi.id };
  pedidos: Record<string, unknown>[] = [];
  /** Assume a resposta da próxima gravação. */
  intervir?: (route: Route, gravar: () => void) => Promise<void>;
  usos: (ReturnType<typeof uso> | null)[] = [uso('dentro', 39, 98020, 160000), uso('dentro', 44, 90310, 160000, 6000)];

  exibir(id: string) {
    const { parcelados, comprasDoMes, versao } = this.limites[id];
    const valor = (centavos: number | null) => centavos === null ? null : dinheiro(centavos);
    return { parcelados: valor(parcelados), comprasDoMes: valor(comprasDoMes), versao };
  }

  catalogo() {
    return { semResponsavel: [], responsaveis: pessoas.map(responsavel => {
      const cartoes = Object.keys(this.donos).filter(id => this.donos[id] === responsavel.id).map(id => ({
        id, nome: `${id === 'itau' ? 'Itaú' : 'Inter'} · Final 1234`, instituicao: id === 'itau' ? 'Itaú' : 'Inter', final: '1234', bandeira: 'Mastercard',
        quantidade: 1, subtotal: dinheiro(5000), responsavelId: responsavel.id, versao: 1 }));
      return { responsavel, total: dinheiro(5000 * cartoes.length), totalParcial: false, cartoesNaFatura: cartoes.length, cartoes,
        limites: cartoes.length ? this.exibir(responsavel.id) : null };
    }) };
  }

  fatura(aba: string | null) {
    return {
      situacao: 'completa', vencimento: '2026-12', mes: novembro, total: dinheiro(125670), cobertura: [], coberturaExibicao: '1 lançamento em 1 de 1 cartão',
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02', abas: [voce, gabi], abaAtiva: aba, responsaveis: pessoas,
      cartoesDaVisao: [{ id: 'itau', nome: 'Itaú · Final 1234', selecionado: true }], totalDaVisao: dinheiro(125670), situacaoDaVisao: 'completa',
      categorias: [{ nome: 'Compras do mês', valor: dinheiro(125670) }],
      totaisPorResponsavel: [{ responsavel: voce, categorias: [{ nome: 'Compras do mês', valor: dinheiro(125670) }], valor: dinheiro(125670) }],
      resumoPessoal: aba && { distribuicao: [], restante: null, gastos: [
        { nome: 'Parcelados e recorrentes', valor: dinheiro(61980), limite: this.usos[0] }, { nome: 'Compras do mês', valor: dinheiro(63690), limite: this.usos[1] }] },
      outrosCartoes: aba && { mesExibicao: 'Novembro', total: dinheiro(12700), totalVisivel: dinheiro(0), totalComPix: dinheiro(12700),
        totalVisivelComPix: dinheiro(0), quantidadeTotal: 0, quantidadeVisivel: 0, lancamentos: [], partes: [] },
      revisao: { quantidadeTotal: 1, quantidadeVisivel: 1, subtotalVisivel: dinheiro(125670), categorias: [] },
      ...emBancos([{ id: 'itau', nome: 'Itaú · Final 1234', bandeira: 'Mastercard', subtotal: dinheiro(125670), subtotalVisivel: dinheiro(125670),
        quantidadeTotal: 1, quantidadeVisivel: 1, situacao: 'completa', vencimentoExibicao: null, semResponsavel: false,
        ...agrupar([{ id: 'mercado', descricao: 'Mercado', data: '18/12/2026', tipo: 'Compra do mês', valor: dinheiro(125670),
          responsavel: 'Você', atribuicao: { responsavelId: voce.id, versao: 0 }, divisao: null }]) }]),
    };
  }

  async instalar(page: Page, endereco = '/configuracoes') {
    await page.route('**/api/auth/sessao', route => route.fulfill({ json: { estado: 'autenticada', papel: 'adm',
      expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
    await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: this.fatura(new URL(route.request().url()).searchParams.get('responsavelId')) }));
    await page.route('**/api/acessos', route => route.fulfill({ json: { liberados: [], entraram: [] } }));
    await page.route('**/api/configuracoes/cartoes', route => route.fulfill({ json: this.catalogo() }));
    await page.route('**/api/configuracoes/responsaveis/*/limites', route => {
      const id = route.request().url().split('/responsaveis/')[1].split('/')[0];
      const pedido = route.request().postDataJSON();
      this.pedidos.push(pedido);
      const gravar = () => { this.limites[id] = { parcelados: pedido.parceladosCentavos, comprasDoMes: pedido.comprasDoMesCentavos, versao: this.limites[id].versao + 1 }; };
      const intervir = this.intervir;
      this.intervir = undefined;
      if (intervir) return intervir(route, gravar);
      const atual = this.limites[id];
      if (atual.parcelados !== pedido.parceladosCentavos || atual.comprasDoMes !== pedido.comprasDoMesCentavos) {
        if (pedido.versaoEsperada !== atual.versao || !Object.values(this.donos).includes(id)) return route.fulfill({ status: 409 });
        gravar();
      }
      return route.fulfill({ json: this.exibir(id) });
    });
    await page.goto(endereco);
  }
}

const gastos = (page: Page) => page.getByRole('region', { name: 'Gastos de Você' });
const coluna = (page: Page, nome: string) => page.getByRole('region', { name: `Cartões de ${nome}` });
const gaveta = (page: Page) => page.getByRole('dialog', { name: 'Editar responsável' });
const parcelados = (page: Page) => gaveta(page).getByLabel('Parcelados e recorrentes');
const compras = (page: Page) => gaveta(page).getByLabel('Compras do mês');
const salvar = (page: Page) => gaveta(page).getByRole('button', { name: 'Salvar' });
const engrenagem = (page: Page, nome: string) => page.getByRole('button', { name: `Configurar ${nome}` });
const semRolagemLateral = (page: Page) =>
  expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`28 29 37 em ${largura} px, a faixa mostra a barra, e quanto resta`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    await servidor.instalar(page, '/?responsavel=' + voce.id);
    await expect(gastos(page).locator('.gasto')).toHaveText([
      /^Parcelados e recorrentes\s*R\$ 619,80\s*R\$ 980,20 disponível\s*de R\$ 1\.600,00$/,
      /^Compras do mês\s*R\$ 696,90\s*R\$ 903,10 disponível\s*de R\$ 1\.600,00$/,
      /^Outros cartões e Pix\s*R\$ 127,00$/]);
    await expect(page.getByRole('meter', { name: 'Parcelados e recorrentes: 39% do limite' })).toHaveAttribute('aria-valuenow', '39');
    servidor.usos = [uso('estourou', 124, 11980, 50000), uso('quase', 94, 4310, 68000)];
    await page.reload();
    await expect(gastos(page).locator('.gasto').nth(0)).toHaveText(/recorrentes\s*Estourou\s*R\$ 619,80\s*R\$ 119,80 acima\s*de R\$ 500,00$/);
    await expect(gastos(page).locator('.gasto').nth(1)).toHaveText(/mês\s*Quase no limite\s*R\$ 636,90\s*R\$ 43,10 disponível\s*de R\$ 680,00$/);
    await expect(page.getByRole('meter', { name: 'Parcelados e recorrentes: 124% do limite' })).toHaveAttribute('aria-valuenow', '100');
    await semRolagemLateral(page);
  });

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`28 em ${largura} px, a conta do limite abre em um balão, sem mudar a altura da coluna nem criar rolagem`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    // 709,00 de compras e 89,20 de estornos dão 619,80 nos cartões da pessoa. Com 60,00 em outros cartões, a coluna mostra 679,80.
    servidor.usos = [uso('quase', 97, 2020, 70000, 6000, -8920), uso('dentro', 40, 96310, 160000)];
    await servidor.instalar(page, '/?responsavel=' + voce.id);
    const [parcelados, compras] = [gastos(page).locator('.gasto').nth(0), gastos(page).locator('.gasto').nth(1)];
    const abrir = parcelados.getByRole('button', { name: 'R$ 20,20 disponível em Parcelados e recorrentes. Ver a conta' });
    const balao = parcelados.locator('.balao');
    await expect(compras.getByRole('button')).toHaveCount(0);
    await expect(balao).toHaveCount(0);
    await expect(parcelados.locator('.gasto-valor')).toHaveText('R$ 679,80');
    const antes = (await parcelados.boundingBox())!;
    await abrir.click();
    await page.mouse.move(0, 0);
    await expect(balao.locator('dl > div')).toHaveText([/^Compras\s*R\$ 709,00$/, /^Estornos\s*-R\$ 89,20$/, /^Em outros cartões\s*R\$ 60,00$/, /^Conta no limite\s*R\$ 679,80$/]);
    expect((await parcelados.boundingBox())!.height).toBe(antes.height);
    const caixa = (await balao.locator('dl').boundingBox())!;
    expect(caixa.x >= antes.x && caixa.x + caixa.width <= antes.x + antes.width).toBe(true);
    // O balão fica por cima do que vem depois.
    expect(await balao.locator('dl > div').last().evaluate(linha => {
      linha.scrollIntoView({ block: 'center' });
      const { x, y, width, height } = linha.getBoundingClientRect();
      return linha.contains(document.elementFromPoint(x + width / 2, y + height / 2));
    })).toBe(true);
    await semRolagemLateral(page);
    if (process.env.FOTOS) await page.screenshot({ path: `${process.env.FOTOS}/conta-${largura}.png` });
    await page.keyboard.press('Escape');
    await expect(balao).toHaveCount(0);
    await abrir.press('Enter');
    await expect(balao).toBeVisible();
    await page.getByRole('heading', { name: 'Parcelados e recorrentes' }).click();
    await expect(balao).toHaveCount(0);
  });

test('28 com o mouse por cima o balão abre, e sem estorno a linha dele não aparece', async ({ page }) => {
  await new Servidor().instalar(page, '/?responsavel=' + voce.id);
  const compras = gastos(page).locator('.gasto').nth(1);
  await compras.getByRole('button').hover();
  await expect(compras.locator('.balao dt')).toHaveText(['Compras', 'Em outros cartões', 'Conta no limite']);
  await page.mouse.move(0, 0);
  await expect(compras.locator('.balao')).toHaveCount(0);
});

test('30 36 sem limite a coluna fica como antes, e a Geral não mostra limites', async ({ page }) => {
  const servidor = new Servidor();
  servidor.usos = [uso('dentro', 39, 98020, 160000), null];
  await servidor.instalar(page, '/?responsavel=' + voce.id);
  await expect(gastos(page).getByRole('meter')).toHaveCount(1);
  await expect(gastos(page).locator('.gasto').nth(1)).toHaveText(/^Compras do mês\s*R\$ 636,90$/);
  await page.getByRole('button', { name: 'Geral', exact: true }).click();
  await expect(page.getByRole('region', { name: 'Totais' })).toBeVisible();
  await expect(page.getByRole('meter')).toHaveCount(0);
});

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`33 34 37 em ${largura} px, a gaveta grava os dois limites e a coluna mostra os valores`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    await servidor.instalar(page);
    await expect(coluna(page, 'Gabi').locator('dl')).toHaveText(/Parcelados e recorrentes\s*R\$ 200,00\s*Compras do mês\s*Sem limite/);
    await expect(coluna(page, 'Mãe').locator('dl')).toHaveCount(0);
    await expect(engrenagem(page, 'Mãe')).toHaveCount(0);
    await engrenagem(page, 'Gabi').click();
    await expect(gaveta(page).getByLabel('Nome')).toHaveValue('Gabi');
    await expect(gaveta(page).getByLabel('Nome')).not.toBeEditable();
    await expect(parcelados(page)).toBeFocused();
    await expect(parcelados(page)).toHaveValue('200,00');
    await expect(compras(page)).toHaveValue('');
    await semRolagemLateral(page);
    expect(await gaveta(page).evaluate(janela => [...janela.querySelectorAll('*')].every(item => item.getBoundingClientRect().right <= innerWidth))).toBe(true);
    await parcelados(page).fill('');
    await compras(page).fill('1.600,00');
    await salvar(page).click();
    await expect(page.locator('.aviso-gravacao')).toContainText('Gabi atualizado');
    await expect(gaveta(page)).toHaveCount(0);
    await expect(engrenagem(page, 'Gabi')).toBeFocused();
    await expect(coluna(page, 'Gabi').locator('dl')).toHaveText(/recorrentes\s*Sem limite\s*Compras do mês\s*R\$ 1\.600,00/);
    expect(servidor.pedidos).toEqual([{ parceladosCentavos: null, comprasDoMesCentavos: 160000, versaoEsperada: 3 }]);
  });

test('34 o valor inválido explica o formato e trava Salvar, e sair não grava', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await engrenagem(page, 'Você').click();
  for (const [texto, motivo] of [['2,0,0', 'Use o formato 1.600,00.'], ['0', 'Use o formato 1.600,00.'], ['-10', 'Use o formato 1.600,00.'],
    ['1.000.000,00', 'Informe um valor de até R$ 999.999,99.']]) {
    await compras(page).fill(texto);
    await expect(gaveta(page).getByRole('alert')).toHaveText(motivo);
    await expect(salvar(page)).toBeDisabled();
  }
  // A mensagem de um campo não empurra o campo do lado.
  expect((await parcelados(page).boundingBox())!.y).toBe((await compras(page).boundingBox())!.y);
  for (const texto of ['1.600,00', '1600', '999.999,99', '']) {
    await compras(page).fill(texto);
    await expect(gaveta(page).getByRole('alert')).toHaveCount(0);
    await expect(salvar(page)).toBeEnabled();
  }
  await page.keyboard.press('Escape');
  await expect(gaveta(page)).toHaveCount(0);
  for (const saida of ['Cancelar', 'Fechar']) {
    await engrenagem(page, 'Você').click();
    await expect(compras(page)).toHaveValue('1.600,00');
    await compras(page).fill('1');
    await gaveta(page).getByRole('button', { name: saida }).click();
    await expect(gaveta(page)).toHaveCount(0);
  }
  expect(servidor.pedidos).toHaveLength(0);
});

test('35 a resposta perdida mantém o que foi digitado, e tentar de novo recupera o que foi gravado', async ({ page }) => {
  const servidor = new Servidor();
  servidor.intervir = async (route, gravar) => { gravar(); await route.abort(); };
  await servidor.instalar(page);
  await engrenagem(page, 'Gabi').click();
  await compras(page).fill('300');
  await salvar(page).click();
  await expect(gaveta(page).getByRole('alert')).toContainText('Não deu para confirmar se foi salvo.');
  await expect(compras(page)).toHaveValue('300');
  await gaveta(page).getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(page.locator('.aviso-gravacao')).toContainText('Gabi atualizado');
  expect(servidor.pedidos[1]).toEqual(servidor.pedidos[0]);
  expect(servidor.limites[gabi.id].versao).toBe(4);
});

test('35 limites mudados em outra janela não são apagados, e a gaveta mostra os atuais', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await engrenagem(page, 'Gabi').click();
  servidor.limites[gabi.id] = { parcelados: 70000, comprasDoMes: 80000, versao: 4 };
  await parcelados(page).fill('100');
  await salvar(page).click();
  await expect(gaveta(page).getByRole('alert')).toContainText('Os limites mudaram em outra janela.');
  await expect(parcelados(page)).toHaveValue('700,00');
  await expect(compras(page)).toHaveValue('800,00');
  await parcelados(page).fill('100');
  await salvar(page).click();
  await expect(coluna(page, 'Gabi').locator('dl')).toHaveText(/R\$ 100,00.*R\$ 800,00/s);
});

test('33 35 quem ficou sem cartão em outra janela não recebe limite', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await engrenagem(page, 'Gabi').click();
  servidor.donos.inter = voce.id;
  await parcelados(page).fill('100');
  await salvar(page).click();
  await expect(gaveta(page)).toHaveCount(0);
  await expect(page.getByRole('alert')).toContainText('Só quem tem cartão vinculado tem limite.');
  await expect(engrenagem(page, 'Gabi')).toHaveCount(0);
  expect(servidor.limites[gabi.id].parcelados).toBe(20000);
});
