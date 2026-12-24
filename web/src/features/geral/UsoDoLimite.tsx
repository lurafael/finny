import type { UsoDoLimite as Uso } from '../../shared/api/fatura';

const ETIQUETAS: Record<string, string | undefined> = { quase: 'Quase no limite', estourou: 'Estourou' };

/** Só aparece no alerta. O servidor decide a situação. */
export function EtiquetaDoLimite({ situacao }: Pick<Uso, 'situacao'>) {
  const etiqueta = ETIQUETAS[situacao];
  return etiqueta ? <span className={'etiqueta-limite ' + situacao}>{etiqueta}</span> : null;
}

/** A barra, quanto resta ou passou e a parte do gasto que a coluna não mostra. */
export function UsoDoLimite({ nome, uso: { situacao, porcentagem, diferenca, valor, outrosCartoes } }: { nome: string; uso: Uso }) {
  const cheia = Math.min(100, Number(porcentagem));
  return (
    <div className={'uso-do-limite ' + situacao}>
      <div className="barra-limite" role="meter" aria-valuemin={0} aria-valuemax={100} aria-valuenow={cheia}
        aria-label={`${nome}: ${porcentagem}% do limite`}><div style={{ width: cheia + '%' }} /></div>
      <p><strong>{diferenca.formatado} {situacao === 'estourou' ? 'acima' : 'disponível'}</strong><span>de {valor.formatado}</span></p>
      {outrosCartoes && <p>Inclui {outrosCartoes.formatado} em outros cartões</p>}
    </div>
  );
}
