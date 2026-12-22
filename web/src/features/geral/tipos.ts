import type { Lancamento } from '../../shared/api/fatura';

/** Os tipos que a ADM pode escolher para uma compra avulsa. */
export type Tipo = 'compra-do-mes' | 'recorrente';

export const NOMES_DOS_TIPOS: Record<Tipo, string> = { 'compra-do-mes': 'Compra do mês', recorrente: 'Recorrente' };
export const tipoDe = (compra: Lancamento): Tipo => compra.tipo === NOMES_DOS_TIPOS.recorrente ? 'recorrente' : 'compra-do-mes';
/** A cor do tipo, igual no botão e na etiqueta. O texto vem do servidor, como "Parcela 4/10" ou "Estorno". */
export const corDoTipo = (tipo: string) =>
  tipo === NOMES_DOS_TIPOS['compra-do-mes'] ? 'tipo-mes'
    : tipo === NOMES_DOS_TIPOS.recorrente ? 'tipo-recorrente'
      : tipo.startsWith('Parcela') ? 'tipo-parcela'
        : tipo.startsWith('Estorno') ? 'tipo-estorno' : 'tipo-encargo';
export const idDoTipo = (lancamento: string) => 'tipo-' + lancamento;
