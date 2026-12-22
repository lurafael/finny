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

const bancosComCor = ['itau', 'nubank', 'santander', 'inter'];

/** "Final 2345", igual em todas as telas. O banco pode omitir o número. */
export const finalDoCartao = (final?: string | null) => final ? `Final ${final}` : 'Sem final';

/** A cor vem do nome do banco, que pode chegar com o final, como "Itaú · Final 2345". Os demais usam o cinza de Outro banco. */
export function classeDoBanco(nome?: string) {
  const banco = nome?.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/^banco /, '').split(' ')[0] ?? '';
  if (banco === 'nu') return 'banco-nubank';
  return 'banco-' + (bancosComCor.includes(banco) ? banco : 'outro');
}
