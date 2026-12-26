import { expect, test, type Page } from '@playwright/test';
import { fatura, gabi, instalar as instalarPadrao, voce } from './fatura-do-canvas';
import { dinheiro } from './grupos';

// Os casos levam o número do critério no plano da Spec 08. As contas das partes têm testes próprios no servidor.
type Resposta = ReturnType<typeof fatura>;
type Linha = Resposta['cartoes'][number]['lancamentos'][number];
const centavos = (valor: { decimal: string }) => Math.round(Number(valor.decimal) * 100);

/** Quanto da linha cabe à pessoa. O item agrupado e o estorno dividido não têm atribuição, então vale o nome. */
function parteDe(item: Linha, pessoa: typeof voce): number | undefined {
  const { divisao, atribuicao } = item as unknown as { divisao: { partes: { responsavelId: string; valor: { decimal: string } }[] } | null; atribuicao: { responsavelId: string } | null };
  if (divisao) return divisao.partes.filter(({ responsavelId }) => responsavelId === pessoa.id).map(({ valor }) => centavos(valor))[0];
  if (atribuicao) return atribuicao.responsavelId === pessoa.id ? centavos(item.valor) : undefined;
  if (item.id === 'estorno') return centavos(item.valor) / 2;
  return item.responsavel === pessoa.nome ? centavos(item.valor) : undefined;
}

class Servidor {
  /** As compras que a ADM passou para outra pessoa. */
  trocas = new Map<string, typeof voce>();
  versao = 0;
  consultas: URLSearchParams[] = [];

  ler(responsavelId: string | null, consulta = new URLSearchParams()) {
    const base = fatura(responsavelId);
    const pessoa = [voce, gabi].find(({ id }) => id === responsavelId);
    const naPessoa = consulta.get('origem') === 'da-pessoa' ? pessoa : undefined;
    const busca = (consulta.get('busca') ?? '').toLowerCase();
    const cartoes = base.cartoes.map(cartao => {
      const linhas = cartao.lancamentos.map(item => {
        const novo = this.trocas.get(item.id);
        return novo ? { ...item, responsavel: novo.nome, atribuicao: { responsavelId: novo.id, versao: this.versao } } : item;
      }).filter(item => item.descricao.toLowerCase().includes(busca)).flatMap(item => {
        if (!naPessoa) return [item];
        const itens = (item as { itens?: Linha[] }).itens;
        const partes = itens?.map(filho => ({ ...filho, parteDaPessoa: parteDe(filho, naPessoa) === undefined ? null : dinheiro(parteDe(filho, naPessoa)!) }));
        const parte = partes ? partes.reduce((total, filho) => total + (filho.parteDaPessoa ? centavos(filho.parteDaPessoa) : 0), 0) : parteDe(item, naPessoa);
        return parte === undefined ? [] : [{ ...item, itens: partes, parteDaPessoa: dinheiro(parte) }];
      });
      const visivel = linhas.reduce((total, item) => total + centavos((item as { parteDaPessoa?: { decimal: string } }).parteDaPessoa ?? item.valor), 0);
      const ids = new Set(linhas.map(({ id }) => id));
      return { ...cartao, lancamentos: linhas, subtotalVisivel: dinheiro(visivel), quantidadeVisivel: linhas.length,
        partes: cartao.partes.map(parte => ({ ...parte, lancamentoIds: parte.lancamentoIds.filter(id => ids.has(id)) })) };
    }).filter(cartao => (!naPessoa && !busca) || cartao.lancamentos.length);
    const bancos = base.bancos.map(banco => ({ ...banco, cartaoIds: banco.cartaoIds.filter(id => cartoes.some(cartao => cartao.id === id)) }))
      .filter(banco => banco.cartaoIds.length).map(banco => ({ ...banco,
        totalVisivel: dinheiro(cartoes.filter(({ id }) => banco.cartaoIds.includes(id)).reduce((total, cartao) => total + centavos(cartao.subtotalVisivel), 0)) }));
    const quantidadeVisivel = cartoes.reduce((total, cartao) => total + cartao.lancamentos.length, 0);
    return { ...base, cartoes, bancos, revisao: { ...base.revisao, quantidadeVisivel,
      subtotalVisivel: dinheiro(cartoes.reduce((total, cartao) => total + centavos(cartao.subtotalVisivel), 0)) } };
  }

  async instalar(page: Page, responsavel: string | null = voce.id) {
    await instalarPadrao(page, '/configuracoes');
    await page.route('**/api/faturas/aberta?*', route => this.responder(route));
    await page.route('**/api/faturas/aberta', route => this.responder(route));
    await page.route('**/api/pluggy/atualizacoes*', route => route.fulfill({ json: this.ler(null) }));
    await page.route('**/lancamentos/*/atribuicao*', route => {
      const id = decodeURIComponent(route.request().url().split('/lancamentos/')[1].split('/')[0]);
      const { responsavelId, alcance } = route.request().postDataJSON();
      // O servidor só aceita o alcance em um gasto que se repete.
      if (alcance) return route.fulfill({ status: 400, json: {} });
      this.versao++;
      this.trocas.set(id, [voce, gabi].find(pessoa => pessoa.id === responsavelId)!);
      return route.fulfill({ json: this.ler(null) });
    });
    await page.goto(responsavel ? '/?responsavel=' + responsavel : '/');
  }

  private responder(route: Parameters<Parameters<Page['route']>[1]>[0]) {
    const consulta = new URL(route.request().url()).searchParams;
    this.consultas.push(consulta);
    if (consulta.get('origem') === 'da-pessoa' && !consulta.get('responsavelId')) return route.fulfill({ status: 400, json: {} });
    return route.fulfill({ json: this.ler(consulta.get('responsavelId'), consulta) });
  }
}

const opcoes = (page: Page) => page.getByRole('group', { name: 'Lançamentos na lista' }).getByRole('button');
const linha = (page: Page, nome: string) => page.locator('.lancs > .lanc').filter({ hasText: nome });
const banco = (page: Page, nome: string) => page.getByRole('region', { name: nome, exact: true });

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`38 a 40 e 44 em ${largura} px, o filtro deixa só a parte de Você, sem rolagem lateral`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    await new Servidor().instalar(page);
    await expect(opcoes(page)).toHaveText(['Tudo', 'Somente meus lançamentos']);
    await expect(opcoes(page).nth(0)).toHaveAttribute('aria-pressed', 'true');
    const preto = await page.locator('.fatura-pessoal').innerText();
    await opcoes(page).nth(1).click();
    await expect(opcoes(page).nth(1)).toHaveAttribute('aria-pressed', 'true');

    await expect(linha(page, 'Livraria Central')).toHaveCount(0);
    await expect(linha(page, 'Restaurante da Praça').locator('.lanc-valor')).toHaveText('R$ 80,00');
    await expect(linha(page, 'Restaurante da Praça').locator('.lancamento-info')).toHaveCount(0);
    await expect(linha(page, 'Plano de celular').locator('.lanc-valor')).toHaveText('R$ 60,00');
    await expect(linha(page, 'Plano de celular').locator('.lancamento-info')).toHaveText('Compra de R$ 100,00');
    // 80 + 60 + 5,87 − 5 + a parte de Você na compra com estornos, de −10.
    await expect(banco(page, 'Itaú').locator('.banco-total')).toContainText('R$ 130,87');
    await expect(page.locator('.situacao-revisao')).toContainText('subtotal visível na fatura R$ 230,87');
    expect(await page.locator('.fatura-pessoal').innerText()).toBe(preto);
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
    expect(await opcoes(page).nth(1).evaluate(botao => botao.scrollWidth <= botao.clientWidth), 'o nome cabe inteiro').toBe(true);
    const controle = (await page.getByRole('group', { name: 'Lançamentos na lista' }).boundingBox())!;
    expect(controle.x + controle.width).toBeLessThanOrEqual(largura);
  });

test('38 na aba da Gabi, o nome do filtro é Somente de Gabi', async ({ page }) => {
  await new Servidor().instalar(page, gabi.id);
  await expect(opcoes(page)).toHaveText(['Tudo', 'Somente de Gabi']);
});

test('40 a compra com estornos mostra a parte líquida e só os itens de Você', async ({ page }) => {
  await new Servidor().instalar(page);
  await opcoes(page).nth(1).click();
  const loja = linha(page, 'Loja Exemplo');
  await expect(loja.locator('> .lanc-valor')).toHaveText('-R$ 10,00');
  await expect(loja.locator('> .lanc-nome')).toContainText('Compra de R$ 5,00');
  await loja.getByRole('button', { name: 'Loja Exemplo', exact: true }).click();
  await expect(loja.locator('.itens-compra .lanc')).toHaveCount(1);
});

test('40 com o filtro ativo, Editar divisão usa o valor inteiro', async ({ page }) => {
  await new Servidor().instalar(page);
  await opcoes(page).nth(1).click();
  await linha(page, 'Plano de celular').locator('.lanc-resp button').click();
  await page.getByRole('menuitem', { name: 'Editar divisão' }).click();
  await expect(page.getByRole('dialog')).toContainText('R$ 100,00');
});

test('41 a busca vale junto com o filtro, e o vazio oferece Limpar', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await opcoes(page).nth(1).click();
  await page.getByRole('searchbox').fill('livraria');
  await expect(page.getByText('Nenhum lançamento encontrado')).toBeVisible();
  expect(Object.fromEntries(servidor.consultas.at(-1)!)).toMatchObject({ origem: 'da-pessoa', busca: 'livraria' });
  await page.getByRole('button', { name: 'Limpar filtros' }).click();
  await expect(opcoes(page).nth(0)).toHaveAttribute('aria-pressed', 'true');
  await expect(linha(page, 'Restaurante da Praça')).toHaveCount(0);
  await expect(banco(page, 'Itaú')).toBeVisible();
});

test('42 passar a compra para a Gabi tira a linha, Desfazer a traz de volta, e o filtro continua, também ao atualizar', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await opcoes(page).nth(1).click();
  await linha(page, 'Restaurante da Praça').locator('.lanc-resp button').click();
  await page.getByRole('menuitemradio', { name: 'Gabi' }).click();
  await expect(linha(page, 'Restaurante da Praça')).toHaveCount(0);
  await expect(opcoes(page).nth(1)).toHaveAttribute('aria-pressed', 'true');
  const aviso = page.locator('.aviso-gravacao');
  await expect(aviso).toContainText('Restaurante da Praça agora é de Gabi');
  await aviso.getByRole('button', { name: 'Desfazer', exact: true }).click();
  await expect(linha(page, 'Restaurante da Praça')).toBeVisible();
  await page.getByRole('button', { name: /Atualizar dados/ }).click();
  await expect(page.getByRole('button', { name: /Atualizar dados/ })).toBeEnabled();
  await expect(opcoes(page).nth(1)).toHaveAttribute('aria-pressed', 'true');
  await expect(linha(page, 'Livraria Central')).toHaveCount(0);
});

test('43 ir para a Geral volta a Tudo, sem pedir o filtro da pessoa', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await opcoes(page).nth(1).click();
  await expect(linha(page, 'Livraria Central')).toHaveCount(0);
  await page.getByRole('navigation').or(page.locator('.abas')).getByText('Geral', { exact: true }).last().click();
  await expect(banco(page, 'Santander')).toBeVisible();
  await expect(opcoes(page)).toHaveCount(0);
  await expect(page.locator('.situacao-revisao')).toHaveCount(0);
  expect(servidor.consultas.some(consulta => consulta.get('origem') === 'da-pessoa' && !consulta.get('responsavelId'))).toBe(false);
});
