import type { Fatura } from '../../shared/api/fatura';

/** O que a última leitura informa sobre o vencimento e as abas disponíveis. */
export type Navegacao = Pick<Fatura, 'vencimentoExibicao' | 'abas'>;

/** O vencimento e as abas. Uma pessoa aparece quando tem cartão vinculado no vencimento aberto. */
export function NavegacaoDaFatura({ navegacao: { vencimentoExibicao, abas }, ativa, bloqueada, escolher, lugarDoFiltro }: {
  navegacao: Navegacao;
  /** Ausente na Geral. */
  ativa?: string;
  /** Uma gravação em andamento precisa terminar na aba em que começou. */
  bloqueada: boolean;
  escolher: (responsavelId?: string) => void;
  /** Recebe o elemento onde a fatura da visão coloca o filtro de cartões. */
  lugarDoFiltro: (elemento: HTMLElement | null) => void;
}) {
  if (!vencimentoExibicao) return null;
  return (
    <div className="navegacao-fatura">
      <div className="vencimento"><small>Vencimento</small><strong>{vencimentoExibicao}</strong></div>
      <div className="visao-cartoes">
        <small id="visao-dos-cartoes">Visão dos cartões</small>
        <div className="visao-controles">
          {!!abas?.length && <div className="abas" role="group" aria-labelledby="visao-dos-cartoes">
            {[{ id: undefined, nome: 'Geral' }, ...abas].map(({ id, nome }) => (
              <button key={id ?? 'geral'} type="button" aria-current={id === ativa ? 'true' : undefined} aria-disabled={bloqueada}
                onClick={() => { if (!bloqueada && id !== ativa) escolher(id); }}>{nome}</button>
            ))}
          </div>}
          <div className="lugar-do-filtro" ref={lugarDoFiltro} />
        </div>
      </div>
    </div>
  );
}
