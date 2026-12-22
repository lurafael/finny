import type { Fatura } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { selecaoDe } from './recorte';
import { TotaisNoCartao } from './ResumoPessoal';

/** A lista pode estar filtrada, por isso a contagem integral decide. Ela inclui Pix e outros, que não faz parte da fatura. */
export function faturaSemLancamentos(fatura: Fatura) {
  return fatura.situacao === 'completa' && fatura.total?.decimal === '0.00'
    && (fatura.revisao ? Number(fatura.revisao.quantidadeTotal) === Number(fatura.pixEOutros?.quantidadeTotal ?? 0)
      : fatura.cartoes?.every(cartao => !cartao.lancamentos?.length));
}

/** O valor de todos os cartões da visão, para comparar com a seleção. Um valor incompleto diz que é incompleto. */
function referenciaDaVisao({ totalDaVisao, situacaoDaVisao }: Fatura) {
  if (!totalDaVisao) return 'Total de todos os cartões indisponível';
  if (situacaoDaVisao === 'parcial') return `Subtotal parcial de ${totalDaVisao.formatado} em todos os cartões`;
  return `${totalDaVisao.formatado} em todos os cartões${situacaoDaVisao === 'falhaComDados' ? ', com dados anteriores' : ''}`;
}

/** Na aba de uma pessoa, o cartão mostra só o essencial: a hora da leitura, o valor e quanto é de cada um. */
export function ResumoFatura({ fatura, atualizando, bloqueado, atualizar }: {
  fatura: Fatura;
  atualizando: boolean;
  bloqueado: boolean;
  atualizar: () => void;
}) {
  const recortada = selecaoDe(fatura) !== undefined;
  const pessoal = fatura.resumoPessoal;
  const classe = 'fatura fatura-resumo' + (pessoal ? ' fatura-pessoal' : '') + (faturaSemLancamentos(fatura) ? ' fatura-zerada' : '');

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
                : fatura.ultimaLeituraExibicao && <p><span className={pessoal ? 'visualmente-oculto' : undefined}>Dados do banco: </span>{fatura.ultimaLeituraExibicao}</p>}
            <button type="button" className="atualizar" disabled={atualizando || bloqueado} onClick={atualizar}
              aria-label="Atualizar dados do banco" title="Atualizar dados do banco">
              <IconeCanvas nome="atualizar" />
            </button>
          </div>
          {!pessoal && <p>{fatura.coberturaExibicao}</p>}
          {recortada && <p>{referenciaDaVisao(fatura)}</p>}
        </div>
      </div>
      <div className="fatura-valor">
        <strong className={fatura.total ? 'valor' : 'valor valor-indisponivel'}>
          {fatura.total?.formatado ?? 'Total indisponível'}
        </strong>
        {!pessoal && fatura.total && fatura.vencimento && <p>Os valores podem mudar até o fechamento.</p>}
      </div>
      {pessoal && <TotaisNoCartao resumo={pessoal} />}
    </section>
  );
}
