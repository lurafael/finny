import type { Lancamento } from '../../shared/api/fatura';
import { centavosDe } from '../../shared/ui/dinheiro';

/** As partes que a ADM escolhe. A segunda recebe o restante da compra. */
export interface Partes {
  primeiroResponsavelId: string;
  segundoResponsavelId: string;
  primeiraParteCentavos: number;
}

const moeda = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

export const reais = (centavos: number) => moeda.format(centavos / 100).replace(/\u00a0/g, ' ');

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
