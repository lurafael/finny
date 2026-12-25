import type { UsoDoLimite as Uso, ValorExibido } from '../../shared/api/fatura';
import { useBalao } from '../../shared/ui/useBalao';

const ETIQUETAS: Record<string, string | undefined> = { quase: 'Quase no limite', estourou: 'Estourou' };

/** Só aparece no alerta. O servidor decide a situação. */
export function EtiquetaDoLimite({ situacao }: Pick<Uso, 'situacao'>) {
  const etiqueta = ETIQUETAS[situacao];
  return etiqueta ? <span className={'etiqueta-limite ' + situacao}>{etiqueta}</span> : null;
}

/** A barra e quanto resta ou passou. Com compras em outros cartões ou estornos, o texto abre a conta. */
export function UsoDoLimite({ nome, coluna, uso }: { nome: string; coluna: ValorExibido; uso: Uso }) {
  const { situacao, porcentagem, diferenca, valor, outrosCartoes, estornos } = uso;
  const cheia = Math.min(100, Number(porcentagem));
  const resultado = `${diferenca.formatado} ${situacao === 'estourou' ? 'acima' : 'disponível'}`;
  return (
    <div className={'uso-do-limite ' + situacao}>
      <div className="barra-limite" role="meter" aria-valuemin={0} aria-valuemax={100} aria-valuenow={cheia}
        aria-label={`${nome}: ${porcentagem}% do limite`}><div style={{ width: cheia + '%' }} /></div>
      <div className="saldo-do-limite">
        {outrosCartoes || estornos ? <ContaDoLimite nome={nome} resultado={resultado} coluna={coluna} uso={uso} /> : <strong>{resultado}</strong>}
        <span>de {valor.formatado}</span>
      </div>
    </div>
  );
}

/** O caminho do valor da coluna até o que conta no limite. A conta vem pronta do servidor. */
function ContaDoLimite({ nome, resultado, coluna, uso: { outrosCartoes, estornos, gasto } }: { nome: string; resultado: string; coluna: ValorExibido; uso: Uso }) {
  const { aberto, id, area, botao } = useBalao<HTMLDivElement>();
  return (
    <div className="conta-do-limite" {...area}>
      <button {...botao} aria-label={`${resultado} em ${nome}. Ver a conta`}>
        <strong>{resultado}</strong>
        <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 9l6 6 6-6" /></svg>
      </button>
      {aberto && <div className="balao" id={id}>
        <dl>
          <div><dt>Gasto na coluna</dt><dd>{coluna.formatado}</dd></div>
          {outrosCartoes && <div><dt>Em outros cartões</dt><dd>{outrosCartoes.formatado}</dd></div>}
          {estornos && <div><dt>Estornos</dt><dd className="negativo">{estornos.formatado}</dd></div>}
          <div><dt>Conta no limite</dt><dd>{gasto.formatado}</dd></div>
        </dl>
      </div>}
    </div>
  );
}
