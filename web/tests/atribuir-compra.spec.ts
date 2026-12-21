import { expect, test, type Page } from '@playwright/test';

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
    cartoes: [{ id: 'cartao-1', nome: 'Banco Exemplo •• 2345', bandeira: 'VISA', subtotal: dinheiro(soma(linhas)),
      situacao: 'completa', vencimentoExibicao: null, lancamentos: linhas }],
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
