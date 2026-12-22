import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { flushSync } from 'react-dom';
import type { Cartao, Lancamento, PedidoDeParcelas, Responsavel } from '../../shared/api/fatura';
import { Marca, Menu, Seta, useAbertura, useCliqueFora } from '../../shared/ui/Menu';
import { Pessoa } from '../../shared/ui/Pessoa';
import { centavosDe, metade, podeDividir } from './divisao';
import { JanelaDaDivisao } from './JanelaDaDivisao';
import { JanelaDoAlcance } from './JanelaDoAlcance';
import { atribuir, dividirAoMeio, type EdicaoComAlcance } from './parcelas';
import type { Edicao } from './useAtribuicoes';

/** Permite devolver o foco à compra a partir de um aviso fora da lista. */
export const idDoControle = (lancamento: string) => 'responsavel-' + lancamento;

interface Props {
  item: Lancamento;
  cartao: Cartao;
  responsaveis: Responsavel[];
  bloqueado: boolean;
  salvando: boolean;
  /** Devolve o motivo quando o nome é recusado. */
  editar: (compra: Lancamento, edicao: Edicao) => Promise<string | undefined>;
  editarParcelas: (id: string, pedido: PedidoDeParcelas, resultado: EdicaoComAlcance['resultado']) => Promise<void>;
  reler: () => void;
}

/** A edição de uma parcela antes de a ADM decidir o alcance, com a compra que ela estava vendo. */
interface Rascunho { edicao: EdicaoComAlcance; compra: Lancamento }

/** O nome digitado que o servidor recusou. */
interface NomeRecusado { nome: string; motivo: string }

/** O responsável de uma compra e o menu para trocá-lo ou dividir o valor. Abrir e fechar atualiza só esta célula. */
export function MenuDoResponsavel({ item, cartao, responsaveis, bloqueado, salvando, editar, editarParcelas, reler }: Props) {
  const [aberto, definirAberto] = useState<'menu' | 'cadastro' | 'alcance' | null>(null);
  const [rascunho, definirRascunho] = useState<Rascunho>();
  const [recusado, definirRecusado] = useState<NomeRecusado>();
  // Guarda a compra como estava ao abrir, para que uma leitura nova não troque a versão do rascunho.
  const [emEdicao, definirEmEdicao] = useState<Lancamento>();
  const celula = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const atual = item.atribuicao?.responsavelId;
  const pessoas = item.divisao?.partes.map(parte => parte.responsavelId) ?? (atual ? [atual] : []);

  useCliqueFora(celula, aberto === 'menu', () => definirAberto(null));

  function fechar() {
    // Atrás da janela aberta, o botão não recebe foco. Ela precisa sair da tela antes.
    flushSync(() => { definirAberto(null); definirEmEdicao(undefined); definirRascunho(undefined); definirRecusado(undefined); });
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

  async function editarSoEsta({ edicao: { individual }, compra }: Rascunho) {
    fechar();
    if (individual.tipo === 'atribuir' && 'responsavelId' in individual.escolha && individual.escolha.responsavelId === atual) return;
    const motivo = await editar(compra, individual);
    if (motivo) recusarNome(individual, motivo);
  }

  function recusarNome(edicao: Edicao, motivo: string) {
    if (edicao.tipo !== 'atribuir' || !('nome' in edicao.escolha)) return;
    definirRecusado({ nome: edicao.escolha.nome, motivo });
    definirAberto('cadastro');
  }

  async function cadastrar(nome: string) {
    if (item.parcelamento) {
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
          definirRecusado(undefined);
          definirAberto(aberto ? null : 'menu');
        }}>
        <Pessoa nome={item.responsavel} ids={pessoas} responsaveis={responsaveis} />
        <Seta />
        {salvando && <span className="visualmente-oculto" role="status">Salvando…</span>}
      </button>
      {aberto === 'menu' && (item.divisao
        ? <OpcoesDaDivisao compra={item} responsaveis={responsaveis} editar={() => { definirAberto(null); definirEmEdicao(item); }}
            desfazer={() => enviar({ tipo: 'desfazer' })} fechar={fechar} sair={() => definirAberto(null)} />
        : <Opcoes rotulo={`Responsável por ${item.descricao}`} responsaveis={responsaveis} atual={atual} selecionar={selecionar}
            dividirCom={podeDividir(item) ? dividirCom : undefined} adicionar={() => definirAberto('cadastro')}
            fechar={fechar} sair={() => definirAberto(null)} />)}
      {emEdicao && <JanelaDaDivisao compra={emEdicao} cartao={cartao.nome} responsaveis={responsaveis} bloqueado={bloqueado}
        aplicar={partes => enviar({ tipo: 'dividir', partes }, emEdicao)}
        desfazer={() => enviar({ tipo: 'desfazer' }, emEdicao)} fechar={fechar} />}
      {aberto === 'alcance' && rascunho && <JanelaDoAlcance compra={rascunho.compra} edicao={rascunho.edicao}
        bloqueado={bloqueado} gravarTodas={editarParcelas} soEsta={() => void editarSoEsta(rascunho)}
        recusarNome={motivo => recusarNome(rascunho.edicao.individual, motivo)} reler={reler} fechar={fechar} />}
      {aberto === 'cadastro' && <Cadastro inicial={recusado?.nome} recusa={recusado?.motivo} salvando={salvando} bloqueado={bloqueado} cadastrar={cadastrar} cancelar={fechar} />}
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
              <Pessoa nome={nome} ids={[id]} responsaveis={responsaveis} />{id === atual && <Marca />}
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

function OpcoesDaDivisao({ compra: { descricao, divisao }, responsaveis, editar, desfazer, fechar, sair }: {
  compra: Lancamento; responsaveis: Responsavel[]; editar: () => void; desfazer: () => void; fechar: () => void; sair: () => void;
}) {
  return (
    <Menu rotulo={`Divisão de ${descricao}`} fechar={fechar} sair={sair}>
      <div className="menu-partes" role="presentation">
        {divisao!.partes.map(({ responsavelId, nome, valor }) => (
          <div key={responsavelId}><Pessoa nome={nome} ids={[responsavelId]} responsaveis={responsaveis} /><strong>{valor.formatado}</strong></div>
        ))}
      </div>
      <button className="menu-opcao" type="button" role="menuitem" tabIndex={-1} onClick={editar}>Editar divisão</button>
      <button className="menu-opcao menu-desfazer" type="button" role="menuitem" tabIndex={-1} onClick={desfazer}>Desfazer divisão</button>
    </Menu>
  );
}

function Cadastro({ inicial, recusa, salvando, bloqueado, cadastrar, cancelar }: {
  /** O nome já digitado, quando o servidor o recusa. */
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
