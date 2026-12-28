import { expect, test, type Locator, type Page, type Route } from '@playwright/test';
import { abrirPrimeiroBanco, agrupar, emBancos, novembro } from './grupos';
import { resumoPessoal } from './resumo-pessoal';

test.beforeEach(({ page }) => abrirPrimeiroBanco(page));

// Os casos levam o número do critério no plano da Spec 07.
const dinheiro = (centavos: number) => ({
  decimal: (centavos / 100).toFixed(2),
  formatado: `R$ ${(centavos / 100).toFixed(2).replace('.', ',')}`,
});
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Gabi' };
const mae = { id: 'b0000000-0000-0000-0000-000000000002', nome: 'Mãe' };
const pessoas = [voce, gabi, mae];

interface Cartao {
  id: string; instituicao: string; final: string; compra: string; centavos: number; versao: number;
  /** Ausente enquanto o cartão está sem responsável. */
  dono?: string;
  /** Quanto da compra cabe a Gabi. O restante é de Você. */
  deGabi: number; versaoDaCompra: number;
}

/** Guarda vínculos e atribuições como o servidor e calcula a Geral, as abas e o catálogo a partir deles. */
class Servidor {
  cartoes: Cartao[] = [
    { id: 'nubank', instituicao: 'Nubank', final: '6120', compra: 'Farmácia', centavos: 10000, versao: 0, deGabi: 4000, versaoDaCompra: 1 },
    { id: 'itau', instituicao: 'Itaú', final: '2345', compra: 'Mercado', centavos: 5000, versao: 0, deGabi: 0, versaoDaCompra: 0 },
  ];
  sessao = true;
  vinculos: Record<string, unknown>[] = [];
  consultas: string[] = [];
  escritasNoBanco = 0;
  /** Assume a resposta do próximo vínculo. */
  intervirNoVinculo?: (route: Route, gravar: () => void) => Promise<void>;
  /** Assume a resposta das leituras do catálogo. */
  lerCatalogo?: (route: Route) => Promise<void>;

  cartao(id: string) { return this.cartoes.find(item => item.id === id)!; }

  fatura(responsavelId?: string | null, busca = '') {
    const doRecorte = this.cartoes.filter(cartao => !responsavelId || cartao.dono === responsavelId);
    const visiveis = doRecorte.filter(cartao => cartao.compra.toLowerCase().includes(busca.toLowerCase()));
    const soma = (lista: Cartao[]) => lista.reduce((total, item) => total + item.centavos, 0);
    const coluna = (centavos: number) => [{ nome: 'Compras do mês', valor: dinheiro(centavos) }];
    const cabeAGabi = doRecorte.reduce((total, item) => total + item.deGabi, 0);
    const partes = [{ responsavel: voce, centavos: soma(doRecorte) - cabeAGabi }, { responsavel: gabi, centavos: cabeAGabi }];
    return {
      situacao: 'completa', vencimento: '2026-12', mes: novembro,
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02', cobertura: [],
      abas: pessoas.filter(pessoa => this.cartoes.some(cartao => cartao.dono === pessoa.id)), abaAtiva: responsavelId ?? null,
      total: dinheiro(soma(doRecorte)), categorias: coluna(soma(doRecorte)), responsaveis: pessoas,
      totaisPorResponsavel: partes.filter(parte => parte.centavos)
        .map(({ responsavel, centavos }) => ({ responsavel, categorias: coluna(centavos), valor: dinheiro(centavos) })),
      resumoPessoal: resumoPessoal(responsavelId, partes, dinheiro),
      revisao: { quantidadeTotal: doRecorte.length, quantidadeVisivel: visiveis.length, subtotalVisivel: dinheiro(soma(visiveis)),
        categorias: [{ chave: 'compras-do-mes', nome: 'Compras do mês', quantidade: doRecorte.length }] },
      ...emBancos(visiveis.map(({ id, instituicao, final, compra, centavos, dono, deGabi, versaoDaCompra }) => ({
        id, nome: `${instituicao} · Final ${final}`, bandeira: 'Mastercard', subtotal: dinheiro(centavos), subtotalVisivel: dinheiro(centavos),
        quantidadeTotal: 1, quantidadeVisivel: 1, situacao: 'completa', vencimentoExibicao: null, semResponsavel: !dono,
        dono: pessoas.find(pessoa => pessoa.id === dono)?.nome ?? null,
        ...agrupar([{ id: 'compra-' + id, descricao: compra, data: '18/12/2026', tipo: 'Compra do mês', valor: dinheiro(centavos),
          responsavel: !deGabi ? 'Você' : deGabi === centavos ? 'Gabi' : 'Você e Gabi',
          atribuicao: deGabi && deGabi !== centavos ? null : { responsavelId: deGabi ? gabi.id : voce.id, versao: versaoDaCompra },
          divisao: deGabi && deGabi !== centavos ? { versao: versaoDaCompra, categoria: 'Compras do mês', partes: [
            { responsavelId: voce.id, nome: 'Você', valor: dinheiro(centavos - deGabi) },
            { responsavelId: gabi.id, nome: 'Gabi', valor: dinheiro(deGabi) }] } : null }]),
      }))),
    };
  }

  catalogo() {
    const exibir = ({ id, instituicao, final, centavos, dono, versao }: Cartao) => ({
      id, nome: `${instituicao} · Final ${final}`, instituicao, final, bandeira: 'Mastercard', quantidade: 1, subtotal: dinheiro(centavos),
      responsavelId: dono ?? null, versao });
    return {
      semResponsavel: this.cartoes.filter(cartao => !cartao.dono).map(exibir),
      responsaveis: pessoas.map(responsavel => {
        const cartoes = this.cartoes.filter(cartao => cartao.dono === responsavel.id);
        return { responsavel, total: dinheiro(cartoes.reduce((total, item) => total + item.centavos, 0)), totalParcial: false,
          cartoesNaFatura: cartoes.length, cartoes: cartoes.map(exibir) };
      }),
    };
  }

  async instalar(page: Page, endereco = '/configuracoes') {
    await page.route('**/api/auth/sessao', route => route.fulfill({ json: { estado: this.sessao ? 'autenticada' : 'ausente', papel: this.sessao ? 'adm' : null,
      expiraEm: this.sessao ? new Date(Date.now() + 3_600_000).toISOString() : null, antifalsificacao: 'token' } }));
    await page.route('**/api/pluggy/atualizacoes*', route => {
      this.escritasNoBanco++;
      return route.fulfill({ json: this.fatura() });
    });
    await page.route('**/api/faturas/aberta*', route => {
      const url = new URL(route.request().url());
      const responsavel = url.searchParams.get('responsavelId');
      this.consultas.push(url.search);
      if (responsavel && !this.cartoes.some(cartao => cartao.dono === responsavel)) return route.fulfill({ status: 404 });
      return route.fulfill({ json: this.fatura(responsavel, url.searchParams.get('busca') ?? '') });
    });
    await page.route('**/api/acessos', route => route.fulfill({ json: { liberados: [], entraram: [] } }));
    await page.route('**/api/configuracoes/cartoes', route => {
      if (!this.sessao) return route.fulfill({ status: 401 });
      return this.lerCatalogo ? this.lerCatalogo(route) : route.fulfill({ json: this.catalogo() });
    });
    await page.route('**/api/configuracoes/cartoes/vinculo', async route => {
      const pedido = route.request().postDataJSON();
      this.vinculos.push(pedido);
      const cartao = this.cartao(pedido.cartaoId);
      const gravar = () => { cartao.dono = pedido.responsavelId ?? undefined; cartao.versao++; };
      const intervir = this.intervirNoVinculo;
      this.intervirNoVinculo = undefined;
      if (intervir) return intervir(route, gravar);
      if (!this.sessao) return route.fulfill({ status: 401 });
      if (pedido.versaoEsperada !== cartao.versao) return route.fulfill({ status: 409 });
      gravar();
      return route.fulfill({ json: { cartaoId: cartao.id, responsavelId: cartao.dono ?? null, versao: cartao.versao } });
    });
    await page.route('**/lancamentos/*/atribuicao*', route => {
      const cartao = this.cartao(route.request().url().split('/compra-')[1].split('/')[0]);
      cartao.deGabi = route.request().postDataJSON().responsavelId === gabi.id ? cartao.centavos : 0;
      cartao.versaoDaCompra++;
      return route.fulfill({ json: this.fatura() });
    });
    await page.goto(endereco);
  }
}

const semResponsavel = (page: Page) => page.getByRole('region', { name: 'Sem responsável' });
const coluna = (page: Page, nome: string) => page.getByRole('region', { name: `Cartões de ${nome}` });
const nubank = (page: Page) => semResponsavel(page).getByRole('button', { name: /^Nubank/ });
const abas = (page: Page) => page.getByRole('group', { name: 'Visão dos cartões' }).getByRole('button');
const aba = (page: Page, nome: string) => page.getByRole('group', { name: 'Visão dos cartões' }).getByRole('button', { name: nome, exact: true });
const totais = (page: Page) => page.getByRole('region', { name: 'Totais' });
const semRolagemLateral = (page: Page) =>
  expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);

async function moverPara(page: Page, nome: string) {
  await nubank(page).click();
  await page.getByRole('menuitemradio', { name: nome, exact: true }).click();
}

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`RESP-02 RESP-03 RESP-04 RESP-05 em ${largura} px, mover para Gabi abre a aba dela e preserva Totais`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    await servidor.instalar(page, '/');
    await expect(totais(page).getByRole('table')).toBeVisible();
    await expect(abas(page)).toHaveCount(0);
    const antes = await totais(page).innerText();

    await page.getByRole('link', { name: 'Sem responsável' }).first().click();
    await expect(page.getByRole('heading', { level: 1, name: 'Configurações' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'Configurações' })).toHaveAttribute('aria-current', 'page');
    await expect(nubank(page)).toHaveAccessibleName('Nubank Mastercard Final 6120 1 lançamento R$ 100,00 Mover cartão');
    await nubank(page).click();
    await expect(page.getByRole('menu', { name: 'Mover Nubank · Final 6120 para' }).getByRole('menuitemradio')).toHaveText(['Você', 'Gabi', 'Mãe']);
    await semRolagemLateral(page);
    await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
    await expect(page.locator('.aviso-gravacao')).toContainText('Nubank · Final 6120 agora é de Gabi');
    await expect(coluna(page, 'Gabi').getByRole('button', { name: /^Nubank/ })).toBeFocused();
    await expect(coluna(page, 'Gabi')).toContainText('cobrados em 1 cartão');
    expect(servidor.vinculos).toEqual([{ cartaoId: 'nubank', responsavelId: gabi.id, versaoEsperada: 0 }]);
    await page.reload();
    await expect(coluna(page, 'Gabi')).toContainText('Nubank');

    await page.getByRole('link', { name: 'Geral' }).click();
    await expect(abas(page)).toHaveText(['Geral', 'Gabi']);
    await expect(aba(page, 'Geral')).toHaveAttribute('aria-current', 'true');
    await expect(totais(page).getByRole('table')).toBeVisible();
    expect(await totais(page).innerText()).toBe(antes);
    await aba(page, 'Gabi').click();
    await expect(aba(page, 'Gabi')).toHaveAttribute('aria-current', 'true');
    await expect(aba(page, 'Gabi')).toBeFocused();
    await expect(page.getByText('Farmácia')).toBeVisible();
    await expect(page.getByRole('region', { name: 'Nubank', exact: true }).locator('.cartao-dono')).toHaveText('Cartão de Gabi');
    await expect(page.getByText('Mercado')).toHaveCount(0);
    // A compra continua inteira na fatura do cartão, com a divisão registrada.
    await expect(page.getByRole('group', { name: 'Totais' })).toContainText(/Gabi.*R\$ 40,00.*Lucas.*R\$ 60,00/);
    await page.reload();
    await expect(aba(page, 'Gabi')).toHaveAttribute('aria-current', 'true');
    await expect(page.getByText('Farmácia')).toBeVisible();
    await semRolagemLateral(page);
    expect(servidor.escritasNoBanco).toBe(0);
  });

test('RESP-02 o menu funciona pelo teclado e Escape devolve o foco ao cartão', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await nubank(page).focus();
  await page.keyboard.press('Enter');
  await expect(page.getByRole('menuitemradio', { name: 'Você' })).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('menu')).toHaveCount(0);
  await expect(nubank(page)).toBeFocused();
  expect(servidor.vinculos).toHaveLength(0);
  await page.keyboard.press('Enter');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  await expect(coluna(page, 'Gabi').getByRole('button', { name: /^Nubank/ })).toBeFocused();
});

test('RESP-01 a sessão expirada ao abrir ou ao mover leva à entrada', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await nubank(page).click();
  servidor.sessao = false;
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await expect(page.getByRole('button', { name: 'Entrar com o Google' })).toBeVisible();
  await expect(page.getByText('6120')).toHaveCount(0);
  await page.goto('/configuracoes');
  await expect(page.getByRole('button', { name: 'Entrar com o Google' })).toBeVisible();
  expect(servidor.cartao('nubank').dono).toBeUndefined();
});

test('RESP-03 a resposta perdida é resolvida pela releitura do catálogo', async ({ page }) => {
  const servidor = new Servidor();
  servidor.intervirNoVinculo = async (route, gravar) => { gravar(); await route.abort(); };
  await servidor.instalar(page);
  await moverPara(page, 'Gabi');
  await expect(page.locator('.aviso-gravacao')).toContainText('agora é de Gabi');
  await expect(page.getByRole('alert')).toHaveCount(0);
  expect(servidor.vinculos).toHaveLength(1);
});

test('RESP-03 a gravação recusada mantém o vínculo e permite repetir', async ({ page }) => {
  const servidor = new Servidor();
  servidor.intervirNoVinculo = route => route.fulfill({ status: 500 });
  await servidor.instalar(page);
  await moverPara(page, 'Gabi');
  await expect(page.getByRole('alert')).toContainText('O vínculo continua como estava');
  await moverPara(page, 'Gabi');
  await expect(coluna(page, 'Gabi')).toContainText('Nubank');
  await expect(page.getByRole('alert')).toHaveCount(0);
});

test('RESP-03 o vínculo mudado em outra tela aparece no lugar atual', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await nubank(page).click();
  Object.assign(servidor.cartao('nubank'), { dono: mae.id, versao: 1 });
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await expect(page.getByRole('alert')).toContainText('O vínculo mudou em outra tela');
  await expect(coluna(page, 'Mãe')).toContainText('Nubank');
});

test('RESP-04 editar e buscar na aba mostram só os cartões da pessoa', async ({ page }) => {
  const servidor = new Servidor();
  Object.assign(servidor.cartao('nubank'), { dono: gabi.id, versao: 1, deGabi: 0 });
  await servidor.instalar(page, '/?responsavel=' + gabi.id);
  await page.getByRole('button', { name: 'Responsável por Farmácia' }).click();
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await expect(page.getByRole('region', { name: 'Gastos de Gabi' })).toContainText('R$ 100,00');
  await expect(page.getByText('Mercado')).toHaveCount(0);
  await expect(aba(page, 'Gabi')).toHaveAttribute('aria-current', 'true');
  await page.getByRole('searchbox').fill('mercado');
  await expect.poll(() => servidor.consultas.at(-1)).toContain('busca=mercado');
  expect(servidor.consultas.every(consulta => consulta.includes('responsavelId=' + gabi.id))).toBe(true);
  await expect(page.getByRole('button', { name: 'Responsável por Mercado' })).toHaveCount(0);
});

test('RESP-04 atualizar os dados na aba consulta de novo os cartões da pessoa', async ({ page }) => {
  const servidor = new Servidor();
  Object.assign(servidor.cartao('nubank'), { dono: gabi.id, versao: 1 });
  await servidor.instalar(page, '/?responsavel=' + gabi.id);
  await expect(page.getByText('Farmácia')).toBeVisible();
  servidor.cartao('nubank').compra = 'Padaria';
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(page.getByText('Padaria')).toBeVisible();
  await expect(page.getByText('Mercado')).toHaveCount(0);
  expect(servidor.escritasNoBanco).toBe(1);
});

test('RESP-05 a aba que deixou de existir volta à Geral', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/?responsavel=' + gabi.id);
  await expect(page.getByRole('region', { name: 'Nubank · Final 6120' })).toBeVisible();
  await expect(page).toHaveURL(/\/$/);
  await expect(abas(page)).toHaveCount(0);
});

test('RESP-06 sem cartão importado, Configurações explica e não consulta o banco', async ({ page }) => {
  const servidor = new Servidor();
  servidor.cartoes = [];
  await servidor.instalar(page);
  await expect(page.getByRole('heading', { name: 'Nenhum cartão importado' })).toBeVisible();
  await expect(semResponsavel(page)).toHaveCount(0);
  expect(servidor.escritasNoBanco).toBe(0);
});

test('RESP-07 a leitura demorada e a falha aparecem, e tentar de novo recupera', async ({ page }) => {
  const servidor = new Servidor();
  Object.assign(servidor.cartao('nubank'), { dono: gabi.id, versao: 1 });
  let responder = () => {};
  const espera = new Promise<void>(resolve => { responder = resolve; });
  servidor.lerCatalogo = async route => { await espera; await route.fulfill({ status: 500 }); };
  await servidor.instalar(page);
  await expect(page.getByRole('status')).toHaveText('Abrindo cartões e acessos…');
  responder();
  await expect(page.getByRole('alert')).toContainText('Os vínculos salvos continuam valendo na Geral');
  await page.getByRole('link', { name: 'Geral' }).click();
  await expect(aba(page, 'Gabi')).toBeVisible();
  await page.getByRole('link', { name: 'Configurações' }).click();
  await expect(page.getByRole('alert')).toBeVisible();
  servidor.lerCatalogo = undefined;
  await page.getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(coluna(page, 'Gabi')).toContainText('Nubank');
});

const cartaoEm = (area: Locator, nome: string) => area.getByRole('button', { name: new RegExp('^' + nome) });
const vaga = (page: Page) => page.locator('.vaga');

/** Leva o ponteiro do centro de um elemento ao de outro, sem soltar. */
async function arrastar(page: Page, origem: Locator, destino: Locator) {
  const de = (await origem.boundingBox())!;
  const ate = (await destino.boundingBox())!;
  await page.mouse.move(de.x + de.width / 2, de.y + de.height / 2);
  await page.mouse.down();
  await page.mouse.move(ate.x + ate.width / 2, ate.y + ate.height / 2, { steps: 8 });
}

function comNubankDeGabi() {
  const servidor = new Servidor();
  Object.assign(servidor.cartao('nubank'), { dono: gabi.id, versao: 1 });
  return servidor;
}

test('RESP-15 o menu do cartão vinculado marca o responsável atual e troca para outro', async ({ page }) => {
  const servidor = comNubankDeGabi();
  await servidor.instalar(page);
  await cartaoEm(coluna(page, 'Gabi'), 'Nubank').click();
  await expect(page.getByRole('menuitemradio')).toHaveText(['Você', 'Gabi', 'Mãe', 'Sem responsável']);
  await expect(page.getByRole('menuitemradio', { checked: true })).toHaveText('Gabi');
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await expect(cartaoEm(coluna(page, 'Gabi'), 'Nubank')).toBeFocused();
  expect(servidor.vinculos).toHaveLength(0);

  await cartaoEm(coluna(page, 'Gabi'), 'Nubank').click();
  await page.getByRole('menuitemradio', { name: 'Mãe' }).click();
  await expect(cartaoEm(coluna(page, 'Mãe'), 'Nubank')).toBeFocused();
  await expect(coluna(page, 'Gabi')).toContainText('Arraste um cartão para cá.');
  expect(servidor.vinculos).toEqual([{ cartaoId: 'nubank', responsavelId: mae.id, versaoEsperada: 1 }]);
});

test('RESP-15 arrastar mostra a vaga no destino e grava o mesmo comando do menu depois de soltar', async ({ page }) => {
  const servidor = new Servidor();
  let confirmar = () => {};
  const espera = new Promise<void>(resolve => { confirmar = resolve; });
  servidor.intervirNoVinculo = async (route, gravar) => {
    await espera;
    gravar();
    await route.fulfill({ json: { cartaoId: 'nubank', responsavelId: gabi.id, versao: 1 } });
  };
  await servidor.instalar(page);
  await arrastar(page, nubank(page), coluna(page, 'Gabi'));
  await expect(coluna(page, 'Gabi').locator('.vaga')).toHaveText('Soltar em Gabi');
  await expect(vaga(page)).toHaveCount(1);
  await expect(page.locator('.voando')).toContainText('6120');
  await expect(nubank(page)).toHaveCount(0);
  expect(servidor.vinculos).toHaveLength(0);

  await page.mouse.up();
  await expect(vaga(page)).toHaveCount(0);
  await expect(page.locator('.voando')).toHaveCount(0);
  // Até a confirmação, o cartão continua onde está salvo.
  await expect(nubank(page)).toHaveAttribute('aria-disabled', 'true');
  confirmar();
  await expect(cartaoEm(coluna(page, 'Gabi'), 'Nubank')).toBeFocused();
  await expect(page.locator('.aviso-gravacao')).toContainText('Nubank · Final 6120 agora é de Gabi');
  await expect(page.getByRole('menu')).toHaveCount(0);
  expect(servidor.vinculos).toEqual([{ cartaoId: 'nubank', responsavelId: gabi.id, versaoEsperada: 0 }]);
});

test('RESP-15 Escape cancela o arraste, e soltar na própria coluna não grava nem abre o menu', async ({ page }) => {
  const servidor = comNubankDeGabi();
  Object.assign(servidor.cartao('itau'), { dono: gabi.id, versao: 1 });
  await servidor.instalar(page);
  const deGabi = coluna(page, 'Gabi').getByRole('button');
  await expect(deGabi).toHaveText([/Nubank/, /Itaú/]);

  await arrastar(page, deGabi.first(), coluna(page, 'Mãe'));
  await expect(coluna(page, 'Mãe').locator('.vaga')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(vaga(page)).toHaveCount(0);
  await expect(deGabi.first()).toBeFocused();
  await page.mouse.up();

  await arrastar(page, deGabi.first(), deGabi.last());
  await expect(coluna(page, 'Gabi').locator('.vaga')).toBeVisible();
  await page.mouse.up();
  await expect(vaga(page)).toHaveCount(0);
  await expect(deGabi).toHaveText([/Nubank/, /Itaú/]);
  await expect(page.getByRole('menu')).toHaveCount(0);
  expect(servidor.vinculos).toHaveLength(0);
});

test.describe('no toque', () => {
  test.use({ hasTouch: true, viewport: { width: 375, height: 844 } });

  test('RESP-15 em 375 px, os pontinhos arrastam e a página rola até a coluna', async ({ page }) => {
    const servidor = new Servidor();
    await servidor.instalar(page);
    const toque = await page.context().newCDPSession(page);
    const enviar = (type: 'touchStart' | 'touchMove' | 'touchEnd', x = 0, y = 0) =>
      toque.send('Input.dispatchTouchEvent', { type, touchPoints: type === 'touchEnd' ? [] : [{ x, y }] });
    const alca = (await nubank(page).locator('.pega').boundingBox())!;
    const [x, y] = [alca.x + alca.width / 2, alca.y + alca.height / 2];
    await enviar('touchStart', x, y);
    await enviar('touchMove', x, y + 20);
    await enviar('touchMove', x + 40, 820);
    await expect(coluna(page, 'Mãe').locator('.vaga')).toBeVisible();
    await semRolagemLateral(page);
    await enviar('touchEnd');
    await expect(cartaoEm(coluna(page, 'Mãe'), 'Nubank')).toBeVisible();
    expect(servidor.vinculos).toEqual([{ cartaoId: 'nubank', responsavelId: mae.id, versaoEsperada: 0 }]);
  });
});

for (const gesto of ['menu', 'arraste'])
  test(`RESP-16 remover o vínculo pelo ${gesto} fecha a aba e abre a Geral`, async ({ page }) => {
    const servidor = comNubankDeGabi();
    await servidor.instalar(page, '/');
    await expect(totais(page).getByRole('table')).toBeVisible();
    const antes = await totais(page).innerText();
    await page.getByRole('link', { name: 'Configurações' }).click();
    const cartao = cartaoEm(coluna(page, 'Gabi'), 'Nubank');
    if (gesto === 'menu') {
      await cartao.click();
      await page.getByRole('menuitemradio', { name: 'Sem responsável' }).click();
    } else {
      await arrastar(page, cartao, semResponsavel(page));
      await expect(vaga(page)).toHaveText('Soltar em Sem responsável');
      await page.mouse.up();
    }
    await expect(nubank(page)).toBeFocused();
    await expect(page.locator('.aviso-gravacao')).toContainText('Nubank · Final 6120 ficou sem responsável');
    expect(servidor.vinculos).toEqual([{ cartaoId: 'nubank', responsavelId: null, versaoEsperada: 1 }]);

    await page.goto('/?responsavel=' + gabi.id);
    await expect(page.getByText('Farmácia')).toBeVisible();
    await expect(page).toHaveURL(/\/$/);
    await expect(abas(page)).toHaveCount(0);
    expect(await totais(page).innerText()).toBe(antes);
  });

test('RESP-18 o arraste recusado mantém o cartão, avisa e permite recarregar', async ({ page }) => {
  const servidor = comNubankDeGabi();
  servidor.intervirNoVinculo = route => route.fulfill({ status: 500 });
  await servidor.instalar(page);
  await arrastar(page, cartaoEm(coluna(page, 'Gabi'), 'Nubank'), coluna(page, 'Mãe'));
  await page.mouse.up();
  await expect(page.getByRole('alert')).toContainText('O vínculo continua como estava');
  await expect(cartaoEm(coluna(page, 'Gabi'), 'Nubank')).toBeVisible();

  Object.assign(servidor.cartao('nubank'), { dono: voce.id, versao: 2 });
  await page.getByRole('alert').getByRole('button', { name: 'Recarregar' }).click();
  await expect(cartaoEm(coluna(page, 'Você'), 'Nubank')).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});

test('RESP-18 a remoção com a resposta perdida é resolvida pela releitura, e o conflito mostra o lugar atual', async ({ page }) => {
  const servidor = comNubankDeGabi();
  servidor.intervirNoVinculo = async (route, gravar) => { gravar(); await route.abort(); };
  await servidor.instalar(page);
  await cartaoEm(coluna(page, 'Gabi'), 'Nubank').click();
  await page.getByRole('menuitemradio', { name: 'Sem responsável' }).click();
  await expect(page.locator('.aviso-gravacao')).toContainText('ficou sem responsável');
  await expect(page.getByRole('alert')).toHaveCount(0);

  Object.assign(servidor.cartao('nubank'), { dono: mae.id, versao: 3 });
  await arrastar(page, nubank(page), coluna(page, 'Você'));
  await page.mouse.up();
  await expect(page.getByRole('alert')).toContainText('O vínculo mudou em outra tela');
  await expect(cartaoEm(coluna(page, 'Mãe'), 'Nubank')).toBeVisible();
});
