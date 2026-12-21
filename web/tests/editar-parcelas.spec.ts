import { expect, test, type Page, type Route } from '@playwright/test';
import { contarRenderizacoes } from './renderizacoes';

// Os casos levam o número do critério no plano da Spec 06.
const dinheiro = (centavos: number) => ({
  decimal: (centavos / 100).toFixed(2), formatado: `R$ ${(centavos / 100).toFixed(2).replace('.', ',')}`,
});
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Gabi' };

interface Parcela { id: string; numero: number; mes: string; centavos: number; dono: string; versao: number }

/** Uma compra com a parcela 4/10 em dezembro e a 5/10 já importada em janeiro. */
class Servidor {
  pessoas = [voce, gabi];
  parcelas: Parcela[] = [
    { id: 'p4', numero: 4, mes: 'Dezembro de 2026', centavos: 32000, dono: voce.id, versao: 0 },
    { id: 'p5', numero: 5, mes: 'Janeiro de 2027', centavos: 32001, dono: voce.id, versao: 0 },
  ];
  confirmadas = new Map<string, number>();
  previas: Record<string, unknown>[] = [];
  confirmacoes: { operacaoId: string; retrato: string; mesmaCompra: boolean }[] = [];
  individuais: unknown[] = [];
  intervirNaPrevia?: (route: Route) => Promise<unknown>;
  intervir?: (route: Route, gravar: () => void) => Promise<unknown>;

  nome(id: string) { return this.pessoas.find(pessoa => pessoa.id === id)!.nome; }
  retrato() { return this.parcelas.map(item => item.versao).join('-'); }

  fatura(busca = '') {
    const [p4] = this.parcelas;
    const linhas = [
      { id: 'p4', descricao: 'Notebook', data: 'Compra 08/09/2026', tipo: 'Parcela 4/10', valor: dinheiro(p4.centavos),
        responsavel: this.nome(p4.dono), atribuicao: { responsavelId: p4.dono, versao: p4.versao }, parcelamento: { numero: 4, total: 10 } },
      { id: 'mercado', descricao: 'Mercado', data: '18/12/2026', tipo: 'Compra do mês', valor: dinheiro(1000),
        responsavel: 'Você', atribuicao: { responsavelId: voce.id, versao: 0 }, parcelamento: null },
    ];
    const visiveis = linhas.filter(linha => linha.descricao.toLowerCase().includes(busca.toLowerCase()));
    const total = dinheiro(33000);
    const cabe = (id: string) => dinheiro((p4.dono === id ? p4.centavos : 0) + (id === voce.id ? 1000 : 0));
    return {
      situacao: 'completa', vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026',
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
      cobertura: [], total, categorias: [], responsaveis: this.pessoas,
      totaisPorResponsavel: this.pessoas.map(responsavel => ({ responsavel, categorias: [], valor: cabe(responsavel.id) })),
      revisao: { quantidadeTotal: 2, quantidadeVisivel: visiveis.length, subtotalVisivel: total, categorias: [] },
      cartoes: visiveis.length ? [{ id: 'c', nome: 'Itaú •• 2345', bandeira: null, subtotal: total, subtotalVisivel: total,
        quantidadeTotal: 2, quantidadeVisivel: visiveis.length, situacao: 'completa', vencimentoExibicao: null, lancamentos: visiveis }] : [],
    };
  }

  async instalar(page: Page) {
    await page.route('**/api/auth/sessao', route => route.fulfill({
      json: { estado: 'autenticada', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
    await page.route('**/api/faturas/aberta*', route => route.fulfill({
      json: this.fatura(new URL(route.request().url()).searchParams.get('busca') ?? '') }));
    await page.route('**/lancamentos/*/atribuicao', route => {
      const pedido = route.request().postDataJSON();
      this.individuais.push(pedido);
      Object.assign(this.parcelas[0], { dono: pedido.responsavelId, versao: this.parcelas[0].versao + 1 });
      return route.fulfill({ json: this.fatura() });
    });
    await page.route('**/lancamentos/*/parcelas/previa', async route => {
      const { responsavelId, nome } = route.request().postDataJSON();
      this.previas.push({ responsavelId, nome });
      const intervir = this.intervirNaPrevia;
      this.intervirNaPrevia = undefined;
      if (intervir) return intervir(route);
      const parcelas = this.parcelas.map(({ id, numero, mes, centavos, dono, versao }) => ({
        id, numero, ciclo: mes, vencimento: mes, valor: dinheiro(centavos), versao, responsavelAtual: this.nome(dono),
        responsavelProposto: nome ?? this.nome(responsavelId), altera: dono !== responsavelId }));
      return route.fulfill({ json: { cartao: 'Itaú •• 2345', loja: 'Notebook', dataCompra: '08/09/2026', totalParcelas: 10, parcelas,
        excluidas: [
          { numero: 3, situacao: 'fechada', vencimento: 'Novembro de 2026', motivo: 'Fatura fechada' },
          ...[6, 7].map(numero => ({ numero, situacao: 'ausente', vencimento: null, motivo: 'Não importada' }))],
        quantidadeAAlterar: parcelas.filter(item => item.altera).length, retrato: this.retrato() } });
    });
    await page.route('**/lancamentos/*/parcelas', async route => {
      const pedido = route.request().postDataJSON();
      this.confirmacoes.push(pedido);
      const gravar = () => {
        const { responsavelId, nome } = pedido.edicao;
        const destino = responsavelId ?? 'nova';
        if (nome) this.pessoas = [...this.pessoas, { id: destino, nome }];
        const alteradas = this.parcelas.filter(item => item.dono !== destino);
        alteradas.forEach(item => Object.assign(item, { dono: destino, versao: item.versao + 1 }));
        this.confirmadas.set(pedido.operacaoId, alteradas.length);
      };
      const intervir = this.intervir;
      this.intervir = undefined;
      if (intervir) return intervir(route, gravar);
      if (!this.confirmadas.has(pedido.operacaoId)) {
        if (pedido.retrato !== this.retrato()) return conflito(route, 'As parcelas mudaram desde a conferência. Confira de novo.');
        gravar();
      }
      return route.fulfill({ json: { operacaoId: pedido.operacaoId, estado: 'confirmada',
        quantidadeAlterada: this.confirmadas.get(pedido.operacaoId), fatura: this.fatura() } });
    });
    await page.goto('/');
  }
}

const conflito = (route: Route, detail: string) =>
  route.fulfill({ status: 409, contentType: 'application/problem+json', json: { status: 409, detail } });
const controle = (page: Page, compra = 'Notebook') => page.getByRole('button', { name: `Responsável por ${compra}` });
const janela = (page: Page) => page.getByRole('dialog', { name: 'Atribuir todas as parcelas' });
const caixa = (page: Page) => janela(page).getByRole('checkbox');
const aviso = (page: Page) => page.locator('.aviso-gravacao');
const botao = (page: Page, name: string) => janela(page).getByRole('button', { name });

async function escolher(page: Page, pessoa = 'Gabi') {
  await controle(page).click();
  await page.getByRole('menuitemradio', { name: pessoa }).click();
}

async function abrirJanela(page: Page, pessoa?: string) {
  await escolher(page, pessoa);
  await page.getByRole('menuitem', { name: 'Todas as parcelas' }).click();
  await expect(janela(page)).toBeVisible();
}

async function confirmar(page: Page) {
  await caixa(page).check();
  await botao(page, 'Atribuir 2 parcelas').click();
}

async function instalar(page: Page) {
  const servidor = new Servidor();
  await servidor.instalar(page);
  return servidor;
}

test('PAR-01 o seletor aparece antes de gravar, com teclado, Voltar e Escape', async ({ page }) => {
  const servidor = await instalar(page);
  await escolher(page);
  const menu = page.getByRole('menu', { name: 'Atribuir a Gabi: escolher parcelas' });
  await expect(menu).toContainText('Notebook · Parcela 4/10 de R$ 320,00');
  await expect(menu.getByRole('menuitem')).toHaveText(['Só esta parcela', 'Todas as parcelas', 'Voltar']);
  await expect(menu.getByRole('menuitem', { name: 'Só esta parcela' })).toBeFocused();
  await page.keyboard.press('End');
  await page.keyboard.press('Enter');
  await expect(page.getByRole('menuitemradio', { name: 'Você' })).toBeFocused();
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await page.keyboard.press('Escape');
  await expect(controle(page)).toBeFocused();
  await expect(controle(page)).toHaveText('Você');
  await escolher(page);
  await page.getByRole('heading', { name: 'Totais' }).click();
  await expect(menu).toHaveCount(0);
  expect([servidor.previas, servidor.individuais]).toEqual([[], []]);
});

test('PAR-02 Só esta parcela usa a edição individual, e a compra avulsa não mostra o seletor', async ({ page }) => {
  const servidor = await instalar(page);
  await escolher(page);
  await page.getByRole('menuitem', { name: 'Só esta parcela' }).click();
  await expect(controle(page)).toHaveText('Gabi');
  expect(servidor.individuais).toEqual([{ versao: 0, responsavelId: gabi.id }]);
  expect(servidor.parcelas[1].dono).toBe(voce.id);
  await controle(page, 'Mercado').click();
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await expect.poll(() => servidor.individuais.length).toBe(2);
  expect(servidor.previas).toEqual([]);
});

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`PAR-04 PAR-05 PAR-11 confere e atribui as duas parcelas mantendo a busca em ${largura}`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = await instalar(page);
    await page.getByRole('searchbox').fill('note');
    await expect(page.getByText('Mostrando 1 de 2 lançamentos')).toBeVisible();
    await escolher(page);
    if (process.env.CAPTURAS) await page.screenshot({ path: `${process.env.CAPTURAS}/alcance-${largura}.png` });
    await page.getByRole('menuitem', { name: 'Todas as parcelas' }).click();
    await expect(janela(page)).toContainText('Itaú •• 2345 · Compra em 08/09/2026');
    await expect(janela(page).locator('tbody tr')).toHaveText([
      /4\/10Dezembro de 2026Você → GabiR\$ 320,00/, /5\/10Janeiro de 2027Você → GabiR\$ 320,01/]);
    await expect(janela(page).getByRole('listitem')).toHaveText(['Fatura fechada: 3/10 (Novembro de 2026)', 'Não importada: 6/10, 7/10']);
    await expect(caixa(page)).toBeFocused();
    await expect(botao(page, 'Atribuir 2 parcelas')).toBeDisabled();
    await page.keyboard.press('Space');
    if (process.env.CAPTURAS) await page.screenshot({ path: `${process.env.CAPTURAS}/previa-${largura}.png` });
    expect(await janela(page).evaluate(item => item.scrollWidth <= item.clientWidth)).toBe(true);
    await page.keyboard.press('Enter');
    await expect(aviso(page)).toHaveText('2 parcelas atribuídas a Gabi');
    await expect(janela(page)).toHaveCount(0);
    await expect(controle(page)).toHaveText('Gabi');
    await expect(controle(page)).toBeFocused();
    await expect(page.getByRole('searchbox')).toHaveValue('note');
    await expect(controle(page, 'Mercado')).toHaveCount(0);
    await expect(page.getByRole('region', { name: 'Totais' }).getByRole('row', { name: /^Gabi/ })).toContainText('R$ 320,00');
    expect(servidor.parcelas.map(item => item.dono)).toEqual([gabi.id, gabi.id]);
    expect(servidor.confirmacoes).toHaveLength(1);
    expect(servidor.confirmacoes[0]).toMatchObject({ mesmaCompra: true, retrato: '0-0' });
  });

test('PAR-01 cancelar, fechar ou Escape na janela não grava e devolve o foco', async ({ page }) => {
  const servidor = await instalar(page);
  for (const sair of [() => botao(page, 'Cancelar').click(), () => botao(page, 'Fechar').click(), () => page.keyboard.press('Escape')]) {
    await abrirJanela(page);
    await expect(caixa(page)).toBeFocused();
    await sair();
    await expect(janela(page)).toHaveCount(0);
    await expect(controle(page)).toBeFocused();
  }
  expect(servidor.confirmacoes).toEqual([]);
});

test('PAR-03 a recusa explica o motivo e mantém Só esta parcela', async ({ page }) => {
  const servidor = await instalar(page);
  servidor.intervirNaPrevia = route => conflito(route, 'Há mais de uma cobrança com o mesmo número de parcela.');
  await abrirJanela(page);
  await expect(janela(page).getByRole('alert')).toContainText('mesmo número de parcela');
  await botao(page, 'Só esta parcela').click();
  await expect(controle(page)).toHaveText('Gabi');
  expect(servidor.individuais).toHaveLength(1);
});

test('PAR-04 a prévia sem resposta pode ser repetida', async ({ page }) => {
  const servidor = await instalar(page);
  servidor.intervirNaPrevia = route => route.abort();
  await abrirJanela(page);
  await expect(janela(page).getByRole('alert')).toContainText('Nada foi alterado');
  await botao(page, 'Conferir de novo').click();
  await expect(caixa(page)).toBeVisible();
});

test('PAR-05 o nome novo passa pelo alcance, e a recusa volta ao campo', async ({ page }) => {
  const servidor = await instalar(page);
  servidor.intervirNaPrevia = route => route.fulfill({ status: 400, json: { errors: { nome: ['Digite um nome.'] } } });
  await controle(page).click();
  await page.getByRole('menuitem', { name: 'Adicionar responsável' }).click();
  await page.getByLabel('Nome').fill('Bia');
  await page.keyboard.press('Enter');
  await page.getByRole('menuitem', { name: 'Voltar' }).click();
  await expect(page.getByLabel('Nome')).toHaveValue('Bia');
  await page.keyboard.press('Enter');
  await page.getByRole('menuitem', { name: 'Todas as parcelas' }).click();
  await expect(page.getByRole('alert')).toHaveText('Digite um nome.');
  await expect(page.getByLabel('Nome')).toBeFocused();
  await page.keyboard.press('Enter');
  await page.getByRole('menuitem', { name: 'Todas as parcelas' }).click();
  await confirmar(page);
  await expect(aviso(page)).toHaveText('2 parcelas atribuídas a Bia');
  await expect(controle(page)).toHaveText('Bia');
});

test('PAR-08 mostra o salvamento, impede sair e confirmar de novo e avisa quando nada muda', async ({ page }) => {
  const servidor = await instalar(page);
  let liberar = () => {};
  const espera = new Promise<void>(resolver => { liberar = resolver; });
  servidor.intervir = async (route, gravar) => {
    await espera;
    gravar();
    return route.fulfill({ json: { operacaoId: 'x', estado: 'confirmada', quantidadeAlterada: 2, fatura: servidor.fatura() } });
  };
  await abrirJanela(page);
  await confirmar(page);
  await expect(botao(page, 'Salvando…')).toBeDisabled();
  await expect(botao(page, 'Cancelar')).toBeDisabled();
  await page.keyboard.press('Escape');
  await page.keyboard.press('Escape');
  await expect(janela(page)).toBeVisible();
  liberar();
  await expect(aviso(page)).toBeVisible();
  expect(servidor.confirmacoes).toHaveLength(1);

  await abrirJanela(page);
  await expect(janela(page)).toContainText('As parcelas já estão com Gabi');
  await expect(caixa(page)).toHaveCount(0);
  await expect(janela(page).getByRole('button', { name: /^Atribuir/ })).toHaveCount(0);
});

test('PAR-09 o conflito não reaplica e exige nova conferência', async ({ page }) => {
  const servidor = await instalar(page);
  await abrirJanela(page);
  await expect(caixa(page)).toBeVisible();
  servidor.parcelas[1].versao = 1;
  await confirmar(page);
  await expect(janela(page).getByRole('alert')).toContainText('As parcelas mudaram');
  expect(servidor.parcelas[0].dono).toBe(voce.id);
  await botao(page, 'Conferir de novo').click();
  await expect(caixa(page)).not.toBeChecked();
  await confirmar(page);
  await expect(aviso(page)).toBeVisible();
  const [primeira, segunda] = servidor.confirmacoes;
  expect(segunda.operacaoId).not.toBe(primeira.operacaoId);
});

test('PAR-10 a resposta perdida é recuperada com o mesmo pedido', async ({ page }) => {
  const servidor = await instalar(page);
  servidor.intervir = (route, gravar) => { gravar(); return route.abort(); };
  await abrirJanela(page);
  await confirmar(page);
  await expect(janela(page).getByRole('alert')).toContainText('Não deu para confirmar a alteração');
  await botao(page, 'Tentar de novo').click();
  await expect(aviso(page)).toHaveText('2 parcelas atribuídas a Gabi');
  expect(servidor.confirmacoes[1]).toEqual(servidor.confirmacoes[0]);
  expect(servidor.parcelas.map(item => item.versao)).toEqual([1, 1]);
});

test('PAR-10 desistir de um pedido sem resposta mostra o estado salvo', async ({ page }) => {
  const servidor = await instalar(page);
  servidor.intervir = (route, gravar) => { gravar(); return route.abort(); };
  await abrirJanela(page);
  await confirmar(page);
  await expect(janela(page).getByRole('alert')).toBeVisible();
  await botao(page, 'Cancelar').click();
  await expect(controle(page)).toHaveText('Gabi');
});

test('PAR-09 sair depois do conflito mostra o que outra aba gravou', async ({ page }) => {
  const servidor = await instalar(page);
  await abrirJanela(page);
  await expect(caixa(page)).toBeVisible();
  Object.assign(servidor.parcelas[0], { dono: gabi.id, versao: 1 });
  await confirmar(page);
  await expect(janela(page).getByRole('alert')).toBeVisible();
  await botao(page, 'Cancelar').click();
  await expect(controle(page)).toHaveText('Gabi');
});

test('PAR abrir o seletor e conferir a lista não renderiza cartões nem Totais', async ({ page }) => {
  const { zerar, contagem } = await contarRenderizacoes(page);
  await instalar(page);
  await expect(controle(page)).toBeVisible();
  expect((await contagem()).CartaoDaFatura).toBeGreaterThan(0);
  await zerar();
  await abrirJanela(page);
  await caixa(page).check();
  const local = await contagem();
  expect(local.JanelaDasParcelas).toBeGreaterThan(0);
  expect(Object.keys(local).filter(item => ['Geral', 'Totais', 'CartaoDaFatura', 'LinhaDoLancamento'].includes(item))).toEqual([]);
});
