import { expect, test, type Page, type Route } from '@playwright/test';
import { agrupar, emBancos } from './grupos';
import { contarRenderizacoes } from './renderizacoes';

// Os casos levam o número do critério no plano da Spec 06.
const dinheiro = (centavos: number) => ({
  decimal: (centavos / 100).toFixed(2), formatado: `R$ ${(centavos / 100).toFixed(2).replace('.', ',')}`,
});
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Gabi' };

interface Parcela { id: string; numero: number; mes: string; centavos: number; dono: string; versao: number;
  partes?: { primeiro: string; segundo: string; primeira: number } }

/** Uma compra com a parcela 4/10 em dezembro e a 5/10 já importada em janeiro. */
class Servidor {
  pessoas = [voce, gabi];
  parcelas: Parcela[] = [
    { id: 'p4', numero: 4, mes: 'Dezembro de 2026', centavos: 32000, dono: voce.id, versao: 0 },
    { id: 'p5', numero: 5, mes: 'Janeiro de 2027', centavos: 32001, dono: voce.id, versao: 0 },
  ];
  confirmadas = new Map<string, { quantidade: number; anteriores: Parcela[]; desfeita?: boolean }>();
  desfazimentos = 0;
  intervirNoDesfazer?: (route: Route, desfazer: () => void) => Promise<unknown>;
  pedidos: { operacaoId: string; versao: number; edicao: Record<string, unknown> }[] = [];
  individuais: unknown[] = [];
  desfeitas: unknown[] = [];
  /** As parcelas foram divididas na mesma operação. */
  divididasJuntas = false;
  intervir?: (route: Route, gravar: () => void) => Promise<unknown>;

  nome(id: string) { return this.pessoas.find(pessoa => pessoa.id === id)!.nome; }
  partes({ dono, centavos, partes }: Parcela) {
    const parte = (id: string, valor: number) => ({ responsavelId: id, nome: this.nome(id), valor: dinheiro(valor) });
    return partes ? [parte(partes.primeiro, partes.primeira), parte(partes.segundo, centavos - partes.primeira)] : [parte(dono, centavos)];
  }

  /** A parcela depois da edição, pelas regras do servidor. */
  propor(item: Parcela, edicao: any): Parcela {
    const { primeiroResponsavelId: primeiro, segundoResponsavelId: segundo } = edicao;
    if (edicao.acao === 'atribuir') return { ...item, dono: edicao.responsavelId ?? 'nova', partes: undefined };
    return { ...item, partes: { primeiro, segundo, primeira: Math.ceil(item.centavos / 2) } };
  }

  fatura(busca = '') {
    const [p4] = this.parcelas;
    const linhas = [
      { id: 'p4', descricao: 'Notebook', data: 'Compra 08/09/2026', tipo: 'Parcela 4/10', valor: dinheiro(p4.centavos),
        responsavel: this.partes(p4).map(parte => parte.nome).join(' e '),
        atribuicao: p4.partes ? null : { responsavelId: p4.dono, versao: p4.versao },
        divisao: p4.partes ? { versao: p4.versao, categoria: 'Parcelados e recorrentes', partes: this.partes(p4) } : null, parcelamento: { numero: 4, total: 10 } },
      { id: 'mercado', descricao: 'Mercado', data: '18/12/2026', tipo: 'Compra do mês', valor: dinheiro(1000),
        responsavel: 'Você', atribuicao: { responsavelId: voce.id, versao: 0 }, parcelamento: null },
    ];
    const visiveis = linhas.filter(linha => linha.descricao.toLowerCase().includes(busca.toLowerCase()));
    const total = dinheiro(33000);
    const cabe = (id: string) => dinheiro(this.partes(p4).filter(parte => parte.responsavelId === id)
      .reduce((soma, parte) => soma + Math.round(Number(parte.valor.decimal) * 100), 0) + (id === voce.id ? 1000 : 0));
    return {
      situacao: 'completa', vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026',
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
      cobertura: [], total, categorias: [], responsaveis: this.pessoas,
      totaisPorResponsavel: this.pessoas.map(responsavel => ({ responsavel, categorias: [], valor: cabe(responsavel.id) })),
      revisao: { quantidadeTotal: 2, quantidadeVisivel: visiveis.length, subtotalVisivel: total, categorias: [] },
      ...emBancos(visiveis.length ? [{ id: 'c', nome: 'Itaú •• 2345', bandeira: null, subtotal: total, subtotalVisivel: total,
        quantidadeTotal: 2, quantidadeVisivel: visiveis.length, situacao: 'completa', vencimentoExibicao: null, ...agrupar(visiveis) }] : []),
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
    await page.route('**/lancamentos/*/divisao', route => {
      const pedido = route.request().postDataJSON();
      this.individuais.push(pedido);
      const [p4] = this.parcelas;
      const { primeiroResponsavelId: primeiro, segundoResponsavelId: segundo, primeiraParteCentavos: primeira } = pedido;
      Object.assign(p4, { versao: p4.versao + 1, partes: { primeiro, segundo, primeira } });
      return route.fulfill({ json: { versaoConfirmada: p4.versao, quantidade: 1, fatura: this.fatura() } });
    });
    await page.route('**/lancamentos/*/divisao/desfazer', route => {
      this.desfeitas.push(route.request().postDataJSON());
      const alvos = this.divididasJuntas ? this.parcelas : [this.parcelas[0]];
      for (const item of alvos) Object.assign(item, { versao: item.versao + 1, partes: undefined });
      return route.fulfill({ json: { versaoConfirmada: this.parcelas[0].versao, quantidade: alvos.length, fatura: this.fatura() } });
    });
    await page.route('**/lancamentos/*/parcelas', async route => {
      const pedido = route.request().postDataJSON();
      this.pedidos.push(pedido);
      const gravar = () => {
        const { nome } = pedido.edicao;
        if (nome) this.pessoas = [...this.pessoas, { id: 'nova', nome }];
        const anteriores = this.parcelas;
        this.parcelas = anteriores.map(item => {
          const proposta = this.propor(item, pedido.edicao);
          return JSON.stringify(proposta) === JSON.stringify(item) ? item : { ...proposta, versao: item.versao + 1 };
        });
        this.confirmadas.set(pedido.operacaoId, { anteriores,
          quantidade: this.parcelas.filter((item, indice) => item !== anteriores[indice]).length });
      };
      const intervir = this.intervir;
      this.intervir = undefined;
      if (intervir) return intervir(route, gravar);
      if (!this.confirmadas.has(pedido.operacaoId)) {
        if (pedido.versao !== this.parcelas[0].versao) return conflito(route, 'Esta parcela mudou. Cancele e escolha de novo.');
        gravar();
      }
      return this.responder(route, pedido.operacaoId);
    });
    await page.route('**/operacoes-de-parcelas/*/desfazer', route => {
      const id = route.request().url().split('/').at(-2)!;
      const operacao = this.confirmadas.get(id)!;
      this.desfazimentos++;
      const desfazer = () => {
        if (operacao.desfeita) return;
        operacao.desfeita = true;
        this.parcelas = operacao.anteriores.map((item, indice) => ({ ...item, versao: this.parcelas[indice].versao + 1 }));
      };
      const intervir = this.intervirNoDesfazer;
      this.intervirNoDesfazer = undefined;
      if (intervir) return intervir(route, desfazer);
      desfazer();
      return this.responder(route, id);
    });
    await page.goto('/');
    await page.getByRole('button', { name: /^Parcelas \d/ }).click();
  }

  responder(route: Route, operacaoId: string) {
    const { quantidade, desfeita } = this.confirmadas.get(operacaoId)!;
    return route.fulfill({ json: { operacaoId, estado: desfeita ? 'desfeita' : 'confirmada',
      quantidadeAlterada: quantidade, fatura: this.fatura() } });
  }
}

const conflito = (route: Route, detail: string) =>
  route.fulfill({ status: 409, contentType: 'application/problem+json', json: { status: 409, detail } });
const controle = (page: Page, compra = 'Notebook') => page.getByRole('button', { name: `Responsável por ${compra}` });
const janela = (page: Page) => page.locator('.janela-alcance');
const botao = (page: Page, name: string) => janela(page).getByRole('button', { name });
const aviso = (page: Page) => page.locator('.aviso-gravacao');
const totalDaGabi = (page: Page) => page.getByRole('region', { name: 'Totais' }).getByRole('row', { name: /^Gabi/ });

async function escolher(page: Page, pessoa = 'Gabi') {
  await controle(page).click();
  await page.getByRole('menuitemradio', { name: pessoa }).click();
  await expect(janela(page)).toBeVisible();
}

async function instalar(page: Page) {
  const servidor = new Servidor();
  await servidor.instalar(page);
  return servidor;
}

/** As duas parcelas já divididas ao meio entre Você e Gabi. */
async function comDivisao(page: Page) {
  const servidor = new Servidor();
  for (const item of servidor.parcelas)
    Object.assign(item, { versao: 1, partes: { primeiro: voce.id, segundo: gabi.id, primeira: Math.ceil(item.centavos / 2) } });
  await servidor.instalar(page);
  return servidor;
}

test('PAR-01 o modal pergunta antes de gravar, e cancelar devolve o foco', async ({ page }) => {
  const servidor = await instalar(page);
  for (const sair of [() => botao(page, 'Cancelar').click(), () => page.keyboard.press('Escape')]) {
    await escolher(page);
    await expect(page.getByRole('dialog', { name: 'Atribuir a Gabi' })).toContainText('NotebookParcela 4/10R$ 320,00');
    await expect(janela(page).getByRole('button')).toContainText(['Só esta parcela', 'Todas as parcelas', 'Cancelar']);
    await expect(botao(page, 'Só esta parcela')).toBeFocused();
    await sair();
    await expect(janela(page)).toHaveCount(0);
    await expect(controle(page)).toBeFocused();
  }
  await expect(controle(page)).toHaveText('Você');
  expect([servidor.pedidos, servidor.individuais]).toEqual([[], []]);
});

test('PAR-02 Só esta parcela usa a edição individual, e a compra avulsa não pergunta', async ({ page }) => {
  const servidor = await instalar(page);
  await escolher(page);
  await botao(page, 'Só esta parcela').click();
  await expect(controle(page)).toHaveText('Gabi');
  expect(servidor.individuais).toEqual([{ versao: 0, responsavelId: gabi.id }]);
  expect(servidor.parcelas[1].dono).toBe(voce.id);
  await page.getByRole('button', { name: /^Compras \d/ }).click();
  await controle(page, 'Mercado').click();
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await expect.poll(() => servidor.individuais.length).toBe(2);
  await expect(janela(page)).toHaveCount(0);
  expect(servidor.pedidos).toEqual([]);
});

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`PAR-05 PAR-08 PAR-11 Todas as parcelas grava na hora e mantém a busca em ${largura}`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = await instalar(page);
    await page.getByRole('searchbox').fill('note');
    await expect(page.getByText('Mostrando 1 de 2 lançamentos')).toBeVisible();
    await escolher(page);
    if (process.env.CAPTURAS) await page.screenshot({ path: `${process.env.CAPTURAS}/alcance-${largura}.png` });
    expect(await janela(page).evaluate(item => item.scrollWidth <= item.clientWidth)).toBe(true);
    await botao(page, 'Todas as parcelas').click();
    await expect(aviso(page)).toContainText('2 parcelas atribuídas a Gabi');
    await expect(janela(page)).toHaveCount(0);
    await expect(controle(page)).toHaveText('Gabi');
    await expect(controle(page)).toBeFocused();
    await expect(page.getByRole('searchbox')).toHaveValue('note');
    await expect(controle(page, 'Mercado')).toHaveCount(0);
    await expect(totalDaGabi(page)).toContainText('R$ 320,00');
    expect(servidor.parcelas.map(item => item.dono)).toEqual([gabi.id, gabi.id]);
    expect(servidor.pedidos).toEqual([
      { operacaoId: expect.any(String), versao: 0, edicao: { acao: 'atribuir', responsavelId: gabi.id } }]);
  });

test('PAR-03 a recusa explica o motivo no modal e mantém Só esta parcela', async ({ page }) => {
  const servidor = await instalar(page);
  servidor.intervir = route => conflito(route, 'Há mais de uma cobrança com o mesmo número de parcela.');
  await escolher(page);
  await botao(page, 'Todas as parcelas').click();
  await expect(janela(page).getByRole('alert')).toHaveText('Há mais de uma cobrança com o mesmo número de parcela.');
  await expect(botao(page, 'Só esta parcela')).toBeFocused();
  await botao(page, 'Só esta parcela').click();
  await expect(controle(page)).toHaveText('Gabi');
  expect(servidor.individuais).toHaveLength(1);
});

test('PAR-05 o nome novo passa pelo modal, e a recusa volta ao campo', async ({ page }) => {
  const servidor = await instalar(page);
  servidor.intervir = route => route.fulfill({ status: 400, json: { errors: { nome: ['Digite um nome.'] } } });
  await controle(page).click();
  await page.getByRole('menuitem', { name: 'Adicionar responsável' }).click();
  await page.getByLabel('Nome').fill('Bia');
  await page.keyboard.press('Enter');
  await botao(page, 'Todas as parcelas').click();
  await expect(page.getByRole('alert')).toHaveText('Digite um nome.');
  await expect(page.getByLabel('Nome')).toHaveValue('Bia');
  await expect(page.getByLabel('Nome')).toBeFocused();
  await page.keyboard.press('Enter');
  await botao(page, 'Todas as parcelas').click();
  await expect(aviso(page)).toContainText('2 parcelas atribuídas a Bia');
  await expect(controle(page)).toHaveText('Bia');
});

test('PAR-08 mostra o salvamento e impede sair ou gravar de novo', async ({ page }) => {
  const servidor = await instalar(page);
  let liberar = () => {};
  const espera = new Promise<void>(resolver => { liberar = resolver; });
  servidor.intervir = async (route, gravar) => {
    await espera;
    gravar();
    return servidor.responder(route, servidor.pedidos[0].operacaoId);
  };
  await escolher(page);
  await botao(page, 'Todas as parcelas').click();
  for (const nome of ['Salvando…', 'Só esta parcela', 'Cancelar']) await expect(botao(page, nome)).toBeDisabled();
  await page.keyboard.press('Escape');
  await page.keyboard.press('Escape');
  await expect(janela(page)).toBeVisible();
  liberar();
  await expect(aviso(page)).toBeVisible();
  expect(servidor.pedidos).toHaveLength(1);
});

test('PAR-09 o conflito não grava, e cancelar mostra o que outra aba salvou', async ({ page }) => {
  const servidor = await instalar(page);
  await escolher(page);
  Object.assign(servidor.parcelas[0], { dono: gabi.id, versao: 1 });
  await botao(page, 'Todas as parcelas').click();
  await expect(janela(page).getByRole('alert')).toContainText('Esta parcela mudou');
  expect(servidor.parcelas[1].dono).toBe(voce.id);
  await botao(page, 'Cancelar').click();
  await expect(controle(page)).toHaveText('Gabi');
});

test('PAR-10 a resposta perdida é recuperada com o mesmo pedido', async ({ page }) => {
  const servidor = await instalar(page);
  servidor.intervir = (route, gravar) => { gravar(); return route.abort(); };
  await escolher(page);
  await botao(page, 'Todas as parcelas').click();
  await expect(janela(page).getByRole('alert')).toContainText('Não deu para confirmar a alteração');
  await expect(botao(page, 'Só esta parcela')).toHaveCount(0);
  await botao(page, 'Tentar de novo').click();
  await expect(aviso(page)).toContainText('2 parcelas atribuídas a Gabi');
  expect(servidor.pedidos[1]).toEqual(servidor.pedidos[0]);
  expect(servidor.parcelas.map(item => item.versao)).toEqual([1, 1]);
});

test('PAR-10 desistir de um pedido sem resposta mostra o estado salvo', async ({ page }) => {
  const servidor = await instalar(page);
  servidor.intervir = (route, gravar) => { gravar(); return route.abort(); };
  await escolher(page);
  await botao(page, 'Todas as parcelas').click();
  await expect(janela(page).getByRole('alert')).toBeVisible();
  await botao(page, 'Cancelar').click();
  await expect(controle(page)).toHaveText('Gabi');
});

test('PAR abrir o modal não renderiza cartões nem Totais', async ({ page }) => {
  const { zerar, contagem } = await contarRenderizacoes(page);
  await instalar(page);
  await expect(controle(page)).toBeVisible();
  expect((await contagem()).CartaoDaFatura).toBeGreaterThan(0);
  await zerar();
  await escolher(page);
  const local = await contagem();
  expect(local.JanelaDoAlcance).toBeGreaterThan(0);
  expect(Object.keys(local).filter(item => ['Geral', 'Totais', 'CartaoDaFatura', 'LinhaDoLancamento'].includes(item))).toEqual([]);
});

test('PAR-06 PAR-12 Dividir com usa o mesmo modal, e o aviso desfaz todas', async ({ page }) => {
  const servidor = await instalar(page);
  await controle(page).click();
  await page.getByRole('menuitem', { name: 'Dividir com Gabi' }).click();
  await expect(page.getByRole('dialog', { name: 'Dividir com Gabi' })).toBeVisible();
  await botao(page, 'Todas as parcelas').click();
  await expect(aviso(page)).toContainText('2 parcelas divididas com Gabi');
  await expect(totalDaGabi(page)).toContainText('R$ 160,00');
  expect(servidor.pedidos[0].edicao).toEqual({ acao: 'dividir', primeiroResponsavelId: voce.id, segundoResponsavelId: gabi.id });

  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  await expect(aviso(page)).toHaveText('Edição desfeita em 2 parcelas');
  await expect(controle(page)).toHaveText('Você');
  await expect(controle(page)).toBeFocused();
  expect(servidor.parcelas.map(item => item.partes)).toEqual([undefined, undefined]);
});

for (const origem of ['menu', 'janela'])
  for (const juntas of [true, false])
    test(`PAR-12 Desfazer divisão pelo ${origem} não pergunta e desfaz ${juntas ? 'as divididas juntas' : 'só esta'}`, async ({ page }) => {
      const servidor = await comDivisao(page);
      servidor.divididasJuntas = juntas;
      await controle(page).click();
      if (origem === 'janela') await page.getByRole('menuitem', { name: 'Editar divisão' }).click();
      await page.getByRole(origem === 'menu' ? 'menuitem' : 'button', { name: 'Desfazer divisão' }).click();
      await expect(aviso(page)).toContainText(juntas ? 'Divisão desfeita em 2 parcelas' : 'Divisão desfeita. Notebook voltou para Você');
      await expect(aviso(page).getByRole('button', { name: 'Desfazer' })).toHaveCount(juntas ? 0 : 1);
      await expect(page.getByRole('dialog')).toHaveCount(0);
      await expect(controle(page)).toHaveText('Você');
      await expect(controle(page)).toBeFocused();
      expect(servidor.desfeitas).toEqual([{ versao: 1, valorDoLancamentoCentavos: 32000 }]);
      expect(servidor.pedidos).toEqual([]);
      expect(servidor.parcelas[1].partes === undefined).toBe(juntas);
    });

test('PAR-06 Editar divisão vale só para a parcela aberta', async ({ page }) => {
  const servidor = await comDivisao(page);
  await controle(page).click();
  await page.getByRole('menuitem', { name: 'Editar divisão' }).click();
  const editor = page.getByRole('dialog', { name: 'Editar divisão' });
  await expect(editor.getByRole('radio')).toHaveCount(0);
  await editor.getByLabel('Valor', { exact: true }).fill('200');
  await editor.getByRole('button', { name: 'Aplicar' }).click();
  await expect(totalDaGabi(page)).toContainText('R$ 120,00');
  await expect(janela(page)).toHaveCount(0);
  expect(servidor.pedidos).toEqual([]);
  expect(servidor.parcelas[1].partes?.primeira).toBe(16001);
});

test('PAR-12 o conflito ao desfazer mantém o lote e mostra o motivo', async ({ page }) => {
  const servidor = await instalar(page);
  await escolher(page);
  await botao(page, 'Todas as parcelas').click();
  servidor.intervirNoDesfazer = route => conflito(route, 'Uma das parcelas mudou depois desta edição.');
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  const falha = page.getByRole('alert').filter({ hasText: 'As parcelas não foram desfeitas.' });
  await expect(falha).toContainText('Uma das parcelas mudou depois desta edição. Nenhuma parcela foi alterada.');
  await expect(falha.getByRole('button')).toHaveCount(0);
  await expect(controle(page)).toHaveText('Gabi');
});

test('PAR-12 a resposta perdida ao desfazer é recuperada repetindo o pedido', async ({ page }) => {
  const servidor = await instalar(page);
  await escolher(page);
  await botao(page, 'Todas as parcelas').click();
  servidor.intervirNoDesfazer = (route, desfazer) => { desfazer(); return route.abort(); };
  await aviso(page).getByRole('button', { name: 'Desfazer' }).click();
  const falha = page.getByRole('alert').filter({ hasText: 'Não deu para confirmar o desfazimento' });
  await expect(controle(page)).toHaveText('Você');
  await falha.getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(aviso(page)).toHaveText('Edição desfeita em 2 parcelas');
  await expect(falha).toHaveCount(0);
  expect(servidor.desfazimentos).toBe(2);
  expect(servidor.parcelas.map(item => item.versao)).toEqual([2, 2]);
});
