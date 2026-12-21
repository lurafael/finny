import { useEffect, useId, useLayoutEffect, useRef, useState, type FormEvent, type KeyboardEvent, type ReactNode } from 'react';
import { flushSync } from 'react-dom';
import type { ConfirmacaoDeParcelas, Lancamento, Responsavel } from '../../shared/api/fatura';
import { centavosDe, metade, podeDividir } from './divisao';
import { JanelaDaDivisao } from './JanelaDaDivisao';
import { JanelaDasParcelas } from './JanelaDasParcelas';
import { atribuir, desfazerDivisao, dividirAoMeio, editarDivisao, type EdicaoComAlcance } from './parcelas';
import type { Edicao } from './useAtribuicoes';

/** Permite devolver o foco à compra a partir de um aviso fora da lista. */
export const idDoControle = (lancamento: string) => 'responsavel-' + lancamento;

interface Props {
  item: Lancamento;
  cartao: string;
  responsaveis: Responsavel[];
  bloqueado: boolean;
  salvando: boolean;
  /** Devolve o motivo quando o nome é recusado. */
  editar: (compra: Lancamento, edicao: Edicao) => Promise<string | undefined>;
  editarParcelas: (id: string, pedido: ConfirmacaoDeParcelas, resultado: EdicaoComAlcance['resultado']) => Promise<void>;
  reler: () => void;
}

/** A edição de uma parcela antes de a ADM decidir o alcance, com a compra que ela estava vendo. */
interface Rascunho { edicao: EdicaoComAlcance; compra: Lancamento }

/** O nome digitado, quando a ADM volta do alcance ou o servidor o recusa. */
interface NomeDigitado { nome: string; motivo?: string }

/** O responsável de uma compra e o menu para trocá-lo ou dividir o valor. Abrir e fechar atualiza só esta célula. */
export function MenuDoResponsavel({ item, cartao, responsaveis, bloqueado, salvando, editar, editarParcelas, reler }: Props) {
  const [aberto, definirAberto] = useState<'menu' | 'cadastro' | 'alcance' | 'parcelas' | null>(null);
  const [rascunho, definirRascunho] = useState<Rascunho>();
  const [digitado, definirDigitado] = useState<NomeDigitado>();
  // Guarda a compra como estava ao abrir, para que uma leitura nova não troque a versão do rascunho.
  const [emEdicao, definirEmEdicao] = useState<Lancamento>();
  const celula = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const atual = item.atribuicao?.responsavelId;

  useEffect(() => {
    if (aberto !== 'menu' && aberto !== 'alcance') return;
    const aoClicarFora = (evento: PointerEvent) => {
      if (!celula.current?.contains(evento.target as Node)) definirAberto(null);
    };
    document.addEventListener('pointerdown', aoClicarFora);
    return () => document.removeEventListener('pointerdown', aoClicarFora);
  }, [aberto]);

  function fechar() {
    // Atrás da janela aberta, o botão não recebe foco. Ela precisa sair da tela antes.
    flushSync(() => { definirAberto(null); definirEmEdicao(undefined); definirRascunho(undefined); definirDigitado(undefined); });
    botao.current?.focus();
  }

  function enviar(edicao: Edicao, compra = item) {
    fechar();
    void editar(compra, edicao);
  }

  /** Uma compra parcelada passa pela escolha do alcance. As outras são gravadas na hora. */
  function pedir(edicao: EdicaoComAlcance) {
    if (!item.parcelamento) return enviar(edicao.individual);
    definirRascunho({ edicao, compra: item });
    definirAberto('alcance');
  }

  function dividirCom(segundoResponsavelId: string) {
    pedir(dividirAoMeio({ tipo: 'dividir', partes: {
      primeiroResponsavelId: atual!, segundoResponsavelId, primeiraParteCentavos: metade(centavosDe(item.valor)),
    } }, responsaveis));
  }

  function selecionar(id: string) {
    if (id === atual && !item.parcelamento) fechar();
    else pedir(atribuir({ responsavelId: id }, responsaveis.find(pessoa => pessoa.id === id)!.nome));
  }

  function editarTodas(edicao: EdicaoComAlcance, compra: Lancamento) {
    definirEmEdicao(undefined);
    definirRascunho({ edicao, compra });
    definirAberto('parcelas');
  }

  async function editarSoEsta({ edicao: { individual }, compra }: Rascunho) {
    const nome = digitado?.nome;
    fechar();
    if (individual.tipo === 'atribuir' && 'responsavelId' in individual.escolha && individual.escolha.responsavelId === atual) return;
    const motivo = await editar(compra, individual);
    if (motivo) recusarNome(nome!, motivo);
  }

  function recusarNome(nome: string, motivo: string) {
    definirDigitado({ nome, motivo });
    definirAberto('cadastro');
  }

  async function cadastrar(nome: string) {
    if (item.parcelamento) {
      definirDigitado({ nome });
      pedir(atribuir({ nome }, nome.trim()));
      return;
    }
    const motivo = await editar(item, { tipo: 'atribuir', escolha: { nome } });
    if (!motivo) fechar();
    return motivo;
  }

  return (
    <div className="responsavel" ref={celula}>
      <button className="responsavel-botao" type="button" ref={botao} id={idDoControle(item.id)} aria-haspopup="menu" aria-expanded={aberto !== null}
        aria-disabled={bloqueado} aria-label={`Responsável por ${item.descricao}: ${item.responsavel}`}
        onClick={() => {
          if (bloqueado) return;
          definirDigitado(undefined);
          definirAberto(aberto ? null : 'menu');
        }}>
        <span>{item.responsavel}</span>
        {salvando ? <small role="status">Salvando…</small> : <Seta />}
      </button>
      {aberto === 'menu' && (item.divisao
        ? <OpcoesDaDivisao compra={item} editar={() => { definirAberto(null); definirEmEdicao(item); }}
            desfazer={() => pedir(desfazerDivisao())} fechar={fechar} sair={() => definirAberto(null)} />
        : <Opcoes rotulo={`Responsável por ${item.descricao}`} responsaveis={responsaveis} atual={atual} selecionar={selecionar}
            dividirCom={podeDividir(item) ? dividirCom : undefined} adicionar={() => definirAberto('cadastro')}
            fechar={fechar} sair={() => definirAberto(null)} />)}
      {emEdicao && <JanelaDaDivisao compra={emEdicao} cartao={cartao} responsaveis={responsaveis} bloqueado={bloqueado}
        aplicar={(partes, todas) => todas ? editarTodas(editarDivisao({ tipo: 'dividir', partes }, emEdicao), emEdicao)
          : enviar({ tipo: 'dividir', partes }, emEdicao)}
        desfazer={todas => todas ? editarTodas(desfazerDivisao(), emEdicao) : enviar({ tipo: 'desfazer' }, emEdicao)} fechar={fechar} />}
      {aberto === 'alcance' && rascunho && <OpcoesDeAlcance compra={item} acao={rascunho.edicao.acao}
        soEsta={() => void editarSoEsta(rascunho)} todas={() => definirAberto('parcelas')}
        voltar={() => definirAberto(digitado ? 'cadastro' : 'menu')} fechar={fechar} sair={() => definirAberto(null)} />}
      {aberto === 'parcelas' && rascunho && <JanelaDasParcelas compra={rascunho.compra} edicao={rascunho.edicao}
        bloqueado={bloqueado} gravar={editarParcelas} soEsta={() => void editarSoEsta(rascunho)}
        recusarNome={motivo => recusarNome(digitado!.nome, motivo)} reler={reler} fechar={fechar} />}
      {aberto === 'cadastro' && <Cadastro inicial={digitado?.nome} recusa={digitado?.motivo} salvando={salvando} bloqueado={bloqueado} cadastrar={cadastrar} cancelar={fechar} />}
    </div>
  );
}

/** O menu com a navegação por teclado. O foco começa na escolha atual ou na primeira ação. */
function Menu({ rotulo, fechar, sair, children }: {
  rotulo: string; fechar: () => void; sair: () => void; children: ReactNode;
}) {
  const menu = useAbertura();

  useEffect(() => {
    const itens = menu.current!;
    (itens.querySelector<HTMLElement>('[aria-checked="true"]') ?? itens.querySelector<HTMLElement>('[role^="menuitem"]'))?.focus();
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
      {children}
    </div>
  );
}

function Opcoes({ rotulo, responsaveis, atual, selecionar, dividirCom, adicionar, fechar, sair }: {
  rotulo: string; responsaveis: Responsavel[]; atual?: string;
  selecionar: (id: string) => void;
  /** Ausente quando o valor não permite duas partes. */
  dividirCom?: (id: string) => void;
  adicionar: () => void; fechar: () => void; sair: () => void;
}) {
  const outros = responsaveis.filter(({ id }) => id !== atual);
  return (
    <Menu rotulo={rotulo} fechar={fechar} sair={sair}>
      <div className="menu-lista">
        <div role="group" aria-label="Responsáveis">
          {responsaveis.map(({ id, nome }) => (
            <button key={id} className="menu-opcao" type="button" role="menuitemradio" tabIndex={-1}
              aria-checked={id === atual} onClick={() => selecionar(id)}>
              <span>{nome}</span>{id === atual && <Marca />}
            </button>
          ))}
        </div>
        {dividirCom && outros.length > 0 && <div className="menu-divisao" role="group" aria-label="Dividir">
          {outros.map(({ id, nome }) => (
            <button key={id} className="menu-opcao" type="button" role="menuitem" tabIndex={-1} onClick={() => dividirCom(id)}>
              <span>Dividir com {nome}</span>
            </button>
          ))}
        </div>}
      </div>
      <button className="menu-opcao" type="button" role="menuitem" tabIndex={-1} onClick={adicionar}>
        Adicionar responsável
      </button>
    </Menu>
  );
}

function OpcoesDaDivisao({ compra: { descricao, divisao }, editar, desfazer, fechar, sair }: {
  compra: Lancamento; editar: () => void; desfazer: () => void; fechar: () => void; sair: () => void;
}) {
  return (
    <Menu rotulo={`Divisão de ${descricao}`} fechar={fechar} sair={sair}>
      <div className="menu-partes" role="presentation">
        {divisao!.partes.map(({ responsavelId, nome, valor }) => (
          <div key={responsavelId}><span>{nome}</span><strong>{valor.formatado}</strong></div>
        ))}
      </div>
      <button className="menu-opcao" type="button" role="menuitem" tabIndex={-1} onClick={editar}>Editar divisão</button>
      <button className="menu-opcao menu-desfazer" type="button" role="menuitem" tabIndex={-1} onClick={desfazer}>Desfazer divisão</button>
    </Menu>
  );
}

/** A escolha entre uma parcela e a compra inteira. Nada é gravado antes dela. */
function OpcoesDeAlcance({ compra: { descricao, tipo, valor }, acao, soEsta, todas, voltar, fechar, sair }: {
  compra: Lancamento; acao: string;
  soEsta: () => void; todas: () => void; voltar: () => void; fechar: () => void; sair: () => void;
}) {
  return (
    <Menu rotulo={`${acao}: escolher parcelas`} fechar={fechar} sair={sair}>
      <div className="menu-alcance" role="presentation">
        <strong>{acao}</strong><span>{descricao} · {tipo} de {valor.formatado}</span>
      </div>
      <div className="menu-lista" role="presentation">
        <button className="menu-opcao" type="button" role="menuitem" tabIndex={-1} onClick={soEsta}>Só esta parcela</button>
        <button className="menu-opcao" type="button" role="menuitem" tabIndex={-1} onClick={todas}>Todas as parcelas</button>
      </div>
      <button className="menu-opcao menu-voltar" type="button" role="menuitem" tabIndex={-1} onClick={voltar}>
        <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M15 6l-6 6 6 6" /></svg>Voltar
      </button>
    </Menu>
  );
}

function Cadastro({ inicial, recusa, salvando, bloqueado, cadastrar, cancelar }: {
  /** O nome já digitado, quando a ADM volta do alcance ou o servidor o recusa. */
  inicial?: string; recusa?: string;
  salvando: boolean; bloqueado: boolean;
  cadastrar: (nome: string) => Promise<string | undefined>; cancelar: () => void;
}) {
  const caixa = useAbertura();
  const [motivo, definirMotivo] = useState(recusa);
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
        <input id={campo} type="text" autoComplete="off" defaultValue={inicial} readOnly={salvando}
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
    const altura = caixa.offsetHeight + 20;
    caixa.classList.toggle('acima', linha.bottom + altura > innerHeight && linha.top > altura);
  }, []);
  return elemento;
}

const Seta = () => <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 9l6 6 6-6" /></svg>;
const Marca = () => <svg className="icone-menu marca" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12l5 5 9-10" /></svg>;
