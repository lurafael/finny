import type { Fatura } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { selecaoDe } from './recorte';

/** A lista pode estar filtrada, por isso a contagem integral decide. */
export function faturaSemLancamentos(fatura: Fatura) {
  return fatura.situacao === 'completa' && fatura.total?.decimal === '0.00'
    && (fatura.revisao ? fatura.revisao.quantidadeTotal === 0
      : fatura.cartoes?.every(cartao => !cartao.lancamentos?.length));
}

/** O valor de todos os cartões da visão, para comparar com a seleção. Um valor incompleto diz que é incompleto. */
function referenciaDaVisao({ totalDaVisao, situacaoDaVisao }: Fatura) {
  if (!totalDaVisao) return 'Total de todos os cartões indisponível';
  if (situacaoDaVisao === 'parcial') return `Subtotal parcial de ${totalDaVisao.formatado} em todos os cartões`;
  return `${totalDaVisao.formatado} em todos os cartões${situacaoDaVisao === 'falhaComDados' ? ', com dados anteriores' : ''}`;
}

export function ResumoFatura({ fatura, atualizando, bloqueado, atualizar }: {
  fatura: Fatura;
  atualizando: boolean;
  bloqueado: boolean;
  atualizar: () => void;
}) {
  const recortada = selecaoDe(fatura) !== undefined;
  const classe = faturaSemLancamentos(fatura) ? 'fatura fatura-resumo fatura-zerada' : 'fatura fatura-resumo';

  return (
    <section className={classe} aria-label="Faturas em aberto">
      <div className="fatura-cabecalho">
        <div className="fatura-titulo">
          <h2>Faturas em aberto</h2>
          {fatura.situacao === 'parcial' ? <span className="chip-resumo">Subtotal parcial</span>
            : recortada && fatura.total && <span className="chip-resumo">Recorte de cartões</span>}
        </div>
        <div className="fatura-cobertura">
          <div className="fatura-acoes">
            {atualizando ? <p role="status"><span className="giro" aria-hidden="true" />Atualizando dados do banco…</p> :
              fatura.situacao === 'indisponivel'
                ? fatura.ultimaTentativaExibicao && <p>Última tentativa {fatura.ultimaTentativaExibicao}</p>
                : fatura.ultimaLeituraExibicao && <p>Dados do banco: {fatura.ultimaLeituraExibicao}</p>}
            <button type="button" className="atualizar" disabled={atualizando || bloqueado} onClick={atualizar}
              aria-label="Atualizar dados do banco" title="Atualizar dados do banco">
              <IconeCanvas nome="atualizar" />
            </button>
          </div>
          {!(recortada && fatura.abaAtiva) && <p>{fatura.coberturaExibicao}</p>}
          {recortada && <p>{referenciaDaVisao(fatura)}</p>}
        </div>
      </div>
      <div className="fatura-valor">
        <strong className={fatura.total ? 'valor' : 'valor valor-indisponivel'}>
          {fatura.total?.formatado ?? 'Total indisponível'}
        </strong>
        {fatura.total && fatura.vencimento && <p>Os valores podem mudar até o fechamento.</p>}
      </div>
    </section>
  );
}
