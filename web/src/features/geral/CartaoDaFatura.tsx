import { useEffect, useRef, useState, type ReactNode } from 'react';
import { flushSync } from 'react-dom';
import type { Cartao, Escolha, Fatura, Lancamento, PedidoDeParcelas, Responsavel } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { idsDoNome, Pessoa } from '../../shared/ui/Pessoa';
import { AlcanceDoGasto } from './AlcanceDoGasto';
import { DataEmDestaque } from './DataEmDestaque';
import { MenuDaCompra, MenuDoResponsavel } from './MenuDoResponsavel';
import { MenuDoTipo } from './MenuDoTipo';
import { FREQUENCIAS } from './gastos';
import type { EdicaoComAlcance } from './parcelas';
import { Marcar, selecionavel, temNoTotal, temOculto, type Marcacao } from './SelecaoEmLote';
import { sinaisDe, temSinal } from './sinais';
import { corDoTipo, type Tipo } from './tipos';
import type { Acompanhamento, Edicao, Envio } from './useAtribuicoes';
import type { MudancaDoGasto } from './useGastos';

const NO_COMECO = 10;

/** Os lançamentos de um cartão ou de Pix e outros, que usa as mesmas linhas. */
export type GrupoDaLista = Pick<Cartao, 'nome' | 'lancamentos' | 'partes'> & { foraDoCartao?: boolean };

export interface AcoesDaFatura {
  responsaveis: Responsavel[];
  /** A linha não mostra menus nem botões que gravam. */
  soConsulta: boolean;
  marcacao?: Marcacao;
  mostrarNoTotal?: (linha: Lancamento) => void;
  /** Troca o responsável de todas as parcelas e estornos da compra. */
  atribuirCompra?: (compra: Lancamento, escolha: Escolha) => void;
  bloqueado: boolean;
  /** O mês depois do da tela. Ausente quando ele ainda não pode ser aberto. */
  proximoMes?: { nome: string; bloqueado: boolean; abrir: () => void };
  salvando: string | null;
  falha: string | null;
  /** O gasto que o aviso acabou de confirmar. A linha fica em destaque enquanto o aviso está na tela. */
  recem?: string;
  confirmar: (id: string) => void;
  desfazer: (id: string) => void;
  /** Tira da lista um gasto de Pix e outros. */
  remover: (gasto: Lancamento, mudanca: Exclude<MudancaDoGasto, 'restaurar'>) => void;
  /** Tira do total a compra sem vencimento que a pessoa tinha confirmado. */
  desfazerVencimento: (id: string) => void;
  acompanhamentos: Record<string, Acompanhamento | undefined>;
  editar: (compra: Lancamento, edicao: Edicao) => Promise<string | undefined>;
  /** Rejeita quando a gravação falha ou fica sem resposta. */
  editarParcelas: (id: string, pedido: PedidoDeParcelas, resultado: EdicaoComAlcance['resultado']) => Promise<void>;
  trocarTipo: (compra: Lancamento, tipo: Tipo) => void;
  /** A compra cuja troca de tipo falhou ou não foi confirmada. O aviso fica acima da lista. */
  tipoAConferir?: string;
  reler: () => void;
  repetir: (envio: Envio) => void;
  conferir: (envio: Envio) => void;
}

/** O que a data em destaque não conta: a situação do crédito ou a data que falta nela. */
function detalheDe(item: Lancamento, soConsulta: boolean) {
  if (item.sugestao) return soConsulta ? 'O banco ainda não enviou este crédito, e ele não está descontado do total.' : 'O banco ainda não enviou este crédito. Se ele já aparece na sua fatura, confirme para descontar do total.';
  if (item.emConferencia) return 'Em conferência. O banco enviou mais de um crédito igual, por isso este ajuste está fora do total.';
  if (item.vencimentoConfirmado) return soConsulta ? 'O banco não informou o vencimento. Alguém confirmou que é desta fatura.' : 'Você confirmou que é desta fatura.';
  if (item.repeticao) return `Vence em ${item.data.slice(0, 5)} · ${FREQUENCIAS[item.repeticao].toLowerCase()}`;
  return item.dia ? undefined : item.data;
}

/** A compra que aceita a troca tem o menu. Parcela, estorno, encargo e gasto fora do cartão têm só a etiqueta. */
function TipoDoLancamento({ item, acoes }: { item: Lancamento; acoes: AcoesDaFatura }) {
  if (item.versaoTipo != null && !acoes.soConsulta) return <MenuDoTipo item={item} bloqueado={acoes.bloqueado} trocar={acoes.trocarTipo} />;
  return <span className={'etiqueta ' + corDoTipo(item.tipo)}>{item.tipo}</span>;
}

/** Quem responde por um lançamento que não aceita edição. O estorno de uma compra dividida também é das duas pessoas. */
export const ResponsavelFixo = ({ item: { responsavel }, acoes: { responsaveis } }: { item: Pick<Lancamento, 'responsavel'>; acoes: AcoesDaFatura }) =>
  <span className="responsavel-fixo"><Pessoa nome={responsavel} ids={idsDoNome(responsavel, responsaveis)} responsaveis={responsaveis} /></span>;

function AvisoDaAtribuicao({ acompanhamento: { envio, situacao }, acoes }: {
  acompanhamento: Acompanhamento; acoes: AcoesDaFatura;
}) {
  if (situacao === 'salvando') return null;
  const atribuicao = envio.edicao.tipo === 'atribuir';
  if (situacao === 'conflito')
    return <small role="alert">{atribuicao ? 'A atribuição mudou' : 'A compra mudou'}. Revise a compra e tente de novo.</small>;
  // A falha de uma divisão guarda o rascunho e aparece no alto da Geral.
  if (situacao === 'falha') return atribuicao && <small role="alert">Não deu para salvar. Recarregue a Geral e tente de novo.</small>;
  return (
    <div className="aviso-atribuicao">
      <small role="alert">Não deu para confirmar a alteração.</small>
      <button className="desfazer-ajuste" type="button" disabled={acoes.bloqueado}
        onClick={() => acoes.conferir(envio)}>{situacao === 'conferindo' ? 'Conferindo…' : 'Conferir alteração'}</button>
      <button className="desfazer-ajuste" type="button" disabled={acoes.bloqueado}
        onClick={() => acoes.repetir(envio)}>Repetir alteração</button>
    </div>
  );
}

export const Valor = ({ valor }: { valor: Lancamento['valor'] }) =>
  <strong className={valor.decimal.startsWith('-') ? 'lanc-valor negativo' : 'lanc-valor'}>{valor.formatado}</strong>;

/** O valor inteiro, quando a coluna Valor mostra só a parte da pessoa da aba. */
export const CompraInteira = ({ valor }: { valor: Lancamento['valor'] }) =>
  <div className="lancamento-info"><span>Compra de <strong>{valor.formatado}</strong></span></div>;
const ValorInteiro = ({ item: { valor, parteDaPessoa } }: { item: Lancamento }) =>
  parteDaPessoa && parteDaPessoa.decimal !== valor.decimal ? <CompraInteira valor={valor} /> : null;

/** Tira um gasto da lista. O que se repete pergunta antes se os próximos saem junto. */
function RemoverGasto({ item, acoes }: { item: Lancamento; acoes: AcoesDaFatura }) {
  const [perguntando, definirPerguntando] = useState(false);
  const botao = useRef<HTMLButtonElement>(null);

  function fechar() {
    // Atrás da janela aberta, o botão não recebe foco.
    flushSync(() => definirPerguntando(false));
    botao.current?.focus();
  }

  return <>
    <button className="desfazer-ajuste" type="button" ref={botao} aria-label={`Remover ${item.descricao}`} disabled={acoes.bloqueado}
      onClick={() => item.repeticao ? definirPerguntando(true) : acoes.remover(item, 'remover')}>{acoes.salvando === item.id ? 'Removendo…' : 'Remover'}</button>
    {perguntando && <AlcanceDoGasto gasto={item} acao={`Remover ${item.descricao}`} bloqueado={acoes.bloqueado} fechar={fechar}
      escolher={alcance => { fechar(); acoes.remover(item, alcance === 'este' ? 'remover' : 'encerrar'); }} />}
  </>;
}

/** A linha fora do total. O botão só vem na linha da lista, porque uma compra com estornos volta inteira. */
const ForaDoTotal = ({ linha, acoes, botao }: { linha: Lancamento; acoes: AcoesDaFatura; botao: boolean }) =>
  <div className="linha-fora-do-total">
    <IconeCanvas nome="ocultar" /><span>Fora do total</span>
    {botao && !acoes.soConsulta && <button type="button" className="desfazer-ajuste" disabled={acoes.marcacao?.bloqueada}
      aria-label={`Mostrar ${linha.descricao} no total`} onClick={() => acoes.mostrarNoTotal?.(linha)}>Mostrar</button>}
  </div>;

/**
 * Os itens de uma compra agrupada não têm `data`, que a compra já mostra. A seleção e o responsável também ficam na linha dela,
 * e aqui só dá para confirmar ou desfazer um estorno.
 */
function LinhaDoLancamento({ item, cartao, acoes, data }: {
  item: Lancamento; cartao: GrupoDaLista; acoes: AcoesDaFatura; data?: ReactNode;
}) {
  const classes = ['lanc', !data && 'item-compra', item.sugestao && 'estorno-sugerido', item.emConferencia && 'ajuste-em-conferencia',
    (item.selecao || item.ocultaDoTotal || (!data && item.sugestao)) && acoes.marcacao && 'lanc-selecionavel', item.id === acoes.recem && 'recem'];
  const detalhe = detalheDe(item, acoes.soConsulta);
  const salvando = acoes.salvando === item.id;
  const acompanhamento = acoes.acompanhamentos[item.id];
  const semResultado = acompanhamento?.situacao === 'indeterminada' || acompanhamento?.situacao === 'conferindo';
  const desfazerEstorno = item.manual && !acoes.soConsulta && <button className="desfazer-ajuste" type="button" disabled={acoes.bloqueado}
    onClick={() => acoes.desfazer(item.id)}>{salvando ? 'Desfazendo…' : 'Desfazer'}</button>;
  if (item.ocultaDoTotal) return (
    <li className={classes.concat('lanc-oculto').filter(Boolean).join(' ')}>
      {data}
      {data && item.selecao && acoes.marcacao?.soOcultos && <Marcar itens={[item]} marcacao={acoes.marcacao} rotulo={`Selecionar ${item.descricao}`} lugar="linha" />}
      <div className="lanc-nome">
        <span className="lancamento-nome">{item.descricao}</span>{item.manual && <span className="estorno-manual">Manual</span>}
        <ValorInteiro item={item} />
        <ForaDoTotal linha={item} acoes={acoes} botao={Boolean(data && item.selecao)} />
        {!data && desfazerEstorno}
      </div>
      <Valor valor={item.parteDaPessoa ?? item.valor} />
      <div className="lanc-campos">
        <span className="lanc-tipo"><span className={'etiqueta ' + corDoTipo(item.tipo)}>{item.tipo}</span></span>
        <div className="lanc-resp"><ResponsavelFixo item={item} acoes={acoes} /></div>
      </div>
    </li>
  );
  return (
    <li className={classes.filter(Boolean).join(' ')}>
      {data}
      {data && item.selecao && acoes.marcacao && <Marcar itens={[item]} marcacao={acoes.marcacao}
        rotulo={`Selecionar ${item.descricao}`} lugar="linha" />}
      <div className="lanc-nome">
        <span className="lancamento-nome">{item.descricao}</span>{item.manual && <span className="estorno-manual">Manual</span>}
        <ValorInteiro item={item} />
        {detalhe && <div className="lancamento-info">{detalhe}</div>}
        {cartao.foraDoCartao && !acoes.soConsulta ? <RemoverGasto item={item} acoes={acoes} /> : desfazerEstorno}
        {item.vencimentoConfirmado && !acoes.soConsulta && <button className="desfazer-ajuste" type="button" disabled={acoes.bloqueado}
          onClick={() => acoes.desfazerVencimento(item.id)}>{salvando ? 'Desfazendo…' : 'Desfazer'}</button>}
        {acoes.falha === item.id && <small role="alert">Não deu para salvar. Recarregue a Geral e tente de novo.</small>}
        {acompanhamento && <AvisoDaAtribuicao acompanhamento={acompanhamento} acoes={acoes} />}
      </div>
      <Valor valor={item.parteDaPessoa ?? item.valor} />
      <div className="lanc-campos">
        <div className="lanc-tipo"><TipoDoLancamento item={item} acoes={acoes} /></div>
        <div className="lanc-resp">
          {acoes.soConsulta ? <ResponsavelFixo item={item} acoes={acoes} /> : item.sugestao
            ? <button className="confirmar-estorno" type="button" disabled={acoes.bloqueado}
                onClick={() => acoes.confirmar(item.id)}>{salvando ? 'Confirmando…' : 'Confirmar'}</button>
            : data && (item.atribuicao || item.divisao)
              ? <MenuDoResponsavel item={item} cartao={cartao} responsaveis={acoes.responsaveis} bloqueado={acoes.bloqueado || semResultado}
                  salvando={acompanhamento?.situacao === 'salvando'} editar={acoes.editar}
                  editarParcelas={acoes.editarParcelas} reler={acoes.reler} />
              : <ResponsavelFixo item={item} acoes={acoes} />}
        </div>
      </div>
    </li>
  );
}

function CompraAgrupada({ compra, cartao, acoes, data }: { compra: Lancamento; cartao: GrupoDaLista; acoes: AcoesDaFatura; data: ReactNode }) {
  const [aberta, definirAberta] = useState((compra.pendente || compra.abertoPelaBusca) ?? false);
  useEffect(() => {
    if (compra.pendente) definirAberta(true);
  }, [compra.pendente]);
  const podeMarcar = acoes.marcacao && selecionavel(compra, acoes.marcacao.soOcultos);
  const podeAtribuir = acoes.marcacao && !acoes.marcacao.soOcultos && temNoTotal(compra);
  const oculta = compra.ocultaDoTotal;
  // No filtro da pessoa, os itens de outras pessoas ficam fora da lista, mas a compra continua inteira para a seleção.
  const itens = compra.itens!.filter(item => !compra.parteDaPessoa || item.parteDaPessoa);
  return (
    <li className={['lanc compra-agrupada', acoes.marcacao && (podeMarcar || oculta) && 'lanc-selecionavel', oculta && 'lanc-oculto'].filter(Boolean).join(' ')}>
      {data}
      {podeMarcar && <Marcar itens={[compra]} marcacao={acoes.marcacao!} rotulo={`Selecionar ${compra.descricao}`} lugar="linha" />}
      <div className="lanc-nome">
        <button className="lancamento-nome" type="button" aria-expanded={aberta} onClick={() => definirAberta(!aberta)}>{compra.descricao}</button>
        <ValorInteiro item={compra} />
        <div className="lancamento-info"><span>{compra.tipo}</span>{!compra.dia && <span>{compra.data}</span>}</div>
        {temOculto(compra) && <ForaDoTotal linha={compra} acoes={acoes} botao />}
      </div>
      <Valor valor={compra.parteDaPessoa ?? compra.valor} />
      <div className="lanc-campos"><div className="lanc-resp">
        {podeAtribuir && acoes.atribuirCompra
          ? <MenuDaCompra compra={compra} responsaveis={acoes.responsaveis} bloqueado={acoes.bloqueado || acoes.marcacao!.bloqueada} atribuir={acoes.atribuirCompra} />
          : <ResponsavelFixo item={compra} acoes={acoes} />}
      </div></div>
      {aberta && <ul className="itens-compra" aria-label={`Parcelas e estornos de ${compra.descricao}`}>
        {itens.map(item => <LinhaDoLancamento key={item.id} item={item} cartao={cartao} acoes={acoes} />)}
      </ul>}
    </li>
  );
}

export const contar = (quantidade: number) => `${quantidade} ${quantidade === 1 ? 'lançamento' : 'lançamentos'}`;

/** A lista de um cartão. Um lançamento com algo a resolver fica sempre à vista. */
export function CartaoDaFatura({ cartao, acoes, ...lista }: ModoDaLista & { cartao: GrupoDaLista; acoes: AcoesDaFatura }) {
  return <ListaComDatas {...lista} nome={cartao.nome} linhas={cartao.lancamentos} partes={cartao.partes} sinalizado={item => temSinal(item, acoes)}
    desenhar={(item, data) => item.itens ? <CompraAgrupada key={'compra-' + item.id} compra={item} cartao={cartao} acoes={acoes} data={data} />
      : <LinhaDoLancamento key={item.id} item={item} cartao={cartao} acoes={acoes} data={data} />} />;
}

interface ModoDaLista { filtrado: boolean; vencimento: Fatura['vencimento']; completa: boolean; completar: (completa: boolean) => void }

/** As linhas de um grupo, com as compras primeiro e as parcelas no fim. A lista começa com 10 lançamentos, e a busca mostra todos. */
export function ListaComDatas<Linha extends { id: string; dia?: string | null }>({ nome, linhas, partes, sinalizado, desenhar, filtrado, vencimento, completa, completar }: ModoDaLista & {
  nome: string; linhas: Linha[]; partes: Cartao['partes'];
  /** A linha que escapa do corte. */
  sinalizado?: (linha: Linha) => boolean;
  desenhar: (linha: Linha, data: ReactNode) => ReactNode;
}) {
  const parcelas = partes.find(({ tipo }) => tipo === 'parcelas')?.lancamentoIds ?? [];
  // Um lançamento sinalizado escapa do corte. Ele continua à vista depois de resolvido, para a ADM ver o resultado.
  const mantidos = useRef(new Set<string>()).current;
  if (sinalizado) linhas.filter(sinalizado).forEach(item => mantidos.add(item.id));
  const visiveis = filtrado || completa ? linhas : linhas.filter((item, posicao) => posicao < NO_COMECO || mantidos.has(item.id));
  const botaoMostrar = useRef<HTMLButtonElement>(null);

  function alternarCorte() {
    flushSync(() => completar(!completa));
    // Ao recolher, o botão sobe com a lista. Sem isto, a tela ficaria parada em outro ponto da página.
    if (completa) botaoMostrar.current?.scrollIntoView({ block: 'nearest' });
  }

  return (
    <section aria-label={nome}>
      {linhas.length > 0 && <div className="colunas-da-lista" aria-hidden="true">
        <span>Data</span><span>Compra</span><span>Valor</span><span>Tipo</span><span>Responsável</span>
      </div>}
      {linhas.length ? <ul className="lancs" aria-label={`Lançamentos de ${nome}`}>
        {visiveis.map((item, posicao) => {
          // Nas compras, a data aparece uma vez por dia. Cada parcela mostra a própria data de compra.
          const repetida = !parcelas.includes(item.id) && item.dia === visiveis[posicao - 1]?.dia;
          return desenhar(item, <DataEmDestaque dia={item.dia} vencimento={vencimento} repetida={repetida} />);
        })}
      </ul> : <p className="vazio">Os lançamentos deste cartão ainda não chegaram. O valor dele está fora do subtotal.</p>}
      {!filtrado && (completa ? linhas.length > NO_COMECO : visiveis.length < linhas.length) &&
        <button className="mostrar-mais" type="button" ref={botaoMostrar} aria-expanded={completa} onClick={alternarCorte}>
          {completa ? 'Mostrar menos' : `Mostrar mais ${linhas.length - visiveis.length}`}</button>}
    </section>
  );
}
