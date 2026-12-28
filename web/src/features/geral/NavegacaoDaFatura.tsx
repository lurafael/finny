import type { Fatura, Mes } from '../../shared/api/fatura';

/** O que a última leitura informa sobre o mês e as abas disponíveis. */
export type Navegacao = Pick<Fatura, 'mes' | 'abas' | 'abaAtiva'>;

/** O mês pedido, antes de a leitura dele chegar. O que ainda não se sabe fica de fora. */
function mesPedido(lido: Mes, id?: string): Pick<Mes, 'nome' | 'anterior' | 'proximo'> & { vencimento?: string } {
  const doLido = { id: lido.id, nome: lido.nome.toLowerCase() };
  if (lido.proximo && id === lido.proximo.id) return { nome: emTitulo(lido.proximo.nome), anterior: doLido, proximo: null };
  if (lido.anterior && id === lido.anterior.id) return { nome: emTitulo(lido.anterior.nome), vencimento: doLido.nome, anterior: null, proximo: doLido };
  return lido;
}

const emTitulo = (nome: string) => nome[0].toUpperCase() + nome.slice(1);

function SetaDoMes({ rotulo, mes, traco, bloqueada, escolher }: {
  rotulo: string; mes: Mes['proximo']; traco: string; bloqueada: boolean; escolher: (id: string) => void;
}) {
  // Continua no foco depois do clique, mesmo quando não há outro mês adiante.
  return (
    <button type="button" aria-label={mes ? `${rotulo}: ${mes.nome}` : rotulo} aria-disabled={bloqueada || !mes}
      onClick={() => { if (!bloqueada && mes) escolher(mes.id); }}>
      <svg className="icone-canvas" aria-hidden="true" viewBox="0 0 24 24"><path d={traco} /></svg>
    </button>
  );
}

/** O mês das compras e as abas. Uma pessoa aparece quando tem cartão no mês, com a fatura aberta ou fechada. */
export function NavegacaoDaFatura({ navegacao: { mes: lido, abas }, semGeral, mes: pedido, escolherMes, ativa, bloqueada, escolher, lugarDoFiltro }: {
  navegacao: Navegacao;
  /** A convidada só tem as abas que alcança. */
  semGeral: boolean;
  /** O mês do endereço. Ausente no mês inicial. */
  mes?: string;
  escolherMes: (id: string) => void;
  /** Ausente na Geral. */
  ativa?: string;
  /** Uma gravação em andamento precisa terminar na aba em que começou. */
  bloqueada: boolean;
  escolher: (responsavelId?: string) => void;
  /** Recebe o elemento onde a fatura da visão coloca o filtro de cartões. */
  lugarDoFiltro: (elemento: HTMLElement | null) => void;
}) {
  if (!lido) return null;
  const mes = mesPedido(lido, pedido);
  return (
    <div className="navegacao-fatura">
      <div className="mes-das-compras">
        <small>Mês</small>
        <div className="mes-atual" role="group" aria-label="Mês das compras">
          <SetaDoMes rotulo="Mês anterior" mes={mes.anterior} traco="M15 6l-6 6 6 6" bloqueada={bloqueada} escolher={escolherMes} />
          <span className="mes-nome" aria-live="polite"><strong>{mes.nome}</strong>{' '}<span>{mes.vencimento ? `vence em ${mes.vencimento}` : '\u00a0'}</span></span>
          <SetaDoMes rotulo="Próximo mês" mes={mes.proximo} traco="M9 6l6 6-6 6" bloqueada={bloqueada} escolher={escolherMes} />
        </div>
      </div>
      <div className="visao-cartoes">
        <small id="visao-dos-cartoes">Visão dos cartões</small>
        <div className="visao-controles">
          {!!abas?.length && <div className="abas" role="group" aria-labelledby="visao-dos-cartoes">
            {[...(semGeral ? [] : [{ id: undefined, nome: 'Geral' }]), ...abas].map(({ id, nome }) => (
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
