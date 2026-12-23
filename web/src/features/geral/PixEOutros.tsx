import { useEffect, useRef } from 'react';
import type { PixEOutros } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { Seta } from '../../shared/ui/Menu';
import { CartaoDaFatura, contar, type AcoesDaFatura } from './CartaoDaFatura';
import { idDoControle } from './MenuDoResponsavel';
import { MarcadosNoGrupo, MarcarGrupo } from './SelecaoEmLote';
import { PIX_E_OUTROS, type AlvoDoPix } from './gastos';

/** O nome, o valor e o caminho até o grupo. Sem gasto que caiba à visão, o grupo não existe e **Ver** não aparece. */
export function ValorDePixEOutros({ pix, ver }: { pix: PixEOutros; ver: () => void }) {
  return <>
    <div className="gasto-topo">
      <h2>{PIX_E_OUTROS}</h2>
      {Number(pix.quantidadeTotal) > 0 &&
        <button className="ver" type="button" aria-label={`Ver os lançamentos de ${PIX_E_OUTROS}`} onClick={ver}>Ver<IconeCanvas nome="desce" /></button>}
    </div>
    <span className="gasto-valor">{pix.total.formatado}</span>
  </>;
}

/** Quanto foi gasto fora do cartão no mês, ao lado da fatura. A busca e a categoria da lista não mudam o valor. */
export function ResumoDePixEOutros({ pix, ver }: { pix: PixEOutros; ver: () => void }) {
  return (
    <section className="painel gastos resumo-pix" aria-label={PIX_E_OUTROS}>
      <div className="gasto">
        <ValorDePixEOutros pix={pix} ver={ver} />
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

/** O grupo no fim da lista, com as mesmas linhas dos cartões. */
export function GrupoDePixEOutros({ pix, aberto, alternar, completa, completar, filtrado, acoes, alvo, aoMostrar }: {
  pix: PixEOutros; aberto: boolean; alternar: () => void; completa: boolean; completar: (completa: boolean) => void;
  filtrado: boolean; acoes: AcoesDaFatura;
  /** O que a ADM pediu para ver. */
  alvo?: AlvoDoPix; aoMostrar: () => void;
}) {
  const grupo = useRef<HTMLElement>(null);

  // Espera o grupo abrir, porque só então a linha do gasto existe.
  useEffect(() => {
    if (!alvo || !aberto) return;
    const destino = alvo === 'grupo' ? grupo.current : document.getElementById(idDoControle(alvo));
    if (!destino) return;
    destino.focus({ preventScroll: true });
    const behavior = matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth';
    if (alvo === 'grupo') irAte(destino, behavior);
    else destino.scrollIntoView({ block: 'center', behavior });
    aoMostrar();
  }, [alvo, aberto, completa, pix]);

  const parcial = filtrado && pix.total.decimal !== pix.totalVisivel.decimal;
  return (
    <section className="painel banco grupo-pix" ref={grupo} aria-label={PIX_E_OUTROS} tabIndex={-1}>
      <header className="banco-topo">
        <div className="banco-cabeca">
          <MarcarGrupo linhas={pix.lancamentos} nome={PIX_E_OUTROS} marcacao={acoes.marcacao} />
          <span className="icone-pix"><IconeCanvas nome="carteira" /></span>
          <div className="banco-quem">
            <h3><button className="banco-abre" type="button" aria-expanded={aberto} onClick={alternar}><span className="banco-nome">{PIX_E_OUTROS}</span></button></h3>
            <p className="banco-dono">Gastos de {pix.mesExibicao}, à parte da fatura <MarcadosNoGrupo linhas={pix.lancamentos} marcacao={acoes.marcacao} /></p>
          </div>
          <span className="banco-total">
            <strong>{(filtrado ? pix.totalVisivel : pix.total).formatado}</strong>{parcial && <small>de {pix.total.formatado}</small>}
          </span>
          <Seta />
        </div>
      </header>
      {aberto && <CartaoDaFatura cartao={{ nome: PIX_E_OUTROS, lancamentos: pix.lancamentos, partes: [], foraDoCartao: true }} acoes={acoes}
        filtrado={filtrado} vencimento={pix.mes} completa={completa} completar={completar} />}
    </section>
  );
}
