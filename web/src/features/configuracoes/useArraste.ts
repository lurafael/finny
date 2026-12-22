import { useEffect, useRef, useState, type PointerEvent as EventoDePonteiro } from 'react';
import type { CartaoConfigurado } from '../../shared/api/configuracoes';

/** Até esta distância, o gesto ainda é um clique e abre o menu Mover para. */
const DISTANCIA_PARA_LEVANTAR = 6;
/** Perto do topo ou do fim da janela, a página rola para alcançar as outras colunas. */
const BORDA_DE_ROLAGEM = 70;
const PASSO_DE_ROLAGEM = 10;

/** O cartão que segue o ponteiro e a coluna onde ele cai se for solto agora. */
export interface CartaoNoAr {
  cartao: CartaoConfigurado;
  /** Nulo indica Sem responsável. */
  destino: string | null;
  /** Onde a faixa estava ao sair da coluna. */
  origem: { width: number; translate: string };
}

/** Marca uma coluna que recebe cartões. `destinoSob` lê esta marca. */
export const recebeCartoes = (responsavelId: string | null) => ({ 'data-solta': responsavelId ?? '' });

/** Indefinido fora das colunas. */
function destinoSob(x: number, y: number) {
  const coluna = document.elementFromPoint(x, y)?.closest<HTMLElement>('[data-solta]');
  return coluna ? coluna.dataset.solta || null : undefined;
}

/**
 * Arrasta um cartão entre as colunas. No toque, o gesto começa pelos pontinhos, para a página continuar rolando.
 * Escape cancela. Fora das colunas, vale a última por onde o cartão passou, a que mostra a vaga.
 */
export function useArraste({ soltar, terminar }: {
  soltar: (cartao: CartaoConfigurado, destino: string | null) => void;
  /** O cartão voltou para a coluna, solto ou cancelado. */
  terminar: (cartao: CartaoConfigurado) => void;
}) {
  const [noAr, definirNoAr] = useState<CartaoNoAr>();
  /** Recebe a captura do ponteiro, para que soltar não conte como clique no cartão. */
  const area = useRef<HTMLElement>(null);
  /** Segue o ponteiro por fora do React, sem desenhar as colunas a cada movimento. */
  const voando = useRef<HTMLDivElement>(null);
  const interromper = useRef<() => void>(undefined);
  const encerrado = useRef<CartaoConfigurado>(undefined);

  useEffect(() => () => interromper.current?.(), []);
  useEffect(() => {
    if (noAr || !encerrado.current) return;
    terminar(encerrado.current);
    encerrado.current = undefined;
  }, [noAr]);

  function pegar(evento: EventoDePonteiro<HTMLElement>, cartao: CartaoConfigurado) {
    const pelosPontinhos = (evento.target as Element).closest('.pega');
    if (!evento.isPrimary || evento.button !== 0 || (evento.pointerType !== 'mouse' && !pelosPontinhos)) return;
    interromper.current?.();

    const { pointerId, clientX: inicioX, clientY: inicioY } = evento;
    const faixa = evento.currentTarget.getBoundingClientRect();
    const origem = { width: faixa.width, translate: `${faixa.left}px ${faixa.top}px` };
    const escuta = new AbortController();
    let [x, y] = [inicioX, inicioY];
    let destino = cartao.responsavelId;
    let levantado = false;
    let quadro = 0;

    function levantar() {
      levantado = true;
      area.current?.setPointerCapture(pointerId);
      definirNoAr({ cartao, destino, origem });
      quadro = requestAnimationFrame(acompanhar);
    }

    /** Roda a cada quadro, porque a página rola mesmo com o ponteiro parado na borda. */
    function acompanhar() {
      voando.current?.style.setProperty('translate', `${x - inicioX + faixa.left}px ${y - inicioY + faixa.top}px`);
      if (y < BORDA_DE_ROLAGEM) scrollBy(0, -PASSO_DE_ROLAGEM);
      else if (y > innerHeight - BORDA_DE_ROLAGEM) scrollBy(0, PASSO_DE_ROLAGEM);
      apontar();
      quadro = requestAnimationFrame(acompanhar);
    }

    function apontar() {
      const sob = destinoSob(x, y);
      if (sob === undefined || sob === destino) return;
      destino = sob;
      definirNoAr({ cartao, destino, origem });
    }

    function encerrar(vale: boolean) {
      escuta.abort();
      cancelAnimationFrame(quadro);
      interromper.current = undefined;
      if (!levantado) return;
      if (vale) apontar();
      encerrado.current = cartao;
      definirNoAr(undefined);
      if (vale && destino !== cartao.responsavelId) soltar(cartao, destino);
    }

    const doGesto = (tratar: (evento: PointerEvent) => void) => (evento: PointerEvent) => {
      if (evento.pointerId === pointerId) tratar(evento);
    };
    const { signal } = escuta;
    document.addEventListener('pointermove', doGesto(movimento => {
      [x, y] = [movimento.clientX, movimento.clientY];
      if (!levantado && Math.hypot(x - inicioX, y - inicioY) >= DISTANCIA_PARA_LEVANTAR) levantar();
    }), { signal });
    document.addEventListener('pointerup', doGesto(fim => {
      [x, y] = [fim.clientX, fim.clientY];
      encerrar(true);
    }), { signal });
    document.addEventListener('pointercancel', doGesto(() => encerrar(false)), { signal });
    document.addEventListener('keydown', tecla => {
      if (tecla.key !== 'Escape' || !levantado) return;
      tecla.preventDefault();
      encerrar(false);
    }, { signal });
    interromper.current = () => encerrar(false);
  }

  return { noAr, area, voando, pegar };
}
