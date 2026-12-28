import { expect, test, type Page } from '@playwright/test';
import { abrirPrimeiroBanco, agrupar, dinheiro, emBancos, novembro } from './grupos';

// Os casos levam o número do critério no plano da Spec 07.1. A ordem e a soma são do servidor e têm testes próprios lá.
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Gabi' };

const linha = (id: string, descricao: string, data: string, tipo: string, centavos: number, extra = {}) => ({
  id, descricao, data, tipo, centavos, valor: dinheiro(centavos), responsavel: 'Você', atribuicao: null, divisao: null, ...extra });
type Linha = ReturnType<typeof linha> & { sugestao?: boolean; itens?: Linha[] };

/** Itaú com três cartões na lista (dois dias e parcela, lista longa e indisponível) e um vazio, que não aparece. Nubank com um. */
class Servidor {
  confirmado = false;
  dono = voce;
  falhar = false;
  semDono?: string;

  linhas(): Record<string, Linha[]> {
    const compra = 'Compra 08/10/2026';
    const loja = [
      linha('loja-3', 'Loja Exemplo 03/04', compra, 'Parcela 3/4', 1500), linha('loja-4', 'Loja Exemplo 04/04', compra, 'Parcela 4/4', 1500),
      linha('estorno-1', 'Estorno Loja Exemplo 01/04', compra, 'Estorno 1/4', -1500, this.confirmado ? { manual: true } : { sugestao: true }),
      ...[2, 3, 4].map(numero => linha(`estorno-${numero}`, `Est PCJ Loja Exemplo -0${numero}/04`, compra, `Estorno ${numero}/4`, -1500)),
    ];
    return {
      'Itaú · Final 2345': [
        linha('restaurante', 'Restaurante da Praça', '19/12/2026', 'Compra do mês', 8000,
          { responsavel: this.dono.nome, atribuicao: { responsavelId: this.dono.id, versao: 0 } }),
        linha('celular', 'Plano de celular', '10/12/2026', 'Compra do mês', 10000), linha('academia', 'Academia', '10/12/2026', 'Compra do mês', 8990),
        linha('notebook', 'Notebook', 'Compra 05/09/2025', 'Parcela 4/10', 32000),
      ],
      'Itaú · Final 1111': Array.from({ length: 19 }, (_, posicao) =>
        linha(`longa-${posicao + 1}`, `Compra ${posicao + 1}`, `${20 - Math.floor(posicao / 2)}/12/2026`, 'Compra do mês', 1000)),
      'Itaú · Final 9999': [], 'Itaú · Final 0000': [],
      'Nubank · Final 5530': [linha('livraria', 'Livraria', '18/12/2026', 'Compra do mês', 5000),
        ...Array.from({ length: 10 }, (_, posicao) => linha(`parcela-${posicao}`, `Parcela ${posicao}`, 'Compra 01/11/2026', 'Parcela 2/3', 2400)),
        linha('loja-3', 'Loja Exemplo', compra, '2 parcelas · 3 estornos', this.confirmado ? -3000 : -1500, { itens: loja, pendente: !this.confirmado })],
    };
  }

  fatura(busca = '') {
    const integral = Object.entries(this.linhas());
    const daVisao = integral.map(([nome, linhas]) => {
      const visiveis = linhas.filter(item => item.descricao.toLowerCase().includes(busca.toLowerCase()));
      const chegou = !nome.endsWith('0000');
      return { id: nome, nome, dono: nome === this.semDono ? null : nome.startsWith('Nubank') ? 'Gabi' : 'Você', bandeira: 'Mastercard', subtotal: chegou ? soma(linhas) : null, subtotalVisivel: soma(visiveis),
        quantidadeTotal: linhas.length, quantidadeVisivel: visiveis.length, situacao: chegou ? 'completa' : 'indisponivel', vencimentoExibicao: '28/12',
        semResponsavel: nome === this.semDono, ...agrupar(visiveis) };
    });
    const cartoes = daVisao.filter(cartao => !busca || cartao.lancamentos.length);
    const todas = integral.flatMap(([, linhas]) => linhas);
    const visiveis = cartoes.flatMap(cartao => cartao.lancamentos);
    return {
      situacao: 'completa', vencimento: '2026-12', mes: novembro, cobertura: [],
      ultimaLeituraUtil: '2026-12-21T17:02:00Z', ultimaLeituraExibicao: '21/12/2026 às 14:02',
      total: soma(todas), categorias: [], responsaveis: [voce, gabi], totaisPorResponsavel: [{ responsavel: voce, categorias: [], valor: soma(todas) }],
      revisao: { quantidadeTotal: todas.length, quantidadeVisivel: visiveis.length, subtotalVisivel: soma(visiveis), categorias: [] },
      ...emBancos(cartoes, daVisao),
    };
  }

  async instalar(page: Page) {
    await page.route('**/api/auth/sessao', route => route.fulfill({ json: { estado: 'autenticada', papel: 'adm',
      expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token' } }));
    await page.route('**/api/faturas/aberta*', route =>
      route.fulfill({ json: this.fatura(new URL(route.request().url()).searchParams.get('busca') ?? '') }));
    await page.route('**/estornos-sugeridos/estorno-1*', route => {
      this.confirmado = route.request().method() === 'POST';
      return route.fulfill({ json: this.fatura() });
    });
    await page.route('**/lancamentos/restaurante/atribuicao*', route => {
      if (this.falhar) return route.fulfill({ status: 400 });
      this.dono = gabi;
      return route.fulfill({ json: this.fatura() });
    });
    await page.goto('/');
  }
}
const soma = (linhas: { centavos: number }[]) => dinheiro(linhas.reduce((total, item) => total + item.centavos, 0));

const banco = (page: Page, nome: string) => page.locator('.painel.banco').filter({ has: page.locator('.banco-nome', { hasText: nome }) });
const abre = (page: Page, nome: string) => banco(page, nome).locator('.banco-abre');
const cartao = (page: Page, final: string) => page.getByRole('button', { name: `Final ${final}` });
const cabecalho = (page: Page, nome: string) => banco(page, nome).locator('.banco-cabeca');
const nomes = (page: Page) => page.locator('.lancs > .lanc > .lanc-nome > .lancamento-nome');
const busca = (page: Page) => page.getByRole('searchbox');
const semRolagemLateral = async (page: Page) =>
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`ORG-09 ORG-10 ORG-11 em ${largura} px, os bancos começam fechados e o primeiro cartão de cada um vem aberto`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    await new Servidor().instalar(page);
    await expect(page.locator('.banco-total')).toHaveText(['R$ 779,90', 'R$ 275,00']);
    await expect(abre(page, 'Itaú')).toHaveAttribute('aria-expanded', 'false');
    await expect(abre(page, 'Nubank')).toHaveAttribute('aria-expanded', 'false');
    await expect(page.locator('.lancs')).toHaveCount(0);
    await abre(page, 'Itaú').click();
    await expect(page.locator('.cartao-abre')).toHaveText(['Final 2345', 'Final 1111', 'Final 0000']);
    await expect(page.locator('.cartao-total')).toHaveText(['R$ 589,90', 'R$ 190,00', 'Indisponível']);
    await expect(page.locator('.cartao-dono')).toHaveText(Array(3).fill('Seu cartão · vence em 28/12'));
    // Só o primeiro cartão vem aberto.
    await expect(cartao(page, '2345')).toHaveAttribute('aria-expanded', 'true');
    for (const final of ['1111', '0000']) await expect(cartao(page, final)).toHaveAttribute('aria-expanded', 'false');
    await expect(page.locator('.banco-dono')).toHaveText(['3 cartões', '1 cartão']);
    await expect(page.locator('.colunas-da-lista')).toBeVisible({ visible: largura > 700 });

    // A data aparece uma vez por dia. O leitor de tela recebe a data em todas as linhas.
    await expect(nomes(page)).toHaveText(['Restaurante da Praça', 'Plano de celular', 'Academia', 'Notebook']);
    await expect(page.locator('.data b')).toHaveText(['19', '10', '5']);
    await expect(page.locator('.data').nth(2)).toHaveText('10 de dezembro de 2026');
    // Só a troca de dia tem divisória.
    const divisorias = await page.locator('.lancs > .lanc').evaluateAll(linhas => linhas.map(linha => getComputedStyle(linha).borderTopColor !== 'rgba(0, 0, 0, 0)'));
    expect(divisorias).toEqual(await page.locator('.lancs > .lanc').evaluateAll(linhas => linhas.map(linha => linha.querySelector('.data b') !== null)));
    expect(divisorias).toContain(false);
    // A parcela fica no fim e mostra a data da compra, com o ano quando ela tem um ano ou mais.
    await expect(page.locator('.data').last()).toContainText('5set 25');
    await semRolagemLateral(page);

    // Abrir outro cartão mantém o primeiro aberto.
    await cartao(page, '0000').click();
    await expect(page.getByText('Restaurante da Praça')).toBeVisible();
    await expect(page.getByText('Os lançamentos deste cartão ainda não chegaram.')).toBeVisible();

    // O teclado abre e fecha o banco.
    await abre(page, 'Nubank').focus();
    await page.keyboard.press('Enter');
    await expect(page.getByRole('region', { name: 'Nubank · Final 5530' })).toContainText('Livraria');
    // O banco com um cartão só segue o mesmo formato.
    await expect(banco(page, 'Nubank').locator('.cartao-abre')).toHaveText(['Final 5530']);
    await expect(banco(page, 'Nubank').locator('.cartao-dono')).toHaveText('Cartão de Gabi · vence em 28/12');
    await expect(cartao(page, '5530')).toHaveAttribute('aria-expanded', 'true');
    await abre(page, 'Itaú').press('Space');
    await expect(cartao(page, '2345')).toHaveCount(0);
    await semRolagemLateral(page);
  });

test('ORG-12 mostra 10 lançamentos, abre o restante e volta aos 10 ao fechar o cartão', async ({ page }) => {
  await abrirPrimeiroBanco(page);
  await new Servidor().instalar(page);
  const linhas = page.getByRole('list', { name: 'Lançamentos de Itaú · Final 1111' }).getByRole('listitem');
  await cartao(page, '1111').click();
  await expect(linhas).toHaveCount(10);
  const mais = page.getByRole('button', { name: 'Mostrar mais 9' });
  await mais.click();
  await expect(linhas).toHaveCount(19);
  await page.getByRole('button', { name: 'Mostrar menos' }).click();
  await expect(linhas).toHaveCount(10);
  await expect(mais).toBeInViewport();
  await expect(mais).toBeFocused();
  await mais.click();

  // Mexer em outro cartão ou banco conserva a lista aberta.
  await cartao(page, '2345').click();
  await abre(page, 'Nubank').click();
  await expect(linhas).toHaveCount(19);
  await cartao(page, '1111').click();
  await expect(linhas).toHaveCount(0);
  await cartao(page, '1111').click();
  await expect(linhas).toHaveCount(10);
});

test('ORG-13 repetir uma busca reabre o banco que tinha sido fechado nela', async ({ page }) => {
  await abrirPrimeiroBanco(page);
  await new Servidor().instalar(page);
  await busca(page).fill('academia');
  await expect(nomes(page)).toHaveText(['Academia']);
  await abre(page, 'Itaú').click();
  await busca(page).fill('');
  await expect(nomes(page)).toHaveCount(4);
  await busca(page).fill('academia');
  await expect(nomes(page)).toHaveText(['Academia']);
});

test('ORG-13 a busca abre os bancos com resultado sem corte, e limpar restaura o que estava aberto', async ({ page }) => {
  await new Servidor().instalar(page);
  await abre(page, 'Itaú').click();
  await cartao(page, '1111').click();
  await abre(page, 'Nubank').click();
  await abre(page, 'Itaú').click();
  await busca(page).fill('compra');
  await expect(abre(page, 'Itaú')).toHaveAttribute('aria-expanded', 'true');
  await expect(nomes(page)).toHaveCount(19);
  await expect(page.locator('.banco-total')).toHaveText(['R$ 190,00de R$ 779,90']);
  await expect(page.locator('.cartao-abre')).toHaveText(['Final 1111']);

  // Uma busca nova escolhe o cartão que tem resultado.
  await busca(page).fill('notebook');
  await expect(nomes(page)).toHaveText(['Notebook']);
  await expect(page.locator('.cartao-abre')).toHaveText(['Final 2345']);
  await busca(page).fill('inexistente');
  await expect(page.getByText('Nenhum lançamento encontrado')).toBeVisible();
  await expect(page.locator('.banco')).toHaveCount(0);

  await page.getByRole('button', { name: 'Limpar filtros' }).click();
  await expect(abre(page, 'Itaú')).toHaveAttribute('aria-expanded', 'false');
  await expect(abre(page, 'Nubank')).toHaveAttribute('aria-expanded', 'true');
  await abre(page, 'Itaú').click();
  await expect(cartao(page, '1111')).toHaveAttribute('aria-expanded', 'true');
});

test('ORG-13 uma busca que falha não esquece o que estava aberto', async ({ page }) => {
  await abrirPrimeiroBanco(page);
  await new Servidor().instalar(page);
  await abre(page, 'Nubank').click();
  await page.route('**/api/faturas/aberta?*', route => route.fulfill({ status: 500 }));
  await busca(page).fill('livraria');
  await expect(page.getByText('Não deu para buscar os lançamentos.')).toBeVisible();
  await expect(page.locator('.banco-abre').first()).toBeHidden();
  await page.getByRole('button', { name: 'Limpar filtros' }).click();
  await expect(abre(page, 'Nubank')).toHaveAttribute('aria-expanded', 'true');
});

for (const [largura, altura] of [[1280, 600], [375, 700]])
  test(`ORG-14 em ${largura} px, o cartão que está rolando fica preso no alto`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    await abrirPrimeiroBanco(page);
    await new Servidor().instalar(page);
    await cartao(page, '1111').click();
    await page.getByRole('button', { name: 'Mostrar mais 9' }).click();
    await nomes(page).nth(19).evaluate(item => item.scrollIntoView({ block: 'center' }));
    await expect.poll(async () => Math.round((await page.locator('.cartao-topo').nth(1).boundingBox())!.y)).toBe(0);
    await cartao(page, '1111').click();
    await expect(cartao(page, '1111')).toHaveAttribute('aria-expanded', 'false');
    await expect(cartao(page, '1111')).toBeInViewport();
  });

test('ORG-07 ORG-15 o estorno a confirmar é sinalizado no banco fechado e aparece antes do corte', async ({ page }) => {
  await abrirPrimeiroBanco(page);
  await new Servidor().instalar(page);
  await expect(cabecalho(page, 'Nubank')).toContainText('1 a confirmar');
  await expect(cabecalho(page, 'Itaú')).not.toContainText('a confirmar');
  await abre(page, 'Itaú').click();
  await abre(page, 'Nubank').click();

  // A compra pendente é a última linha. Ela aparece mesmo depois das 10 primeiras.
  await expect(nomes(page)).toHaveCount(11);
  await expect(page.getByRole('button', { name: 'Mostrar mais 1' })).toBeVisible();
  const loja = page.getByRole('button', { name: 'Loja Exemplo', exact: true });
  await expect(loja).toHaveAttribute('aria-expanded', 'true');
  await page.getByRole('button', { name: 'Confirmar', exact: true }).click();
  await expect(page.locator('.banco-total').last()).toHaveText('R$ 260,00');
  await expect(cabecalho(page, 'Nubank')).not.toContainText('a confirmar');
  await page.getByRole('button', { name: 'Desfazer' }).click();
  await expect(page.locator('.banco-total').last()).toHaveText('R$ 275,00');
  await loja.click();
  await expect(nomes(page)).toHaveCount(11);
});

test('ORG-10 o selo Sem responsável fica no cartão, e o link não fecha o cartão', async ({ page }) => {
  const servidor = new Servidor();
  servidor.semDono = 'Itaú · Final 1111';
  await abrirPrimeiroBanco(page);
  await servidor.instalar(page);
  const selo = page.getByRole('link', { name: 'Sem responsável' });
  await expect(selo).toHaveCount(1);
  await expect(page.locator('.cartao-dono').nth(1)).toHaveText('Vence em 28/12');
  await selo.click();
  await expect(page).toHaveURL(/configuracoes$/);
});

test('ORG-11 VIS-04 a bolinha muda com o responsável da compra', async ({ page }) => {
  await abrirPrimeiroBanco(page);
  await new Servidor().instalar(page);
  const responsavel = page.getByRole('button', { name: /^Responsável por Restaurante/ });
  await expect(responsavel.locator('.bolinha')).toHaveAttribute('data-inicial', 'V');
  await responsavel.click();
  await page.getByRole('menuitemradio', { name: 'Gabi', exact: true }).click();
  await expect(responsavel).toHaveText('Gabi');
  await expect(responsavel.locator('.bolinha')).toHaveAttribute('data-inicial', 'G');
  await expect(responsavel.locator('.bolinha')).toHaveClass(/pessoa-2/);
});

test('ORG-15 uma gravação com falha é sinalizada depois de fechar o banco', async ({ page }) => {
  const servidor = new Servidor();
  servidor.falhar = true;
  await abrirPrimeiroBanco(page);
  await servidor.instalar(page);
  await page.getByRole('button', { name: /^Responsável por Restaurante/ }).click();
  await page.getByRole('menuitemradio', { name: 'Gabi', exact: true }).click();
  await expect(page.getByText('Não deu para salvar.')).toBeVisible();
  await cartao(page, '2345').click();
  await expect(page.locator('.cartao-topo').first()).toContainText('Conferir alteração');
  await abre(page, 'Itaú').click();
  await expect(cabecalho(page, 'Itaú')).toContainText('Conferir alteração');
  await abre(page, 'Itaú').click();
  await cartao(page, '2345').click();
  await expect(page.getByText('Não deu para salvar.')).toBeVisible();
});

test('ORG-08 atribuir com a busca ativa mantém a compra e o filtro', async ({ page }) => {
  await abrirPrimeiroBanco(page);
  await new Servidor().instalar(page);
  await busca(page).fill('restaurante');
  await expect(nomes(page)).toHaveText(['Restaurante da Praça']);
  await page.getByRole('button', { name: /^Responsável por Restaurante/ }).click();
  await page.getByRole('menuitemradio', { name: 'Gabi', exact: true }).click();
  await expect(page.getByRole('button', { name: /^Responsável por Restaurante.*Gabi/ })).toBeVisible();
  await expect(nomes(page)).toHaveText(['Restaurante da Praça']);
});

test('ORG-15 Mostrar lançamento abre o banco e o cartão da compra que o filtro escondeu', async ({ page }) => {
  const servidor = new Servidor();
  servidor.falhar = true;
  await abrirPrimeiroBanco(page);
  await servidor.instalar(page);
  await cartao(page, '2345').click();
  await abre(page, 'Itaú').click();
  await busca(page).fill('restaurante');
  await page.getByRole('button', { name: /^Responsável por Restaurante/ }).click();
  await page.getByRole('menuitemradio', { name: 'Gabi', exact: true }).click();
  await expect(page.getByText('Não deu para salvar.')).toBeVisible();
  await busca(page).fill('livraria');
  await page.getByRole('button', { name: 'Mostrar lançamento' }).click();
  await expect(cartao(page, '2345')).toHaveAttribute('aria-expanded', 'true');
  await expect(page.getByText('Não deu para salvar.')).toBeVisible();
});
