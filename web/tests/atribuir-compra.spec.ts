import { expect, test, type Page } from '@playwright/test';
import { abrirPrimeiroBanco, agrupar, emBancos } from './grupos';

test.beforeEach(({ page }) => abrirPrimeiroBanco(page));

const dinheiro = (centavos: number) => ({
  decimal: (centavos / 100).toFixed(2),
  formatado: `${centavos < 0 ? '-' : ''}R$ ${(Math.abs(centavos) / 100).toFixed(2).replace('.', ',')}`,
});
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const ana = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Ana' };
const compras = [{ id: 'mercado', descricao: 'Mercado', centavos: 10000 }, { id: 'farmacia', descricao: 'Farmácia', centavos: 5000 }];

/** Reproduz a resposta do servidor para uma lista de compras e o responsável salvo em cada uma. */
type Atribuicoes = Record<string, { responsavel: typeof voce; versao: number }>;
function fatura(atribuicoes: Atribuicoes = {}, responsaveis = [voce, ana], itens = compras) {
  const linhas = itens.map(({ id, descricao, centavos }) => {
    const { responsavel, versao } = atribuicoes[id] ?? { responsavel: voce, versao: 0 };
    return { id, descricao, centavos, data: '18/12/2026', tipo: 'Compra do mês', valor: dinheiro(centavos),
      responsavel: responsavel.nome, atribuicao: { responsavelId: responsavel.id, versao } };
  });
  const soma = (lista: typeof linhas) => lista.reduce((total, item) => total + item.centavos, 0);
  const coluna = (centavos: number) => [{ nome: 'Compras do mês', valor: dinheiro(centavos) }];
  const totaisPorResponsavel = responsaveis.map(responsavel => ({ responsavel,
    itens: linhas.filter(linha => linha.atribuicao.responsavelId === responsavel.id) }))
    .filter(({ responsavel, itens }) => responsavel === voce || itens.length)
    .map(({ responsavel, itens }) => ({ responsavel, categorias: coluna(soma(itens)), valor: dinheiro(soma(itens)) }));
  return {
    situacao: 'completa', vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026',
    ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
    cobertura: [{ origem: 'Banco Exemplo', situacao: 'completa', motivo: null }],
    total: dinheiro(soma(linhas)), categorias: coluna(soma(linhas)), responsaveis, totaisPorResponsavel,
    ...emBancos([{ id: 'cartao-1', nome: 'Banco Exemplo · Final 2345', bandeira: 'VISA', subtotal: dinheiro(soma(linhas)),
      situacao: 'completa', vencimentoExibicao: null, ...agrupar(linhas) }]),
  };
}

const controle = (page: Page, compra = 'Mercado') => page.getByRole('button', { name: `Responsável por ${compra}` });
const totais = (page: Page) => page.getByRole('region', { name: 'Totais' });
const comAna: Atribuicoes = { mercado: { responsavel: ana, versao: 1 } };

test.beforeEach(({ page }) => page.route('**/api/auth/sessao', route => route.fulfill({
  json: { estado: 'autenticada', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' },
})));

test('ATR-01 ATR-19 atribuir pelo menu atualiza a linha e transfere o valor em Totais', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura() }));
  await page.route('**/lancamentos/mercado/atribuicao', route => {
    expect(route.request().headers()['x-finny-antifalsificacao']).toBe('token');
    expect(route.request().postDataJSON()).toEqual({ versao: 0, responsavelId: ana.id });
    return route.fulfill({ json: fatura(comAna) });
  });
  await page.goto('/');
  await expect(totais(page).getByRole('row', { name: 'Você R$ 150,00 R$ 150,00' })).toBeVisible();
  await controle(page).click();
  await page.getByRole('menuitemradio', { name: 'Ana' }).click();
  await expect(controle(page)).toHaveText('Ana');
  await expect(controle(page, 'Farmácia')).toHaveText('Você');
  await expect(totais(page).getByRole('row', { name: 'Você R$ 50,00 R$ 50,00' })).toBeVisible();
  await expect(totais(page).getByRole('row', { name: 'Ana R$ 100,00 R$ 100,00' })).toBeVisible();
  await expect(totais(page).getByRole('row', { name: 'Total R$ 150,00 R$ 150,00' })).toBeVisible();
});

test('ATR-09 ATR-10 o menu identifica a escolha atual, volta a Você e ignora a repetição', async ({ page }) => {
  const pedidos: unknown[] = [];
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura(comAna) }));
  await page.route('**/lancamentos/mercado/atribuicao', route => {
    pedidos.push(route.request().postDataJSON());
    return route.fulfill({ json: fatura({ mercado: { responsavel: voce, versao: 2 } }) });
  });
  await page.goto('/');
  await controle(page).click();
  const menu = page.getByRole('menu', { name: 'Responsável por Mercado' });
  await expect(menu.getByRole('menuitemradio')).toHaveText(['Você', 'Ana']);
  await expect(menu.getByRole('menuitemradio', { checked: true })).toHaveText('Ana');
  await expect(menu.getByRole('textbox', { name: 'Buscar ou criar responsável' })).toBeFocused();

  await menu.getByRole('menuitemradio', { name: 'Ana' }).click();
  await expect(menu).toHaveCount(0);
  await expect(controle(page)).toHaveText('Ana');
  expect(pedidos).toEqual([]);

  await controle(page).click();
  await menu.getByRole('menuitemradio', { name: 'Você' }).click();
  await expect(controle(page)).toHaveText('Você');
  await expect(totais(page).getByRole('row', { name: 'Você R$ 150,00 R$ 150,00' })).toBeVisible();
  expect(pedidos).toEqual([{ versao: 1, responsavelId: voce.id }]);
});

test('ATR-09 o teclado percorre o menu e escolhe', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura() }));
  await page.route('**/lancamentos/mercado/atribuicao', route => route.fulfill({ json: fatura(comAna) }));
  await page.goto('/');
  await controle(page).focus();
  await page.keyboard.press('Enter');
  await expect(campo(page)).toBeFocused();
  await page.keyboard.press('ArrowUp');
  await expect(page.getByRole('menuitem', { name: 'Dividir com Ana' })).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await expect(campo(page)).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await expect(page.getByRole('menuitemradio', { name: 'Você' })).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  await expect(controle(page)).toHaveText('Ana');
  await expect(controle(page)).toBeFocused();
});

test('ATR-11 criar o nome digitado atribui a compra e deixa o nome disponível nas outras', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura({}, [voce]) }));
  await page.route('**/lancamentos/mercado/atribuicao', route => {
    expect(route.request().postDataJSON()).toEqual({ versao: 0, nome: 'Ana' });
    return route.fulfill({ json: fatura(comAna) });
  });
  await page.goto('/');
  await controle(page).click();
  await expect(page.getByRole('menuitemradio')).toHaveText(['Você']);
  await expect(page.getByRole('menuitem', { name: /Criar/ })).toHaveCount(0);
  await campo(page).fill(' Ana ');
  await expect(page.getByRole('menuitemradio')).toHaveCount(0);
  await page.getByRole('menuitem', { name: 'Criar “Ana”' }).click();
  await expect(controle(page)).toHaveText('Ana');
  await expect(campo(page)).toHaveCount(0);
  await expect(totais(page).getByRole('row', { name: 'Ana R$ 100,00 R$ 100,00' })).toBeVisible();
  await controle(page, 'Farmácia').click();
  await expect(page.getByRole('menuitemradio')).toHaveText(['Você', 'Ana']);
});

test('ATR-11 digitar filtra as pessoas, e Enter escolhe a que já existe em vez de criar outra', async ({ page }) => {
  const pedidos: unknown[] = [];
  const adriana = { id: 'c0000000-0000-0000-0000-000000000003', nome: 'Adriana' };
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura({}, [voce, adriana, ana]) }));
  await page.route('**/lancamentos/mercado/atribuicao', route => {
    pedidos.push(route.request().postDataJSON());
    return route.fulfill({ json: fatura(comAna) });
  });
  await page.goto('/');
  await controle(page).click();
  await page.keyboard.press('Enter');
  await campo(page).fill('voce');
  await expect(page.getByRole('menuitemradio')).toHaveText(['Você']);
  await expect(page.getByRole('menuitem')).toHaveCount(0);
  await campo(page).fill('ana');
  await expect(page.getByRole('menuitemradio')).toHaveText(['Adriana', 'Ana']);
  await expect(page.getByRole('menuitem')).toHaveText(['Dividir com Adriana', 'Dividir com Ana']);
  await campo(page).press('Enter');
  await expect(controle(page)).toHaveText('Ana');
  await expect(controle(page)).toBeFocused();
  expect(pedidos).toEqual([{ versao: 0, responsavelId: ana.id }]);
});

test('ATR-12 o nome recusado mostra o motivo no campo e mantém o texto para corrigir', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura({}, [voce]) }));
  await page.route('**/lancamentos/mercado/atribuicao', route => route.request().postDataJSON().nome === 'Nome longo'
    ? route.fulfill({ status: 400, contentType: 'application/problem+json',
      body: JSON.stringify({ status: 400, errors: { nome: ['Use até 60 caracteres.'] } }) })
    : route.fulfill({ json: fatura(comAna) }));
  await page.goto('/');
  await controle(page).click();
  const nome = campo(page);
  await nome.fill('Nome longo');
  await nome.press('Enter');
  await expect(nome).toHaveAccessibleDescription('Use até 60 caracteres.');
  await expect(nome).toHaveValue('Nome longo');
  await expect(nome).toBeFocused();
  await expect(page.getByRole('alert')).toHaveCount(1);
  await expect(controle(page)).toHaveText('Você');
  await nome.fill('Ana');
  await expect(page.getByRole('alert')).toHaveCount(0);
  await nome.press('Enter');
  await expect(controle(page)).toHaveText('Ana');
});

/** O campo no alto do menu do responsável. */
const campo = (page: Page) => page.getByRole('textbox', { name: 'Buscar ou criar responsável' });

/** Escolhe Ana para o Mercado pelo menu. */
async function escolherAna(page: Page) {
  await controle(page).click();
  await page.getByRole('menuitemradio', { name: 'Ana' }).click();
}

const bia = { id: 'b0000000-0000-0000-0000-000000000002', nome: 'Bia' };
const semConfirmacao = 'Não deu para confirmar a alteração.';

test('ATR-06 o conflito recarrega a fatura e pede revisão antes de outra tentativa', async ({ page }) => {
  let gravadaEmOutraAba = false;
  const versoes: number[] = [];
  const comBia = { mercado: { responsavel: bia, versao: 1 } };
  await page.route('**/api/faturas/aberta', route => route.fulfill({
    json: gravadaEmOutraAba ? fatura(comBia, [voce, ana, bia]) : fatura() }));
  await page.route('**/lancamentos/mercado/atribuicao', route => {
    versoes.push(route.request().postDataJSON().versao);
    if (gravadaEmOutraAba) return route.fulfill({ json: fatura({ mercado: { responsavel: ana, versao: 2 } }, [voce, ana, bia]) });
    gravadaEmOutraAba = true;
    return route.fulfill({ status: 409 });
  });
  await page.goto('/');
  await escolherAna(page);
  await expect(page.getByRole('alert')).toHaveText('A atribuição mudou. Revise a compra e tente de novo.');
  await expect(controle(page)).toContainText('Bia');
  await expect(totais(page).getByRole('row', { name: 'Bia R$ 100,00 R$ 100,00' })).toBeVisible();
  await escolherAna(page);
  await expect(controle(page)).toHaveText('Ana');
  await expect(page.getByRole('alert')).toHaveCount(0);
  expect(versoes).toEqual([0, 1]);
});

test('ATR-06 a compra que saiu da fatura em aberto mostra a fatura atual com aviso', async ({ page }) => {
  let fechou = false;
  await page.route('**/api/faturas/aberta', route => route.fulfill({
    json: fechou ? fatura({}, [voce, ana], [compras[1]]) : fatura() }));
  await page.route('**/lancamentos/mercado/atribuicao', route => { fechou = true; return route.fulfill({ status: 409 }); });
  await page.goto('/');
  await escolherAna(page);
  await expect(page.getByRole('alert')).toContainText('A compra saiu da fatura em aberto.');
  await expect(controle(page)).toHaveCount(0);
  await expect(controle(page, 'Farmácia')).toBeVisible();
});

test('ATR-07 a falha depois da gravação mostra a atribuição confirmada pela consulta', async ({ page }) => {
  let gravada = false;
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura(gravada ? comAna : {}) }));
  await page.route('**/lancamentos/mercado/atribuicao', route => { gravada = true; return route.fulfill({ status: 500 }); });
  await page.goto('/');
  await escolherAna(page);
  await expect(controle(page)).toHaveText('Ana');
  await expect(totais(page).getByRole('row', { name: 'Ana R$ 100,00 R$ 100,00' })).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});

test('ATR-07 sem resposta no prazo, a escolha fica indeterminada até a consulta confirmar', async ({ page }) => {
  let gravada = false;
  await page.clock.install();
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura(gravada ? comAna : {}) }));
  await page.route('**/lancamentos/mercado/atribuicao', () => { /* O servidor não responde. */ });
  await page.goto('/');
  const envio = page.waitForRequest('**/atribuicao');
  await escolherAna(page);
  await envio;
  await expect(controle(page)).toContainText('Você');
  await page.clock.fastForward(21_000);
  await expect(page.getByRole('alert')).toHaveText(semConfirmacao);
  await expect(controle(page)).toHaveText('Você');
  await expect(controle(page)).toBeDisabled();
  await expect(controle(page, 'Farmácia')).toBeEnabled();

  await page.getByRole('button', { name: 'Conferir alteração', exact: true }).click();
  await expect(page.getByRole('alert')).toHaveText(semConfirmacao);
  gravada = true;
  await page.getByRole('button', { name: 'Conferir alteração', exact: true }).click();
  await expect(controle(page)).toHaveText('Ana');
  await expect(page.getByRole('alert')).toHaveCount(0);
  await expect(controle(page)).toBeEnabled();
});

test('ATR-07 repetir envia a mesma escolha e reconhece a primeira gravação tardia', async ({ page }) => {
  let gravada = false;
  const pedidos: unknown[] = [];
  await page.route('**/api/faturas/aberta', route => pedidos.length === 1 ? route.abort() : route.fulfill({ json: fatura(gravada ? comAna : {}) }));
  await page.route('**/lancamentos/mercado/atribuicao', route => {
    pedidos.push(route.request().postDataJSON());
    if (pedidos.length === 1) return route.abort();
    gravada = true;
    return route.fulfill({ status: 409 });
  });
  await page.goto('/');
  await escolherAna(page);
  await expect(page.getByRole('alert')).toHaveText(semConfirmacao);
  await page.getByRole('button', { name: 'Repetir alteração' }).click();
  await expect(controle(page)).toHaveText('Ana');
  await expect(page.getByRole('alert')).toHaveCount(0);
  expect(pedidos).toEqual([{ versao: 0, responsavelId: ana.id }, { versao: 0, responsavelId: ana.id }]);
});

test('ATR-07 a atualização do banco também resolve o resultado indeterminado', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura() }));
  await page.route('**/lancamentos/mercado/atribuicao', route => route.fulfill({ status: 503 }));
  await page.route('**/api/pluggy/atualizacoes', route => route.fulfill({ json: fatura(comAna) }));
  await page.goto('/');
  await escolherAna(page);
  await expect(page.getByRole('alert')).toHaveText(semConfirmacao);
  await page.getByRole('button', { name: 'Atualizar dados do banco' }).click();
  await expect(controle(page)).toHaveText('Ana');
  await expect(page.getByRole('alert')).toHaveCount(0);
});

test('ATR-07 a recusa do servidor aparece na linha e mantém a atribuição', async ({ page }) => {
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura() }));
  await page.route('**/lancamentos/mercado/atribuicao', route => route.fulfill({ status: 404 }));
  await page.goto('/');
  await escolherAna(page);
  await expect(page.getByRole('listitem').filter({ hasText: 'Mercado' }).getByRole('alert')).toContainText('Não deu para salvar.');
  await expect(controle(page)).toHaveText('Você');
});

test('ATR-18 enquanto salva, anuncia o andamento só ao leitor de tela com o último estado e não reenvia', async ({ page }) => {
  let pedidos = 0;
  let responder = () => {};
  const espera = new Promise<void>(resolve => { responder = resolve; });
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura() }));
  await page.route('**/lancamentos/mercado/atribuicao', async route => {
    pedidos++;
    await espera;
    await route.fulfill({ json: fatura(comAna) });
  });
  await page.goto('/');
  await escolherAna(page);
  await expect(controle(page).getByRole('status')).toHaveText('Salvando…');
  await expect(controle(page).getByRole('status')).toHaveClass('visualmente-oculto');
  await expect(controle(page)).toContainText('Você');
  await expect(totais(page).getByRole('row', { name: 'Você R$ 150,00 R$ 150,00' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Atualizar dados do banco' })).toBeDisabled();
  await controle(page).click({ force: true });
  await controle(page).press('Enter');
  await controle(page, 'Farmácia').click({ force: true });
  await expect(page.getByRole('menu')).toHaveCount(0);
  responder();
  await expect(controle(page)).toHaveText('Ana');
  expect(pedidos).toBe(1);
});

test('ATR-18 cancelar o menu, mesmo com um nome digitado, devolve o foco sem alterar dados', async ({ page }) => {
  let pedidos = 0;
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura() }));
  await page.route('**/atribuicao', route => { pedidos++; return route.abort(); });
  await page.goto('/');
  await controle(page).click();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('menu')).toHaveCount(0);
  await expect(controle(page)).toBeFocused();
  await controle(page).click();
  await campo(page).fill('Bia');
  await page.keyboard.press('Escape');
  await expect(campo(page)).toHaveCount(0);
  await expect(controle(page)).toBeFocused();
  // O nome não fica guardado para a próxima vez.
  await controle(page).click();
  await expect(campo(page)).toHaveValue('');
  await expect(controle(page)).toHaveText('Você');
  expect(pedidos).toBe(0);
});

test('ATR-04 perder a sessão ao salvar descarta a fatura e leva à entrada', async ({ page }) => {
  let encerrada = false;
  await page.route('**/api/auth/sessao', route => route.fulfill({ json: encerrada ? { estado: 'expirada', antifalsificacao: 'token' }
    : { estado: 'autenticada', expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura() }));
  await page.route('**/lancamentos/mercado/atribuicao', route => { encerrada = true; return route.fulfill({ status: 401 }); });
  await page.goto('/');
  await escolherAna(page);
  await expect(page.getByRole('button', { name: 'Entrar com o Google' })).toBeVisible();
  await expect(page.getByText('Mercado')).toHaveCount(0);
});

test('ATR-15 no grupo parcelado, a ação fica na linha da parcela', async ({ page }) => {
  const base = fatura();
  const [parcela] = fatura({}, [voce, ana], [{ id: 'parcela-3', descricao: 'Loja Teste 03/04', centavos: 1000 }]).cartoes[0].lancamentos;
  const estorno = { ...parcela, id: 'estorno-3', descricao: 'Estorno Loja Teste 03/04', tipo: 'Estorno 3/4', atribuicao: null };
  const comGrupo = (responsavel: typeof voce, versao: number) => ({ ...base, cartoes: [{ ...base.cartoes[0], ...agrupar([{
    ...parcela, descricao: 'Loja Teste', tipo: '1 parcela · 1 estorno', responsavel: responsavel.nome, atribuicao: null,
    itens: [{ ...parcela, responsavel: responsavel.nome, atribuicao: { responsavelId: responsavel.id, versao } }, { ...estorno, responsavel: responsavel.nome }],
  }]) }] });
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: comGrupo(voce, 0) }));
  await page.route('**/lancamentos/parcela-3/atribuicao', route => route.fulfill({ json: comGrupo(ana, 1) }));
  await page.goto('/');
  const acoes = page.getByRole('button', { name: /^Responsável por/ });
  await expect(page.getByRole('button', { name: 'Loja Teste' })).toBeVisible();
  await expect(acoes).toHaveCount(0);
  await page.getByRole('button', { name: 'Loja Teste' }).click();
  await expect(acoes).toHaveCount(1);
  await acoes.click();
  await page.getByRole('menuitemradio', { name: 'Ana' }).click();
  await expect(acoes).toHaveText('Ana');
  await expect(page.locator('.item-compra', { hasText: 'Estorno Loja Teste' }).locator('.lanc-resp')).toHaveText('Ana');
  await expect(page.locator('.compra-agrupada > .lanc-campos > .lanc-resp')).toHaveText('Ana');
});

test('ATR-09 em 375 px o menu longo rola sozinho e a página não rola para o lado', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 844 });
  const pessoas = [voce, ana, ...Array.from({ length: 20 }, (_, indice) => ({ id: `p${indice}`, nome: `Pessoa com um nome bem comprido ${indice}` }))];
  await page.route('**/api/faturas/aberta', route => route.fulfill({ json: fatura({}, pessoas) }));
  await page.goto('/');
  await controle(page, 'Farmácia').click();
  // Responsáveis e divisões rolam juntos, abaixo do campo de busca.
  const lista = page.locator('.menu-lista');
  expect(await lista.evaluate(item => item.scrollHeight > item.clientHeight)).toBe(true);
  await page.keyboard.press('ArrowUp');
  await expect(page.getByRole('menuitem', { name: 'Dividir com Pessoa com um nome bem comprido 19' })).toBeInViewport();
  await expect(campo(page)).toBeInViewport();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});
