import { useEffect, useRef, type ReactNode } from 'react';
import type { Lancamento, PixEOutros } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { Seta } from '../../shared/ui/Menu';
import { CartaoDaFatura, contar, type AcoesDaFatura } from './CartaoDaFatura';
import { idDoControle } from './MenuDoResponsavel';
import { MarcadosNoGrupo, MarcarGrupo } from './SelecaoEmLote';
import { PIX_E_OUTROS, type AlvoDoPix } from './gastos';
import { Total } from './Total';

/** O nome, o valor e o caminho até o grupo. Sem gasto que caiba à visão, o grupo não existe e **Ver** não aparece. */
export function ValorForaDaFatura({ nome, valor, temGrupo, ver }: {
  nome: string; valor?: PixEOutros['total'] | null; temGrupo: boolean; ver: () => void;
}) {
  return <>
    <div className="gasto-topo">
      <h2>{nome}</h2>
      {temGrupo && <button className="ver" type="button" aria-label={`Ver os lançamentos de ${nome}`} onClick={ver}>Ver<IconeCanvas nome="desce" /></button>}
    </div>
    <span className={valor ? 'gasto-valor' : 'gasto-valor sem-valor'}>{valor?.formatado ?? 'Indisponível'}</span>
  </>;
}

/** Quanto foi gasto fora do cartão no mês, ao lado da fatura. A busca e a categoria da lista não mudam o valor. */
export function ResumoDePixEOutros({ pix, ver }: { pix: PixEOutros; ver: () => void }) {
  return (
    <section className="painel gastos resumo-pix" aria-label={PIX_E_OUTROS}>
      <div className="gasto">
        <ValorForaDaFatura nome={PIX_E_OUTROS} valor={pix.total} temGrupo={Number(pix.quantidadeTotal) > 0} ver={ver} />
        <small>{contar(Number(pix.quantidadeTotal))} de {pix.mesExibicao}, à parte da fatura</small>
      </div>
    </section>
  );
}

/** Acende a borda e as linhas do grupo em ouro, uma depois da outra, para mostrar onde a página parou. */
function destacar(grupo: HTMLElement) {
  grupo.animate([{ boxShadow: '0 0 0 0 rgba(181,146,74,0)' }, { boxShadow: '0 0 0 4px rgba(181,146,74,.55)', offset: .25 },
    { boxShadow: '0 0 0 0 rgba(181,146,74,0)' }], { duration: 1600, easing: 'ease-out' });
  grupo.querySelectorAll('.lanc').forEach((linha, posicao) => linha.animate([{ backgroundColor: '#f6ebcf' }, { backgroundColor: 'transparent' }],
    { duration: 1400, delay: posicao * 90, easing: 'ease-out' }));
}

/** Rola até o grupo e o destaca na chegada. Antes disso, o destaque terminaria fora da tela. */
function irAte(grupo: HTMLElement, behavior: ScrollBehavior) {
  const margem = parseFloat(getComputedStyle(grupo).scrollMarginTop);
  const chegou = () => {
    const fim = document.documentElement.scrollHeight - innerHeight;
    const destino = Math.max(0, Math.min(fim, scrollY + grupo.getBoundingClientRect().top - margem));
    return Math.abs(destino - scrollY) < 2;
  };
  if (chegou()) return destacar(grupo);
  const terminar = () => {
    clearTimeout(prazo);
    removeEventListener('scrollend', aoParar);
    destacar(grupo);
  };
  // O fim de uma rolagem anterior, feita pela pessoa, também dispara `scrollend`.
  const aoParar = () => { if (chegou()) terminar(); };
  // O prazo cobre os navegadores sem `scrollend`.
  const prazo = setTimeout(terminar, 1_200);
  addEventListener('scrollend', aoParar);
  grupo.scrollIntoView({ block: 'start', behavior });
}

/** O painel no fim da lista, com o que fica à parte da fatura. A caixa marca só os `lancamentos`, que aceitam edição. */
export function GrupoForaDaFatura({ nome, detalhe, lancamentos, total, visivel, filtrado, aberto, alternar, acoes, alvo, aoMostrar, children }: {
  nome: string; detalhe: string; lancamentos: Lancamento[]; total: PixEOutros['total']; visivel: PixEOutros['total'];
  filtrado: boolean; aberto: boolean; alternar: () => void; acoes: AcoesDaFatura;
  /** O que a ADM pediu para ver. */
  alvo?: AlvoDoPix; aoMostrar: () => void; children: ReactNode;
}) {
  const grupo = useRef<HTMLElement>(null);

  // Tenta a cada renderização, porque a linha do gasto só existe depois que o grupo abre.
  useEffect(() => {
    if (!alvo || !aberto) return;
    const destino = alvo === 'grupo' ? grupo.current : document.getElementById(idDoControle(alvo));
    if (!destino) return;
    destino.focus({ preventScroll: true });
    const behavior = matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth';
    if (alvo === 'grupo') irAte(destino, behavior);
    else destino.scrollIntoView({ block: 'center', behavior });
    aoMostrar();
  });

  return (
    <section className="painel banco grupo-pix" ref={grupo} aria-label={nome} tabIndex={-1}>
      <header className="banco-topo">
        <div className="banco-cabeca">
          <MarcarGrupo linhas={lancamentos} nome={nome} marcacao={acoes.marcacao} />
          <span className="icone-pix"><IconeCanvas nome="carteira" /></span>
          <div className="banco-quem">
            <h3><button className="banco-abre" type="button" aria-expanded={aberto} onClick={alternar}><span className="banco-nome">{nome}</span></button></h3>
            <p className="banco-dono">{detalhe} <MarcadosNoGrupo linhas={lancamentos} marcacao={acoes.marcacao} /></p>
          </div>
          <span className="banco-total"><Total total={total} visivel={visivel} filtrado={filtrado} /></span>
          <Seta />
        </div>
      </header>
      {aberto && children}
    </section>
  );
}

/** Os gastos do mês, com as mesmas linhas dos cartões. */
export function LancamentosDePixEOutros({ pix, ...lista }: {
  pix: PixEOutros; acoes: AcoesDaFatura; filtrado: boolean; completa: boolean; completar: (completa: boolean) => void;
}) {
  return <CartaoDaFatura cartao={{ nome: PIX_E_OUTROS, lancamentos: pix.lancamentos, partes: [], foraDoCartao: true }} vencimento={pix.mes} {...lista} />;
}
