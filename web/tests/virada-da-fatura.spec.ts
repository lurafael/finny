import { expect, test, type Page, type Route } from '@playwright/test';
import { catalogo, fatura, gabi, instalar as instalarPadrao, voce } from './fatura-do-canvas';
import { dinheiro } from './grupos';

// Os casos levam o número do critério no plano da Spec 08. Quem fecha, em que mês e o que soma têm testes próprios no servidor.
type Resposta = ReturnType<typeof fatura>;
const DEZEMBRO = '2027-01', JANEIRO = '2027-02';
const meses = {
  [DEZEMBRO]: { id: DEZEMBRO, nome: 'Dezembro', nomeComAno: 'Dezembro de 2026', vencimento: 'janeiro', anterior: null,
    proximo: { id: JANEIRO, nome: 'janeiro' }, inicial: true, todasFechadas: false },
  [JANEIRO]: { id: JANEIRO, nome: 'Janeiro', nomeComAno: 'Janeiro de 2027', vencimento: 'fevereiro', anterior: { id: DEZEMBRO, nome: 'dezembro' },
    proximo: null, inicial: false, todasFechadas: false },
};

const trocarLinhas = (dados: Resposta, trocar: (linha: { id: string }) => object[]): Resposta => JSON.parse(JSON.stringify(dados), (_, valor) =>
  Array.isArray(valor) && valor.some(item => item?.id === 'restaurante') ? valor.flatMap(trocar) : valor);
const comRestaurante = (dados: Resposta, mudanca: object) => trocarLinhas(dados, linha => [linha.id === 'restaurante' ? { ...linha, ...mudanca } : linha]);
const semRestaurante = (dados: Resposta) => trocarLinhas(dados, linha => linha.id === 'restaurante' ? [] : [linha]);

/** Dezembro, com o Nubank fechado, e janeiro, em que só Você tem cartão. */
class Servidor {
  falharMes?: string;
  /** Segura as respostas de um mês até o teste liberar. */
  espera?: Promise<void>;
  ajustar: (dados: Resposta) => object = dados => dados;
  consultas: URLSearchParams[] = [];

  ler(mes: keyof typeof meses, responsavelId: string | null, cartaoIds: string[]) {
    const base = fatura(responsavelId);
    const dezembro = mes === DEZEMBRO;
    const fechado = (nome: string) => dezembro && nome.startsWith('Nubank') ? { data: '30/12' } : null;
    return this.ajustar({ ...base, vencimento: mes, mes: meses[mes], abas: dezembro ? [voce, gabi] : [voce],
      total: dezembro ? base.total : dinheiro(12345),
      cartoesDaVisao: base.cartoesDaVisao.map(cartao => ({ ...cartao, selecionado: !cartaoIds.length || cartaoIds.includes(cartao.id) })),
      cartoes: base.cartoes.map((cartao: { nome: string }) => ({ ...cartao, fechada: fechado(cartao.nome) })),
      bancos: base.bancos.map((banco: { nome: string }) => ({ ...banco, fechada: fechado(banco.nome) })) } as unknown as Resposta);
  }

  async responder(route: Route) {
    const consulta = new URL(route.request().url()).searchParams;
    this.consultas.push(consulta);
    const mes = consulta.get('mes') ?? DEZEMBRO;
    const pessoa = consulta.get('responsavelId');
    if (!(mes in meses)) return route.fulfill({ status: 404, json: { detail: 'Este mês não pode ser aberto.' } });
    if (mes === JANEIRO && pessoa === gabi.id) return route.fulfill({ status: 404, json: { title: 'Not Found' } });
    if (mes === JANEIRO) await this.espera;
    if (mes === this.falharMes) return route.fulfill({ status: 500, json: {} });
    return route.fulfill({ json: this.ler(mes as keyof typeof meses, pessoa, consulta.getAll('cartaoId')) });
  }

  async instalar(page: Page, caminho = '/') {
    await instalarPadrao(page, '/configuracoes');
    await page.route('**/api/configuracoes/cartoes', route => route.fulfill({ json: catalogo() }));
    await page.route('**/api/faturas/aberta*', route => this.responder(route));
    await page.goto(caminho);
  }
}

const mesAtual = (page: Page) => page.getByRole('group', { name: 'Mês das compras' });
const seta = (page: Page, nome: string) => mesAtual(page).getByRole('button', { name: nome });
const aba = (page: Page, nome: string) => page.getByRole('group', { name: 'Visão dos cartões' }).getByRole('button', { name: nome, exact: true });
const banco = (page: Page, nome: string) => page.getByRole('region', { name: nome, exact: true });
const valor = (page: Page) => page.locator('.fatura-valor .valor');
const aviso = (page: Page) => page.locator('.aviso-gravacao');
const restaurante = (page: Page) => page.locator('.lanc').filter({ hasText: 'Restaurante da Praça' });
const parametros = (page: Page) => Object.fromEntries(new URL(page.url()).searchParams);

test('4 as setas trocam o mês no endereço, mantêm a aba e voltam a todos os cartões, sem busca', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/?responsavel=' + voce.id);
  await expect(mesAtual(page)).toHaveText('Dezembro vence em janeiro');
  await expect(seta(page, 'Mês anterior')).toBeDisabled();
  await page.getByRole('button', { name: 'Todos os cartões' }).click();
  await page.locator('.filtro-lista input').first().click();
  await expect(page.getByText(/^Você está vendo/)).toBeVisible();
  await page.keyboard.press('Escape');
  await page.getByRole('searchbox').fill('mercado');
  await expect.poll(() => servidor.consultas.at(-1)!.get('busca')).toBe('mercado');

  await seta(page, 'Próximo mês: janeiro').click();
  await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
  expect(parametros(page)).toEqual({ responsavel: voce.id, mes: JANEIRO });
  await expect(aba(page, 'Você')).toHaveAttribute('aria-current', 'true');
  await expect(page.getByRole('button', { name: 'Todos os cartões' })).toBeVisible();
  await expect(page.getByRole('searchbox')).toHaveValue('');
  const ultima = servidor.consultas.at(-1)!;
  expect([ultima.get('mes'), ultima.get('busca'), ultima.getAll('cartaoId')]).toEqual([JANEIRO, null, []]);
  await expect(seta(page, 'Próximo mês')).toBeDisabled();

  await page.reload();
  await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
  await aba(page, 'Geral').click();
  await expect(valor(page)).toHaveText('R$ 123,45');
  expect(parametros(page)).toEqual({ mes: JANEIRO });
  await seta(page, 'Mês anterior: dezembro').click();
  await expect(mesAtual(page)).toHaveText('Dezembro vence em janeiro');
  expect(parametros(page)).toEqual({ mes: DEZEMBRO });
});

test('4 a busca consulta o mês da tela', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/?mes=' + JANEIRO);
  await page.getByRole('searchbox').fill('mercado');
  await expect.poll(() => servidor.consultas.at(-1)!.get('busca')).toBe('mercado');
  expect(servidor.consultas.every(consulta => consulta.get('mes') === JANEIRO)).toBe(true);
});

test('5 a pessoa sem cartão no mês leva à Geral dele, e o mês indisponível leva ao inicial', async ({ page }) => {
  await new Servidor().instalar(page, '/?responsavel=' + gabi.id);
  await seta(page, 'Próximo mês: janeiro').click();
  await expect(valor(page)).toHaveText('R$ 123,45');
  await expect(aba(page, 'Geral')).toHaveAttribute('aria-current', 'true');
  expect(parametros(page)).toEqual({ mes: JANEIRO });

  await page.goto(`/?responsavel=${gabi.id}&mes=2031-01`);
  await expect(mesAtual(page)).toHaveText('Dezembro vence em janeiro');
  await expect(aba(page, 'Gabi')).toHaveAttribute('aria-current', 'true');
  expect(parametros(page)).toEqual({ responsavel: gabi.id });
});

test('6 durante uma atualização, as setas e Ver janeiro ficam bloqueados', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  let liberar = () => {};
  const espera = new Promise<void>(resolver => { liberar = resolver; });
  await page.route('**/api/pluggy/atualizacoes*', async route => { await espera; await route.fulfill({ json: servidor.ler(DEZEMBRO, null, []) }); });
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(seta(page, 'Próximo mês: janeiro')).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Ver janeiro' })).toBeDisabled();
  await seta(page, 'Próximo mês: janeiro').click({ force: true });
  expect(parametros(page)).toEqual({});
  liberar();
  await expect(seta(page, 'Próximo mês: janeiro')).toBeEnabled();
});

test('6 atualizar em outro mês continua nele', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page, '/?mes=' + JANEIRO);
  await page.route('**/api/pluggy/atualizacoes*', route => route.fulfill({ json: servidor.ler(DEZEMBRO, null, []) }));
  await expect(valor(page)).toHaveText('R$ 123,45');
  const antes = servidor.consultas.length;
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect.poll(() => servidor.consultas.length).toBeGreaterThan(antes);
  await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
  await expect(valor(page)).toHaveText('R$ 123,45');
});

test('6 a falha do mês mostra o aviso sem valores de outro mês, e dá para voltar', async ({ page }) => {
  const servidor = new Servidor();
  servidor.falharMes = JANEIRO;
  let liberar = () => {};
  servidor.espera = new Promise<void>(resolver => { liberar = resolver; });
  await servidor.instalar(page);
  await expect(valor(page)).toBeVisible();
  await seta(page, 'Próximo mês: janeiro').click();
  await expect(page.getByText('Abrindo a fatura…')).toBeVisible();
  await expect(valor(page)).toHaveCount(0);
  liberar();
  await expect(page.getByRole('alert')).toContainText('Não deu para consultar a fatura.');
  await expect(page.getByRole('alert').getByRole('button', { name: 'Tentar de novo' })).toBeVisible();
  await expect(page.getByText(/R\$/)).toHaveCount(0);
  await expect(mesAtual(page)).toContainText('Janeiro');
  await seta(page, 'Mês anterior: dezembro').click();
  await expect(mesAtual(page)).toHaveText('Dezembro vence em janeiro');
  await expect(valor(page)).toBeVisible();
});

test('7 o banco fechado mostra a data e leva ao mês seguinte', async ({ page }) => {
  await new Servidor().instalar(page);
  await expect(banco(page, 'Nubank').locator('.banco-topo')).toContainText('Fechada em 30/12');
  await expect(page.getByText(/^Fechada/)).toHaveCount(1);
  await banco(page, 'Nubank').getByRole('button', { name: 'Nubank' }).click();
  // O cartão não repete o que a linha do banco já diz.
  await expect(page.getByText(/^Fechada/)).toHaveCount(1);
  await page.getByRole('button', { name: 'Ver janeiro' }).click();
  await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
  await expect(page.getByText(/^Fechada/)).toHaveCount(0);
});

test('7 sem data mostra só Fechada, e com uma conta aberta a etiqueta fica no cartão', async ({ page }) => {
  const servidor = new Servidor();
  servidor.ajustar = dados => ({ ...dados,
    bancos: dados.bancos.map((item: { nome: string }) => ({ ...item, fechada: item.nome === 'Nubank' ? { data: null } : null })),
    cartoes: dados.cartoes.map((item: { nome: string }) => ({ ...item, fechada: item.nome.startsWith('Nubank') ? { data: null } : item.nome === 'Itaú · Final 1234' ? { data: '28/12' } : null })) });
  await servidor.instalar(page);
  await expect(banco(page, 'Nubank').getByText('Fechada', { exact: true })).toBeVisible();
  await expect(banco(page, 'Itaú').getByText(/^Fechada/)).toHaveCount(0);
  await banco(page, 'Itaú').getByRole('button', { name: 'Itaú' }).click();
  await expect(banco(page, 'Itaú').locator('.cartao-bloco').filter({ hasText: '1234' }).getByText('Fechada em 28/12')).toBeVisible();
  await expect(banco(page, 'Itaú').getByText(/^Fechada/)).toHaveCount(1);
  await expect(banco(page, 'Itaú').getByRole('button', { name: /^Ver / })).toHaveCount(0);
});

test('7 e 12 com tudo fechado, o título muda, e sem mês seguinte não há botão', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await expect(page.getByRole('heading', { name: 'Faturas em aberto' })).toBeVisible();
  await expect(page.getByText('Os valores podem mudar até o fechamento.')).toBeVisible();
  servidor.ajustar = dados => ({ ...dados, mes: { ...dados.mes, proximo: null, todasFechadas: true } });
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Faturas fechadas' })).toBeVisible();
  await expect(page.getByText('Os valores podem mudar até o fechamento.')).toHaveCount(0);
  await expect(page.getByText('Fechada em 30/12')).toBeVisible();
  await expect(page.getByRole('button', { name: /^Ver / })).toHaveCount(0);
});

test('14 a edição, Desfazer e Atualizar continuam no mês e na aba, com os valores novos', async ({ page }) => {
  const servidor = new Servidor();
  let dono = voce, versao = 0;
  const pedidos: string[] = [];
  servidor.ajustar = dados => comRestaurante(dados, { responsavel: dono.nome, atribuicao: { responsavelId: dono.id, versao } });
  await servidor.instalar(page, `/?mes=${JANEIRO}&responsavel=${voce.id}`);
  await page.route('**/lancamentos/restaurante/divisao{,/desfazer}*', route => {
    const url = new URL(route.request().url());
    pedidos.push(url.searchParams.get('mes')!);
    versao++;
    dono = url.pathname.endsWith('desfazer') ? voce : { ...voce, nome: 'Você e Gabi' };
    const divisao = dono === voce ? null : { versao, categoria: 'Compras do mês', partes: [
      { responsavelId: voce.id, nome: 'Você', valor: dinheiro(4000) }, { responsavelId: gabi.id, nome: 'Gabi', valor: dinheiro(4000) }] };
    servidor.ajustar = dados => ({ ...comRestaurante(dados, { responsavel: dono.nome, divisao,
      atribuicao: divisao ? null : { responsavelId: voce.id, versao } }), total: dinheiro(divisao ? 8345 : 12345) });
    return route.fulfill({ json: { fatura: servidor.ler(JANEIRO, null, []), versaoConfirmada: versao, quantidade: 1, comProximos: false } });
  });
  await page.route('**/api/pluggy/atualizacoes*', route => {
    pedidos.push(new URL(route.request().url()).searchParams.get('mes')!);
    return route.fulfill({ json: servidor.ler(JANEIRO, null, []) });
  });
  const naMesmaTela = async (total: string) => {
    await expect(valor(page)).toHaveText(total);
    await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
    expect(parametros(page)).toEqual({ mes: JANEIRO, responsavel: voce.id });
  };
  await banco(page, 'Itaú').getByRole('button', { name: 'Itaú' }).click();
  await restaurante(page).getByRole('button', { name: /^Responsável/ }).click();
  await page.getByRole('menuitem', { name: 'Dividir com Gabi' }).click();
  await naMesmaTela('R$ 83,45');
  await page.getByRole('button', { name: 'Desfazer', exact: true }).click();
  await naMesmaTela('R$ 123,45');
  await expect(page.getByText(/Divisão desfeita/)).toBeVisible();
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect.poll(() => pedidos).toEqual([JANEIRO, JANEIRO, JANEIRO]);
  await naMesmaTela('R$ 123,45');
});

test('14 a atualização que fecha o mês inicial continua nele, também ao trocar de aba', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await page.route('**/api/pluggy/atualizacoes*', route => {
    expect(new URL(route.request().url()).searchParams.get('mes')).toBe(DEZEMBRO);
    servidor.ajustar = dados => ({ ...dados, mes: { ...dados.mes, inicial: false, todasFechadas: true } });
    return route.fulfill({ json: servidor.ler(DEZEMBRO, null, []) });
  });
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(page.getByRole('heading', { name: 'Faturas fechadas' })).toBeVisible();
  await expect(mesAtual(page)).toHaveText('Dezembro vence em janeiro');
  await aba(page, 'Gabi').click();
  await expect(aba(page, 'Gabi')).toHaveAttribute('aria-current', 'true');
  expect(parametros(page)).toEqual({ responsavel: gabi.id, mes: DEZEMBRO });
});

test('14 a falha fora do mês inicial confere a compra naquele mês e não diz que ela saiu', async ({ page }) => {
  const servidor = new Servidor();
  // O restaurante só existe em janeiro.
  servidor.ajustar = dados => dados.vencimento === JANEIRO ? dados : semRestaurante(dados);
  await servidor.instalar(page, '/?mes=' + JANEIRO);
  await page.route('**/lancamentos/restaurante/atribuicao*', route => route.fulfill({ status: 500, json: {} }));
  await banco(page, 'Itaú').getByRole('button', { name: 'Itaú' }).click();
  servidor.consultas = [];
  await restaurante(page).getByRole('button', { name: /^Responsável/ }).click();
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await expect.poll(() => servidor.consultas.length).toBeGreaterThan(0);
  expect(servidor.consultas.every(consulta => consulta.get('mes') === JANEIRO)).toBe(true);
  await expect(restaurante(page).getByRole('button', { name: 'Conferir alteração', exact: true })).toBeVisible();
  await expect(page.getByText('A compra saiu desta fatura.')).toHaveCount(0);
});

test('15 e 18 ocultar no mês fechado manda o mês da tela e baixa só o total dele', async ({ page }) => {
  const servidor = new Servidor();
  let oculta = false;
  const selecao = { categoria: 'compras-do-mes', oculto: false };
  servidor.ajustar = dados => ({ ...comRestaurante(dados, { selecao: { ...selecao, oculto: oculta }, oculto: oculta }),
    total: dinheiro(oculta ? 7345 : 12345), mes: { ...dados.mes, todasFechadas: true },
    revisao: { ...dados.revisao, categorias: [...dados.revisao.categorias, ...(oculta ? [{ chave: 'ocultos', nome: 'Ocultos', quantidade: 1 }] : [])] } });
  await servidor.instalar(page, '/?mes=' + JANEIRO);
  const filtros: string[] = [];
  await page.route('**/lancamentos/lote/previa', route => {
    filtros.push(route.request().postDataJSON().filtros.mes);
    const plano = { referencia: 'plano', quantidade: 1, linhas: [], valor: dinheiro(5000) };
    return route.fulfill({ json: { exigeConfirmacao: false, nesteMes: plano, completa: null } });
  });
  await page.route('**/lancamentos/lote*', route => {
    filtros.push(new URL(route.request().url()).searchParams.get('mes')!);
    oculta = true;
    return route.fulfill({ json: { operacaoId: crypto.randomUUID(), estado: 'gravada', quantidadeAlterada: 1, fatura: servidor.ler(JANEIRO, null, []) } });
  });
  await banco(page, 'Itaú').getByRole('button', { name: 'Itaú' }).click();
  await page.route('**/api/responsaveis', route => route.fulfill({ json: { id: crypto.randomUUID(), nome: 'Tia' } }));
  await page.getByRole('button', { name: 'Novo' }).click();
  await page.getByRole('menuitem', { name: /responsável/i }).click();
  await page.getByRole('dialog').getByRole('textbox').fill('Tia');
  await page.keyboard.press('Enter');
  await expect(aviso(page)).toContainText('Tia adicionado');
  await page.getByRole('checkbox', { name: 'Selecionar Restaurante da Praça' }).check();
  await page.getByRole('button', { name: 'Ocultar do total' }).click();
  await expect(valor(page)).toHaveText('R$ 73,45');
  // O aviso novo toma o lugar do anterior, e o **Desfazer** dele fica livre.
  await expect(aviso(page)).toHaveText(/^Lançamentos fora do total/);
  expect(filtros).toEqual([JANEIRO, JANEIRO]);
  await page.route('**/api/pluggy/atualizacoes*', route => route.fulfill({ json: servidor.ler(JANEIRO, null, []) }));
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(aviso(page)).toHaveCount(0);
  await page.setViewportSize({ width: 375, height: 844 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(375);
  await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
});

for (const [data, mensagem] of [['10/01/2027', /adicionado em Pix e outros$/], ['28/12/2026', /adicionado em Pix e outros de dezembro( de 2026)?$/]] as const)
  test(`20 Novo em janeiro com data ${data} avisa o mês só quando é outro`, async ({ page }) => {
    const servidor = new Servidor();
    await servidor.instalar(page, '/?mes=' + JANEIRO);
    await page.route('**/api/pix-e-outros*', route => {
      expect(new URL(route.request().url()).searchParams.get('mes')).toBe(JANEIRO);
      const { id, descricao, data: dia } = route.request().postDataJSON();
      if (dia.startsWith('2027-01')) servidor.ajustar = dados => ({ ...dados, pixEOutros: { mesExibicao: 'janeiro', total: dinheiro(2000), totalVisivel: dinheiro(2000),
        quantidadeTotal: 1, quantidadeVisivel: 1, lancamentos: [{ id, descricao, data, tipo: 'Compra do mês', valor: dinheiro(2000), responsavel: 'Você',
          versaoTipo: 1, atribuicao: { responsavelId: voce.id, versao: 1 }, divisao: null, manual: true, repeticao: null, itens: null }] } });
      return route.fulfill({ json: servidor.ler(JANEIRO, null, []) });
    });
    await page.getByRole('button', { name: 'Novo' }).click();
    await page.getByRole('menuitem', { name: /lançamento/i }).click();
    const janela = page.getByRole('dialog');
    await janela.getByLabel(/Descrição/).fill('Feira');
    await janela.getByLabel(/Valor/).fill('20,00');
    await janela.getByLabel('Data do gasto').fill(data);
    await janela.getByRole('button', { name: /Adicionar|Salvar/ }).click();
    await expect(page.locator('.aviso-gravacao, [role=status]').getByText(mensagem)).toBeVisible();
    await expect(mesAtual(page)).toHaveText('Janeiro vence em fevereiro');
  });

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`4 e 7 em ${largura} px, o mês e o banco fechado cabem na tela`, async ({ page }, info) => {
    await page.setViewportSize({ width: largura, height: altura });
    await new Servidor().instalar(page);
    await expect(page.getByRole('button', { name: 'Ver janeiro' })).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
    const caixa = (await mesAtual(page).boundingBox())!;
    expect(Math.round(caixa.width)).toBe(largura === 375 ? 347 : 224);
    const lado = largura === 375 ? 44 : 36;
    expect(await seta(page, 'Próximo mês: janeiro').boundingBox()).toMatchObject({ width: lado, height: lado });
    await page.screenshot({ path: info.outputPath(`mes-${largura}.png`), fullPage: true });
  });

const parcela = (descricao: string, centavos: number) => ({ id: descricao, descricao, valor: dinheiro(centavos) });
const terminam = (terminamEm: string, alivia: string, ...compras: ReturnType<typeof parcela>[]) => ({ terminamEm, alivia, compras,
  total: dinheiro(compras.reduce((total, { valor: { decimal } }) => total + Math.round(Number(decimal) * 100), 0)) });
const emDezembro = terminam('dezembro', 'janeiro', parcela('Curso online', 15000), parcela('Fone de ouvido', 5000));
const emJaneiro = terminam('janeiro', 'fevereiro', parcela('Mesa de escritório', 12000));
const ultimas = (page: Page) => page.getByRole('region', { name: 'Últimas parcelas' });

test('21 e 22 a linha diz quanto alivia, começa fechada e mostra as compras por mês', async ({ page }) => {
  const servidor = new Servidor();
  servidor.ajustar = dados => ({ ...dados, ultimasParcelas: dados.abaAtiva ? [emDezembro, emJaneiro] : null });
  await servidor.instalar(page, '/?responsavel=' + voce.id);
  const linha = ultimas(page).getByRole('button');
  await expect(linha).toHaveText('Últimas parcelas: janeiro alivia R$ 200,00, fevereiro mais R$ 120,00');
  await expect(linha).toHaveAttribute('aria-expanded', 'false');
  await expect(ultimas(page).getByRole('listitem')).toHaveCount(0);
  await linha.focus();
  await page.keyboard.press('Enter');
  await expect(ultimas(page).getByRole('region', { name: 'Terminam em dezembro' }).getByRole('listitem'))
    .toHaveText(['Curso onlineR$ 150,00', 'Fone de ouvidoR$ 50,00']);
  await expect(ultimas(page).getByRole('region', { name: 'Terminam em janeiro' }).getByRole('listitem')).toHaveText(['Mesa de escritórioR$ 120,00']);

  const topo = async (alvo: ReturnType<Page['locator']>) => (await alvo.boundingBox())!.y;
  expect(await topo(ultimas(page))).toBeGreaterThan(await topo(page.getByRole('region', { name: 'Gastos de Você' })));
  expect(await topo(ultimas(page))).toBeLessThan(await topo(banco(page, 'Itaú')));

  // A busca refaz a lista, e a linha continua aberta.
  await page.getByRole('searchbox').fill('mercado');
  await expect.poll(() => servidor.consultas.at(-1)!.get('busca')).toBe('mercado');
  await expect(linha).toHaveAttribute('aria-expanded', 'true');
  await linha.click();
  await expect(ultimas(page).getByRole('listitem')).toHaveCount(0);

  await aba(page, 'Geral').click();
  await expect(aba(page, 'Geral')).toHaveAttribute('aria-current', 'true');
  await expect(banco(page, 'Itaú')).toBeVisible();
  await expect(ultimas(page)).toHaveCount(0);
});

test('21 e 26 só com janeiro, a frase começa por fevereiro, e sem grupos a linha não aparece', async ({ page }) => {
  const servidor = new Servidor();
  servidor.ajustar = dados => ({ ...dados, ultimasParcelas: dados.mes.id === DEZEMBRO ? [emJaneiro] : null });
  await servidor.instalar(page, '/?responsavel=' + voce.id);
  await expect(ultimas(page).getByRole('button')).toHaveText('Últimas parcelas: fevereiro alivia R$ 120,00');
  await seta(page, 'Próximo mês: janeiro').click();
  await expect(banco(page, 'Itaú')).toBeVisible();
  await expect(ultimas(page)).toHaveCount(0);
});

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`27 em ${largura} px, a linha aberta cabe na tela, mesmo com um nome longo`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    servidor.ajustar = dados => ({ ...dados, ultimasParcelas: [terminam('dezembro', 'janeiro', parcela('Loja'.repeat(30), 123456789)), emJaneiro] });
    await servidor.instalar(page, '/?responsavel=' + voce.id);
    await ultimas(page).getByRole('button').click();
    await expect(ultimas(page).getByRole('listitem')).toHaveCount(2);
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
    for (const item of await ultimas(page).getByRole('listitem').all())
      expect(await item.evaluate(linha => linha.scrollWidth <= linha.clientWidth)).toBe(true);
  });
