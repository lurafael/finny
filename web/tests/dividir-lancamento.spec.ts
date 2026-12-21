import { expect, test, type Page, type Route } from '@playwright/test';

// Os casos levam o número do critério no plano da Spec 05.
const dinheiro = (centavos: number) => ({
  decimal: (centavos / 100).toFixed(2),
  formatado: `R$ ${(centavos / 100).toFixed(2).replace('.', ',')}`,
});
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Gabi' };
const mae = { id: 'b0000000-0000-0000-0000-000000000002', nome: 'Mãe' };
const pessoas = [voce, gabi, mae];
const nome = (id: string) => pessoas.find(pessoa => pessoa.id === id)!.nome;

interface Compra {
  id: string; descricao: string; centavos: number; versao: number; dono: string;
  partes?: { primeiro: string; segundo: string; primeira: number };
}

/** Guarda as compras como o servidor e devolve a fatura calculada a partir delas. */
class Servidor {
  compras: Compra[] = [
    { id: 'plano', descricao: 'Plano de celular', centavos: 10000, versao: 0, dono: voce.id },
    { id: 'mercado', descricao: 'Mercado', centavos: 10001, versao: 0, dono: voce.id },
    { id: 'bala', descricao: 'Bala', centavos: 1, versao: 0, dono: voce.id },
  ];
  pedidos: Record<string, unknown>[] = [];
  /** Troca a resposta da próxima escrita. Devolve falso para seguir o caminho normal. */
  intervir?: (route: Route, gravar: () => void) => Promise<boolean>;

  compra(id: string) { return this.compras.find(item => item.id === id)!; }

  fatura(busca = '') {
    const linhas = this.compras.map(({ id, descricao, centavos, versao, dono, partes }) => ({
      id, descricao, centavos, data: '18/12/2026', tipo: 'Compra do mês', valor: dinheiro(centavos),
      responsavel: partes ? `${nome(partes.primeiro)} e ${nome(partes.segundo)}` : nome(dono),
      atribuicao: partes ? null : { responsavelId: dono, versao },
      divisao: partes ? { versao, categoria: 'Compras do mês', partes: [
        { responsavelId: partes.primeiro, nome: nome(partes.primeiro), valor: dinheiro(partes.primeira) },
        { responsavelId: partes.segundo, nome: nome(partes.segundo), valor: dinheiro(centavos - partes.primeira) }] } : null,
    }));
    const visiveis = linhas.filter(linha => linha.descricao.toLowerCase().includes(busca.toLowerCase()));
    const soma = (lista: typeof linhas) => lista.reduce((total, item) => total + item.centavos, 0);
    const coluna = (centavos: number) => [{ nome: 'Compras do mês', valor: dinheiro(centavos) }];
    const cabe = (id: string) => this.compras.reduce((total, { centavos, dono, partes }) => total + (partes
      ? (partes.primeiro === id ? partes.primeira : partes.segundo === id ? centavos - partes.primeira : 0)
      : dono === id ? centavos : 0), 0);
    return {
      situacao: 'completa', vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026',
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
      cobertura: [{ origem: 'Itaú', situacao: 'completa', motivo: null }],
      total: dinheiro(soma(linhas)), categorias: coluna(soma(linhas)), responsaveis: pessoas,
      totaisPorResponsavel: pessoas.filter(pessoa => pessoa === voce || cabe(pessoa.id))
        .map(responsavel => ({ responsavel, categorias: coluna(cabe(responsavel.id)), valor: dinheiro(cabe(responsavel.id)) })),
      revisao: { quantidadeTotal: linhas.length, quantidadeVisivel: visiveis.length, subtotalVisivel: dinheiro(soma(visiveis)),
        categorias: [{ chave: 'compras-do-mes', nome: 'Compras do mês', quantidade: linhas.length }] },
      cartoes: visiveis.length ? [{ id: 'cartao-1', nome: 'Itaú •• 2345', bandeira: 'Mastercard', subtotal: dinheiro(soma(linhas)),
        subtotalVisivel: dinheiro(soma(visiveis)), quantidadeTotal: linhas.length, quantidadeVisivel: visiveis.length,
        situacao: 'completa', vencimentoExibicao: null, lancamentos: visiveis }] : [],
    };
  }

  async instalar(page: Page) {
    await page.route('**/api/auth/sessao', route => route.fulfill({
      json: { estado: 'autenticada', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
    await page.route('**/api/faturas/aberta*', route => route.fulfill({
      json: this.fatura(new URL(route.request().url()).searchParams.get('busca') ?? '') }));
    await page.route('**/lancamentos/*/divisao{,/desfazer}', async route => {
      const url = route.request().url();
      const desfazer = url.endsWith('/desfazer');
      const compra = this.compra(url.split('/lancamentos/')[1].split('/')[0]);
      const pedido = route.request().postDataJSON();
      this.pedidos.push(pedido);
      const gravar = () => {
        compra.versao++;
        compra.partes = desfazer ? undefined
          : { primeiro: pedido.primeiroResponsavelId, segundo: pedido.segundoResponsavelId, primeira: pedido.primeiraParteCentavos };
      };
      const intervir = this.intervir;
      this.intervir = undefined;
      if (await intervir?.(route, gravar)) return;
      if (pedido.versao !== compra.versao || pedido.valorDoLancamentoCentavos !== compra.centavos)
        return route.fulfill({ status: 409 });
      gravar();
      return route.fulfill({ json: { versaoConfirmada: compra.versao, fatura: this.fatura() } });
    });
    await page.goto('/');
  }
}

const controle = (page: Page, compra = 'Plano de celular') => page.getByRole('button', { name: `Responsável por ${compra}` });
const total = (page: Page, pessoa: string, valor: string) =>
  expect(page.getByRole('region', { name: 'Totais' }).getByRole('row', { name: `${pessoa} ${valor} ${valor}` })).toBeVisible();
const janela = (page: Page) => page.getByRole('dialog', { name: 'Editar divisão' });
const valor = (page: Page) => janela(page).getByLabel('Valor', { exact: true });
const aviso = (page: Page) => page.locator('.aviso-gravacao');
const dividida = { primeiro: voce.id, segundo: gabi.id, primeira: 5000 };

async function abrirJanela(page: Page) {
  await controle(page).click();
  await page.getByRole('menuitem', { name: 'Editar divisão' }).click();
  await expect(janela(page)).toBeVisible();
}

/** Um servidor em que o plano de R$ 100,00 já está dividido ao meio, na versão 1. */
async function comDivisao(page: Page) {
  const servidor = new Servidor();
  Object.assign(servidor.compra('plano'), { versao: 1, partes: { ...dividida } });
  await servidor.instalar(page);
  return servidor;
}

test('DIV-01 DIV-02 DIV-04 dividir R$ 100,01, ajustar, recarregar e desfazer', async ({ page }) => {
  const servidor = new Servidor();
  servidor.compra('mercado').dono = mae.id;
  await servidor.instalar(page);
  await controle(page, 'Mercado').click();
  await expect(page.getByRole('menuitem')).toHaveText(['Dividir com Você', 'Dividir com Gabi', 'Adicionar responsável']);
  await page.getByRole('menuitem', { name: 'Dividir com Gabi' }).click();
  await expect(controle(page, 'Mercado')).toHaveText('Mãe e Gabi');
  await expect(controle(page, 'Mercado')).toBeFocused();
  await expect(aviso(page)).toContainText('Mercado: dividida com Gabi');
  await total(page, 'Mãe', 'R$ 50,01');
  await total(page, 'Gabi', 'R$ 50,00');

  await controle(page, 'Mercado').click();
  await page.getByRole('menuitem', { name: 'Editar divisão' }).click();
  await valor(page).fill('70,01');
  await janela(page).getByRole('button', { name: 'Aplicar' }).click();
  await total(page, 'Mãe', 'R$ 70,01');
  await page.reload();
  await total(page, 'Gabi', 'R$ 30,00');
  await controle(page, 'Mercado').click();
  await page.getByRole('menuitem', { name: 'Desfazer divisão' }).click();
  await expect(controle(page, 'Mercado')).toHaveText('Mãe');
  await expect(aviso(page)).toContainText('Divisão desfeita. Mercado voltou para Mãe');
  await total(page, 'Mãe', 'R$ 100,01');
  expect(servidor.pedidos.map(pedido => pedido.versao)).toEqual([0, 1, 2]);
});

test('DIV-01 uma compra de R$ 0,01 só aceita atribuição integral', async ({ page }) => {
  await new Servidor().instalar(page);
  await controle(page, 'Bala').click();
  await expect(page.getByRole('menuitemradio')).toHaveText(['Você', 'Gabi', 'Mãe']);
  await expect(page.getByRole('menuitem')).toHaveText(['Adicionar responsável']);
});

test('DIV-03 o menu da compra dividida mostra as partes e as duas ações, também pelo teclado', async ({ page }) => {
  await comDivisao(page);
  await controle(page).press('Enter');
  const menu = page.getByRole('menu', { name: 'Divisão de Plano de celular' });
  await expect(menu.locator('.menu-partes > div')).toHaveText(['VocêR$ 50,00', 'GabiR$ 50,00']);
  await expect(menu.getByRole('menuitem')).toHaveText(['Editar divisão', 'Desfazer divisão']);
  await expect(menu.getByRole('menuitemradio')).toHaveCount(0);
  await expect(menu.getByRole('menuitem', { name: 'Editar divisão' })).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await expect(menu.getByRole('menuitem', { name: 'Desfazer divisão' })).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(controle(page)).toBeFocused();
});

test('DIV-05 cancelar, fechar ou Escape descarta o rascunho e devolve o foco', async ({ page }) => {
  const servidor = await comDivisao(page);
  for (const sair of [() => janela(page).getByRole('button', { name: 'Cancelar' }).click(),
    () => janela(page).getByRole('button', { name: 'Fechar' }).click(), () => page.keyboard.press('Escape')]) {
    await abrirJanela(page);
    await expect(janela(page)).toContainText('Itaú •• 2345 · Compra do mês');
    await expect(janela(page)).toContainText('As duas partes entram em Compras do mês.');
    await expect(valor(page)).toBeFocused();
    await expect(valor(page)).toHaveValue('50,00');
    await valor(page).fill('12,34');
    await expect(janela(page).getByLabel('Valor restante')).toHaveValue('87,66');
    await sair();
    await expect(janela(page)).toHaveCount(0);
    await expect(controle(page)).toBeFocused();
  }
  expect(servidor.pedidos).toEqual([]);
});

test('DIV-06 aplicar R$ 60,00 avisa e o desfazer do aviso volta às partes anteriores', async ({ page }) => {
  const servidor = await comDivisao(page);
  await abrirJanela(page);
  await valor(page).fill('60');
  await valor(page).press('Enter');
  await expect(aviso(page)).toContainText('Divisão salva');
  await total(page, 'Gabi', 'R$ 40,00');
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  await total(page, 'Gabi', 'R$ 50,00');
  await expect(controle(page)).toBeFocused();
  expect(servidor.pedidos).toEqual([
    { versao: 1, valorDoLancamentoCentavos: 10000, primeiroResponsavelId: voce.id, segundoResponsavelId: gabi.id, primeiraParteCentavos: 6000 },
    { versao: 2, valorDoLancamentoCentavos: 10000, primeiroResponsavelId: voce.id, segundoResponsavelId: gabi.id, primeiraParteCentavos: 5000 },
  ]);
});

test('DIV-06 o desfazer do aviso não passa por cima de outra aba', async ({ page }) => {
  const servidor = await comDivisao(page);
  await abrirJanela(page);
  await valor(page).fill('60');
  await valor(page).press('Enter');
  await expect(aviso(page)).toContainText('Divisão salva');
  Object.assign(servidor.compra('plano'), { versao: 3, partes: { ...dividida, primeira: 1000 } });
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  await expect(page.getByRole('alert')).toHaveText('A compra mudou. Revise a compra e tente de novo.');
  await total(page, 'Gabi', 'R$ 90,00');
});

test('DIV-06 o aviso perde o desfazer quando a Geral conhece uma versão mais nova', async ({ page }) => {
  const servidor = await comDivisao(page);
  await abrirJanela(page);
  await valor(page).fill('60');
  await valor(page).press('Enter');
  await expect(aviso(page).getByRole('button', { name: 'Desfazer' })).toBeVisible();
  Object.assign(servidor.compra('plano'), { versao: 3, partes: { ...dividida, primeira: 1000 } });
  await page.getByRole('searchbox').fill('plano');
  await total(page, 'Gabi', 'R$ 90,00');
  await expect(aviso(page).getByRole('button')).toHaveCount(0);
});

test('DIV-06 o aviso some depois do tempo de leitura', async ({ page }) => {
  await page.clock.install();
  await comDivisao(page);
  await controle(page).click();
  await page.getByRole('menuitem', { name: 'Desfazer divisão' }).click();
  await expect(aviso(page)).toContainText('Divisão desfeita');
  await page.mouse.move(0, 0);
  await page.clock.fastForward(9_500);
  await expect(aviso(page)).toHaveCount(0);
});

test('DIV-07 valores e pessoas inválidos mostram o motivo e impedem a gravação', async ({ page }) => {
  const servidor = await comDivisao(page);
  await abrirJanela(page);
  for (const invalido of ['', '0', '0,00', '-5', '100', '120,00', '10,001', '1.0', 'abc']) {
    await valor(page).fill(invalido);
    await expect(valor(page)).toHaveAccessibleDescription('Informe um valor entre R$ 0,01 e R$ 99,99.');
    await expect(janela(page).getByLabel('Valor restante')).toHaveValue('');
    await janela(page).getByRole('button', { name: 'Aplicar' }).click();
    await expect(valor(page)).toBeFocused();
  }
  await janela(page).getByRole('button', { name: 'Metade para cada' }).click();
  await expect(valor(page)).toHaveValue('50,00');
  await janela(page).getByLabel('Outra parte com').selectOption('Você');
  await expect(janela(page).getByLabel('Outra parte com')).toHaveAccessibleDescription('Escolha duas pessoas diferentes.');
  await janela(page).getByRole('button', { name: 'Aplicar' }).click();
  await expect(janela(page)).toBeVisible();
  expect(servidor.pedidos).toEqual([]);

  await janela(page).getByLabel('Uma parte com').selectOption('Mãe');
  await valor(page).fill('99,99');
  await janela(page).getByRole('button', { name: 'Aplicar' }).click();
  await expect(controle(page)).toHaveText('Mãe e Você');
  await total(page, 'Mãe', 'R$ 99,99');
});

test('DIV-08 enquanto salva, mostra o andamento, mantém Totais e não reenvia', async ({ page }) => {
  const servidor = await comDivisao(page);
  let responder = () => {};
  const espera = new Promise<void>(resolve => { responder = resolve; });
  servidor.intervir = async () => { await espera; return false; };
  await abrirJanela(page);
  await valor(page).fill('60');
  await valor(page).press('Enter');
  await expect(controle(page).getByText('Salvando…')).toBeVisible();
  await total(page, 'Gabi', 'R$ 50,00');
  await controle(page).click({ force: true });
  await expect(page.getByRole('menu')).toHaveCount(0);
  responder();
  await total(page, 'Gabi', 'R$ 40,00');
  expect(servidor.pedidos).toHaveLength(1);
});

test('DIV-08 a falha mostra as partes confirmadas, guarda o rascunho e tenta de novo', async ({ page }) => {
  const servidor = await comDivisao(page);
  servidor.intervir = async route => { await route.fulfill({ status: 500 }); return true; };
  await abrirJanela(page);
  await valor(page).fill('60');
  await valor(page).press('Enter');
  await expect(page.getByRole('alert')).toContainText('A edição não foi salva. Plano de celular continua em R$ 50,00 para Você ' +
    'e R$ 50,00 para Gabi. A divisão de R$ 60,00 e R$ 40,00 está guardada para tentar de novo.');
  await expect(page.getByRole('alert')).toBeInViewport({ ratio: 1 });
  await page.getByRole('button', { name: 'Tentar de novo' }).click();
  await total(page, 'Gabi', 'R$ 40,00');
  await expect(page.getByRole('alert')).toHaveCount(0);
  expect(servidor.pedidos[1]).toEqual(servidor.pedidos[0]);
});

test('DIV-09 o conflito relê a fatura e pede revisão', async ({ page }) => {
  const servidor = await comDivisao(page);
  await abrirJanela(page);
  Object.assign(servidor.compra('plano'), { versao: 2, partes: { ...dividida, primeira: 1000 } });
  await valor(page).fill('60');
  await valor(page).press('Enter');
  await expect(page.getByRole('alert')).toHaveText('A compra mudou. Revise a compra e tente de novo.');
  await total(page, 'Gabi', 'R$ 90,00');
});

test('DIV-11 a resposta perdida é resolvida pela consulta, sem oferecer o desfazer do aviso', async ({ page }) => {
  const servidor = await comDivisao(page);
  servidor.intervir = async (route, gravar) => { gravar(); await route.abort(); return true; };
  await abrirJanela(page);
  await valor(page).fill('60');
  await valor(page).press('Enter');
  await total(page, 'Gabi', 'R$ 40,00');
  await expect(page.getByRole('alert')).toHaveCount(0);
  await expect(aviso(page)).toHaveCount(0);

  // Sem resposta e sem mudança visível, a gravação ainda pode chegar.
  servidor.intervir = async route => { await route.abort(); return true; };
  await controle(page).click();
  await page.getByRole('menuitem', { name: 'Desfazer divisão' }).click();
  await expect(page.getByRole('alert')).toHaveText('Não deu para confirmar a alteração.');
  await page.getByRole('button', { name: 'Repetir alteração' }).click();
  await expect(controle(page)).toHaveText('Você');
});

test('DIV-12 em 375 px, por toque e com a busca ativa, dividir reaplica o filtro', async ({ browser }) => {
  const contexto = await browser.newContext({ viewport: { width: 375, height: 844 }, hasTouch: true, baseURL: 'http://127.0.0.1:4193' });
  const page = await contexto.newPage();
  await new Servidor().instalar(page);
  await page.getByRole('searchbox').fill('plano');
  const situacao = page.getByText('Mostrando 1 de 3 lançamentos · subtotal visível R$ 100,00');
  await expect(situacao).toBeVisible();
  await controle(page).tap();
  await page.getByRole('menuitem', { name: 'Dividir com Gabi' }).tap();
  await expect(controle(page)).toHaveText('Você e Gabi');
  await expect(situacao).toBeVisible();
  await expect(page.getByText('Mercado')).toHaveCount(0);
  await controle(page).tap();
  await page.getByRole('menuitem', { name: 'Editar divisão' }).tap();
  const caixa = (await janela(page).boundingBox())!;
  expect(caixa.x).toBeGreaterThanOrEqual(0);
  expect(caixa.x + caixa.width).toBeLessThanOrEqual(375);
  expect(caixa.y + caixa.height).toBeLessThanOrEqual(844);
  await valor(page).fill('60');
  await janela(page).getByRole('button', { name: 'Aplicar' }).tap();
  await expect(page.getByRole('region', { name: 'Totais' }).getByRole('row', { name: /^Gabi/ })).toContainText('R$ 40,00');
  await expect(situacao).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(375);
  await contexto.close();
});

test('DIV a edição local não renderiza cartões nem Totais', async ({ page }) => {
  // Conta os componentes que trabalharam em cada commit do React, no modo de desenvolvimento.
  await page.addInitScript(() => {
    const contagem: Record<string, number> = {};
    const visitar = (fibra: any) => {
      for (let atual = fibra; atual; atual = atual.sibling) {
        const tipo = atual.type?.type ?? atual.type;
        if (typeof tipo === 'function' && atual.flags & 1) {
          // O Vite numera os componentes com memo.
          const nome = tipo.name.replace(/\d+$/, '');
          contagem[nome] = (contagem[nome] ?? 0) + 1;
        }
        if (!atual.alternate || atual.child !== atual.alternate.child) visitar(atual.child);
      }
    };
    Object.assign(window, { contagem, __REACT_DEVTOOLS_GLOBAL_HOOK__: {
      supportsFiber: true, renderers: new Map(), inject: () => 1, onCommitFiberUnmount() {}, onPostCommitFiberRoot() {},
      onCommitFiberRoot: (_: number, raiz: any) => visitar(raiz.current),
    } });
  });
  await comDivisao(page);
  await expect(controle(page)).toBeVisible();
  const zerar = () => page.evaluate(() => { const { contagem } = window as any; for (const item in contagem) delete contagem[item]; });
  const contagem = () => page.evaluate(() => (window as any).contagem as Record<string, number>);
  expect((await contagem()).CartaoDaFatura).toBeGreaterThan(0);
  await zerar();
  await abrirJanela(page);
  await valor(page).fill('60');
  await valor(page).fill('61,50');
  const local = await contagem();
  expect(local.JanelaDaDivisao).toBeGreaterThan(0);
  expect(Object.keys(local).filter(item => ['Geral', 'Totais', 'CartaoDaFatura', 'LinhaDoLancamento'].includes(item))).toEqual([]);
});
