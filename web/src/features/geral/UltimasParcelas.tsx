import { Fragment, useId, useState } from 'react';
import type { GrupoDeUltimasParcelas } from '../../shared/api/fatura';

/** Quanto as próximas duas faturas aliviam. A API já escolhe as compras, a ordem e os meses, e a linha começa fechada. */
export function UltimasParcelas({ grupos }: { grupos: GrupoDeUltimasParcelas[] }) {
  const [aberta, definirAberta] = useState(false);
  const lista = useId();
  return (
    <section className="painel ultimas" aria-label="Últimas parcelas">
      <button className="ultimas-abre" type="button" aria-expanded={aberta} aria-controls={aberta ? lista : undefined}
        onClick={() => definirAberta(!aberta)}>
        <span>
          <b>Últimas parcelas:</b>{' '}
          {grupos.map(({ alivia, total }, posicao) => (
            <Fragment key={alivia}>{posicao ? `, ${alivia} mais ` : `${alivia} alivia `}<strong>{total.formatado}</strong></Fragment>
          ))}
        </span>
        <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 9l6 6 6-6" /></svg>
      </button>
      {aberta && <div className="ultimas-grupos" id={lista}>
        {grupos.map(({ terminamEm, compras }) => (
          <section key={terminamEm} aria-label={'Terminam em ' + terminamEm}>
            <h3>Terminam em {terminamEm}</h3>
            <ul>{compras.map(({ id, descricao, valor }) => <li key={id}><span>{descricao}</span><span>{valor.formatado}</span></li>)}</ul>
          </section>
        ))}
      </div>}
    </section>
  );
}
