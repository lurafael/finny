import { useEffect, useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react';
import type { Lancamento, Responsavel } from '../../shared/api/fatura';

interface Props {
  item: Lancamento;
  responsaveis: Responsavel[];
  bloqueado: boolean;
  salvando: boolean;
  escolher: (responsavelId: string) => void;
}

/** O responsável de uma compra e o menu para trocá-lo. Abrir e fechar atualiza só esta célula. */
export function MenuDoResponsavel({ item, responsaveis, bloqueado, salvando, escolher }: Props) {
  const [aberto, definirAberto] = useState(false);
  const celula = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const atual = item.atribuicao?.responsavelId;

  useEffect(() => {
    if (!aberto) return;
    const aoClicarFora = (evento: PointerEvent) => {
      if (!celula.current?.contains(evento.target as Node)) definirAberto(false);
    };
    document.addEventListener('pointerdown', aoClicarFora);
    return () => document.removeEventListener('pointerdown', aoClicarFora);
  }, [aberto]);

  function fechar() {
    definirAberto(false);
    botao.current?.focus();
  }

  function selecionar(id: string) {
    fechar();
    if (id !== atual) escolher(id);
  }

  return (
    <div className="responsavel" ref={celula}>
      <button className="responsavel-botao" type="button" ref={botao} aria-haspopup="menu" aria-expanded={aberto}
        aria-disabled={bloqueado} aria-label={`Responsável por ${item.descricao}: ${item.responsavel}`}
        onClick={() => { if (!bloqueado) definirAberto(!aberto); }}>
        <span>{item.responsavel}</span>
        {salvando ? <small role="status">Salvando…</small> : <Seta />}
      </button>
      {aberto && <Opcoes rotulo={`Responsável por ${item.descricao}`} responsaveis={responsaveis} atual={atual}
        selecionar={selecionar} fechar={fechar} sair={() => definirAberto(false)} />}
    </div>
  );
}

function Opcoes({ rotulo, responsaveis, atual, selecionar, fechar, sair }: {
  rotulo: string; responsaveis: Responsavel[]; atual?: string;
  selecionar: (id: string) => void; fechar: () => void; sair: () => void;
}) {
  const menu = useAbertura();

  useEffect(() => {
    menu.current?.querySelector<HTMLElement>('[aria-checked="true"]')?.focus();
  }, [menu]);

  function navegar(evento: KeyboardEvent) {
    const itens = [...menu.current!.querySelectorAll<HTMLElement>('[role^="menuitem"]')];
    const posicao = itens.indexOf(document.activeElement as HTMLElement);
    const destinos: Record<string, number> = {
      ArrowDown: (posicao + 1) % itens.length, ArrowUp: (posicao - 1 + itens.length) % itens.length,
      Home: 0, End: itens.length - 1,
    };
    if (evento.key === 'Escape') fechar();
    else if (evento.key === 'Tab') return sair();
    else if (evento.key in destinos) itens[destinos[evento.key]].focus();
    else return;
    evento.preventDefault();
  }

  return (
    <div className="menu-responsavel" role="menu" aria-label={rotulo} ref={menu} onKeyDown={navegar}>
      <div className="menu-lista" role="group" aria-label="Responsáveis">
        {responsaveis.map(({ id, nome }) => (
          <button key={id} className="menu-opcao" type="button" role="menuitemradio" tabIndex={-1}
            aria-checked={id === atual} onClick={() => selecionar(id)}>
            <span>{nome}</span>{id === atual && <Marca />}
          </button>
        ))}
      </div>
    </div>
  );
}

/** Abre para cima quando não cabe abaixo da linha. */
function useAbertura() {
  const elemento = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const caixa = elemento.current!;
    const linha = caixa.parentElement!.getBoundingClientRect();
    const altura = caixa.offsetHeight + 12;
    caixa.classList.toggle('acima', linha.bottom + altura > innerHeight && linha.top > altura);
  }, []);
  return elemento;
}

const Seta = () => <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 9l6 6 6-6" /></svg>;
const Marca = () => <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12l5 5 9-10" /></svg>;
