import { useEffect, useId, useRef, useState, type RefObject } from 'react';
import type { CartaoDaVisao } from '../../shared/api/fatura';
import { classeDoBanco } from '../../shared/ui/Banco';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { useCliqueFora } from '../../shared/ui/Menu';

/** Escolhe os cartões da visão ativa. As caixas respondem na hora, e a contagem acompanha a leitura confirmada. */
export function FiltroDeCartoes({ cartoes, marcados, consultando, falhou, bloqueado, botao, selecionar }: {
  /** Todos os cartões da visão, com a seleção confirmada pela última leitura. */
  cartoes: CartaoDaVisao[];
  marcados: string[];
  consultando: boolean;
  /** A troca falhou. O menu fecha para não cobrir o aviso. */
  falhou: boolean;
  /** Uma gravação em andamento precisa terminar no recorte em que começou. */
  bloqueado: boolean;
  botao: RefObject<HTMLButtonElement | null>;
  /** Sem cartões, volta a mostrar todos. */
  selecionar: (cartoes?: string[]) => void;
}) {
  const [aberto, definirAberto] = useState(false);
  const area = useRef<HTMLDivElement>(null);
  const menu = useId();
  const confirmados = cartoes.filter(cartao => cartao.selecionado).length;
  const unico = marcados.length === 1;
  useCliqueFora(area, aberto, () => definirAberto(false));

  function fechar() {
    definirAberto(false);
    botao.current?.focus();
  }

  useEffect(() => {
    if (!aberto) return;
    const aoTeclar = (evento: KeyboardEvent) => { if (evento.key === 'Escape') fechar(); };
    document.addEventListener('keydown', aoTeclar);
    return () => document.removeEventListener('keydown', aoTeclar);
  }, [aberto]);

  useEffect(() => { if (falhou && aberto) fechar(); }, [falhou]);

  function alternar(id: string) {
    if (bloqueado) return;
    // A ordem da visão mantém o mesmo pedido para a mesma seleção.
    selecionar(cartoes.map(cartao => cartao.id).filter(item => marcados.includes(item) !== (item === id)));
  }

  return (
    <div className="filtro-cartoes" ref={area}
      onBlur={evento => { if (evento.relatedTarget && !area.current!.contains(evento.relatedTarget)) definirAberto(false); }}>
      <button type="button" className="filtro-botao" ref={botao} disabled={cartoes.length < 2} aria-expanded={aberto}
        aria-controls={aberto ? menu : undefined} onClick={() => definirAberto(!aberto)}>
        {consultando ? <span className="giro" aria-hidden="true" /> : <IconeCanvas nome="filtro" />}
        {confirmados === cartoes.length ? 'Todos os cartões' : `${confirmados} de ${cartoes.length} cartões`}
      </button>
      {aberto && <div className="filtro-menu" id={menu} role="group" aria-label="Cartões que aparecem">
        <div className="filtro-lista">
          {cartoes.map(({ id, nome }) => (
            <label className="menu-opcao" key={id}>
              <input type="checkbox" checked={marcados.includes(id)} disabled={unico && marcados.includes(id)}
                aria-disabled={bloqueado || undefined} onChange={() => alternar(id)} />
              <span className={'icone-cartao ' + classeDoBanco(nome)} aria-hidden="true" />
              <span className="filtro-nome">{nome}</span>
            </label>
          ))}
        </div>
        <button type="button" className="menu-opcao" disabled={marcados.length === cartoes.length} aria-disabled={bloqueado || undefined}
          onClick={() => { if (!bloqueado) { selecionar(); fechar(); } }}>Mostrar todos os cartões</button>
      </div>}
    </div>
  );
}
