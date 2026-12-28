import { expect, test, type Page, type Route } from '@playwright/test';
import { faturaDaGabi } from './fatura-da-convidada';
import { catalogo, gabi, voce } from './fatura-do-canvas';
import { abrirBancos, dinheiro } from './grupos';

// Spec 09 · S3. Os casos levam o número do critério no plano. O alcance e o comprovante têm testes próprios no servidor.
const TAMANHOS = [[1280, 900], [375, 812]];
interface Gasto { id: string; descricao: string; responsavelId: string; versao: number }
interface Chamada { rota: string; aba: string | null; corpo: Record<string, unknown> | null }

/** Guarda a compra do cartão e os gastos de Pix como o servidor, e devolve só a aba da Gabi. */
class Servidor {
  gastos: Gasto[] = [{ id: 'pix-feira', descricao: 'Pix da feira', responsavelId: gabi.id, versao: 1 }];
  donoDaFeira = { id: gabi.id, nome: 'Gabi', versao: 0 };
  limites = { parcelados: 20000 as number | null, comprasDoMes: null as number | null, versao: 1 };
  chamadas: Chamada[] = [];
  /** Responde no lugar da próxima gravação. */
  recusar?: (route: Route) => Promise<void>;

  ler(comprovante: string | null = null) {
    const base = faturaDaGabi();
    const daGabi = this.gastos.filter(gasto => gasto.responsavelId === gabi.id);
    const total = dinheiro(5000 * daGabi.length);
    for (const linha of base.cartoes.flatMap(cartao => cartao.lancamentos) as { id: string; responsavel: string; atribuicao: object }[])
      if (linha.id === 'feira') Object.assign(linha, { responsavel: this.donoDaFeira.nome, atribuicao: { responsavelId: this.donoDaFeira.id, versao: this.donoDaFeira.versao } });
    return { ...base, comprovante, pixEOutros: daGabi.length ? { mes: '2026-11', mesExibicao: 'novembro', total, totalVisivel: total,
      quantidadeTotal: daGabi.length, quantidadeVisivel: daGabi.length, lancamentos: daGabi.map(({ id, descricao, versao }) => ({
        id, descricao, data: '20/11/2026', dia: '2026-11-20', tipo: 'Compra do mês', valor: dinheiro(5000), manual: true, versaoTipo: 0,
        responsavel: 'Gabi', atribuicao: { responsavelId: gabi.id, versao }, divisao: null, repeticao: null,
        selecao: { versao, versaoTipo: 0, centavos: 5000, ehCompra: true, ocultaDoTotal: false } })) } : null };
  }

  configuracoes() {
    const coluna = catalogo().responsaveis.find(({ responsavel }) => responsavel.id === gabi.id)!;
    const valor = (centavos: number | null) => centavos === null ? null : dinheiro(centavos);
    return { semResponsavel: [], pessoas: faturaDaGabi().responsaveis, responsaveis: [{ ...coluna, limites: { parcelados: valor(this.limites.parcelados), comprasDoMes: valor(this.limites.comprasDoMes), versao: this.limites.versao } }] };
  }

  async instalar(page: Page, endereco = '/') {
    await page.clock.setFixedTime(new Date('2026-11-20T15:00:00Z'));
    await page.route(url => url.pathname.startsWith('/api/'), async route => {
      const pedido = route.request(), { pathname, searchParams } = new URL(pedido.url());
      if (pathname === '/api/auth/sessao') return route.fulfill({ json: { estado: 'autenticada', papel: 'convidada', nome: 'Gabi', email: 'gabi@exemplo.com',
        expiraEm: '2026-11-20T23:00:00Z', antifalsificacao: 'token' } });
      if (pedido.method() === 'GET') return route.fulfill(pathname === '/api/faturas/aberta' ? { json: this.ler() }
        : pathname === '/api/configuracoes/cartoes' ? { json: this.configuracoes() } : { status: 403 });
      const corpo = pedido.postData() ? pedido.postDataJSON() : null;
      this.chamadas.push({ rota: pathname, aba: searchParams.get('responsavelId'), corpo });
      const recusar = this.recusar;
      this.recusar = undefined;
      return recusar ? recusar(route) : this.gravar(route, pathname, corpo);
    });
    await page.goto(endereco);
  }

  private gravar(route: Route, rota: string, corpo: Record<string, unknown> | null) {
    const [, id, acao] = /lancamentos\/([^/]+)\/(\w+)$/.exec(rota) ?? /pix-e-outros\/([^/]+)\/(\w+)$/.exec(rota) ?? [];
    if (rota.endsWith('/limites')) {
      this.limites = { parcelados: corpo!.parceladosCentavos as number | null, comprasDoMes: corpo!.comprasDoMesCentavos as number | null, versao: this.limites.versao + 1 };
      return route.fulfill({ json: this.configuracoes().responsaveis[0].limites });
    }
    if (rota.endsWith('/lote/previa')) return route.fulfill({ json: { nesteMes: { referencia: 'previa', alvos: [], recorrencias: 0 }, completa: null, exigeConfirmacao: false, motivoDoAlcance: null } });
    if (rota.endsWith('/lote')) {
      this.gastos.forEach(gasto => { gasto.responsavelId = voce.id; });
      return route.fulfill({ json: { operacaoId: 'operacao', estado: 'aplicada', quantidadeAlterada: 1, fatura: this.ler('do-lote') } });
    }
    if (rota.endsWith('/lote/operacao/desfazer')) {
      expect(corpo).toEqual({ comprovante: 'do-lote' });
      this.gastos.forEach(gasto => { gasto.responsavelId = gabi.id; });
      return route.fulfill({ json: { operacaoId: 'operacao', estado: 'desfeita', quantidadeAlterada: 1, fatura: this.ler() } });
    }
    if (rota === '/api/pix-e-outros') this.gastos.push({ id: corpo!.id as string, descricao: corpo!.descricao as string, responsavelId: corpo!.responsavelId as string, versao: 1 });
    if (acao === 'remover') this.gastos = this.gastos.filter(gasto => gasto.id !== id);
    if (acao === 'atribuicao' && id === 'feira')
      this.donoDaFeira = { id: corpo!.responsavelId as string, nome: corpo!.responsavelId === gabi.id ? 'Gabi' : 'Lucas', versao: this.donoDaFeira.versao + 1 };
    else if (acao === 'atribuicao') this.gastos = this.gastos.map(gasto => gasto.id === id ? { ...gasto, responsavelId: corpo!.responsavelId as string, versao: gasto.versao + 1 } : gasto);
    return route.fulfill({ json: this.ler('comprovante') });
  }
}

const abrir = async (page: Page, [largura, altura] = TAMANHOS[0]) => {
  const servidor = new Servidor();
  await page.setViewportSize({ width: largura, height: altura });
  await servidor.instalar(page);
  await abrirBancos(page);
  // Pix e outros também começa fechado.
  const grupo = page.getByRole('button', { name: /^Outros cartões e Pix/ });
  if (await grupo.getAttribute('aria-expanded') === 'false') await grupo.click();
  return servidor;
};
const linhaDe = (page: Page, descricao: string) => page.locator('.lanc').filter({ hasText: descricao });
const passarPara = async (page: Page, descricao: string, nome: string) => {
  await linhaDe(page, descricao).getByRole('button', { name: /^Responsável por/ }).click();
  await page.getByRole('menuitemradio', { name: nome, exact: true }).click();
};
const semRolagemLateral = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);

for (const tamanho of TAMANHOS)
  test(`18 21 em ${tamanho[0]} px, o menu mostra só nomes, e a compra que passa para Lucas continua na aba com Desfazer`, async ({ page }) => {
    const servidor = await abrir(page, tamanho);
    await linhaDe(page, 'Feira de sábado').getByRole('button', { name: /^Responsável por/ }).click();
    const menu = page.getByRole('menu');
    await expect(menu.getByRole('menuitemradio', { name: 'Lucas', exact: true })).toBeVisible();
    await expect(menu.getByText(/R\$|Final|Você/)).toHaveCount(0);
    expect(await semRolagemLateral(page)).toBe(0);
    await menu.getByRole('menuitemradio', { name: 'Lucas', exact: true }).click();
    await expect(page.getByText('Feira de sábado agora é de Lucas')).toBeVisible();
    await expect(linhaDe(page, 'Feira de sábado')).toContainText('Lucas');
    await page.getByRole('button', { name: 'Desfazer', exact: true }).click();
    await expect(page.getByText('Feira de sábado agora é de Gabi')).toBeVisible();
    expect(servidor.chamadas.map(({ aba }) => aba)).toEqual([gabi.id, gabi.id]);
  });

for (const tamanho of TAMANHOS)
  test(`21 em ${tamanho[0]} px, o Pix que passa para Lucas sai da aba, e Desfazer leva o comprovante`, async ({ page }) => {
    const servidor = await abrir(page, tamanho);
    await passarPara(page, 'Pix da feira', 'Lucas');
    await expect(page.getByText('Pix da feira agora é de Lucas')).toBeVisible();
    await expect(linhaDe(page, 'Pix da feira')).toHaveCount(0);
    expect(await semRolagemLateral(page)).toBe(0);
    await page.getByRole('button', { name: 'Desfazer', exact: true }).click();
    await expect(linhaDe(page, 'Pix da feira')).toHaveCount(1);
    expect(servidor.chamadas[1].corpo).toMatchObject({ versao: 2, responsavelId: gabi.id, comprovante: 'comprovante' });
  });

for (const [status, motivo] of [[409, 'Pix da feira mudou depois da sua edição.'], [404, 'O prazo para desfazer a edição de Pix da feira terminou.']] as const)
  test(`21 quando o servidor responde ${status} ao Desfazer, a tela diz por que o gasto não voltou`, async ({ page }) => {
    const servidor = await abrir(page);
    await passarPara(page, 'Pix da feira', 'Lucas');
    await expect(page.getByText('Pix da feira agora é de Lucas')).toBeVisible();
    servidor.recusar = route => route.fulfill({ status, json: {} });
    await page.getByRole('button', { name: 'Desfazer', exact: true }).click();
    await expect(page.getByRole('alert')).toHaveText(`Não deu para desfazer. ${motivo}`);
    await expect(page.getByRole('button', { name: 'Desfazer', exact: true })).toHaveCount(0);
  });

test('21 o gasto novo começa com ela, e o de Lucas avisa e pode ser desfeito sem oferecer a volta', async ({ page }) => {
  const servidor = await abrir(page);
  await page.getByRole('button', { name: 'Novo', exact: true }).click();
  await page.getByRole('menuitem', { name: 'Adicionar lançamento' }).click();
  const janela = page.getByRole('dialog');
  await expect(janela.getByLabel('Responsável')).toHaveValue(gabi.id);
  await janela.getByLabel('Responsável').selectOption({ label: 'Lucas' });
  await janela.getByLabel('Descrição').fill('Presente');
  await janela.getByLabel('Valor').fill('50,00');
  await janela.getByRole('button', { name: /^Adicionar/ }).click();
  await expect(page.getByText('Presente adicionado para Lucas')).toBeVisible();
  await expect(linhaDe(page, 'Presente')).toHaveCount(0);
  await page.getByRole('button', { name: 'Desfazer', exact: true }).click();
  await expect(page.getByText('Presente removido de Pix e outros')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Desfazer', exact: true })).toHaveCount(0);
  expect(servidor.chamadas.at(-1)).toMatchObject({ aba: gabi.id, corpo: { comprovante: 'comprovante' } });
});

test('18 21 o lote de Pix para Lucas sai da aba e volta com o comprovante', async ({ page }) => {
  const servidor = await abrir(page);
  await page.getByRole('checkbox', { name: 'Selecionar Pix da feira' }).check();
  await page.getByRole('region', { name: 'Ações da seleção' }).getByRole('button', { name: 'Atribuir a' }).click();
  await page.getByRole('menuitemradio', { name: 'Lucas', exact: true }).click();
  await expect(page.getByText('Atribuição em lote salva')).toBeVisible();
  await expect(linhaDe(page, 'Pix da feira')).toHaveCount(0);
  await page.getByRole('button', { name: 'Desfazer', exact: true }).click();
  await expect(linhaDe(page, 'Pix da feira')).toHaveCount(1);
  expect(servidor.chamadas[0].corpo).toMatchObject({ filtros: { responsavelId: gabi.id } });
});

test('24 a recusa dos próximos meses aparece com o motivo do servidor na atribuição, no tipo e na remoção', async ({ page }) => {
  const servidor = await abrir(page);
  const recusa = (route: Route) => route.fulfill({ status: 409, json: { detail: 'Os próximos meses são de outra pessoa.' } });
  servidor.recusar = recusa;
  await passarPara(page, 'Pix da feira', 'Lucas');
  await expect(linhaDe(page, 'Pix da feira').getByRole('alert')).toHaveText('Os próximos meses são de outra pessoa.');
  servidor.recusar = recusa;
  await linhaDe(page, 'Pix da feira').getByRole('button', { name: /^Tipo d/ }).click();
  await page.getByRole('menuitemradio', { name: 'Recorrente' }).click();
  await expect(page.getByRole('alert')).toHaveText('O tipo de Pix da feira não foi trocado. Os próximos meses são de outra pessoa.');
  servidor.recusar = recusa;
  await page.getByRole('button', { name: 'Remover Pix da feira' }).click();
  await expect(page.getByRole('alert')).toHaveText('Pix da feira não foi removido. Os próximos meses são de outra pessoa.');
  await expect(page.getByRole('button', { name: 'Tentar de novo' })).toHaveCount(0);
});

test('20 atualizar pelo banco pede e mostra só a aba dela', async ({ page }) => {
  const servidor = await abrir(page);
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect.poll(() => servidor.chamadas).toEqual([{ rota: '/api/pluggy/atualizacoes', aba: gabi.id, corpo: null }]);
  await expect(page.getByRole('region', { name: 'Gastos de Gabi' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Geral', exact: true })).toHaveCount(0);
});

for (const [largura, altura] of TAMANHOS)
  test(`22 23 em ${largura} px, Configurações mostra só os cartões dela e salva os limites`, async ({ page }) => {
    const servidor = new Servidor();
    await page.setViewportSize({ width: largura, height: altura });
    await servidor.instalar(page);
    await abrirBancos(page);
    const cor = (await page.locator('.bolinha[data-inicial="G"]').first().getAttribute('class'))!;
    await page.getByRole('link', { name: 'Configurações' }).click();
    await expect(page.getByText('Seus cartões e seus limites do mês.')).toBeVisible();
    await expect(page.locator('.dono')).toHaveCount(1);
    await expect(page.locator('.dono .bolinha')).toHaveClass(cor);
    await expect(page.locator('.faixa')).toHaveCount(2);
    await expect(page.locator('.pega')).toHaveCount(0);
    for (const texto of ['Quem acessa', 'Sem responsável', 'Mover cartão', 'Arraste']) await expect(page.getByText(texto)).toHaveCount(0);
    expect(await semRolagemLateral(page)).toBe(0);
    await page.getByRole('button', { name: 'Configurar Gabi' }).click();
    await page.getByLabel('Compras do mês').fill('300,00');
    await page.getByRole('button', { name: 'Salvar' }).click();
    await expect(page.getByText('Gabi atualizado')).toBeVisible();
    await expect(page.locator('.dono-limites')).toContainText('R$ 300,00');
    expect(servidor.chamadas).toEqual([{ rota: `/api/configuracoes/responsaveis/${gabi.id}/limites`, aba: null,
      corpo: { parceladosCentavos: 20000, comprasDoMesCentavos: 30000, versaoEsperada: 1 } }]);
  });
