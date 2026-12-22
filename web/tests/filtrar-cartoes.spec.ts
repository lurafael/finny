import { expect, test, type Page, type Route } from '@playwright/test';
import { abrirPrimeiroBanco, abrirBancos, agrupar, emBancos } from './grupos';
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

interface Cartao { id: string; nome: string; dono: string; compra: string; centavos: number; responsavel: string; versao: number; indisponivel?: boolean }

/** Projeta o recorte pedido como o servidor. Cada consulta pode ser retida para chegar fora de ordem. */
class Servidor {
  cartoes: Cartao[] = [
    { id: 'item/inter/3456', nome: 'Inter · Final 3456', dono: gabi.id, compra: 'Padaria do Bairro', centavos: 3000, responsavel: gabi.id, versao: 0 },
    { id: 'item/itau/1234', nome: 'Itaú · Final 1234', dono: gabi.id, compra: 'Plano de celular', centavos: 8000, responsavel: gabi.id, versao: 0 },
    { id: 'item/itau/2345', nome: 'Itaú · Final 2345', dono: voce.id, compra: 'Farmácia', centavos: 33440, responsavel: voce.id, versao: 0 },
    { id: 'item/nubank/5530', nome: 'Nubank · Final 5530', dono: voce.id, compra: 'Mercado', centavos: 97227, responsavel: voce.id, versao: 0 },
    { id: 'item/nubank/7788', nome: 'Nubank · Final 7788', dono: mae.id, compra: 'Floricultura', centavos: 4500, responsavel: mae.id, versao: 0 },
  ];
  consultas: URLSearchParams[] = [];
  /** Assume a resposta das consultas. A fatura é calculada quando o pedido chega. */
  intervir?: (route: Route, consulta: URLSearchParams, responder: () => Promise<void>) => Promise<void>;
  intervirNaAtribuicao?: (route: Route) => Promise<void>;

  fatura(consulta = new URLSearchParams()) {
    const responsavel = consulta.get('responsavelId');
    const pedidos = consulta.getAll('cartaoId');
    const busca = (consulta.get('busca') ?? '').toLowerCase();
    const daVisao = this.cartoes.filter(cartao => !responsavel || cartao.dono === responsavel);
    if (responsavel && !daVisao.length) return 404;
    const recorte = pedidos.length ? daVisao.filter(cartao => pedidos.includes(cartao.id)) : daVisao;
    if (recorte.length < pedidos.length) return 400;
    const visiveis = recorte.filter(cartao => !cartao.indisponivel && cartao.compra.toLowerCase().includes(busca));
    const resumir = (lista: Cartao[]) => {
      const conhecidos = lista.filter(cartao => !cartao.indisponivel);
      return { total: conhecidos.length ? dinheiro(conhecidos.reduce((soma, item) => soma + item.centavos, 0)) : null,
        situacao: !conhecidos.length ? 'indisponivel' : conhecidos.length < lista.length ? 'parcial' : 'completa' };
    };
    const { total, situacao } = resumir(recorte);
    const coluna = (centavos: number) => [{ nome: 'Compras do mês', valor: dinheiro(centavos) }];
    const partes = pessoas.map(pessoa => ({ responsavel: pessoa, centavos: recorte.filter(item => !item.indisponivel && item.responsavel === pessoa.id)
      .reduce((soma, item) => soma + item.centavos, 0) })).filter(parte => parte.centavos);
    return {
      situacao, vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026', total,
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02', cobertura: [], coberturaExibicao: `${recorte.length} em recorte`,
      abas: pessoas.filter(pessoa => this.cartoes.some(cartao => cartao.dono === pessoa.id)), abaAtiva: responsavel,
      cartoesDaVisao: daVisao.map(({ id, nome }) => ({ id, nome, selecionado: recorte.some(item => item.id === id) })),
      totalDaVisao: resumir(daVisao).total, situacaoDaVisao: resumir(daVisao).situacao,
      categorias: coluna(partes.reduce((soma, parte) => soma + parte.centavos, 0)), responsaveis: pessoas,
      totaisPorResponsavel: partes.map(({ responsavel, centavos }) => ({ responsavel, categorias: coluna(centavos), valor: dinheiro(centavos) })),
      resumoPessoal: resumoPessoal(responsavel, partes, dinheiro),
      revisao: { quantidadeTotal: recorte.length, quantidadeVisivel: visiveis.length,
        subtotalVisivel: dinheiro(visiveis.reduce((soma, item) => soma + item.centavos, 0)),
        categorias: [{ chave: 'compras-do-mes', nome: 'Compras do mês', quantidade: recorte.length }] },
      ...emBancos(visiveis.map(({ id, nome, compra, centavos, responsavel: dono, versao }) => ({
        id, nome, bandeira: 'Mastercard', subtotal: dinheiro(centavos), subtotalVisivel: dinheiro(centavos), quantidadeTotal: 1,
        quantidadeVisivel: 1, situacao: 'completa', vencimentoExibicao: null, semResponsavel: false,
        ...agrupar([{ id: 'compra-' + id.split('/')[2], descricao: compra, data: '18/12/2026', tipo: 'Compra do mês', valor: dinheiro(centavos),
          responsavel: pessoas.find(pessoa => pessoa.id === dono)!.nome, atribuicao: { responsavelId: dono, versao }, divisao: null }]),
      }))),
    };
  }

  async instalar(page: Page, endereco = '/?responsavel=' + gabi.id) {
    await page.route('**/api/auth/sessao', route => route.fulfill({ json: { estado: 'autenticada',
      expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
    await page.route('**/api/pluggy/atualizacoes', route => route.fulfill({ json: this.fatura() }));
    await page.route('**/api/faturas/aberta*', route => {
      const consulta = new URL(route.request().url()).searchParams;
      this.consultas.push(consulta);
      const fatura = this.fatura(consulta);
      const responder = () => route.fulfill(typeof fatura === 'number' ? { status: fatura } : { json: fatura });
      return this.intervir ? this.intervir(route, consulta, responder) : responder();
    });
    await page.route('**/lancamentos/*/atribuicao', route => {
      if (this.intervirNaAtribuicao) return this.intervirNaAtribuicao(route);
      const cartao = this.cartoes.find(item => route.request().url().includes('/compra-' + item.id.split('/')[2]))!;
      cartao.responsavel = route.request().postDataJSON().responsavelId;
      cartao.versao++;
      return route.fulfill({ json: this.fatura() });
    });
    await page.goto(endereco);
  }

  cartoesPedidos() { return this.consultas.at(-1)!.getAll('cartaoId'); }
}

const filtro = (page: Page) => page.locator('.filtro-botao');
const menu = (page: Page) => page.getByRole('group', { name: 'Cartões que aparecem' });
const caixa = (page: Page, nome: string) => menu(page).getByRole('checkbox', { name: nome });
const aba = (page: Page, nome: string) => page.getByRole('group', { name: 'Visão dos cartões' }).getByRole('button', { name: nome, exact: true });
const resumo = (page: Page) => page.getByRole('region', { name: 'Faturas em aberto' });
const valor = (page: Page) => resumo(page).locator('.valor');
const totais = (page: Page) => page.getByRole('region', { name: 'Totais' });
const gastos = (page: Page) => page.getByRole('region', { name: 'Gastos de Gabi' });
const lista = (page: Page) => page.locator('.lista-cartoes');
const aviso = (page: Page) => page.locator('.aviso-recorte');
const semRolagemLateral = (page: Page) =>
  expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);

async function manterInter(page: Page) {
  await filtro(page).click();
  await caixa(page, 'Itaú · Final 1234').uncheck();
  await expect(filtro(page)).toHaveText('1 de 2 cartões');
}

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`RESP-08 RESP-09 RESP-13 em ${largura} px, manter só o Inter na aba Gabi e voltar a todos`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    await servidor.instalar(page);
    await expect(filtro(page)).toHaveText('Todos os cartões');
    await expect(valor(page)).toHaveText('R$ 110,00');
    await expect(aviso(page)).toHaveCount(0);

    await filtro(page).click();
    await expect(menu(page).getByRole('checkbox')).toHaveCount(2);
    for (const nome of ['Inter · Final 3456', 'Itaú · Final 1234']) await expect(caixa(page, nome)).toBeChecked();
    await expect(menu(page).getByRole('button', { name: 'Mostrar todos os cartões' })).toBeDisabled();
    await expect(menu(page)).toBeInViewport({ ratio: 1 });
    await semRolagemLateral(page);

    await caixa(page, 'Itaú · Final 1234').uncheck();
    await expect(filtro(page)).toHaveText('1 de 2 cartões');
    await expect(valor(page)).toHaveText('R$ 30,00');
    await expect(resumo(page)).toContainText('Recorte de cartões');
    await expect(resumo(page)).toContainText('R$ 110,00 em todos os cartões');
    await expect(aviso(page)).toContainText('Você está vendo 1 de 2 cartões. Itaú · Final 1234 ficou fora do recorte.');
    await expect(gastos(page)).toContainText('R$ 30,00');
    await expect(lista(page).getByRole('heading', { level: 3 })).toHaveText([/^Inter/]);
    expect(servidor.cartoesPedidos()).toEqual(['item/inter/3456']);
    // O menu continua aberto, e o último cartão marcado não pode sair.
    await expect(caixa(page, 'Inter · Final 3456')).toBeDisabled();
    await semRolagemLateral(page);

    await menu(page).getByRole('button', { name: 'Mostrar todos os cartões' }).click();
    await expect(menu(page)).toHaveCount(0);
    await expect(filtro(page)).toBeFocused();
    await expect(valor(page)).toHaveText('R$ 110,00');
    await expect(lista(page).getByRole('heading', { level: 3 })).toHaveCount(2);
    expect(servidor.cartoesPedidos()).toEqual([]);

    await manterInter(page);
    await page.keyboard.press('Escape');
    await aviso(page).getByRole('button', { name: 'Mostrar todos os cartões' }).click();
    await expect(aviso(page)).toHaveCount(0);
    await expect(filtro(page)).toBeFocused();
    await expect(filtro(page)).toHaveText('Todos os cartões');
  });

test('RESP-08 com um cartão o filtro fica indisponível, e a Geral filtra todos', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/?responsavel=' + mae.id);
  await expect(valor(page)).toHaveText('R$ 45,00');
  await expect(filtro(page)).toBeDisabled();
  await aba(page, 'Geral').click();
  await filtro(page).click();
  await expect(menu(page).getByRole('checkbox')).toHaveCount(5);
  await caixa(page, 'Nubank · Final 5530').uncheck();
  await caixa(page, 'Itaú · Final 2345').uncheck();
  await expect(filtro(page)).toHaveText('3 de 5 cartões');
  await expect(valor(page)).toHaveText('R$ 155,00');
  await expect(resumo(page)).toContainText('3 em recorte');
  await expect(aviso(page)).toContainText('Itaú · Final 2345 e Nubank · Final 5530 ficaram fora do recorte. A lista e Totais usam só os cartões marcados.');
});

test('RESP-11 selecionar só o cartão indisponível não mostra valor e avisa que a referência é parcial', async ({ page }) => {
  const servidor = new Servidor();
  servidor.cartoes[1].indisponivel = true;
  await servidor.instalar(page);
  await expect(resumo(page)).toContainText('Subtotal parcial');
  await filtro(page).click();
  await caixa(page, 'Inter · Final 3456').uncheck();
  await expect(valor(page)).toHaveText('Total indisponível');
  await expect(resumo(page)).toContainText('Subtotal parcial de R$ 30,00 em todos os cartões');
  await expect(lista(page)).toHaveCount(0);
  await caixa(page, 'Inter · Final 3456').check();
  await caixa(page, 'Itaú · Final 1234').uncheck();
  await expect(valor(page)).toHaveText('R$ 30,00');
  await expect(resumo(page)).toContainText('Recorte de cartões');
});

test('RESP-12 a busca procura só nos cartões marcados, e trocar o recorte repete a busca', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await manterInter(page);
  await page.getByRole('searchbox').fill('celular');
  await expect(page.getByText('Nenhum lançamento encontrado')).toBeVisible();
  expect(servidor.cartoesPedidos()).toEqual(['item/inter/3456']);
  await expect(valor(page)).toHaveText('R$ 30,00');
  await expect(gastos(page)).toContainText('R$ 30,00');

  await filtro(page).click();
  await caixa(page, 'Itaú · Final 1234').check();
  await expect(page.getByRole('searchbox')).toHaveValue('celular');
  await expect(page.locator('.situacao-revisao')).toContainText('1 de 2 lançamentos · subtotal visível na fatura R$ 80,00');
  await expect(valor(page)).toHaveText('R$ 110,00');
  await expect(lista(page).getByRole('heading', { level: 3 })).toHaveText([/^Itaú/]);
});

test('RESP-12 limpar a busca relê o recorte, sem trazer os outros cartões', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await manterInter(page);
  await page.getByRole('searchbox').fill('padaria');
  await expect(page.locator('.situacao-revisao')).toContainText('1 de 1');
  await page.getByRole('button', { name: 'Limpar filtros' }).click();
  await expect.poll(() => servidor.consultas.at(-1)!.has('busca')).toBe(false);
  expect(servidor.cartoesPedidos()).toEqual(['item/inter/3456']);
  await expect(filtro(page)).toHaveText('1 de 2 cartões');
  await expect(lista(page).getByRole('heading', { level: 3 })).toHaveCount(1);
});

test('RESP-13 o filtro funciona pelo teclado e Escape devolve o foco ao controle', async ({ page }) => {
  await new Servidor().instalar(page);
  await expect(filtro(page)).toBeEnabled();
  await filtro(page).focus();
  await page.keyboard.press('Enter');
  await expect(filtro(page)).toHaveAttribute('aria-expanded', 'true');
  await page.keyboard.press('Tab');
  await expect(caixa(page, 'Inter · Final 3456')).toBeFocused();
  await page.keyboard.press('Tab');
  await page.keyboard.press('Space');
  await expect(filtro(page)).toHaveText('1 de 2 cartões');
  await expect(caixa(page, 'Itaú · Final 1234')).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(menu(page)).toHaveCount(0);
  await expect(filtro(page)).toBeFocused();
  await expect(filtro(page)).toHaveText('1 de 2 cartões');
  // Sair do menu com Tab também o fecha.
  await page.keyboard.press('Enter');
  for (let passo = 0; passo < 3; passo++) await page.keyboard.press('Tab');
  await page.keyboard.press('Tab');
  await expect(menu(page)).toHaveCount(0);
});

test('RESP-13 RESP-14 trocar de aba recomeça com todos os cartões, sem mostrar o recorte anterior', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await manterInter(page);
  let liberar = () => {};
  const espera = new Promise<void>(resolve => { liberar = resolve; });
  servidor.intervir = async (_, __, responder) => { await espera; await responder(); };
  await aba(page, 'Você').click();
  await expect(page.getByText('Abrindo a fatura…')).toBeVisible();
  await expect(page.getByText('Padaria do Bairro')).toHaveCount(0);
  await expect(aviso(page)).toHaveCount(0);
  await expect(menu(page)).toHaveCount(0);
  await expect(filtro(page)).toHaveText('Todos os cartões');
  await expect(filtro(page)).toBeDisabled();
  liberar();
  await expect(valor(page)).toHaveText('R$ 1306,67');
  servidor.intervir = undefined;
  await aba(page, 'Gabi').click();
  await expect(valor(page)).toHaveText('R$ 110,00');
  await expect(filtro(page)).toHaveText('Todos os cartões');
});

test('RESP-14 a resposta antiga que chega depois não substitui a seleção atual', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/');
  await expect(filtro(page)).toBeEnabled();
  const retidas: (() => Promise<void>)[] = [];
  servidor.intervir = async (_, consulta, responder) => {
    if (consulta.getAll('cartaoId').length === 4) retidas.push(responder);
    else await responder();
  };
  await filtro(page).click();
  await caixa(page, 'Inter · Final 3456').uncheck();
  await expect.poll(() => retidas.length).toBe(1);
  // A última visão confirmada continua na tela enquanto a seleção carrega.
  await expect(filtro(page)).toHaveText('Todos os cartões');
  await expect(lista(page).getByRole('heading', { level: 3 })).toHaveText([/^Inter/, /^Itaú/, /^Nubank/]);
  await caixa(page, 'Itaú · Final 1234').uncheck();
  await expect(filtro(page)).toHaveText('3 de 5 cartões');
  await retidas[0]().catch(() => {});
  await page.waitForTimeout(200);
  await expect(filtro(page)).toHaveText('3 de 5 cartões');
  await expect(page.getByText('Plano de celular')).toHaveCount(0);
  await expect(caixa(page, 'Inter · Final 3456')).not.toBeChecked();
});

test('RESP-14 a busca do recorte anterior não aparece com o resumo do recorte novo', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await page.getByRole('searchbox').fill('p');
  await expect(page.locator('.situacao-revisao')).toContainText('2 de 2');
  const retidas: (() => Promise<void>)[] = [];
  servidor.intervir = async (_, consulta, responder) => {
    if (consulta.has('busca')) retidas.push(responder);
    else await responder();
  };
  await manterInter(page);
  await expect(valor(page)).toHaveText('R$ 30,00');
  await expect(page.getByText('Buscando lançamentos…')).toBeVisible();
  await expect(page.getByText('Plano de celular')).toHaveCount(0);
  await retidas.at(-1)!();
  await expect(page.locator('.situacao-revisao')).toContainText('1 de 1');
});

test('RESP-14 editar uma compra consulta de novo a seleção ativa, na aba e na Geral', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  for (const visao of ['Gabi', 'Geral']) {
    if (visao === 'Geral') {
      await aba(page, 'Geral').click();
      await filtro(page).click();
      for (const nome of ['Itaú · Final 1234', 'Itaú · Final 2345', 'Nubank · Final 5530', 'Nubank · Final 7788']) await caixa(page, nome).uncheck();
      await expect(filtro(page)).toHaveText('1 de 5 cartões');
    } else await manterInter(page);
    const destino = visao === 'Gabi' ? 'Mãe' : 'Você';
    await page.getByRole('button', { name: 'Responsável por Padaria do Bairro' }).click();
    await page.getByRole('menuitemradio', { name: destino }).click();
    // Na aba, a parte de Gabi zera. Na Geral, a tabela mostra quem recebeu.
    if (visao === 'Gabi') await expect(gastos(page)).not.toContainText('R$ 30,00');
    else await expect(totais(page).getByRole('row', { name: `${destino} R$ 30,00` })).toBeVisible();
    await expect(valor(page)).toHaveText('R$ 30,00');
    await expect(lista(page).getByRole('heading', { level: 3 })).toHaveCount(1);
    expect(servidor.cartoesPedidos()).toEqual(['item/inter/3456']);
  }
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(filtro(page)).toHaveText('1 de 5 cartões');
  await expect(valor(page)).toHaveText('R$ 30,00');
});

test('RESP-14 a seleção que perdeu a validade volta a todos os cartões, e a aba perdida volta à Geral', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await manterInter(page);
  await page.keyboard.press('Escape');
  servidor.cartoes[0].dono = mae.id;
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(valor(page)).toHaveText('R$ 80,00');
  await expect(filtro(page)).toHaveText('Todos os cartões');
  await expect(page.getByRole('alert')).toHaveCount(0);
  servidor.cartoes[1].dono = mae.id;
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(aba(page, 'Geral')).toHaveAttribute('aria-current', 'true');
  await expect(filtro(page)).toHaveText('Todos os cartões');
});

test('RESP-14 a busca em uma seleção que perdeu a validade se recupera sozinha', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await manterInter(page);
  servidor.cartoes[0].dono = mae.id;
  await page.getByRole('searchbox').fill('plano');
  await expect(page.locator('.situacao-revisao')).toContainText('1 de 1 lançamento');
  await expect(valor(page)).toHaveText('R$ 80,00');
});

test('RESP-14 a falha ao trocar mantém a seleção confirmada e permite repetir', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await filtro(page).click();
  servidor.intervir = route => route.fulfill({ status: 500 });
  await caixa(page, 'Itaú · Final 1234').click();
  await expect(page.getByRole('alert')).toContainText('Não deu para trocar os cartões');
  // O menu aberto cobriria o aviso.
  await expect(menu(page)).toHaveCount(0);
  await expect(filtro(page)).toBeFocused();
  await expect(filtro(page)).toHaveText('Todos os cartões');
  await expect(valor(page)).toHaveText('R$ 110,00');
  await filtro(page).click();
  await expect(caixa(page, 'Itaú · Final 1234')).toBeChecked();
  await page.keyboard.press('Escape');
  servidor.intervir = undefined;
  await page.getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(valor(page)).toHaveText('R$ 30,00');
  await expect(page.getByRole('alert')).toHaveCount(0);
});

test('RESP-14 a alteração que falhou continua avisada quando o cartão sai do recorte', async ({ page }) => {
  const servidor = new Servidor();
  servidor.intervirNaAtribuicao = route => route.fulfill({ status: 404 });
  await servidor.instalar(page);
  await abrirBancos(page);
  await page.getByRole('button', { name: 'Responsável por Plano de celular' }).click();
  await page.getByRole('menuitemradio', { name: 'Mãe' }).click();
  await expect(page.getByRole('alert')).toContainText('Não deu para salvar');
  await manterInter(page);
  await expect(page.getByRole('alert')).toContainText('Não deu para concluir a alteração em Plano de celular');
  await page.getByRole('button', { name: 'Mostrar lançamento' }).click();
  await expect(filtro(page)).toHaveText('Todos os cartões');
  await expect(page.getByRole('button', { name: 'Responsável por Plano de celular' })).toBeVisible();
});
