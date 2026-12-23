import type { Banco } from '../../shared/api/fatura';

/** O valor de um banco, de um cartão ou do que fica à parte da fatura. Com busca, mostra o que está visível e, se for diferente, o total. */
export function Total({ total, visivel, filtrado }: { total?: Banco['total']; visivel?: Banco['totalVisivel'] | null; filtrado: boolean }) {
  if (!filtrado || !visivel) return <strong>{total?.formatado ?? 'Indisponível'}</strong>;
  return <><strong>{visivel.formatado}</strong>{total && total.decimal !== visivel.decimal && <small>de {total.formatado}</small>}</>;
}
