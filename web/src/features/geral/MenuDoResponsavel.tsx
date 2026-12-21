import { useEffect, useId, useLayoutEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import type { Lancamento, Responsavel } from '../../shared/api/fatura';

export type Escolha = { responsavelId: string } | { nome: string };

interface Props {
  item: Lancamento;
  responsaveis: Responsavel[];
  bloqueado: boolean;
  salvando: boolean;
  /** Devolve o motivo quando o nome é recusado. */
  escolher: (escolha: Escolha) => Promise<string | undefined>;
}

/** O responsável de uma compra e o menu para trocá-lo. Abrir e fechar atualiza só esta célula. */
export function MenuDoResponsavel({ item, responsaveis, bloqueado, salvando, escolher }: Props) {
  const [aberto, definirAberto] = useState<'menu' | 'cadastro' | null>(null);
  const celula = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const atual = item.atribuicao?.responsavelId;

  useEffect(() => {
    if (aberto !== 'menu') return;
    const aoClicarFora = (evento: PointerEvent) => {
      if (!celula.current?.contains(evento.target as Node)) definirAberto(null);
    };
    document.addEventListener('pointerdown', aoClicarFora);
    return () => document.removeEventListener('pointerdown', aoClicarFora);
  }, [aberto]);

  function fechar() {
    definirAberto(null);
    botao.current?.focus();
  }

  function selecionar(id: string) {
    fechar();
    if (id !== atual) void escolher({ responsavelId: id });
  }

  async function cadastrar(nome: string) {
    const motivo = await escolher({ nome });
    if (!motivo) fechar();
    return motivo;
  }

  return (
    <div className="responsavel" ref={celula}>
      <button className="responsavel-botao" type="button" ref={botao} aria-haspopup="menu" aria-expanded={aberto !== null}
        aria-disabled={bloqueado} aria-label={`Responsável por ${item.descricao}: ${item.responsavel}`}
        onClick={() => { if (!bloqueado) definirAberto(aberto ? null : 'menu'); }}>
        <span>{item.responsavel}</span>
        {salvando ? <small role="status">Salvando…</small> : <Seta />}
      </button>
      {aberto === 'menu' && <Opcoes rotulo={`Responsável por ${item.descricao}`} responsaveis={responsaveis} atual={atual}
        selecionar={selecionar} adicionar={() => definirAberto('cadastro')} fechar={fechar} sair={() => definirAberto(null)} />}
      {aberto === 'cadastro' && <Cadastro salvando={salvando} bloqueado={bloqueado} cadastrar={cadastrar} cancelar={fechar} />}
    </div>
  );
}

function Opcoes({ rotulo, responsaveis, atual, selecionar, adicionar, fechar, sair }: {
  rotulo: string; responsaveis: Responsavel[]; atual?: string;
  selecionar: (id: string) => void; adicionar: () => void; fechar: () => void; sair: () => void;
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
      <button className="menu-opcao menu-adicionar" type="button" role="menuitem" tabIndex={-1} onClick={adicionar}>
        Adicionar responsável
      </button>
    </div>
  );
}

function Cadastro({ salvando, bloqueado, cadastrar, cancelar }: {
  salvando: boolean; bloqueado: boolean;
  cadastrar: (nome: string) => Promise<string | undefined>; cancelar: () => void;
}) {
  const caixa = useAbertura();
  const [motivo, definirMotivo] = useState<string>();
  const campo = useId();

  useEffect(() => { caixa.current?.querySelector('input')?.focus(); }, [caixa]);

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (bloqueado) return;
    const entrada = evento.currentTarget.querySelector('input')!;
    definirMotivo(undefined);
    const recusa = await cadastrar(entrada.value);
    if (!recusa) return;
    definirMotivo(recusa);
    entrada.focus();
  }

  return (
    <div className="menu-responsavel" ref={caixa}
      onKeyDown={evento => { if (evento.key === 'Escape' && !salvando) cancelar(); }}>
      <form className="cadastro-responsavel" aria-label="Adicionar responsável" onSubmit={enviar}>
        <label htmlFor={campo}>Nome</label>
        <input id={campo} type="text" autoComplete="off" readOnly={salvando}
          aria-invalid={motivo !== undefined} aria-describedby={motivo && campo + '-motivo'} />
        {motivo && <small id={campo + '-motivo'} role="alert">{motivo}</small>}
        <div>
          <button className="confirmar-estorno" type="submit" aria-disabled={bloqueado}>Adicionar</button>
          <button className="tentar" type="button" disabled={salvando} onClick={cancelar}>Cancelar</button>
        </div>
      </form>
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
