import type { Fatura } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { quantosForaDaFatura } from './gastos';
import { selecaoDe } from './recorte';
import { TotaisNoCartao } from './ResumoPessoal';

/** A lista pode estar filtrada, por isso a contagem integral decide. Ela inclui o que fica à parte da fatura. */
export function faturaSemLancamentos(fatura: Fatura) {
  return fatura.situacao === 'completa' && fatura.total?.decimal === '0.00'
    && (fatura.revisao ? Number(fatura.revisao.quantidadeTotal) === quantosForaDaFatura(fatura)
      : fatura.cartoes?.every(cartao => !cartao.lancamentos?.length));
}

/** O valor de todos os cartões da visão, para comparar com a seleção. */
function referenciaDaVisao({ totalDaVisao, situacaoDaVisao }: Fatura) {
  if (!totalDaVisao) return 'Total de todos os cartões indisponível';
  return `${totalDaVisao.formatado} em todos os cartões${situacaoDaVisao === 'falhaComDados' ? ', com dados anteriores' : ''}`;
}

/** Na aba de uma pessoa, o cartão mostra só o essencial: a hora da leitura, o valor e quanto é de cada um. */
export function ResumoFatura({ fatura, atualizando, bloqueado, atualizar, lugarDosOcultos }: {
  fatura: Fatura;
  atualizando: boolean;
  bloqueado: boolean;
  /** Ausente para quem só consulta. */
  atualizar?: () => void;
  lugarDosOcultos: (elemento: HTMLDivElement | null) => void;
}) {
  const recortada = selecaoDe(fatura) !== undefined;
  const pessoal = fatura.resumoPessoal;
  const fechadas = fatura.mes?.todasFechadas;
  const titulo = fechadas ? 'Faturas fechadas' : 'Faturas em aberto';
  // Na aba, o servidor já soma Outros cartões e Pix à fatura dos cartões da pessoa.
  const total = pessoal?.total ?? fatura.total;
  const classe = 'fatura fatura-resumo' + (pessoal ? ' fatura-pessoal' : '') + (faturaSemLancamentos(fatura) && total?.decimal === '0.00' ? ' fatura-zerada' : '');

  return (
    <section className={classe} aria-label={titulo}>
      <div className="fatura-cabecalho">
        <div className="fatura-titulo">
          <h2>{titulo}</h2>
          {recortada && fatura.total && <span className="chip-resumo">Recorte de cartões</span>}
        </div>
        <div className="fatura-cobertura">
          <div className="fatura-acoes">
            {atualizando ? <p role="status"><span className="giro" aria-hidden="true" />Atualizando dados do banco…</p> :
              fatura.situacao === 'indisponivel'
                ? fatura.ultimaTentativaExibicao && <p>Última tentativa {fatura.ultimaTentativaExibicao}</p>
                : fatura.ultimaLeituraExibicao && <p><span className={pessoal ? 'visualmente-oculto' : undefined}>Dados do banco: </span>{fatura.ultimaLeituraExibicao}</p>}
            {atualizar && <button type="button" className="atualizar" disabled={atualizando || bloqueado} onClick={atualizar}
              aria-label="Atualizar dados do banco" title="Atualizar dados do banco">
              <IconeCanvas nome="atualizar" />
            </button>}
          </div>
          {!pessoal && <p>{fatura.coberturaExibicao}</p>}
          {recortada && <p>{referenciaDaVisao(fatura)}</p>}
        </div>
      </div>
      <div className="fatura-valor">
        <strong className={total ? 'valor' : 'valor valor-indisponivel'}>
          {total?.formatado ?? 'Total indisponível'}
        </strong>
        {!pessoal && fatura.total && fatura.vencimento && !fechadas && <p>Os valores podem mudar até o fechamento.</p>}
      </div>
      <div className="resumo-ocultos" ref={lugarDosOcultos} />
      {pessoal && <TotaisNoCartao resumo={pessoal} />}
    </section>
  );
}
