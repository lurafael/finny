import type { Lancamento } from '../../shared/api/fatura';

/** Os tipos que a ADM pode escolher para uma compra avulsa. */
export type Tipo = 'compra-do-mes' | 'recorrente';

export const NOMES_DOS_TIPOS: Record<Tipo, string> = { 'compra-do-mes': 'Compra do mês', recorrente: 'Recorrente' };
export const tipoDe = (compra: Lancamento): Tipo => compra.tipo === NOMES_DOS_TIPOS.recorrente ? 'recorrente' : 'compra-do-mes';
export const idDoTipo = (lancamento: string) => 'tipo-' + lancamento;
