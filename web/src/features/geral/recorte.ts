import type { Fatura } from '../../shared/api/fatura';

/** Os cartões que a leitura confirmou. Ausente quando ela mostra todos os da visão. */
export function selecaoDe({ cartoesDaVisao }: Fatura): string[] | undefined {
  return cartoesDaVisao?.some(cartao => !cartao.selecionado)
    ? cartoesDaVisao.filter(cartao => cartao.selecionado).map(cartao => cartao.id) : undefined;
}

export const mesmaSelecao = (uma?: string[], outra?: string[]) => uma?.join() === outra?.join();
