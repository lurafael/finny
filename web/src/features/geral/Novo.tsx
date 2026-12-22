import { useRef, useState } from 'react';
import { flushSync } from 'react-dom';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { Menu, Seta, useCliqueFora } from '../../shared/ui/Menu';

const ID_DO_NOVO = 'novo';

/** A janela de cadastro devolve o foco para cá ao fechar. */
export const focarNovo = () => document.getElementById(ID_DO_NOVO)?.focus();

/** O menu com o que a ADM pode cadastrar. */
export function Novo({ bloqueado, adicionarLancamento }: { bloqueado: boolean; adicionarLancamento: () => void }) {
  const [aberto, definirAberto] = useState(false);
  const area = useRef<HTMLDivElement>(null);
  useCliqueFora(area, aberto, () => definirAberto(false));

  function fechar() {
    flushSync(() => definirAberto(false));
    focarNovo();
  }

  return (
    <div className="novo" ref={area}>
      <button className="novo-botao" type="button" id={ID_DO_NOVO} aria-haspopup="menu" aria-expanded={aberto} aria-disabled={bloqueado}
        onClick={() => { if (!bloqueado) definirAberto(!aberto); }}>
        <IconeCanvas nome="mais" />Novo<Seta />
      </button>
      {aberto && <Menu rotulo="Novo" fechar={fechar} sair={() => definirAberto(false)}>
        <button className="menu-opcao" type="button" role="menuitem" tabIndex={-1} aria-disabled={bloqueado}
          onClick={() => { if (bloqueado) return; definirAberto(false); adicionarLancamento(); }}>
          <IconeCanvas nome="recibo" /><span>Adicionar lançamento</span>
        </button>
      </Menu>}
    </div>
  );
}
