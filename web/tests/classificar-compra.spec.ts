import { expect, test, type Page, type Route } from '@playwright/test';
import { abrirPrimeiroBanco, agrupar, dinheiro, emBancos } from './grupos';

test.beforeEach(({ page }) => abrirPrimeiroBanco(page));

// Os casos levam o número do critério no plano da Spec 07.1. A regra da classificação tem testes próprios no servidor.
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const NOMES: Record<string, string> = { 'compra-do-mes': 'Compra do mês', recorrente: 'Recorrente' };
const PARCELADOS = 'parcelados-e-recorrentes';

class Servidor {
  tipo = 'compra-do-mes';
  versao = 0;
  pedidos: { tipo: string; versaoEsperada: number }[] = [];
  consultas: string[] = [];
  /** Assume a resposta de uma gravação. `gravar` aplica o pedido como o servidor. */
  intervir?: (route: Route, gravar: () => void) => Promise<void>;
  falharConsultas = false;

  fatura(categoria = 'todos') {
    const linhas = [
      { id: 'academia', descricao: 'Academia', tipo: NOMES[this.tipo], centavos: 10000, versaoTipo: this.versao, categoria: this.tipo === 'recorrente' ? PARCELADOS : 'compras-do-mes' },
      { id: 'mercado', descricao: 'Mercado', tipo: 'Compra do mês', centavos: 5000, versaoTipo: 0, categoria: 'compras-do-mes' },
      { id: 'encargo', descricao: 'Encargo', tipo: 'Encargo', centavos: 1000, versaoTipo: null, categoria: 'estornos-e-encargos' },
    ];
    const visiveis = linhas.filter(item => categoria === 'todos' || item.categoria === categoria);
    const soma = (itens: typeof linhas) => dinheiro(itens.reduce((total, item) => total + item.centavos, 0));
    const contar = (chave: string, nome: string) => ({ chave, nome, quantidade: linhas.filter(item => item.categoria === chave).length });
    return {
      situacao: 'completa', vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026', cobertura: [],
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
      total: soma(linhas), categorias: [], responsaveis: [voce], totaisPorResponsavel: [{ responsavel: voce, categorias: [], valor: soma(linhas) }],
      revisao: { quantidadeTotal: 3, quantidadeVisivel: visiveis.length, subtotalVisivel: soma(visiveis),
        categorias: [contar(PARCELADOS, 'Parcelados e recorrentes'), contar('compras-do-mes', 'Compras do mês'), contar('estornos-e-encargos', 'Estornos e encargos')] },
      ...emBancos(visiveis.length ? [{ id: 'c', nome: 'Itaú · Final 2345', bandeira: null, subtotal: soma(linhas), subtotalVisivel: soma(visiveis), quantidadeTotal: 3,
        quantidadeVisivel: visiveis.length, situacao: 'completa', vencimentoExibicao: null, semResponsavel: false,
        ...agrupar(visiveis.map(item => ({ ...item, data: '18/12/2026', valor: dinheiro(item.centavos), responsavel: 'Você', atribuicao: { responsavelId: voce.id, versao: 0 }, divisao: null }))) }] : []),
    };
  }

  async instalar(page: Page) {
    await page.route('**/api/auth/sessao', route => route.fulfill({ json: { estado: 'autenticada',
      expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
    await page.route('**/api/faturas/aberta*', route => {
      const consulta = new URL(route.request().url()).searchParams;
      this.consultas.push(consulta.get('categoria') ?? 'integral');
      return this.falharConsultas ? route.fulfill({ status: 500 }) : route.fulfill({ json: this.fatura(consulta.get('categoria') ?? 'todos') });
    });
    await page.route('**/lancamentos/academia/tipo', route => {
      const pedido = route.request().postDataJSON();
      expect(route.request().headers()['x-finny-antifalsificacao']).toBe('token');
      this.pedidos.push(pedido);
      const gravar = () => { this.tipo = pedido.tipo; this.versao++; };
      if (this.intervir) return this.intervir(route, gravar);
      if (pedido.versaoEsperada !== this.versao) return route.fulfill({ status: 409 });
      gravar();
      return route.fulfill({ json: { tipo: this.tipo, versao: this.versao } });
    });
    await page.goto('/');
  }
}

const tipo = (page: Page) => page.getByRole('button', { name: /^Tipo de Academia/ });
const categoria = (page: Page, nome: string) => page.getByRole('group', { name: 'Categoria' }).getByRole('button', { name: nome });
const gravado = (page: Page) => page.locator('.aviso-gravacao');
const erro = (page: Page) => page.locator('.aviso-erro');
async function escolher(page: Page, nome = 'Recorrente') {
  await tipo(page).click();
  await page.getByRole('menuitemradio', { name: nome }).click();
}

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`TIPO-01 TIPO-02 em ${largura} px, troca o tipo e desfaz pelo aviso`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    await servidor.instalar(page);
    await expect(page.getByRole('button', { name: /^Tipo de/ })).toHaveCount(2);
    await expect(page.locator('.lanc-tipo').last()).toHaveText('Encargo');

    await tipo(page).focus();
    await page.keyboard.press('Enter');
    const menu = page.getByRole('menu', { name: 'Tipo de Academia' });
    await expect(menu).toBeInViewport({ ratio: 1 });
    await expect(menu.getByRole('menuitemradio')).toHaveText(['Compra do mês', 'Recorrente']);
    await expect(menu.getByRole('menuitemradio', { checked: true })).toHaveText('Compra do mês');
    await expect(menu).toContainText('Vale só para esta compra.');
    await page.keyboard.press('Escape');
    await expect(menu).toHaveCount(0);
    await expect(tipo(page)).toBeFocused();

    // Escolher o tipo atual só fecha o menu.
    await page.keyboard.press('Enter');
    await page.keyboard.press('Enter');
    await expect(menu).toHaveCount(0);
    expect(servidor.pedidos).toEqual([]);

    await page.keyboard.press('Enter');
    await page.keyboard.press('ArrowDown');
    await page.keyboard.press('Enter');
    await expect(gravado(page)).toContainText('Academia agora é recorrente');
    await expect(tipo(page)).toHaveText('Recorrente');
    await expect(tipo(page)).toBeFocused();
    await expect(categoria(page, 'Parcelados e recorrentes')).toHaveText('Parcelados e recorrentes 1');

    await gravado(page).getByRole('button', { name: 'Desfazer' }).click();
    await expect(gravado(page)).toContainText('Academia agora é compra do mês');
    await expect(tipo(page)).toHaveText('Compra do mês');
    await expect(tipo(page)).toBeFocused();
    expect(servidor.pedidos).toEqual([{ tipo: 'recorrente', versaoEsperada: 0 }, { tipo: 'compra-do-mes', versaoEsperada: 1 }]);
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
  });

test('TIPO-02 quando a compra sai do filtro, o foco vai para a categoria e Desfazer a traz de volta', async ({ page }) => {
  await new Servidor().instalar(page);
  await categoria(page, 'Compras do mês').click();
  await escolher(page);
  await expect(tipo(page)).toHaveCount(0);
  await expect(categoria(page, 'Compras do mês')).toBeFocused();
  await gravado(page).getByRole('button', { name: 'Desfazer' }).press('Enter');
  await expect(tipo(page)).toHaveText('Compra do mês');
  await expect(categoria(page, 'Compras do mês')).toBeFocused();
});

test('TIPO-08 outra edição mais nova recusa a troca, mostra o tipo atual e avisa', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await expect(tipo(page)).toBeVisible();
  Object.assign(servidor, { tipo: 'recorrente', versao: 1 });
  await escolher(page);
  await expect(erro(page)).toContainText('O tipo de Academia não foi trocado.');
  await expect(tipo(page)).toHaveText('Recorrente');
  await expect(gravado(page)).toHaveCount(0);
});

test('TIPO-08 o conflito sem releitura oferece recarregar, sem anunciar a troca', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  servidor.intervir = route => { Object.assign(servidor, { tipo: 'recorrente', versao: 1, falharConsultas: true }); return route.fulfill({ status: 409 }); };
  await escolher(page);
  await expect(erro(page)).toContainText('Recarregue para ver o tipo atual.');
  servidor.falharConsultas = false;
  await erro(page).getByRole('button', { name: 'Recarregar lista' }).click();
  await expect(tipo(page)).toHaveText('Recorrente');
  await expect(erro(page)).toContainText('Confira o tipo atual e tente de novo.');
  await expect(gravado(page)).toHaveCount(0);
});

test('TIPO-08 a falha conserva o tipo, e tentar de novo repete a mesma versão', async ({ page }) => {
  const servidor = new Servidor();
  servidor.intervir = route => route.fulfill({ status: 500 });
  await servidor.instalar(page);
  await escolher(page);
  await expect(erro(page)).toContainText('Não deu para mudar Academia para Recorrente.');
  await expect(tipo(page)).toHaveText('Compra do mês');
  await expect(page.locator('.banco-cabeca')).toContainText('Conferir alteração');
  servidor.intervir = undefined;
  await erro(page).getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(gravado(page)).toContainText('Academia agora é recorrente');
  await expect(erro(page)).toHaveCount(0);
  await expect(tipo(page)).toBeFocused();
  expect(servidor.pedidos.map(pedido => pedido.versaoEsperada)).toEqual([0, 0]);
});

test('TIPO-08 com a resposta perdida e a linha fora do filtro, a leitura integral confirma a troca', async ({ page }) => {
  const servidor = new Servidor();
  servidor.intervir = (route, gravar) => { gravar(); return route.abort(); };
  await servidor.instalar(page);
  await categoria(page, 'Compras do mês').click();
  await escolher(page);
  await expect(gravado(page)).toContainText('Academia agora é recorrente');
  await expect(tipo(page)).toHaveCount(0);
  await expect(page.getByText('Mercado')).toBeVisible();
  await expect(gravado(page).getByRole('button', { name: 'Desfazer' })).toBeVisible();
});

test('TIPO-08 sem confirmação possível, avisa e deixa conferir ou repetir', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  servidor.intervir = (route, gravar) => { gravar(); servidor.falharConsultas = true; return route.abort(); };
  await escolher(page);
  await expect(erro(page)).toContainText('Não deu para confirmar o tipo de Academia.');
  servidor.falharConsultas = false;
  servidor.intervir = undefined;
  // A primeira tentativa foi gravada, então a repetição recebe conflito e a leitura confirma.
  await erro(page).getByRole('button', { name: 'Repetir troca' }).click();
  await expect(gravado(page)).toContainText('Academia agora é recorrente');
  expect(servidor.versao).toBe(1);
});

test('TIPO-09 se a gravação deu certo e a consulta falhou, avisa e recarrega a seleção', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  servidor.intervir = (route, gravar) => { gravar(); servidor.falharConsultas = true; return route.fulfill({ json: { tipo: 'recorrente', versao: 1 } }); };
  await escolher(page);
  await expect(erro(page)).toContainText('Academia agora é recorrente, mas a lista não foi atualizada.');
  await expect(erro(page)).toHaveCount(1);
  servidor.falharConsultas = false;
  await page.getByRole('button', { name: 'Recarregar lista' }).click();
  await expect(tipo(page)).toHaveText('Recorrente');
  await expect(erro(page)).toHaveCount(0);
  expect(servidor.pedidos).toHaveLength(1);
});

test('TIPO-09 trocar de categoria durante a gravação mostra a categoria nova com os dados atuais', async ({ page }) => {
  const servidor = new Servidor();
  let liberar = () => {};
  const espera = new Promise<void>(resolver => { liberar = resolver; });
  servidor.intervir = async (route, gravar) => { await espera; gravar(); await route.fulfill({ json: { tipo: 'recorrente', versao: 1 } }); };
  await servidor.instalar(page);
  await escolher(page);
  await categoria(page, 'Parcelados e recorrentes').click();
  await expect(page.getByText('Nenhum lançamento encontrado')).toBeVisible();
  liberar();
  await expect(tipo(page)).toHaveText('Recorrente');
  await expect(categoria(page, 'Parcelados e recorrentes')).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByText('Mercado')).toHaveCount(0);
});
