import { expect, test } from '@playwright/test';
import { fatura, instalar } from './fatura-do-canvas';
import { dinheiro } from './grupos';

const pergunta = { id: 'sem-1', descricao: 'Loja Teste 11/12', data: '28/01/2026', cartao: 'Inter · Final 3456', parcela: 'Parcela 11/12',
  valor: dinheiro(3000), outraFatura: false };
const dependente = { origem: 'Inter', situacao: 'parcial', motivo: 'Há cobranças aguardando confirmação do vencimento.', dependeDeResposta: true };
const aguardando = { ...fatura(), situacao: 'parcial', cobertura: [dependente], semVencimento: [pergunta] };
const recusada = { ...fatura(), semVencimento: [{ ...pergunta, outraFatura: true }] };

test('VEN-08 responde se a compra é da fatura, desfaz e mantém o foco na tela', async ({ page }) => {
  await instalar(page);
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: aguardando }));
  const pedidos: unknown[] = [];
  await page.route('**/sem-vencimento/sem-1*', route => {
    const pedido = route.request().postDataJSON();
    pedidos.push(pedido);
    return route.fulfill({ json: pedido.daFatura === null ? aguardando : pedido.daFatura ? fatura() : recusada });
  });
  await page.goto('/');
  const painel = page.getByRole('region', { name: 'Compras sem vencimento' });
  await expect(painel.getByRole('heading')).toHaveText('Entram na fatura de novembro de 2026?');
  await expect(painel).toContainText('28/01/2026 · Inter · Final 3456 · Parcela 11/12');
  // Tentar de novo não resolve uma pergunta, então o aviso de leitura parcial não aparece.
  await expect(page.getByRole('button', { name: 'Tentar de novo' })).toHaveCount(0);
  await painel.getByRole('button', { name: 'É de outra' }).click();
  await expect(painel.getByText('De outra fatura', { exact: true })).toBeVisible();
  await expect(painel).toBeFocused();
  await painel.getByRole('button', { name: 'Desfazer' }).click();
  await painel.getByRole('button', { name: 'É desta fatura' }).click();
  await expect(painel).toHaveCount(0);
  await expect(page.getByRole('region', { name: 'Lançamentos', exact: true })).toBeFocused();
  expect(pedidos).toEqual([false, null, true].map(daFatura => ({ vencimento: '2026-12', daFatura })));
});

test('VEN-09 a compra confirmada pode sair da fatura pela lista', async ({ page }) => {
  await instalar(page);
  const confirmada = structuredClone(fatura());
  Object.assign(confirmada.cartoes[0].lancamentos[0], { vencimentoConfirmado: true });
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: confirmada }));
  await page.route('**/sem-vencimento/restaurante*', route => route.fulfill({ json: aguardando }));
  await page.goto('/');
  await page.locator('.banco-abre').first().click();
  const linha = page.getByRole('listitem').filter({ hasText: 'Você confirmou que é desta fatura.' });
  await linha.getByRole('button', { name: 'Desfazer' }).click();
  await expect(page.getByRole('region', { name: 'Compras sem vencimento' })).toBeFocused();
});

test('VEN-10 avisa quando a resposta não foi salva, sem rolagem lateral em 375 px', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 800 });
  await instalar(page);
  const outroAviso = { origem: 'Nubank', situacao: 'parcial', motivo: 'A origem não retornou uma página.' };
  await page.route('**/api/faturas/aberta*', route => route.fulfill({ json: { ...aguardando, cobertura: [dependente, outroAviso] } }));
  await page.route('**/sem-vencimento/sem-1*', route => route.fulfill({ status: 409 }));
  await page.goto('/');
  await expect(page.getByText('Dados incompletos de Nubank.')).toBeVisible();
  const painel = page.getByRole('region', { name: 'Compras sem vencimento' });
  await painel.getByRole('button', { name: 'É desta fatura' }).click();
  await expect(painel.getByRole('alert')).toContainText('Não deu para salvar');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});
