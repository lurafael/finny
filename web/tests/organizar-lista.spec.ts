import { expect, test, type Page } from '@playwright/test';
import { agrupar } from './grupos';

// Os casos levam o número do critério no plano da Spec 07.1. A ordem e a soma são do servidor e têm testes próprios lá.
const dinheiro = (centavos: number) => ({
  decimal: (centavos / 100).toFixed(2),
  formatado: `${centavos < 0 ? '-' : ''}R$ ${(Math.abs(centavos) / 100).toFixed(2).replace('.', ',')}`,
});
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Gabi' };

/** Dois dias, uma parcela isolada e a compra agrupada da captura do canvas, com o estorno 1/4 a confirmar. */
class Servidor {
  confirmado = false;
  dono = voce;

  fatura(busca = '') {
    const linha = (id: string, descricao: string, data: string, tipo: string, centavos: number, extra = {}) => ({
      id, descricao, data, tipo, centavos, valor: dinheiro(centavos), responsavel: 'Você', atribuicao: null, divisao: null, ...extra });
    const compra = 'Compra 08/10/2026';
    const loja = [
      linha('loja-3', 'Loja Exemplo 03/04', compra, 'Parcela 3/4', 1500), linha('loja-4', 'Loja Exemplo 04/04', compra, 'Parcela 4/4', 1500),
      linha('estorno-1', 'Estorno Loja Exemplo 01/04', compra, 'Estorno 1/4', -1500, this.confirmado ? { manual: true } : { sugestao: true }),
      ...[2, 3, 4].map(numero => linha(`estorno-${numero}`, `Est PCJ Loja Exemplo -0${numero}/04`, compra, `Estorno ${numero}/4`, -1500)),
    ];
    const todas = [
      linha('restaurante', 'Restaurante da Praça', '19/12/2026', 'Compra do mês', 8000,
        { responsavel: this.dono.nome, atribuicao: { responsavelId: this.dono.id, versao: 0 } }),
      linha('celular', 'Plano de celular', '10/12/2026', 'Compra do mês', 10000), linha('academia', 'Academia', '10/12/2026', 'Compra do mês', 8990),
      linha('notebook', 'Notebook', 'Compra 05/09/2026', 'Parcela 4/10', 32000),
      linha('loja-3', 'Loja Exemplo', compra, '2 parcelas · 3 estornos', this.confirmado ? -3000 : -1500, { itens: loja, pendente: !this.confirmado }),
    ];
    const visiveis = todas.filter(item => item.descricao.toLowerCase().includes(busca.toLowerCase()));
    const soma = (linhas: typeof todas) => dinheiro(linhas.reduce((total, item) => total + item.centavos, 0));
    return {
      situacao: 'completa', vencimento: '2026-12', vencimentoExibicao: 'Dezembro de 2026', cobertura: [],
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
      total: soma(todas), categorias: [], responsaveis: [voce, gabi], totaisPorResponsavel: [{ responsavel: voce, categorias: [], valor: soma(todas) }],
      revisao: { quantidadeTotal: todas.length, quantidadeVisivel: visiveis.length, subtotalVisivel: soma(visiveis), categorias: [] },
      cartoes: visiveis.length ? [{ id: 'c', nome: 'Itaú •• 2345', bandeira: 'Mastercard', subtotal: soma(todas), subtotalVisivel: soma(visiveis),
        quantidadeTotal: todas.length, quantidadeVisivel: visiveis.length, situacao: 'completa', vencimentoExibicao: null, semResponsavel: false,
        ...agrupar(visiveis) }] : [],
    };
  }

  async instalar(page: Page) {
    await page.route('**/api/auth/sessao', route => route.fulfill({ json: { estado: 'autenticada',
      expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
    await page.route('**/api/faturas/aberta*', route =>
      route.fulfill({ json: this.fatura(new URL(route.request().url()).searchParams.get('busca') ?? '') }));
    await page.route('**/estornos-sugeridos/estorno-1', route => {
      this.confirmado = route.request().method() === 'POST';
      return route.fulfill({ json: this.fatura() });
    });
    await page.route('**/lancamentos/restaurante/atribuicao', route => {
      this.dono = gabi;
      return route.fulfill({ json: this.fatura() });
    });
    await page.goto('/');
  }
}

const cabecalhos = (page: Page) => page.locator('.cabecalho-do-grupo');
const parcelas = (page: Page) => cabecalhos(page).filter({ hasText: 'Parcelas' });
const busca = (page: Page) => page.getByRole('searchbox');
const integrais = ['19 de dezembro sábado R$ 80,00', '10 de dezembro quinta-feira R$ 189,90', 'Parcelas de compras anteriores R$ 305,00'];

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`ORG-02 ORG-03 em ${largura} px, separa os dias e deixa as parcelas no fim`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    await new Servidor().instalar(page);
    await expect(cabecalhos(page)).toHaveText(integrais);
    await expect(page.getByRole('rowheader', { name: integrais[0] })).toBeVisible();

    // A data fica no cabeçalho do dia. Em Parcelas, cada linha mostra a data da compra.
    await expect(page.locator('tbody').filter({ hasText: '10 de dezembro' }).getByRole('rowheader')).toHaveText([integrais[1], 'Plano de celular', 'Academia']);
    await expect(page.getByRole('rowheader', { name: /^Notebook/ })).toHaveText('NotebookCompra 05/09/2026');

    // Fechar o grupo conserva a posição e o total dele.
    const loja = page.getByRole('button', { name: 'Loja Exemplo', exact: true });
    await expect(loja).toHaveAttribute('aria-expanded', 'true');
    await loja.click();
    await expect(page.locator('tbody').last().getByRole('row')).toHaveCount(3);
    await expect(cabecalhos(page)).toHaveText(integrais);
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
  });

test('ORG-05 ORG-06 a busca deixa só os grupos com linhas visíveis, e limpar restaura todos', async ({ page }) => {
  await new Servidor().instalar(page);
  await busca(page).fill('academia');
  await expect(cabecalhos(page)).toHaveText(['10 de dezembro quinta-feira R$ 89,90']);
  await busca(page).fill('inexistente');
  await expect(page.getByText('Nenhum lançamento encontrado')).toBeVisible();
  await expect(cabecalhos(page)).toHaveCount(0);
  await page.getByRole('button', { name: 'Limpar filtros' }).click();
  await expect(cabecalhos(page)).toHaveText(integrais);
});

test('ORG-07 confirmar e desfazer o estorno recalcula o cabeçalho de Parcelas', async ({ page }) => {
  await new Servidor().instalar(page);
  await page.getByRole('button', { name: 'Confirmar' }).click();
  await expect(parcelas(page)).toHaveText('Parcelas de compras anteriores R$ 290,00');
  await page.getByRole('button', { name: 'Desfazer' }).click();
  await expect(parcelas(page)).toHaveText(integrais[2]);
});

test('ORG-08 atribuir com a busca ativa mantém a compra no dia e o filtro', async ({ page }) => {
  await new Servidor().instalar(page);
  await busca(page).fill('restaurante');
  await expect(cabecalhos(page)).toHaveText([integrais[0]]);
  await page.getByRole('button', { name: /^Responsável por Restaurante/ }).click();
  await page.getByRole('menuitemradio', { name: 'Gabi', exact: true }).click();
  await expect(page.getByRole('button', { name: /^Responsável por Restaurante.*Gabi/ })).toBeVisible();
  await expect(cabecalhos(page)).toHaveText([integrais[0]]);
});
