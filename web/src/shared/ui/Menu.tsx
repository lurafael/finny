import { useEffect, useLayoutEffect, useRef, type KeyboardEvent, type ReactNode, type RefObject } from 'react';

/**
 * O menu com a navegação por teclado. O foco começa no campo de busca, quando há um, na escolha atual ou na primeira ação.
 * No celular ele não começa no campo, para o teclado da tela não cobrir as opções.
 */
export function Menu({ rotulo, fechar, sair, children }: {
  rotulo: string; fechar: () => void; sair: () => void; children: ReactNode;
}) {
  const menu = useAbertura();

  useEffect(() => {
    const itens = menu.current!;
    const campo = matchMedia('(pointer: coarse)').matches ? null : itens.querySelector('input');
    (campo ?? itens.querySelector<HTMLElement>('[aria-checked="true"]') ?? itens.querySelector<HTMLElement>('[role^="menuitem"]'))?.focus();
  }, [menu]);

  function navegar(evento: KeyboardEvent) {
    const itens = [...menu.current!.querySelectorAll<HTMLElement>('input, [role^="menuitem"]')];
    const digitando = document.activeElement instanceof HTMLInputElement;
    const posicao = itens.indexOf(document.activeElement as HTMLElement);
    const destinos: Record<string, number> = {
      ArrowDown: (posicao + 1) % itens.length, ArrowUp: (posicao - 1 + itens.length) % itens.length,
      Home: 0, End: itens.length - 1,
    };
    if (evento.key === 'Escape') fechar();
    else if (evento.key === 'Tab') return sair();
    // No campo, Home e End movem o cursor do texto.
    else if (evento.key in destinos && !(digitando && ['Home', 'End'].includes(evento.key))) itens[destinos[evento.key]].focus();
    else return;
    evento.preventDefault();
  }

  return (
    <div className="menu-responsavel" role="menu" aria-label={rotulo} ref={menu} onKeyDown={navegar}>
      {children}
    </div>
  );
}

export const Seta = () => <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 9l6 6 6-6" /></svg>;
export const Marca = () => <svg className="icone-menu marca" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12l5 5 9-10" /></svg>;

/** Abre para cima quando não cabe abaixo da linha. */
export function useAbertura() {
  const elemento = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const caixa = elemento.current!;
    const linha = caixa.parentElement!.getBoundingClientRect();
    const altura = caixa.offsetHeight + 20;
    caixa.classList.toggle('acima', linha.bottom + altura > innerHeight && linha.top > altura);
  }, []);
  return elemento;
}

/** Fecha o que está aberto quando a pessoa clica em outra parte da tela. */
export function useCliqueFora(area: RefObject<HTMLElement | null>, aberto: boolean, fechar: () => void) {
  useEffect(() => {
    if (!aberto) return;
    const aoClicar = (evento: PointerEvent) => {
      if (!area.current?.contains(evento.target as Node)) fechar();
    };
    document.addEventListener('pointerdown', aoClicar);
    return () => document.removeEventListener('pointerdown', aoClicar);
  }, [aberto]);
}
