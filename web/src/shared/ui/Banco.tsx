export function Bandeira({ nome }: { nome: string }) {
  switch (nome.toLowerCase()) {
    case 'mastercard':
      return <span className="bandeira mastercard" role="img" aria-label="Mastercard"><i /><i /></span>;
    case 'visa':
      return <span className="bandeira visa">VISA</span>;
    case 'elo':
      return <span className="bandeira elo">elo</span>;
    default:
      return <span className="bandeira">{nome}</span>;
  }
}

const bancosComCor = ['itau', 'nubank', 'santander', 'inter', 'c6'];

/** A cor vem do primeiro nome da instituição, como em "Itaú •• 2345". */
export function classeDoBanco(nome?: string) {
  const banco = nome?.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().split(' ')[0] ?? '';
  return 'banco-' + (bancosComCor.includes(banco) ? banco : 'outro');
}
