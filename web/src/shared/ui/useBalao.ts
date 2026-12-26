import { useEffect, useId, useRef, useState, type PointerEvent } from 'react';
import { useCliqueFora } from './Menu';

/** O balão abre com o mouse por cima ou fica aberto com clique, toque ou teclado. Esc ou um clique fora fecham. */
export function useBalao<Area extends HTMLElement>() {
  const [sobre, definirSobre] = useState(false);
  const [fixado, definirFixado] = useState(false);
  const ref = useRef<Area>(null);
  const id = useId();
  const aberto = sobre || fixado;

  function fechar() {
    definirSobre(false);
    definirFixado(false);
  }
  useCliqueFora(ref, aberto, fechar);

  useEffect(() => {
    if (!aberto) return;
    // O foco nunca entra no balão, então continua no controle quando ele estava ativo.
    const aoTeclar = (evento: KeyboardEvent) => { if (evento.key === 'Escape') fechar(); };
    document.addEventListener('keydown', aoTeclar);
    return () => document.removeEventListener('keydown', aoTeclar);
  }, [aberto]);

  const comMouse = (valor: boolean) => (evento: PointerEvent) => { if (evento.pointerType === 'mouse') definirSobre(valor); };

  return {
    aberto, id,
    area: { ref, onPointerEnter: comMouse(true), onPointerLeave: comMouse(false) },
    botao: { type: 'button' as const, 'aria-expanded': aberto, 'aria-controls': aberto ? id : undefined,
      onClick: () => { if (fixado) fechar(); else definirFixado(true); }, onBlur: () => definirFixado(false) },
  };
}
