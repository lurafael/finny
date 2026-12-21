import type { Lancamento } from '../../shared/api/fatura';

/** As partes que a ADM escolhe. A segunda recebe o restante da compra. */
export interface Partes {
  primeiroResponsavelId: string;
  segundoResponsavelId: string;
  primeiraParteCentavos: number;
}

const moeda = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const campo = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2 });

export const reais = (centavos: number) => moeda.format(centavos / 100).replace(/\u00a0/g, ' ');
/** O valor como aparece no campo, sem o símbolo da moeda. */
export const paraCampo = (centavos: number) => campo.format(centavos / 100);
export const centavosDe = (valor: Lancamento['valor']) => Math.round(Number(valor.decimal) * 100);

/** Lê um valor em reais, como `60`, `60,5` ou `1.234,56`. */
export function lerReais(texto: string) {
  const partes = /^(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d{1,2}))?$/.exec(texto.trim());
  return partes ? Number(partes[1].replace(/\./g, '')) * 100 + Number((partes[2] ?? '').padEnd(2, '0')) : undefined;
}

/** A primeira parte de uma divisão ao meio, que fica com o centavo ímpar. */
export const metade = (centavos: number) => Math.ceil(centavos / 2);

export const podeDividir = (compra: Lancamento) => centavosDe(compra.valor) >= 2;

/** Atribuir e dividir usam a mesma versão. Um lançamento sem edição não tem versão. */
export const versaoDe = (lancamento?: Lancamento) =>
  (lancamento?.atribuicao ?? lancamento?.divisao)?.versao;

export function partesDe({ divisao }: Lancamento): Partes | undefined {
  if (!divisao) return undefined;
  const [primeira, segunda] = divisao.partes;
  return {
    primeiroResponsavelId: primeira.responsavelId, segundoResponsavelId: segunda.responsavelId,
    primeiraParteCentavos: centavosDe(primeira.valor),
  };
}

export const mesmasPartes = (uma?: Partes, outra?: Partes) => uma !== undefined && outra !== undefined &&
  uma.primeiroResponsavelId === outra.primeiroResponsavelId && uma.segundoResponsavelId === outra.segundoResponsavelId &&
  uma.primeiraParteCentavos === outra.primeiraParteCentavos;
