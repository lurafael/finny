import { expect, test, type Page, type Route } from '@playwright/test';
import { faturaDaGabi } from './fatura-da-convidada';

// Os casos levam o número do critério no plano da Spec 09.
const dinheiro = (centavos: number) => ({ decimal: (centavos / 100).toFixed(2), formatado: `R$ ${(centavos / 100).toFixed(2).replace('.', ',')}` });
const voce = { id: '00000000-0000-0000-0000-000000000000', nome: 'Você' };
const gabi = { id: 'a0000000-0000-0000-0000-000000000001', nome: 'Gabi' };
const semLimite = { parcelados: null, comprasDoMes: null, versao: 0 };

interface Acesso { id: string; responsavelId: string; email: string; jaEntrou: boolean; versao: number }
interface Conta { id: string; email: string; alcanca: string[] }

/** Guarda os acessos como o servidor. `papel` é o da sessão aberta. */
class Servidor {
  papel = 'adm';
  nome: string | null = null;
  sessaoFora = false;
  privadas = 0;
  acessos: Acesso[] = [];
  entraram: Conta[] = [];
  escolhas: (string | undefined)[] = [];
  /** Assume a resposta da próxima gravação. */
  intervir?: (route: Route, gravar: () => void) => Promise<void>;
  leituraFalha = false;
  liberacoes: string[] = [];

  async instalar(page: Page, endereco = '/configuracoes') {
    await page.route(url => url.pathname.startsWith('/api/'), route => {
      this.privadas++;
      return route.fulfill({ status: 403 });
    });
    let sessao = 'autenticada';
    await page.route('**/api/auth/sessao', route => this.sessaoFora ? route.abort() : route.fulfill({ json: sessao === 'autenticada'
      ? { estado: sessao, expiraEm: new Date(Date.now() + 3_600_000).toISOString(), antifalsificacao: 'token', papel: this.papel, nome: this.nome,
        email: this.papel === 'adm' ? null : 'gabi@exemplo.com' }
      : { estado: sessao, expiraEm: null, antifalsificacao: 'token', papel: null, nome: null, email: null } }));
    await page.route('**/api/auth/sair', route => { sessao = 'ausente'; return route.fulfill({ status: 204 }); });
    if (this.papel === 'adm') {
      const cartao = (id: string, instituicao: string, responsavelId: string) => ({ id, nome: `${instituicao} · Final 1234`, instituicao, final: '1234',
        bandeira: 'Mastercard', quantidade: 1, subtotal: dinheiro(8000), responsavelId, versao: 1 });
      await page.route('**/api/configuracoes/cartoes', route => route.fulfill({ json: { semResponsavel: [], responsaveis: [
        { responsavel: voce, total: dinheiro(8000), totalParcial: false, cartoesNaFatura: 1, cartoes: [cartao('itau', 'Itaú', voce.id)], limites: semLimite },
        { responsavel: gabi, total: dinheiro(8000), totalParcial: false, cartoesNaFatura: 1, cartoes: [cartao('inter', 'Inter', gabi.id)], limites: semLimite },
      ] } }));
      await page.route('**/api/acessos', route => route.request().method() === 'GET'
        ? route.fulfill(this.leituraFalha ? { status: 500 } : { json: { liberados: this.acessos, entraram: this.entraram } }) : this.liberar(route));
      await page.route('**/api/acessos/contas/*/remover', route => {
        const id = route.request().url().split('/').at(-2);
        return this.gravar(route, { status: 204 }, () => { this.entraram = this.entraram.filter(item => item.id !== id); });
      });
      await page.route('**/api/acessos/*/remover', route => {
        const id = route.request().url().split('/').at(-2);
        const acesso = this.acessos.find(item => item.id === id);
        if (acesso?.versao !== route.request().postDataJSON().versaoEsperada) return route.fulfill({ status: acesso ? 409 : 404 });
        return this.gravar(route, { status: 204 }, () => { this.acessos = this.acessos.filter(item => item.id !== id); });
      });
    }
    await page.goto(endereco);
  }

  private liberar(route: Route) {
    const { responsavelId, email: digitado, contaQueEntrou } = route.request().postDataJSON();
    this.liberacoes.push(digitado);
    this.escolhas.push(contaQueEntrou);
    const email = digitado.trim().toLowerCase();
    if (!/^\S+@\S+\.\S+$/.test(email))
      return route.fulfill({ status: 400, json: { errors: { email: ['Digite o e-mail completo, como nome@exemplo.com.'] } } });
    if (this.acessos.some(acesso => acesso.responsavelId === responsavelId && acesso.email === email))
      return route.fulfill({ status: 409, json: { detail: 'Este e-mail já tem acesso a estes cartões.' } });
    const acesso = { id: `acesso-${this.liberacoes.length}`, responsavelId, email, jaEntrou: contaQueEntrou !== undefined, versao: 1 };
    return this.gravar(route, { json: acesso }, () => {
      this.acessos = [...this.acessos, acesso];
      this.entraram = this.entraram.map(conta => conta.id === contaQueEntrou ? { ...conta, alcanca: [...conta.alcanca, responsavelId] } : conta);
    });
  }

  private gravar(route: Route, resposta: Parameters<Route['fulfill']>[0], gravar: () => void) {
    const intervir = this.intervir;
    this.intervir = undefined;
    if (intervir) return intervir(route, gravar);
    gravar();
    return route.fulfill(resposta);
  }
}

const coluna = (page: Page, nome: string) => page.getByRole('region', { name: `Cartões de ${nome}` });
const campo = (page: Page, nome = 'Gabi') => coluna(page, nome).getByLabel('Quem acessa estes cartões');
const lista = (page: Page) => coluna(page, 'Gabi').getByRole('listitem');
const daGabi = (jaEntrou: boolean): Acesso => ({ id: 'da-gabi', responsavelId: gabi.id, email: 'gabi@exemplo.com', jaEntrou, versao: jaEntrou ? 2 : 1 });

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`2 em ${largura} px, a ADM digita o e-mail, confirma e vê Ainda não entrou`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    servidor.acessos = [{ ...daGabi(true), id: 'outra', email: 'uma.conta.com.endereco.bem.comprido@exemplo.com' }];
    await servidor.instalar(page);
    await campo(page).fill('joana');
    await expect(coluna(page, 'Gabi').getByRole('status')).toHaveText('Para liberar alguém novo, digite o e-mail completo.');
    await campo(page).fill('Joana@Exemplo.com');
    await coluna(page, 'Gabi').getByRole('button', { name: 'joana@exemplo.com Liberar antes da primeira entrada' }).click();
    await expect(lista(page)).toHaveText([/^uma\.conta\.com\.endereco\.bem\.comprido@exemplo\.com$/, /^joana@exemplo\.comAinda não entrou$/]);
    await expect(campo(page)).toHaveValue('');
    await expect(campo(page)).toBeFocused();
    await expect(page.getByText('joana@exemplo.com vai acessar os cartões de Gabi quando entrar')).toBeVisible();
    await expect(coluna(page, 'Você').getByRole('listitem')).toHaveCount(0);
    expect(page.url()).not.toContain('exemplo');
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
  });

const joana: Conta = { id: 'conta-joana', email: 'joana@exemplo.com', alcanca: [] };
const rafael: Conta = { id: 'conta-rafael', email: 'rafael.com.endereco.bem.comprido@exemplo.com', alcanca: [voce.id] };
const sugestoes = (page: Page, nome = 'Gabi') => coluna(page, nome).getByRole('list', { name: 'Quem já entrou no Finny' });

for (const [largura, altura] of [[1280, 900], [375, 844]])
  test(`26 27 em ${largura} px, quem entrou aparece ao abrir o campo, e escolher libera só aquela conta`, async ({ page }) => {
    await page.setViewportSize({ width: largura, height: altura });
    const servidor = new Servidor();
    servidor.entraram = [joana, rafael];
    await servidor.instalar(page);
    await campo(page, 'Você').click();
    await expect(sugestoes(page, 'Você').getByRole('listitem')).toHaveText([/^joana@exemplo\.com/]);
    await campo(page).click();
    await expect(sugestoes(page, 'Você')).toHaveCount(0);
    await expect(sugestoes(page).getByRole('listitem')).toHaveCount(2);
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBe(0);
    // O endereço comprido aparece inteiro, para a ADM saber quem está liberando.
    expect(await sugestoes(page).getByText(rafael.email).evaluate(item => item.scrollWidth <= item.parentElement!.clientWidth)).toBe(true);
    await campo(page).fill('JOA');
    await expect(sugestoes(page).getByRole('listitem')).toHaveCount(1);
    await sugestoes(page).getByRole('button', { name: 'joana@exemplo.com Já entrou no Finny' }).click();
    await expect(lista(page)).toHaveText(['joana@exemplo.com']);
    await expect(page.getByText('joana@exemplo.com já acessa os cartões de Gabi')).toBeVisible();
    await expect(sugestoes(page)).toHaveCount(0);
    await expect(campo(page)).toBeFocused();
    await expect(campo(page)).toHaveValue('');
    await campo(page).click();
    await expect(sugestoes(page).getByRole('listitem')).toHaveText([/^rafael/]);
    expect(servidor.escolhas).toEqual(['conta-joana']);
  });

test('26 27 pelo teclado, a lista abre com o foco, o Esc e o Tab fecham, e o e-mail inteiro escolhe a conta', async ({ page }) => {
  const servidor = new Servidor();
  servidor.entraram = [joana];
  await servidor.instalar(page);
  await campo(page).focus();
  await expect(sugestoes(page)).toBeVisible();
  await page.keyboard.press('Tab');
  await expect(sugestoes(page).getByRole('button', { name: /^joana/ })).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(sugestoes(page)).toHaveCount(0);
  await expect(campo(page)).toBeFocused();
  await campo(page).click();
  await expect(sugestoes(page)).toBeVisible();
  await page.keyboard.press('Shift+Tab');
  await expect(sugestoes(page)).toHaveCount(0);
  await campo(page).fill(' Joana@exemplo.com');
  await expect(coluna(page, 'Gabi').getByText('Liberar antes da primeira entrada')).toHaveCount(0);
  await campo(page).press('Enter');
  await expect(lista(page)).toHaveText(['joana@exemplo.com']);
  expect(servidor.escolhas).toEqual(['conta-joana']);
});

test('26 quem entra com a tela aberta aparece ao abrir o campo, e uma falha mantém a lista', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  await expect(campo(page)).toBeEnabled();
  servidor.entraram = [joana];
  await campo(page).click();
  await expect(sugestoes(page).getByRole('listitem')).toHaveCount(1);
  await page.keyboard.press('Escape');
  servidor.leituraFalha = true;
  const leitura = page.waitForResponse('**/api/acessos');
  await campo(page).click();
  await leitura;
  await expect(sugestoes(page).getByRole('listitem')).toHaveCount(1);
  await expect(page.getByRole('alert')).toHaveCount(0);
});

test('27 a conta que mudou mostra o motivo no campo', async ({ page }) => {
  const servidor = new Servidor();
  servidor.entraram = [joana];
  await servidor.instalar(page);
  servidor.intervir = route => route.fulfill({ status: 409, json: { detail: 'Esta conta mudou. Confira a lista e escolha de novo.' } });
  await campo(page).click();
  await sugestoes(page).getByRole('button', { name: /^joana/ }).click();
  await expect(coluna(page, 'Gabi').getByRole('alert')).toHaveText('Esta conta mudou. Confira a lista e escolha de novo.');
  await expect(lista(page)).toHaveCount(0);
});

test('29 o X tira da lista só quem não acessa nada, e a falha mostra o motivo', async ({ page }) => {
  const servidor = new Servidor();
  servidor.entraram = [joana, rafael];
  await servidor.instalar(page);
  await campo(page).click();
  await expect(sugestoes(page).getByRole('button', { name: /^Tirar / })).toHaveCount(1);
  const tirar = page.getByRole('button', { name: 'Tirar joana@exemplo.com da lista' });
  servidor.intervir = route => route.fulfill({ status: 500 });
  await tirar.click();
  await expect(coluna(page, 'Gabi').getByRole('alert')).toHaveText('Não deu para tirar joana@exemplo.com da lista. Tente de novo.');
  await campo(page).click();
  await tirar.click();
  await expect(page.getByText('joana@exemplo.com saiu da lista')).toBeVisible();
  await campo(page).click();
  await expect(sugestoes(page).getByRole('listitem')).toHaveText([/^rafael/]);
});

test('3 o e-mail inválido ou repetido mostra o motivo no campo, que some ao digitar', async ({ page }) => {
  const servidor = new Servidor();
  servidor.acessos = [daGabi(true)];
  await servidor.instalar(page);
  await campo(page).fill('gabi@');
  await campo(page).press('Enter');
  await expect(coluna(page, 'Gabi').getByRole('alert')).toHaveText('Digite o e-mail completo, como nome@exemplo.com.');
  await expect(campo(page)).toHaveAttribute('aria-invalid', 'true');
  await expect(campo(page)).toHaveValue('gabi@');
  await campo(page).fill(' GABI@exemplo.com ');
  await expect(coluna(page, 'Gabi').getByRole('alert')).toHaveCount(0);
  await expect(coluna(page, 'Gabi').getByRole('status')).toHaveText('Já tem acesso a estes cartões.');
  await campo(page).press('Enter');
  await expect(coluna(page, 'Gabi').getByRole('alert')).toHaveText('Este e-mail já tem acesso a estes cartões.');
  await expect(lista(page)).toHaveCount(1);
});

test('2 a resposta perdida mostra o que ficou salvo, e a falha mantém o e-mail no campo', async ({ page }) => {
  const servidor = new Servidor();
  await servidor.instalar(page);
  servidor.intervir = async (route, gravar) => { gravar(); await route.abort(); };
  await campo(page).fill('joana@exemplo.com');
  await campo(page).press('Enter');
  await expect(lista(page)).toHaveText([/^joana@exemplo\.com/]);
  servidor.intervir = route => route.fulfill({ status: 500 });
  await campo(page).fill('rafael@exemplo.com');
  await campo(page).press('Enter');
  await expect(coluna(page, 'Gabi').getByRole('alert')).toHaveText('Não deu para liberar. Tente de novo.');
  await expect(campo(page)).toHaveValue('rafael@exemplo.com');
});

test('7 a ADM tira o acesso, e quem acabou de entrar pede uma nova confirmação', async ({ page }) => {
  const servidor = new Servidor();
  servidor.acessos = [daGabi(false)];
  await servidor.instalar(page);
  await expect(lista(page)).toContainText('Ainda não entrou');
  servidor.acessos = [daGabi(true)];
  const tirar = page.getByRole('button', { name: 'Tirar o acesso de gabi@exemplo.com' });
  await tirar.click();
  await expect(coluna(page, 'Gabi').getByRole('alert')).toHaveText('gabi@exemplo.com acabou de entrar no Finny. Tire o acesso de novo.');
  await expect(lista(page)).not.toContainText('Ainda não entrou');
  await tirar.click();
  await expect(lista(page)).toHaveCount(0);
  await expect(page.getByText('gabi@exemplo.com não acessa mais os cartões de Gabi')).toBeVisible();
  await expect(campo(page)).toBeFocused();
});

test('2 se os acessos não carregam, os cartões continuam e tentar de novo recupera', async ({ page }) => {
  const servidor = new Servidor();
  servidor.acessos = [daGabi(true)];
  servidor.leituraFalha = true;
  await servidor.instalar(page);
  await expect(page.getByRole('alert')).toContainText('Os acessos não carregaram. Dá para mover cartões.');
  await expect(campo(page)).toBeDisabled();
  await expect(coluna(page, 'Gabi')).toContainText('Inter');
  servidor.leituraFalha = false;
  await page.getByRole('button', { name: 'Tentar de novo' }).click();
  await expect(lista(page)).toHaveText(['gabi@exemplo.com']);
  await expect(page.getByRole('alert')).toHaveCount(0);
});

for (const endereco of ['/', '/configuracoes'])
  test(`6 7 22 sem concessão, ${endereco} mostra o aviso, e Verificar de novo acompanha a liberação e a retirada`, async ({ page }) => {
    const servidor = new Servidor();
    servidor.papel = 'semAcesso';
    await servidor.instalar(page, endereco);
    await page.route('**/api/faturas/aberta*', route => route.fulfill(servidor.papel === 'convidada' ? { json: faturaDaGabi() } : { status: 403 }));
    await page.route('**/api/configuracoes/cartoes', route => route.fulfill(servidor.papel === 'convidada'
      ? { json: { semResponsavel: [], responsaveis: [], pessoas: [] } } : { status: 403 }));
    const semCartao = page.getByRole('heading', { name: 'Nenhum cartão liberado para você' });
    const verificar = page.getByRole('button', { name: 'Verificar de novo' });
    await expect(semCartao).toBeVisible();
    await expect(page.getByText('Você entrou com gabi@exemplo.com. Peça a quem cuida dos cartões para liberar esse e-mail.')).toBeVisible();
    await expect(page.getByRole('navigation')).toHaveCount(0);

    servidor.sessaoFora = true;
    await verificar.click();
    await expect(page.getByRole('alert')).toContainText('Não deu para verificar.');
    await expect(verificar).toBeFocused();
    servidor.sessaoFora = false;
    Object.assign(servidor, { papel: 'convidada', nome: 'Gabi' });
    await verificar.click();
    if (endereco === '/configuracoes') {
      await expect(page.getByRole('heading', { name: 'Configurações' })).toBeVisible();
      await page.getByRole('link', { name: 'Fatura' }).click();
    }
    await expect(page.getByRole('group', { name: 'Totais' })).toContainText('Gabi');
    await expect(semCartao).toHaveCount(0);

    // A ADM tira o acesso com a fatura aberta. A próxima consulta é recusada, e os valores saem da tela.
    Object.assign(servidor, { papel: 'semAcesso', nome: null });
    await page.getByLabel('Buscar por valor ou lançamento').fill('feira');
    await expect(semCartao).toBeVisible();
    await expect(page.getByText('R$')).toHaveCount(0);
    await expect(page.getByText('Gabi', { exact: true })).toHaveCount(0);
    expect(servidor.privadas).toBe(0);

    await page.getByRole('button', { name: 'Usar outra conta' }).click();
    await expect(page.getByRole('button', { name: 'Entrar com o Google' })).toBeVisible();
  });
