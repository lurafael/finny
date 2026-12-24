import { useEffect, useId, useRef, useState } from 'react';
import { flushSync } from 'react-dom';
import type { Escolha, Lancamento, PedidoDeParcelas, Responsavel } from '../../shared/api/fatura';
import { Marca, Menu, Seta, useCliqueFora } from '../../shared/ui/Menu';
import { idsDoNome, Pessoa, semAcento } from '../../shared/ui/Pessoa';
import { AlcanceDoGasto } from './AlcanceDoGasto';
import { centavosDe } from '../../shared/ui/dinheiro';
import { metade, podeDividir } from './divisao';
import type { GrupoDaLista } from './CartaoDaFatura';
import type { Alcance } from './gastos';
import { JanelaDaDivisao } from './JanelaDaDivisao';
import { JanelaDoAlcance } from './JanelaDoAlcance';
import { atribuir, dividirAoMeio, type EdicaoComAlcance } from './parcelas';
import type { Edicao } from './useAtribuicoes';

/** Permite devolver o foco à compra a partir de um aviso fora da lista. */
export const idDoControle = (lancamento: string) => 'responsavel-' + lancamento;

interface Props {
  item: Lancamento;
  cartao: Pick<GrupoDaLista, 'nome' | 'foraDoCartao'>;
  responsaveis: Responsavel[];
  bloqueado: boolean;
  salvando: boolean;
  /** Devolve o motivo quando o nome é recusado. */
  editar: (compra: Lancamento, edicao: Edicao) => Promise<string | undefined>;
  editarParcelas: (id: string, pedido: PedidoDeParcelas, resultado: EdicaoComAlcance['resultado']) => Promise<void>;
  reler: () => void;
}

/** A edição de uma parcela ou de um gasto que se repete antes de a ADM decidir o alcance, com a compra que ela estava vendo. */
interface Rascunho { edicao: EdicaoComAlcance; compra: Lancamento }

/** O nome digitado que o servidor recusou. */
interface NomeRecusado { nome: string; motivo: string }

/** O responsável de uma compra e o menu para trocá-lo, criar uma pessoa ou dividir o valor. Abrir e fechar atualiza só esta célula. */
export function MenuDoResponsavel({ item, cartao, responsaveis, bloqueado, salvando, editar, editarParcelas, reler }: Props) {
  const [aberto, definirAberto] = useState<'menu' | 'alcance' | null>(null);
  const [rascunho, definirRascunho] = useState<Rascunho>();
  const [recusado, definirRecusado] = useState<NomeRecusado>();
  // Guarda a compra como estava ao abrir, para que uma leitura nova não troque a versão do rascunho.
  const [emEdicao, definirEmEdicao] = useState<Lancamento>();
  const celula = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const atual = item.atribuicao?.responsavelId;
  const pessoas = item.divisao?.partes.map(parte => parte.responsavelId) ?? (atual ? [atual] : []);

  const temAlcance = Boolean(item.parcelamento || item.repeticao);

  useCliqueFora(celula, aberto === 'menu', () => definirAberto(null));

  function fechar() {
    // Atrás da janela aberta, o botão não recebe foco. Ela precisa sair da tela antes.
    flushSync(() => { definirAberto(null); definirEmEdicao(undefined); definirRascunho(undefined); definirRecusado(undefined); });
    botao.current?.focus();
  }

  async function enviar(edicao: Edicao, compra = item) {
    fechar();
    const motivo = await editar(compra, edicao);
    if (motivo) recusarNome(edicao, motivo);
  }

  /** Uma compra parcelada e um gasto que se repete passam pela escolha do alcance. Os outros são gravados na hora. */
  function pedir(edicao: EdicaoComAlcance) {
    if (!temAlcance) return void enviar(edicao.individual);
    definirRascunho({ edicao, compra: item });
    definirAberto('alcance');
  }

  function dividirCom(segundoResponsavelId: string) {
    pedir(dividirAoMeio({ tipo: 'dividir', partes: {
      primeiroResponsavelId: atual!, segundoResponsavelId, primeiraParteCentavos: metade(centavosDe(item.valor)),
    } }, responsaveis));
  }

  function selecionar(id: string) {
    if (id === atual && !temAlcance) fechar();
    else pedir(atribuir({ responsavelId: id }, responsaveis.find(pessoa => pessoa.id === id)!.nome));
  }

  /** O alcance só existe no gasto que se repete. */
  function editarSoEsta({ edicao: { individual }, compra }: Rascunho, alcance?: Alcance) {
    if (individual.tipo === 'atribuir' && 'responsavelId' in individual.escolha && individual.escolha.responsavelId === atual) fechar();
    else void enviar({ ...individual, alcance }, compra);
  }

  function recusarNome(edicao: Edicao, motivo: string) {
    if (edicao.tipo !== 'atribuir' || !('nome' in edicao.escolha)) return;
    definirRecusado({ nome: edicao.escolha.nome, motivo });
    definirAberto('menu');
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
            desfazer={() => void enviar({ tipo: 'desfazer' })} fechar={fechar} sair={() => definirAberto(null)} />
        : <Opcoes rotulo={`Responsável por ${item.descricao}`} responsaveis={responsaveis} atual={atual} selecionar={selecionar}
            dividirCom={podeDividir(item) ? dividirCom : undefined} criar={nome => pedir(atribuir({ nome }, nome))}
            recusado={recusado} bloqueado={bloqueado} fechar={fechar} sair={() => definirAberto(null)} />)}
      {emEdicao && <JanelaDaDivisao compra={emEdicao} cartao={cartao} responsaveis={responsaveis} bloqueado={bloqueado}
        aplicar={partes => void enviar({ tipo: 'dividir', partes, alcance: emEdicao.repeticao ? 'este' : undefined }, emEdicao)}
        desfazer={() => void enviar({ tipo: 'desfazer' }, emEdicao)} fechar={fechar} />}
      {aberto === 'alcance' && rascunho && (rascunho.compra.repeticao ? <AlcanceDoGasto gasto={rascunho.compra} acao={rascunho.edicao.acao}
        bloqueado={bloqueado} fechar={fechar} escolher={alcance => alcance === 'este' ? editarSoEsta(rascunho, alcance)
          : void enviar({ ...rascunho.edicao.individual, alcance }, rascunho.compra)} /> : <JanelaDoAlcance compra={rascunho.compra} edicao={rascunho.edicao}
        bloqueado={bloqueado} gravarTodas={editarParcelas} soEsta={() => editarSoEsta(rascunho)}
        recusarNome={motivo => recusarNome(rascunho.edicao.individual, motivo)} reler={reler} fechar={fechar} />)}
    </div>
  );
}

/** O responsável de uma compra com estornos. A troca vale para todas as parcelas e estornos dela, por isso não há divisão. */
export function MenuDaCompra({ compra, responsaveis, bloqueado, atribuir: gravar }: {
  compra: Lancamento; responsaveis: Responsavel[]; bloqueado: boolean; atribuir: (compra: Lancamento, escolha: Escolha) => void;
}) {
  const [aberto, definirAberto] = useState(false);
  const celula = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const ids = idsDoNome(compra.responsavel, responsaveis);
  const atual = ids.length === 1 ? ids[0] : undefined;
  useCliqueFora(celula, aberto, () => definirAberto(false));
  useEffect(() => { if (bloqueado) definirAberto(false); }, [bloqueado]);

  function fechar() { definirAberto(false); botao.current?.focus(); }
  function escolher(escolha: Escolha) { fechar(); gravar(compra, escolha); }

  return (
    <div className="responsavel" ref={celula}>
      <button className="responsavel-botao" type="button" ref={botao} aria-haspopup="menu" aria-expanded={aberto} aria-disabled={bloqueado}
        aria-label={`Responsável por ${compra.descricao}: ${compra.responsavel}`} onClick={() => { if (!bloqueado) definirAberto(!aberto); }}>
        <Pessoa nome={compra.responsavel} ids={ids} responsaveis={responsaveis} />
        <Seta />
      </button>
      {aberto && <Opcoes rotulo={`Responsável por ${compra.descricao}`} responsaveis={responsaveis} atual={atual} bloqueado={bloqueado}
        selecionar={responsavelId => responsavelId === atual ? fechar() : escolher({ responsavelId })} criar={nome => escolher({ nome })}
        fechar={fechar} sair={() => definirAberto(false)} />}
    </div>
  );
}

/** Escolher, criar ou dividir. O texto digitado filtra as pessoas e, quando ninguém tem esse nome, oferece criar. */
export function Opcoes({ rotulo, responsaveis, atual, recusado, bloqueado, selecionar, criar, dividirCom, fechar, sair }: {
  rotulo: string; responsaveis: Responsavel[]; atual?: string;
  /** Volta ao campo com o motivo, para a pessoa corrigir o nome. */
  recusado?: NomeRecusado;
  bloqueado: boolean;
  selecionar: (id: string) => void;
  criar: (nome: string) => void;
  /** Ausente quando o valor não permite duas partes. */
  dividirCom?: (id: string) => void;
  fechar: () => void; sair: () => void;
}) {
  const [texto, definirTexto] = useState(recusado?.nome ?? '');
  const campo = useRef<HTMLInputElement>(null);
  const idDoMotivo = useId();
  const procurado = semAcento(texto);
  const achados = responsaveis.filter(({ nome }) => semAcento(nome).includes(procurado));
  const mesmoNome = achados.find(({ nome }) => semAcento(nome) === procurado);
  const outros = achados.filter(({ id }) => id !== atual);
  const nomeNovo = procurado && !mesmoNome ? texto.trim() : undefined;
  const motivo = recusado?.nome === texto ? recusado.motivo : undefined;

  useEffect(() => { if (recusado) campo.current?.focus(); }, []);

  /** Enter escolhe a pessoa com o nome digitado, a primeira da lista ou cria o nome novo. */
  function confirmar() {
    if (!procurado) return;
    const escolhido = mesmoNome ?? achados[0];
    if (escolhido) selecionar(escolhido.id);
    else criarNome();
  }

  function criarNome() {
    if (nomeNovo && !bloqueado) criar(nomeNovo);
  }

  return (
    <Menu rotulo={rotulo} fechar={fechar} sair={sair}>
      <input className="menu-busca" type="text" ref={campo} value={texto} placeholder="Buscar ou criar" autoComplete="off"
        aria-label="Buscar ou criar responsável" aria-invalid={motivo !== undefined} aria-describedby={motivo && idDoMotivo}
        onChange={evento => definirTexto(evento.target.value)}
        onKeyDown={evento => { if (evento.key === 'Enter' && !evento.nativeEvent.isComposing) { evento.preventDefault(); confirmar(); } }} />
      {motivo && <small className="menu-motivo" id={idDoMotivo} role="alert">{motivo}</small>}
      <div className="menu-lista">
        {achados.length > 0 && <div role="group" aria-label="Responsáveis">
          {achados.map(({ id, nome }) => (
            <button key={id} className="menu-opcao" type="button" role="menuitemradio" tabIndex={-1}
              aria-checked={id === atual} onClick={() => selecionar(id)}>
              <Pessoa nome={nome} ids={[id]} responsaveis={responsaveis} />{id === atual && <Marca />}
            </button>
          ))}
        </div>}
        {nomeNovo && <button className="menu-opcao menu-criar" type="button" role="menuitem" tabIndex={-1} aria-disabled={bloqueado} onClick={criarNome}>
          <Mais /><span>Criar “{nomeNovo}”</span>
        </button>}
        {dividirCom && outros.length > 0 && <div className="menu-divisao" role="group" aria-label="Dividir">
          {outros.map(({ id, nome }) => (
            <button key={id} className="menu-opcao" type="button" role="menuitem" tabIndex={-1} onClick={() => dividirCom(id)}>
              <span>Dividir com {nome}</span>
            </button>
          ))}
        </div>}
      </div>
    </Menu>
  );
}

const Mais = () => <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14" /></svg>;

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
