import type { Fatura, Lancamento, Origem } from '../../shared/api/fatura';

export const PIX_E_OUTROS = 'Pix e outros';
export const EM_OUTROS_CARTOES = 'Em outros cartões';

type ForaDaFatura = Pick<Fatura, 'pixEOutros' | 'outrosCartoes'>;

/** O nome do que fica à parte da fatura. Na aba de uma pessoa, ele reúne também a parte dela em outros cartões. */
export const nomeDoGrupo = ({ outrosCartoes }: ForaDaFatura) => outrosCartoes ? 'Outros cartões e Pix' : PIX_E_OUTROS;

/** As opções da lista. Na aba de uma pessoa, a escolha é entre tudo e só o que cabe a ela. Na Geral, a origem só aparece com algo à parte da fatura. Na conta de uma convidada, a única aba é a dela. */
export function origensDe(fatura: Fatura, responsavelId?: string, convidada = false): [Origem, string][] {
  if (responsavelId) {
    const nome = fatura.abas?.find(({ id }) => id === responsavelId)?.nome;
    const propria = !nome || nome === 'Você' || (convidada && fatura.abas?.length === 1);
    return [['tudo', 'Tudo'], ['da-pessoa', propria ? 'Somente meus lançamentos' : `Somente de ${nome}`]];
  }
  return temGastos(fatura) ? [['tudo', 'Tudo'], ['cartoes', 'Cartões'], ['pix-e-outros', PIX_E_OUTROS]] : [];
}

/** O que o aviso e as ações precisam saber de um gasto que pode já ter saído da lista. */
export type Gasto = Pick<Lancamento, 'id' | 'descricao'>;

/** Até onde vai a edição ou a remoção de um gasto que se repete. */
export type Alcance = 'este' | 'este-e-proximos';

/** De quanto em quanto tempo um gasto se repete, com a chave que o servidor usa. */
export const FREQUENCIAS: Record<string, string> = { mes: 'Todo mês', ano: 'Todo ano' };

/** O que a lista precisa mostrar e receber o foco: o grupo inteiro ou o gasto com este ID. */
export type AlvoDoPix = 'grupo' | (string & {});

/** Tudo que pode ser editado na tela: os lançamentos dos cartões, com os itens das compras agrupadas, e os de Pix e outros. O que está em outros cartões é só para consulta. */
export const lancamentosDe = ({ cartoes, pixEOutros }: Pick<Fatura, 'cartoes' | 'pixEOutros'>) =>
  [...cartoes.flatMap(cartao => cartao.lancamentos).flatMap(item => item.itens ?? [item]), ...pixEOutros?.lancamentos ?? []];

/** Quantas linhas a visão tem à parte da fatura, mesmo que um filtro as esconda. */
export const quantosForaDaFatura = ({ pixEOutros, outrosCartoes }: ForaDaFatura) =>
  Number(pixEOutros?.quantidadeTotal ?? 0) + Number(outrosCartoes?.quantidadeTotal ?? 0);
export const temGastos = (fatura: ForaDaFatura) => quantosForaDaFatura(fatura) > 0;
/** O grupo tem linhas à vista. */
export const temGastosVisiveis = ({ pixEOutros, outrosCartoes }: ForaDaFatura) =>
  Boolean(pixEOutros?.lancamentos.length || outrosCartoes?.lancamentos.length);

export const temParte = ({ atribuicao, divisao }: Lancamento, responsavelId: string) =>
  divisao ? divisao.partes.some(parte => parte.responsavelId === responsavelId) : atribuicao?.responsavelId === responsavelId;

/** O dia de hoje em São Paulo, como `2026-12-22`. O servidor usa o mesmo fuso para escolher o mês. */
export const hojeEmSaoPaulo = () => new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo', dateStyle: 'short' }).format(new Date());

/** O mês antes do atual, como `2026-11`. Um recorrente pode começar nele, porque a tela inicial ainda pode mostrá-lo. */
export function mesPassado() {
  const [ano, mes] = hojeEmSaoPaulo().split('-').map(Number);
  return new Date(Date.UTC(ano, mes - 2, 1)).toISOString().slice(0, 7);
}

/** Escreve `2026-12-22` como `22/12/2026`. */
export const paraCampoDeData = (dia: string) => dia.split('-').reverse().join('/');

/** Lê `22/12/2026` ou `22122026`, porque o teclado numérico do celular pode não ter a barra. Uma data que não existe fica sem valor. */
export function lerData(texto: string) {
  const partes = /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/.exec(texto.trim()) ?? /^(\d{2})(\d{2})(\d{4})$/.exec(texto.trim());
  if (!partes) return undefined;
  const dia = `${partes[3]}-${partes[2].padStart(2, '0')}-${partes[1].padStart(2, '0')}`;
  const data = new Date(dia + 'T00:00:00Z');
  return !Number.isNaN(data.getTime()) && data.toISOString().startsWith(dia) ? dia : undefined;
}

/** O mês de uma data, como `fevereiro`. O ano só aparece quando não é o atual. */
export function mesPorExtenso(dia: string) {
  const outroAno = dia.slice(0, 4) !== hojeEmSaoPaulo().slice(0, 4);
  return new Date(dia + 'T00:00:00Z').toLocaleDateString('pt-BR', { month: 'long', ...(outroAno && { year: 'numeric' }), timeZone: 'UTC' });
}
