import { expect, test, type Page, type Route } from '@playwright/test';
import { fatura, gabi, pessoas, voce } from './fatura-do-canvas';
import { dinheiro } from './grupos';

// Os casos levam o número do critério no plano da Spec 07.2. As regras do cadastro e do mês têm testes próprios no servidor.
interface Pedido { id: string; tipo: string; descricao: string; valorCentavos: number; data: string; responsavelId: string; frequencia?: string }
interface Partes { primeiroResponsavelId: string; segundoResponsavelId: string; primeiraParteCentavos: number }
/** `antes` guarda o estado anterior de uma edição de **Este e os próximos**. */
type Gravado = Pedido & { removido?: boolean; versao?: number; versaoTipo?: number; partes?: Partes; antes?: string };

const nomeDe = (responsavelId: string) => pessoas.find(({ id }) => id === responsavelId)!.nome;
/** Quanto do gasto cabe à pessoa. Sem pessoa, é o valor inteiro. */
const parteDe = ({ valorCentavos, responsavelId, partes }: Gravado, pessoa?: string | null) =>
  !pessoa ? valorCentavos : !partes ? (responsavelId === pessoa ? valorCentavos : 0)
    : partes.primeiroResponsavelId === pessoa ? partes.primeiraParteCentavos
      : partes.segundoResponsavelId === pessoa ? valorCentavos - partes.primeiraParteCentavos : 0;

/** Hoje é 22/12/2026 em São Paulo. */
class Servidor {
  gastos: Gravado[] = [];
  pedidos: Pedido[] = [];
  mudancas: string[] = [];
  /** O alcance de cada remoção, atribuição e divisão, na ordem. */
  alcances: (string | undefined)[] = [];
  leituras = 0;
  responsaveis = [...pessoas];
  situacao: 'completa' | 'zerada' | 'indisponivel' | 'primeiraLeitura' = 'completa';
  /** Assume a resposta de uma gravação. `gravar` aplica o pedido como o servidor. */
  intervir?: (route: Route, gravar: () => void) => Promise<void>;

  ler(responsavelId?: string | null, busca = '', origem = 'tudo') {
    if (this.situacao === 'primeiraLeitura') return { situacao: 'primeiraLeitura', cobertura: [], total: null, cartoes: [] };
    const base = { ...fatura(responsavelId), responsaveis: this.responsaveis };
    const doMes = this.gastos.filter(item => !item.removido && item.data.startsWith('2026-12'));
    const linhas = doMes.filter(item => parteDe(item, responsavelId));
    const visiveis = linhas.filter(item => origem !== 'cartoes' && item.descricao.toLowerCase().includes(busca.toLowerCase()));
    const soma = (itens: Gravado[], pessoa = responsavelId) => dinheiro(itens.reduce((total, item) => total + parteDe(item, pessoa), 0));
    const pixEOutros = doMes.length ? { mes: '2026-12', mesExibicao: 'dezembro', total: soma(linhas), totalVisivel: soma(visiveis),
      quantidadeTotal: linhas.length, quantidadeVisivel: visiveis.length, lancamentos: visiveis.map(item => ({
        id: item.id, descricao: item.descricao, data: item.data.split('-').reverse().join('/'), dia: item.data, tipo: item.frequencia ? 'Recorrente' : 'Compra do mês', repeticao: item.frequencia ?? null, valor: dinheiro(item.valorCentavos),
        manual: true, versaoTipo: item.versaoTipo ?? 1, ...(item.partes ? {
          responsavel: `${nomeDe(item.partes.primeiroResponsavelId)} e ${nomeDe(item.partes.segundoResponsavelId)}`, atribuicao: null,
          divisao: { versao: item.versao, categoria: 'Compras do mês', partes: [item.partes.primeiroResponsavelId, item.partes.segundoResponsavelId]
            .map(id => ({ responsavelId: id, nome: nomeDe(id), valor: dinheiro(parteDe(item, id)) })) },
        } : { responsavel: nomeDe(item.responsavelId), divisao: null, atribuicao: { responsavelId: item.responsavelId, versao: item.versao ?? 1 } }) })) } : null;
    const dela = (id: string) => doMes.filter(item => parteDe(item, id));
    const outrosCartoes = base.outrosCartoes && { ...base.outrosCartoes, totalComPix: soma(linhas), totalVisivelComPix: soma(visiveis) };
    const comPix = { ...base, pixEOutros, outrosCartoes, totaisPorResponsavel: base.totaisPorResponsavel.map(item => ({ ...item,
      pixEOutros: dela(item.responsavel.id).length ? soma(dela(item.responsavel.id), item.responsavel.id) : null })) };
    const semCartoes = busca !== '' || origem === 'pix-e-outros';
    comPix.revisao = { ...base.revisao, quantidadeTotal: 14 + linhas.length, quantidadeVisivel: (semCartoes ? 0 : 14) + visiveis.length };
    if (semCartoes) Object.assign(comPix, { cartoes: [], bancos: [] });
    if (this.situacao === 'completa') return comPix;
    const zerada = this.situacao === 'zerada';
    const comLinha = comPix.totaisPorResponsavel.filter(item => item.pixEOutros || item.responsavel === voce);
    return { ...comPix, situacao: this.situacao, ...(zerada && { situacao: 'completa' }), cartoes: [], bancos: [], total: zerada ? dinheiro(0) : null, categorias: [],
      totaisPorResponsavel: pixEOutros || zerada ? comLinha.map(item => ({ ...item, categorias: [], valor: zerada ? dinheiro(0) : null })) : [],
      revisao: { quantidadeTotal: linhas.length, quantidadeVisivel: visiveis.length, subtotalVisivel: dinheiro(0), categorias: [] } };
  }

  async instalar(page: Page, caminho = '/') {
    await page.clock.setFixedTime(new Date('2026-12-22T15:00:00Z'));
    await page.route('**/api/auth/sessao', route => route.fulfill({ json: { estado: 'autenticada', papel: 'adm', expiraEm: '2026-12-22T23:00:00Z', antifalsificacao: 'token' } }));
    await page.route('**/api/faturas/aberta*', route => {
      const consulta = new URL(route.request().url()).searchParams;
      this.leituras++;
      return route.fulfill({ json: this.ler(consulta.get('responsavelId'), consulta.get('busca') ?? '', consulta.get('origem') ?? undefined) });
    });
    await page.route('**/api/responsaveis', route => {
      const { nome } = route.request().postDataJSON();
      const gravar = () => { this.responsaveis.push({ id: 'pessoa-' + nome, nome }); };
      if (this.intervir) return this.intervir(route, gravar);
      gravar();
      return route.fulfill({ json: this.responsaveis.at(-1) });
    });
    await page.route('**/api/pix-e-outros*', route => {
      const pedido: Pedido = route.request().postDataJSON();
      expect(route.request().headers()['x-finny-antifalsificacao']).toBe('token');
      this.pedidos.push(pedido);
      const gravar = () => { if (!this.gastos.some(({ id }) => id === pedido.id)) this.gastos.push(pedido); };
      if (this.intervir) return this.intervir(route, gravar);
      gravar();
      return route.fulfill({ json: this.ler() });
    });
    await page.route('**/api/pix-e-outros/*/**', route => {
      const [id, mudanca] = new URL(route.request().url()).pathname.split('/').slice(-2);
      this.mudancas.push(mudanca);
      if (mudanca === 'remover') this.alcances.push(route.request().postDataJSON().alcance);
      const gravar = () => { this.gastos.find(item => item.id === id)!.removido = mudanca === 'remover'; };
      if (this.intervir) return this.intervir(route, gravar);
      gravar();
      return route.fulfill({ json: this.ler() });
    });
    await page.route('**/api/pix-e-outros/*/alcance/desfazer*', route => {
      const id = new URL(route.request().url()).pathname.split('/').at(-3);
      const item = this.gastos.find(gravado => gravado.id === id)!;
      expect(route.request().postDataJSON()).toEqual({ versao: item.versao });
      this.mudancas.push('alcance/desfazer');
      Object.assign(item, { partes: undefined, ...JSON.parse(item.antes!), antes: undefined, versao: item.versao! + 1 });
      return route.fulfill({ json: this.ler() });
    });
    await page.route('**/api/faturas/aberta/lancamentos/**', route => {
      const [id, ...acao] = decodeURIComponent(new URL(route.request().url()).pathname).split('/lancamentos/')[1].split('/');
      const pedido = route.request().postDataJSON();
      const item = this.gastos.find(gravado => gravado.id === id)!;
      this.mudancas.push(acao.join('/'));
      if (acao[0] === 'tipo') {
        expect(pedido.versaoEsperada).toBe(item.versaoTipo ?? 1);
        Object.assign(item, { tipo: pedido.tipo, versaoTipo: pedido.versaoEsperada + 1, frequencia: pedido.tipo === 'recorrente' ? 'mes' : undefined });
        return route.fulfill({ json: { tipo: item.tipo, versao: item.versaoTipo } });
      }
      expect(pedido.versao).toBe(item.versao ?? 1);
      const desfaz = acao[1] === 'desfazer';
      const comProximos = desfaz ? item.antes !== undefined : pedido.alcance === 'este-e-proximos';
      if (!desfaz) this.alcances.push(pedido.alcance);
      item.antes = comProximos && !desfaz ? JSON.stringify({ responsavelId: item.responsavelId, partes: item.partes }) : undefined;
      item.versao = pedido.versao + 1;
      item.partes = acao.join('/') === 'divisao' ? pedido : undefined;
      if (acao[0] === 'atribuicao') item.responsavelId = pedido.responsavelId;
      return route.fulfill({ json: acao[0] === 'atribuicao' ? this.ler() : { versaoConfirmada: item.versao, quantidade: 1, comProximos, fatura: this.ler() } });
    });
    await page.goto(caminho);
  }
}

const gasto = (descricao: string, valorCentavos: number, dono = voce, data = '2026-12-18'): Gravado =>
  ({ id: 'gasto-' + descricao, tipo: 'compra-do-mes', descricao, valorCentavos, data, responsavelId: dono.id });
const recorrente = (descricao: string, valorCentavos: number, dono = voce): Gravado =>
  ({ ...gasto(descricao, valorCentavos, dono, '2026-12-27'), tipo: 'recorrente', frequencia: 'mes' });
const janela = (page: Page) => page.getByRole('dialog', { name: 'Adicionar lançamento' });
const card = (page: Page) => page.locator('.resumo-pix');
const grupo = (page: Page) => page.locator('.grupo-pix');
const linha = (page: Page, nome: string) => grupo(page).locator('.lanc').filter({ hasText: nome });
const aviso = (page: Page) => page.locator('.aviso-gravacao');
const novo = (page: Page) => page.getByRole('button', { name: 'Novo', exact: true });
const botao = (page: Page, nome: string) => janela(page).getByRole('button', { name: nome, exact: true });
const responsavelDe = (page: Page, nome: string) => page.getByRole('button', { name: `Responsável por ${nome}` });

async function abrir(page: Page) {
  await novo(page).click();
  await page.getByRole('menuitem', { name: 'Adicionar lançamento' }).click();
}
async function preencher(page: Page, valor = '90,00') {
  await abrir(page);
  await janela(page).getByLabel('Descrição').fill('Presente de aniversário');
  await janela(page).getByLabel('Valor').fill(valor);
}
const faixa = (page: Page, nome = 'Gabi') => page.getByRole('region', { name: 'Gastos de ' + nome });
const semRolagemLateral = async (page: Page) =>
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`1, 2, 7 e 10 em ${largura} px, cadastra, confere, remove e desfaz`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    await servidor.instalar(page);
    await expect(novo(page)).toBeVisible();
    await expect(card(page)).toHaveCount(0);
    await expect(grupo(page)).toHaveCount(0);
    await expect(page.getByRole('columnheader', { name: 'Pix e outros' })).toHaveCount(0);

    await novo(page).click();
    await expect(page.getByRole('menu', { name: 'Novo' })).toBeInViewport({ ratio: 1 });
    await semRolagemLateral(page);
    await page.keyboard.press('Enter');
    await expect(janela(page).getByLabel('Descrição')).toBeFocused();
    await expect(janela(page).getByLabel('Data do gasto')).toHaveValue('22/12/2026');
    await expect(janela(page).getByLabel('Responsável').locator('option:checked')).toHaveText('Você');
    await expect(janela(page)).not.toContainText('Onde foi');
    await expect(botao(page, 'Adicionar')).toBeDisabled();
    await page.keyboard.type('Presente de aniversário');
    await janela(page).getByLabel('Valor').fill('90,00');
    await semRolagemLateral(page);
    await botao(page, 'Adicionar').click();

    await expect(janela(page)).toHaveCount(0);
    await expect(aviso(page)).toContainText('Presente de aniversário adicionado em Pix e outros');
    await expect(responsavelDe(page, 'Presente de aniversário')).toBeFocused();
    await expect(linha(page, 'Presente de aniversário')).toBeInViewport({ ratio: 1 });
    await expect(linha(page, 'Presente de aniversário')).toHaveCSS('background-color', 'rgb(251, 246, 234)');
    await expect(linha(page, 'Presente de aniversário')).toContainText('R$ 90,00');
    // O grupo é o último da página, e o aviso não pode cobrir o gasto que ele anuncia.
    await expect.poll(async () => (await linha(page, 'Presente de aniversário').boundingBox())!.y + (await linha(page, 'Presente de aniversário').boundingBox())!.height
      <= (await aviso(page).boundingBox())!.y).toBe(true);
    await expect(card(page)).toContainText('1 lançamento de dezembro, à parte da fatura');
    await expect(page.getByRole('region', { name: 'Totais' }).locator('tfoot [data-rotulo="Pix e outros"]')).toHaveText('R$ 90,00');
    await expect(page.getByRole('region', { name: 'Totais' }).locator('tbody [data-rotulo="Pix e outros"]')).toHaveText(['R$ 90,00', ...pessoas.slice(1).map(() => '—')]);
    await semRolagemLateral(page);
    expect(servidor.pedidos).toEqual([{ id: expect.stringMatching(/^[\da-f-]{36}$/), tipo: 'compra-do-mes', descricao: 'Presente de aniversário',
      valorCentavos: 9000, data: '2026-12-22', responsavelId: voce.id }]);

    await page.getByRole('button', { name: 'Remover Presente de aniversário' }).click();
    await expect(aviso(page)).toContainText('Presente de aniversário removido de Pix e outros');
    await expect(grupo(page)).toHaveCount(0);
    await expect(card(page)).toHaveCount(0);
    await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
    await expect(aviso(page)).toContainText('Presente de aniversário voltou para Pix e outros');
    await expect(responsavelDe(page, 'Presente de aniversário')).toBeFocused();
    expect(servidor.mudancas).toEqual(['remover', 'restaurar']);
  });

test('2 o aviso do cadastro desfaz, e um gasto de outro mês diz o mês e não muda a tela', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await preencher(page);
  await janela(page).getByLabel('Data do gasto').fill('05022027');
  await botao(page, 'Adicionar').click();
  await expect(aviso(page)).toContainText('Presente de aniversário adicionado em Pix e outros de fevereiro de 2027');
  await expect(card(page)).toHaveCount(0);
  await expect(novo(page)).toBeFocused();
  expect(servidor.pedidos[0].data).toBe('2027-02-05');
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  await expect(aviso(page)).toContainText('removido');
  expect(servidor.gastos[0].removido).toBe(true);
});

test('2 o cadastro para outra pessoa abre a Geral, e o da pessoa da aba fica nela', async ({ page }) => {
  await new Servidor().instalar(page, '/?responsavel=' + gabi.id);
  await preencher(page);
  await janela(page).getByLabel('Responsável').selectOption('Gabi');
  await botao(page, 'Adicionar').click();
  await expect(responsavelDe(page, 'Presente de aniversário')).toBeFocused();
  expect(new URL(page.url()).searchParams.get('responsavel')).toBe(gabi.id);

  await abrir(page);
  await janela(page).getByLabel('Descrição').fill('Conserto');
  await janela(page).getByLabel('Valor').fill('10');
  await botao(page, 'Adicionar').click();
  await expect(responsavelDe(page, 'Conserto')).toBeFocused();
  expect(new URL(page.url()).search).toBe('');
  await expect(aviso(page)).toContainText('Conserto adicionado em Pix e outros');
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  await expect(aviso(page)).toContainText('Conserto removido');
});

test('2 o cadastro limpa a busca que esconderia o gasto', async ({ page }) => {
  await new Servidor().instalar(page);
  await page.getByRole('searchbox').fill('mercado');
  await expect(page.getByText('Nenhum lançamento encontrado')).toBeVisible();
  await preencher(page);
  await botao(page, 'Adicionar').click();
  await expect(responsavelDe(page, 'Presente de aniversário')).toBeFocused();
  await expect(page.getByRole('searchbox')).toHaveValue('');
});

test('3 o erro aparece no campo, e a recusa do servidor também', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await preencher(page, '0,00');
  await janela(page).getByLabel('Data do gasto').fill('31/02/2027');
  await janela(page).getByLabel('Responsável').focus();
  await expect(janela(page).getByRole('alert')).toHaveText(['Informe um valor maior que zero.', 'Informe uma data como 22/12/2026.']);
  await expect(janela(page).getByLabel('Valor')).toHaveAttribute('aria-invalid', 'true');
  await expect(botao(page, 'Adicionar')).toBeDisabled();

  await janela(page).getByLabel('Valor').fill('0,01');
  await janela(page).getByLabel('Data do gasto').fill('23/12/2027');
  servidor.intervir = route => route.fulfill({ status: 400, json: { errors: { data: ['Informe uma data até um ano antes ou depois de hoje.'] } } });
  await botao(page, 'Adicionar').click();
  await expect(janela(page).getByRole('alert')).toHaveText('Informe uma data até um ano antes ou depois de hoje.');
  await expect(janela(page).getByLabel('Data do gasto')).toBeFocused();
  servidor.intervir = undefined;
  await janela(page).getByLabel('Data do gasto').fill('22/12/2026');
  await expect(janela(page).getByRole('alert')).toHaveCount(0);
  await page.keyboard.press('Enter');
  await expect(aviso(page)).toContainText('adicionado');
  expect(servidor.gastos.map(item => item.valorCentavos)).toEqual([1]);
});

for (const status of [0, 500])
  test(`4 e 13 sem confirmação (${status || 'rede'}), a janela trava e repete o mesmo pedido`, async ({ page }) => {
    const servidor = new Servidor();
    await servidor.instalar(page);
    await preencher(page);
    servidor.intervir = async (route, gravar) => { gravar(); await (status ? route.fulfill({ status }) : route.abort()); };
    await botao(page, 'Adicionar').click();
    await expect(janela(page).getByRole('alert')).toContainText('Não deu para confirmar se foi salvo.');
    await expect(janela(page).getByLabel('Descrição')).toBeDisabled();
    await expect(janela(page).getByLabel('Responsável')).toBeDisabled();
    await expect(botao(page, 'Tentar de novo')).toBeFocused();
    servidor.intervir = undefined;
    await botao(page, 'Tentar de novo').click();
    await expect(linha(page, 'Presente de aniversário')).toBeVisible();
    expect(servidor.pedidos).toHaveLength(2);
    expect(servidor.pedidos[1]).toEqual(servidor.pedidos[0]);
    expect(servidor.gastos).toHaveLength(1);
  });

test('13 cancelar sem confirmação relê a fatura e mostra o gasto que foi gravado', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await preencher(page);
  servidor.intervir = async (route, gravar) => { gravar(); await route.abort(); };
  await botao(page, 'Adicionar').click();
  await expect(card(page)).toHaveCount(0);
  await botao(page, 'Cancelar').click();
  await expect(janela(page)).toHaveCount(0);
  await expect(card(page)).toContainText('R$ 90,00');
  await expect(novo(page)).toBeFocused();
});

test('13 enquanto salva, nada fecha a janela nem repete o pedido', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await preencher(page);
  let liberar = () => {};
  servidor.intervir = async (route, gravar) => {
    await new Promise<void>(resolve => { liberar = resolve; });
    gravar();
    await route.fulfill({ json: servidor.ler() });
  };
  await botao(page, 'Adicionar').click();
  await expect(botao(page, 'Salvando…')).toBeDisabled();
  await expect(botao(page, 'Cancelar')).toBeDisabled();
  await expect(botao(page, 'Fechar')).toBeDisabled();
  // Os rádios travados continuam invisíveis, sem cobrir os nomes do tipo, e o giro segue a cor do botão.
  await expect(janela(page).getByRole('radio', { name: 'Gasto por Pix' })).toHaveCSS('opacity', '0');
  await expect(botao(page, 'Salvando…').locator('.giro')).toHaveCSS('border-top-color', 'rgb(255, 255, 255)');
  await page.keyboard.press('Escape');
  await page.keyboard.press('Enter');
  await expect(janela(page)).toBeVisible();
  liberar();
  await expect(linha(page, 'Presente de aniversário')).toBeVisible();
  expect(servidor.pedidos).toHaveLength(1);
});

test('4 um cadastro que mudou depois só deixa fechar e conferir', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await preencher(page);
  servidor.intervir = route => route.fulfill({ status: 409 });
  await botao(page, 'Adicionar').click();
  await expect(janela(page).getByRole('alert')).toContainText('já foi salvo e mudou depois');
  const leituras = servidor.leituras;
  await janela(page).locator('footer').getByRole('button', { name: 'Fechar' }).click();
  await expect.poll(() => servidor.leituras).toBe(leituras + 1);
});

test('7 com a fatura zerada ou indisponível, Pix e outros continua à vista', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [gasto('Conserto da bicicleta', 6000, gabi)];
  servidor.situacao = 'zerada';
  await servidor.instalar(page);
  const totais = page.getByRole('region', { name: 'Totais' });
  await expect(totais.getByRole('row')).toHaveText([/Total das faturasPix e outros/, /VocêR\$ 0,00—/, /GabiR\$ 0,00R\$ 60,00/, /TotalR\$ 0,00R\$ 60,00/]);
  await expect(page.getByText('Sem lançamentos neste vencimento')).toHaveCount(0);
  await expect(grupo(page)).toBeVisible();

  servidor.situacao = 'indisponivel';
  await page.reload();
  await expect(page.getByText('Total indisponível')).toBeVisible();
  await expect(card(page)).toContainText('R$ 60,00');
  await expect(totais.getByRole('row')).toHaveText([/ResponsávelPix e outros/, /Você—/, /GabiR\$ 60,00/, /TotalR\$ 60,00/]);
  await expect(grupo(page)).toBeVisible();

  servidor.gastos = [];
  await page.reload();
  await expect(novo(page)).toBeVisible();
  await expect(page.getByRole('searchbox')).toHaveCount(0);
  await expect(totais).toContainText('não dá para calcular');
});

test('9 Ver abre o grupo com foco e limpa só o filtro que o esconde', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [gasto('Conserto da bicicleta', 6000, gabi), gasto('Streaming', 2500)];
  await servidor.instalar(page);
  await expect(grupo(page).locator('.lanc')).toHaveCount(0);
  const ver = page.getByRole('button', { name: 'Ver os lançamentos de Pix e outros' });
  await ver.click();
  await expect(grupo(page)).toBeFocused();
  await expect(grupo(page)).toBeInViewport();
  await expect(grupo(page).locator('.lanc')).toHaveCount(2);

  await page.getByRole('searchbox').fill('streaming');
  await expect(grupo(page).locator('.lanc')).toHaveCount(1);
  await expect(grupo(page).locator('.banco-total')).toHaveText('R$ 25,00de R$ 85,00');
  await ver.click();
  await expect(grupo(page)).toBeFocused();
  await expect(page.getByRole('searchbox')).toHaveValue('streaming');

  await page.getByRole('searchbox').fill('nada parecido');
  await expect(grupo(page)).toHaveCount(0);
  await ver.click();
  await expect(grupo(page)).toBeFocused();
  await expect(page.getByRole('searchbox')).toHaveValue('');
  await expect(card(page)).toContainText('R$ 85,00');
});

for (const reducedMotion of ['no-preference', 'reduce'] as const) {
  test(`9 Ver acende a borda e as linhas do grupo na chegada (${reducedMotion})`, async ({ page }) => {
    await page.emulateMedia({ reducedMotion });
    await page.setViewportSize({ width: 1280, height: 500 });
    const servidor = new Servidor();
    servidor.gastos = [gasto('Conserto da bicicleta', 6000, gabi), gasto('Streaming', 2500)];
    await servidor.instalar(page);
    await page.evaluate(() => {
      const animar = Element.prototype.animate;
      const acesos: { linha: boolean; visivel: boolean }[] = [];
      Object.assign(window, { acesos });
      Element.prototype.animate = function (...pedido) {
        const { top, bottom } = this.getBoundingClientRect();
        acesos.push({ linha: this.matches('.lanc'), visivel: top < innerHeight && bottom > 0 });
        return animar.apply(this, pedido);
      };
    });
    const acesos = () => page.evaluate(() => (window as unknown as { acesos: unknown[] }).acesos);
    const esperado = [{ linha: false, visivel: true }, { linha: true, visivel: true }, { linha: true, visivel: true }];
    const ver = page.getByRole('button', { name: 'Ver os lançamentos de Pix e outros' });
    await ver.click();
    await expect.poll(acesos).toEqual(esperado);
    // Com o grupo já aberto, o segundo clique acende de novo.
    await ver.click();
    await expect.poll(acesos).toEqual([...esperado, ...esperado]);
  });
}

test('10 a remoção sem resposta avisa e pode ser repetida', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [gasto('Streaming', 2500)];
  await servidor.instalar(page);
  await grupo(page).getByRole('button', { name: 'Pix e outros' }).click();
  // O desfazer do estorno não vale para o gasto.
  await expect(linha(page, 'Streaming').getByRole('button', { name: 'Desfazer' })).toHaveCount(0);
  servidor.intervir = route => route.abort();
  await page.getByRole('button', { name: 'Remover Streaming' }).click();
  const erro = page.locator('.aviso-erro');
  await expect(erro).toContainText('Não deu para confirmar se Streaming foi removido.');
  servidor.intervir = undefined;
  await erro.getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(aviso(page)).toContainText('Streaming removido');
  await expect(erro).toHaveCount(0);
});

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`14 e 15 em ${largura} px, divide na Geral e confere a parte na aba da Gabi`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    servidor.gastos = [gasto('Presente', 10000), gasto('Feira', 2000)];
    await servidor.instalar(page);
    await page.getByRole('button', { name: 'Ver os lançamentos de Pix e outros' }).click();
    await responsavelDe(page, 'Presente').click();
    await page.getByRole('menuitem', { name: 'Dividir com Gabi' }).click();
    await responsavelDe(page, 'Presente').click();
    await page.getByRole('menuitem', { name: 'Editar divisão' }).click();
    const divisao = page.getByRole('dialog', { name: 'Editar divisão' });
    await expect(divisao).toContainText('O gasto continua à parte da fatura.');
    await expect(divisao).toContainText('Pix e outros · Compra do mês');
    await expect(divisao).toContainText('As duas partes entram em Pix e outros.');
    await expect(divisao.locator('.icone-pix')).toBeVisible();
    await expect(divisao.locator('.icone-cartao')).toHaveCount(0);
    await divisao.getByLabel('Valor', { exact: true }).fill('60,00');
    await divisao.getByRole('button', { name: 'Aplicar' }).click();
    await expect(card(page)).toContainText('R$ 120,00');

    await page.getByRole('button', { name: 'Gabi', exact: true }).first().click();
    await expect(faixa(page).locator('.gasto')).toHaveText([/^Parcelados e recorrentes/, /^Compras do mês/, /^Outros cartões e Pix\s*Ver\s*R\$ 40,00$/]);
    if (largura > 760) {
      const alturas = await faixa(page).locator('.gasto-valor').evaluateAll(itens => itens.map(item => item.getBoundingClientRect().top));
      expect(Math.max(...alturas) - Math.min(...alturas)).toBeLessThan(0.5);
    }
    const topos = await faixa(page).locator('.gasto').evaluateAll(itens => new Set(itens.map(item => Math.round(item.getBoundingClientRect().top))).size);
    expect(topos).toBe(largura > 760 ? 1 : 3);
    await semRolagemLateral(page);
    await expect(card(page)).toHaveCount(0);
    await faixa(page).getByRole('button', { name: 'Ver os lançamentos de Outros cartões e Pix' }).click();
    await expect(grupo(page)).toBeFocused();
    await expect(grupo(page).locator('.lanc')).toHaveCount(1);
    await expect(linha(page, 'Presente')).toContainText('R$ 100,00');

    // Desfazer a divisão devolve o gasto a Você, e ele sai da aba da Gabi.
    await responsavelDe(page, 'Presente').click();
    await page.getByRole('menuitem', { name: 'Desfazer divisão' }).click();
    await expect(faixa(page)).toContainText('R$ 0,00');
    await expect(grupo(page)).toHaveCount(0);
    expect(servidor.mudancas).toEqual(['divisao', 'divisao', 'divisao/desfazer']);
  });

test('14 sem gasto no mês, e quando a pessoa não tem parte, a faixa mostra zero sem Ver', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/?responsavel=' + gabi.id);
  await expect(faixa(page).locator('.gasto').nth(2)).toHaveText(/^Outros cartões e Pix\s*R\$ 0,00$/);
  servidor.gastos = [gasto('Feira', 2000)];
  await page.reload();
  await expect(faixa(page).locator('.gasto').nth(2)).toHaveText(/^Outros cartões e Pix\s*R\$ 0,00$/);
  await expect(faixa(page).getByRole('button')).toHaveCount(0);
  await expect(grupo(page)).toHaveCount(0);
});

test('15 atribuir um gasto na aba leva a parte para a outra pessoa', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [gasto('Presente', 9000, gabi)];
  await servidor.instalar(page, '/?responsavel=' + gabi.id);
  await faixa(page).getByRole('button', { name: 'Ver os lançamentos de Outros cartões e Pix' }).click();
  await responsavelDe(page, 'Presente').click();
  await page.getByRole('menuitemradio', { name: 'Lucas' }).click();
  await expect(grupo(page)).toHaveCount(0);
  await expect(faixa(page)).toContainText('R$ 0,00');
  await expect(page.getByRole('alert')).toHaveCount(0);
});

const tipoDo = (page: Page, nome: string) => page.getByRole('button', { name: `Tipo de ${nome}:` });
const alcance = (page: Page, acao: string) => page.getByRole('dialog', { name: acao });
const opcao = (page: Page, nome: 'Só este' | 'Este e os próximos') => page.getByRole('button', { name: new RegExp('^' + nome) });
const abrirGrupo = (page: Page) => page.getByRole('button', { name: 'Ver os lançamentos de Pix e outros' }).click();

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`17 e 19 em ${largura} px, cadastra um recorrente e pergunta ao remover`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    await servidor.instalar(page);
    await abrir(page);
    await expect(janela(page).getByLabel('Frequência')).toHaveCount(0);
    await janela(page).getByText('Recorrente', { exact: true }).click();
    await janela(page).getByLabel('Descrição').fill('Aluguel');
    await janela(page).getByLabel('Valor de cada vez').fill('1.800,00');
    await expect(janela(page).getByLabel('Frequência').locator('option')).toHaveText(['Todo mês', 'Todo ano']);
    // O mês passado vale, porque a tela inicial ainda pode mostrá-lo. Antes dele, não.
    await janela(page).getByLabel('Próxima data').fill('31/10/2026');
    await janela(page).getByLabel('Responsável').focus();
    await expect(janela(page).getByRole('alert')).toHaveText('Informe uma data a partir do mês passado.');
    await expect(botao(page, 'Adicionar')).toBeDisabled();
    await janela(page).getByLabel('Próxima data').fill('01/11/2026');
    await expect(janela(page).getByRole('alert')).toHaveCount(0);
    await expect(botao(page, 'Adicionar')).toBeEnabled();
    await janela(page).getByLabel('Próxima data').fill('01/12/2026');
    await expect(janela(page).getByRole('alert')).toHaveCount(0);
    await semRolagemLateral(page);
    await expect(janela(page)).toBeInViewport({ ratio: 1 });
    await botao(page, 'Adicionar').click();
    await expect(linha(page, 'Aluguel')).toContainText('Vence em 01/12 · todo mês');
    expect(servidor.pedidos).toEqual([{ id: expect.any(String), tipo: 'recorrente', descricao: 'Aluguel', valorCentavos: 180000,
      data: '2026-12-01', responsavelId: voce.id, frequencia: 'mes' }]);
    await expect(tipoDo(page, 'Aluguel')).toHaveText('Recorrente');

    const remover = page.getByRole('button', { name: 'Remover Aluguel' });
    await remover.click();
    await expect(alcance(page, 'Remover Aluguel')).toContainText('Recorrente · todo mês');
    await expect(opcao(page, 'Só este')).toBeFocused();
    await semRolagemLateral(page);
    await alcance(page, 'Remover Aluguel').getByRole('button', { name: 'Cancelar' }).click();
    await expect(remover).toBeFocused();
    expect(servidor.mudancas).toEqual([]);

    for (const [nome, mensagem] of [['Só este', 'Aluguel removido de Pix e outros'], ['Este e os próximos', 'Aluguel e os próximos removidos de Pix e outros']] as const) {
      await remover.click();
      await opcao(page, nome).click();
      await expect(aviso(page)).toContainText(mensagem);
      await expect(grupo(page)).toHaveCount(0);
      await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
      await expect(linha(page, 'Aluguel')).toBeVisible();
    }
    expect(servidor.alcances).toEqual(['este', 'este-e-proximos']);
    expect(servidor.mudancas).toEqual(['remover', 'restaurar', 'remover', 'restaurar']);
  });

test('17 desfazer o cadastro de um recorrente tira também os próximos', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await preencher(page);
  await janela(page).getByText('Recorrente', { exact: true }).click();
  await janela(page).getByLabel('Frequência').selectOption('Todo ano');
  await botao(page, 'Adicionar').click();
  await expect(linha(page, 'Presente de aniversário')).toContainText('todo ano');
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  await expect(grupo(page)).toHaveCount(0);
  expect(servidor.alcances).toEqual(['este-e-proximos']);
});

test('21 atribuir pergunta o alcance, e Desfazer devolve o gasto e os próximos', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [recorrente('Aluguel', 180000)];
  await servidor.instalar(page);
  await abrirGrupo(page);
  for (const [nome, mensagem, volta] of [['Só este', 'Aluguel agora é de Gabi', 'atribuicao'],
    ['Este e os próximos', 'Aluguel e os próximos agora são de Gabi', 'alcance/desfazer']] as const) {
    await responsavelDe(page, 'Aluguel').click();
    await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
    await expect(opcao(page, 'Só este')).toBeFocused();
    await opcao(page, nome).click();
    await expect(aviso(page)).toContainText(mensagem);
    expect(servidor.gastos[0].responsavelId).toBe(gabi.id);
    await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
    await expect.poll(() => servidor.gastos[0].responsavelId).toBe(voce.id);
    expect(servidor.mudancas.at(-1)).toBe(volta);
    await expect(responsavelDe(page, 'Aluguel')).toContainText('Você');
  }
  expect(servidor.alcances).toEqual(['este', 'este', 'este-e-proximos']);
});

test('21 na aba da pessoa, o gasto que saiu ainda pode voltar pelo aviso', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [recorrente('Aluguel', 90000, gabi)];
  await servidor.instalar(page, '/?responsavel=' + gabi.id);
  await faixa(page).getByRole('button', { name: 'Ver os lançamentos de Outros cartões e Pix' }).click();
  await responsavelDe(page, 'Aluguel').click();
  await page.getByRole('menuitemradio', { name: 'Lucas' }).click();
  await opcao(page, 'Este e os próximos').click();
  await expect(aviso(page)).toContainText('Aluguel e os próximos agora são de Lucas');
  await expect(grupo(page)).toHaveCount(0);
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  await expect(faixa(page)).toContainText('R$ 900,00');
  await expect(aviso(page)).toContainText('Edição desfeita em Aluguel e nos próximos');
  expect(servidor.gastos[0].responsavelId).toBe(gabi.id);
});

test('21 dividir pergunta o alcance, editar vale só para o mês, e desfazer não pergunta', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [recorrente('Aluguel', 180000)];
  await servidor.instalar(page);
  await abrirGrupo(page);
  const dividir = async (nome: 'Só este' | 'Este e os próximos') => {
    await responsavelDe(page, 'Aluguel').click();
    await page.getByRole('menuitem', { name: 'Dividir com Gabi' }).click();
    await opcao(page, nome).click();
  };
  await dividir('Este e os próximos');
  await expect(aviso(page)).toContainText('Aluguel e os próximos: divididos com Gabi');
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  await expect(aviso(page)).toContainText('Edição desfeita');
  expect(servidor.gastos[0].partes).toBeUndefined();

  // Pelo menu, quem foi dividido junto volta junto, sem outra pergunta.
  await dividir('Este e os próximos');
  await responsavelDe(page, 'Aluguel').click();
  await page.getByRole('menuitem', { name: 'Desfazer divisão' }).click();
  await expect(aviso(page)).toContainText('Divisão desfeita em Aluguel e nos próximos');
  await expect(page.getByRole('dialog')).toHaveCount(0);

  await dividir('Só este');
  await expect(aviso(page)).toContainText('Aluguel: dividida com Gabi');
  await responsavelDe(page, 'Aluguel').click();
  await page.getByRole('menuitem', { name: 'Editar divisão' }).click();
  const divisao = page.getByRole('dialog', { name: 'Editar divisão' });
  await divisao.getByLabel('Valor', { exact: true }).fill('1.000,00');
  await divisao.getByRole('button', { name: 'Aplicar' }).click();
  await expect(aviso(page)).toContainText('Divisão salva');
  expect(servidor.gastos[0].partes!.primeiraParteCentavos).toBe(100000);
  expect(servidor.alcances).toEqual(['este-e-proximos', 'este-e-proximos', 'este', 'este']);
});

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`27 em ${largura} px, o menu Tipo liga e para a repetição, e Desfazer volta`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    servidor.gastos = [gasto('Violão', 12000)];
    await servidor.instalar(page);
    await abrirGrupo(page);
    await tipoDo(page, 'Violão').click();
    const menu = page.getByRole('menu', { name: 'Tipo de Violão' });
    await expect(menu).toContainText('Recorrente repete todo mês na mesma data.');
    await expect(menu).not.toContainText('Vale só');
    await expect(menu).toBeInViewport({ ratio: 1 });
    await semRolagemLateral(page);
    await menu.getByRole('menuitemradio', { name: 'Recorrente' }).click();
    await expect(aviso(page)).toContainText('Violão agora é recorrente');
    await expect(linha(page, 'Violão')).toContainText('Vence em 18/12 · todo mês');

    await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
    await expect(aviso(page)).toContainText('Violão agora é compra do mês');
    await expect(tipoDo(page, 'Violão')).toHaveText('Compra do mês');
    await expect(tipoDo(page, 'Violão')).toBeFocused();
    await expect(linha(page, 'Violão')).not.toContainText('todo mês');
    expect(servidor.mudancas).toEqual(['tipo', 'tipo']);
  });

test('27 na aba da pessoa, o gasto que virou recorrente passa a perguntar o alcance', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [gasto('Violão', 12000, gabi)];
  await servidor.instalar(page, '/?responsavel=' + gabi.id);
  await faixa(page).getByRole('button', { name: 'Ver os lançamentos de Outros cartões e Pix' }).click();
  await tipoDo(page, 'Violão').click();
  await page.getByRole('menuitemradio', { name: 'Recorrente' }).click();
  await expect(tipoDo(page, 'Violão')).toHaveText('Recorrente');
  await page.getByRole('button', { name: 'Remover Violão' }).click();
  await expect(opcao(page, 'Só este')).toBeFocused();
});

const origem = (page: Page, nome: string) => page.getByRole('group', { name: 'Origem' }).getByRole('button', { name: nome, exact: true });
const situacao = (page: Page) => page.locator('.situacao-revisao p');
const todos = (page: Page) => page.getByRole('group', { name: 'Categoria' }).getByRole('button', { name: /^Todos/ });
const banco = (page: Page) => page.locator('.banco:not(.grupo-pix)');

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`22, 23 e 25 em ${largura} px, a origem escolhe o que a lista mostra, com subtotais separados`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    servidor.gastos = [gasto('Conserto da bicicleta', 6000, gabi), gasto('Streaming', 2500)];
    await servidor.instalar(page);
    await expect(todos(page)).toHaveText('Todos 16');
    await expect(origem(page, 'Tudo')).toHaveAttribute('aria-pressed', 'true');
    await semRolagemLateral(page);

    await origem(page, 'Pix e outros').click();
    await expect(situacao(page)).toHaveText('Mostrando 2 de 16 lançamentos · Pix e outros R$ 85,00');
    await expect(banco(page)).toHaveCount(0);
    await expect(grupo(page).locator('.lanc')).toHaveCount(2);
    await semRolagemLateral(page);

    await origem(page, 'Cartões').click();
    await expect(situacao(page)).toHaveText(/^Mostrando 14 de 16 lançamentos · subtotal visível na fatura R\$ [\d,.]+$/);
    await expect(grupo(page)).toHaveCount(0);
    await expect(banco(page).first()).toBeVisible();
    await expect(card(page)).toContainText('R$ 85,00');
    // Ver limpa a origem que esconde o grupo.
    await page.getByRole('button', { name: 'Ver os lançamentos de Pix e outros' }).click();
    await expect(grupo(page)).toBeFocused();
    await expect(origem(page, 'Tudo')).toHaveAttribute('aria-pressed', 'true');

    await page.getByRole('searchbox').fill('streaming');
    await expect(situacao(page)).toHaveText('Mostrando 1 de 16 lançamentos · Pix e outros R$ 25,00');
    await origem(page, 'Cartões').click();
    await expect(page.locator('.revisao-vazia')).toContainText('Nada com esses filtros nesta visão.');
    await page.getByRole('button', { name: 'Limpar filtros' }).click();
    await expect(origem(page, 'Tudo')).toHaveAttribute('aria-pressed', 'true');
  });

test('23 sem gasto na visão não há origem, e remover o último volta para Tudo', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [gasto('Streaming', 2500)];
  await servidor.instalar(page, '/?responsavel=' + gabi.id);
  await expect(page.getByRole('searchbox')).toBeVisible();
  await expect(page.getByRole('group', { name: 'Origem' })).toHaveCount(0);

  await page.goto('/');
  await origem(page, 'Pix e outros').click();
  await page.getByRole('button', { name: 'Remover Streaming' }).click();
  await expect(page.getByRole('group', { name: 'Origem' })).toHaveCount(0);
  await expect(banco(page).first()).toBeVisible();
  await expect(situacao(page)).toHaveCount(0);
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  await expect(responsavelDe(page, 'Streaming')).toBeFocused();
});

test('7 e 22 a fatura com só um Pix continua com o estilo de zerada', async ({ page }) => {
  const servidor = new Servidor();
  servidor.gastos = [gasto('Streaming', 2500)];
  servidor.situacao = 'zerada';
  await servidor.instalar(page);
  await expect(todos(page)).toHaveText('Todos 1');
  await expect(page.locator('.fatura-zerada')).toBeVisible();
});

const cadastro = (page: Page) => page.getByRole('dialog', { name: 'Novo responsável' });
const salvarPessoa = (page: Page) => cadastro(page).locator('button[type="submit"]');
async function abrirCadastro(page: Page) {
  await novo(page).click();
  await page.getByRole('menuitem', { name: 'Adicionar responsável' }).click();
  await expect(cadastro(page).getByLabel('Nome')).toBeFocused();
}

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`24 e 25 em ${largura} px, a pessoa nova aparece nos menus sem recarregar`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    servidor.gastos = [gasto('Streaming', 2500)];
    await servidor.instalar(page);
    await novo(page).click();
    await expect(page.getByRole('menu', { name: 'Novo' }).getByRole('menuitem')).toHaveText(['Adicionar lançamento', 'Adicionar responsável']);
    await expect(page.getByRole('menu', { name: 'Novo' })).toBeInViewport({ ratio: 1 });
    await page.keyboard.press('ArrowDown');
    await page.keyboard.press('Enter');
    await expect(salvarPessoa(page)).toBeDisabled();
    await cadastro(page).getByLabel('Nome').fill(' mae ');
    await expect(cadastro(page).getByRole('alert')).toHaveText('Já existe um responsável com esse nome.');
    await expect(salvarPessoa(page)).toBeDisabled();
    await cadastro(page).getByLabel('Nome').fill('Teresa');
    await expect(cadastro(page).getByRole('alert')).toHaveCount(0);
    await expect(cadastro(page)).toBeInViewport({ ratio: 1 });
    await semRolagemLateral(page);
    await page.keyboard.press('Enter');

    await expect(aviso(page)).toContainText('Teresa adicionado');
    await expect(cadastro(page)).toHaveCount(0);
    await expect(novo(page)).toBeFocused();
    await abrirGrupo(page);
    await responsavelDe(page, 'Streaming').click();
    await expect(page.getByRole('menuitemradio', { name: 'Teresa' })).toBeVisible();
    await page.keyboard.press('Escape');
    await abrir(page);
    await expect(janela(page).getByLabel('Responsável').locator('option', { hasText: 'Teresa' })).toHaveCount(1);
  });

test('24 a recusa do servidor volta ao campo, e repetir sem resposta aceita o nome já salvo', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await abrirCadastro(page);
  await cadastro(page).getByLabel('Nome').fill('Teresa');
  servidor.intervir = route => route.fulfill({ status: 409 });
  await salvarPessoa(page).click();
  await expect(cadastro(page).getByRole('alert')).toHaveText('Já existe um responsável com esse nome.');
  await expect(cadastro(page).getByLabel('Nome')).toBeFocused();

  await cadastro(page).getByLabel('Nome').fill('Teresa Lima');
  servidor.intervir = async (route, gravar) => { gravar(); await route.abort(); };
  await salvarPessoa(page).click();
  await expect(cadastro(page).getByRole('alert')).toContainText('Não deu para confirmar se foi salvo.');
  await expect(cadastro(page).getByLabel('Nome')).toBeDisabled();
  await expect(salvarPessoa(page)).toBeFocused();
  servidor.intervir = route => route.fulfill({ status: 409 });
  await salvarPessoa(page).click();
  await expect(aviso(page)).toContainText('Teresa Lima adicionado');
  expect(servidor.responsaveis.filter(({ nome }) => nome === 'Teresa Lima')).toHaveLength(1);
});

test('26 Novo só aparece depois da primeira leitura', async ({ page }) => {
  const servidor = new Servidor();
  servidor.situacao = 'primeiraLeitura';
  let liberar = () => {};
  const leitura = new Promise<void>(resolve => { liberar = resolve; });
  await page.route('**/api/pluggy/atualizacoes*', async route => {
    await leitura;
    servidor.situacao = 'completa';
    await route.fulfill({ json: servidor.ler() });
  });
  await servidor.instalar(page);
  await expect(page.getByText('Buscando a fatura em aberto no banco…')).toBeVisible();
  await expect(novo(page)).toHaveCount(0);
  liberar();
  await expect(novo(page)).toBeVisible();
});
