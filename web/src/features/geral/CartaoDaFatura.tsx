import { useEffect, useRef, useState, type ReactNode } from 'react';
import { flushSync } from 'react-dom';
import { Link } from 'react-router';
import type { Cartao, Fatura, Lancamento, PedidoDeParcelas, Responsavel } from '../../shared/api/fatura';
import { Bandeira } from '../../shared/ui/Banco';
import { DataEmDestaque } from './DataEmDestaque';
import { MenuDoResponsavel } from './MenuDoResponsavel';
import { MenuDoTipo } from './MenuDoTipo';
import type { EdicaoComAlcance } from './parcelas';
import { sinaisDe, temSinal } from './sinais';
import type { Tipo } from './tipos';
import type { Acompanhamento, Edicao, Envio } from './useAtribuicoes';

const NO_COMECO = 8;
const TITULOS: Record<string, string> = { compras: 'Compras', parcelas: 'Parcelas' };

export interface AcoesDaFatura {
  responsaveis: Responsavel[];
  bloqueado: boolean;
  salvando: string | null;
  falha: string | null;
  confirmar: (id: string) => void;
  desfazer: (id: string) => void;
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

/** O tipo e, quando houver, o que a data em destaque não conta. */
function DetalhesDoLancamento({ item, acoes }: { item: Lancamento; acoes: AcoesDaFatura }) {
  if (item.sugestao) return 'O banco ainda não enviou este crédito. Se ele já aparece na sua fatura, confirme para descontar do total.';
  if (item.emConferencia) return 'Em conferência. O banco enviou mais de um crédito igual, por isso este ajuste está fora do total.';
  return <>
    {item.versaoTipo != null ? <MenuDoTipo item={item} bloqueado={acoes.bloqueado} trocar={acoes.trocarTipo} />
      : <span className={item.tipo.startsWith('Estorno') ? 'tipo-estorno' : undefined}>{item.tipo}</span>}
    {!item.dia && <span>{item.data}</span>}
  </>;
}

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

const Valor = ({ valor }: { valor: Lancamento['valor'] }) =>
  <strong className={valor.decimal.startsWith('-') ? 'lanc-valor negativo' : 'lanc-valor'}>{valor.formatado}</strong>;

/** `data` fica ausente nos itens de uma compra agrupada, que já mostra a data dela. */
function LinhaDoLancamento({ item, cartao, acoes, data, novoDia }: {
  item: Lancamento; cartao: Cartao; acoes: AcoesDaFatura; data?: ReactNode; novoDia?: boolean;
}) {
  const classes = ['lanc', novoDia && 'novo-dia', !data && 'item-compra', item.sugestao && 'estorno-sugerido', item.emConferencia && 'ajuste-em-conferencia'];
  const salvando = acoes.salvando === item.id;
  const acompanhamento = acoes.acompanhamentos[item.id];
  const semResultado = acompanhamento?.situacao === 'indeterminada' || acompanhamento?.situacao === 'conferindo';
  return (
    <li className={classes.filter(Boolean).join(' ')}>
      {data}
      <div className="lanc-nome">
        <span className="lancamento-nome">{item.descricao}</span>{item.manual && <span className="estorno-manual">Manual</span>}
        <div className="lancamento-info"><DetalhesDoLancamento item={item} acoes={acoes} /></div>
        {item.manual && <button className="desfazer-ajuste" type="button" disabled={acoes.bloqueado}
          onClick={() => acoes.desfazer(item.id)}>{salvando ? 'Desfazendo…' : 'Desfazer'}</button>}
        {acoes.falha === item.id && <small role="alert">Não deu para salvar. Recarregue a Geral e tente de novo.</small>}
        {acompanhamento && <AvisoDaAtribuicao acompanhamento={acompanhamento} acoes={acoes} />}
      </div>
      <Valor valor={item.valor} />
      <div className="lanc-resp">
        {item.sugestao
          ? <button className="confirmar-estorno" type="button" disabled={acoes.bloqueado}
              onClick={() => acoes.confirmar(item.id)}>{salvando ? 'Confirmando…' : 'Confirmar'}</button>
          : item.atribuicao || item.divisao
            ? <MenuDoResponsavel item={item} cartao={cartao.nome} responsaveis={acoes.responsaveis} bloqueado={acoes.bloqueado || semResultado}
                salvando={acompanhamento?.situacao === 'salvando'} editar={acoes.editar}
                editarParcelas={acoes.editarParcelas} reler={acoes.reler} />
            : item.responsavel}
      </div>
    </li>
  );
}

function CompraAgrupada({ compra, cartao, acoes, data }: { compra: Lancamento; cartao: Cartao; acoes: AcoesDaFatura; data: ReactNode }) {
  const [aberta, definirAberta] = useState((compra.pendente || compra.abertoPelaBusca) ?? false);
  useEffect(() => {
    if (compra.pendente) definirAberta(true);
  }, [compra.pendente]);
  return (
    <li className="lanc novo-dia compra-agrupada">
      {data}
      <div className="lanc-nome">
        <button className="lancamento-nome" type="button" aria-expanded={aberta} onClick={() => definirAberta(!aberta)}>{compra.descricao}</button>
        <div className="lancamento-info"><span>{compra.tipo}</span>{!compra.dia && <span>{compra.data}</span>}</div>
      </div>
      <Valor valor={compra.valor} />
      <div className="lanc-resp">{compra.responsavel}</div>
      {aberta && <ul className="itens-compra" aria-label={`Parcelas e estornos de ${compra.descricao}`}>
        {compra.itens!.map(item => <LinhaDoLancamento key={item.id} item={item} cartao={cartao} acoes={acoes} />)}
      </ul>}
    </li>
  );
}

/** O ponto que avisa, no cartão e na parte, que há algo para a ADM resolver ali. */
export function Sinal({ lancamentos, acoes }: { lancamentos: Lancamento[]; acoes: AcoesDaFatura }) {
  const { estornos, alteracoes } = sinaisDe(lancamentos, acoes);
  if (!estornos && !alteracoes) return null;
  return <i className="sinal" role="img" aria-label={estornos ? 'Estorno a confirmar' : 'Conferir alteração'} />;
}

export const contar = (quantidade: number) => `${quantidade} ${quantidade === 1 ? 'lançamento' : 'lançamentos'}`;

/** Compras ou Parcelas de um cartão. A lista integral mostra os primeiros 8 lançamentos, e a busca mostra todos. */
export function CartaoDaFatura({ cartao, acoes, filtrado, vencimento, parteEscolhida, escolherParte, completa, completar }: {
  cartao: Cartao; acoes: AcoesDaFatura; filtrado: boolean; vencimento: Fatura['vencimento'];
  parteEscolhida?: string; escolherParte: (tipo: string) => void;
  completa: boolean; completar: (completa: boolean) => void;
}) {
  const linhasDe = (ids: string[]) => cartao.lancamentos.filter(item => ids.includes(item.id));
  // Um lançamento sinalizado escolhe a parte e escapa do corte. Ele continua à vista depois de resolvido, para a ADM ver o resultado.
  const [inicial] = useState(() => cartao.partes.find(parte => linhasDe(parte.lancamentoIds).some(item => temSinal(item, acoes)))?.tipo);
  const mantidos = useRef(new Set<string>()).current;
  cartao.lancamentos.filter(item => temSinal(item, acoes)).forEach(item => mantidos.add(item.id));

  const encontrar = (tipo?: string) => cartao.partes.find(parte => parte.tipo === tipo);
  const parte = encontrar(parteEscolhida) ?? encontrar(inicial) ?? cartao.partes[0];
  const linhas = parte ? linhasDe(parte.lancamentoIds) : [];
  const visiveis = filtrado || completa ? linhas : linhas.filter((item, posicao) => posicao < NO_COMECO || mantidos.has(item.id));
  const botaoMostrar = useRef<HTMLButtonElement>(null);

  function alternarCorte() {
    flushSync(() => completar(!completa));
    // Ao recolher, o botão sobe com a lista. Sem isto, a tela ficaria parada em outro ponto da página.
    if (completa) botaoMostrar.current?.scrollIntoView({ block: 'nearest' });
  }

  return (
    <section aria-label={cartao.nome}>
      <div className="partes-topo">
        {cartao.partes.length > 0 && <div className="partes-botoes" role="group" aria-label={`Lançamentos de ${cartao.nome}`}>
          {cartao.partes.map(({ tipo, quantidade, totalVisivel, lancamentoIds }) => (
            <button className="parte-botao" type="button" key={tipo} aria-pressed={tipo === parte?.tipo} onClick={() => escolherParte(tipo)}>
              {TITULOS[tipo]}<Sinal lancamentos={linhasDe(lancamentoIds)} acoes={acoes} /> <span>{quantidade} · {totalVisivel.formatado}</span></button>
          ))}
        </div>}
        <p className="cartao-dono">
          {cartao.bandeira && <Bandeira nome={cartao.bandeira} />}
          {[cartao.dono && (cartao.dono === 'Você' ? 'Seu cartão' : `Cartão de ${cartao.dono}`),
            cartao.vencimentoExibicao && `vence em ${cartao.vencimentoExibicao}`].filter(Boolean).join(' · ')}
          {cartao.semResponsavel && <Link className="sem-responsavel" to="/configuracoes" title="Definir em Configurações">Sem responsável</Link>}
        </p>
      </div>
      {parte ? <ul className="lancs" aria-label={`${TITULOS[parte.tipo]} de ${cartao.nome}`}>
        {visiveis.map((item, posicao) => {
          // Nas compras, a data aparece uma vez por dia. Cada parcela mostra a própria data de compra.
          const novoDia = parte.tipo === 'parcelas' || item.dia !== visiveis[posicao - 1]?.dia;
          const data = <DataEmDestaque dia={item.dia} vencimento={vencimento} repetida={!novoDia} />;
          return item.itens ? <CompraAgrupada key={'compra-' + item.id} compra={item} cartao={cartao} acoes={acoes} data={data} />
            : <LinhaDoLancamento key={item.id} item={item} cartao={cartao} acoes={acoes} data={data} novoDia={novoDia} />;
        })}
      </ul> : <p className="vazio">{cartao.subtotal
        ? 'Sem lançamentos neste vencimento.'
        : 'Os lançamentos deste cartão ainda não chegaram. O valor dele está fora do subtotal.'}</p>}
      {!filtrado && (completa ? linhas.length > NO_COMECO : visiveis.length < linhas.length) &&
        <button className="mostrar-mais" type="button" ref={botaoMostrar} aria-expanded={completa} onClick={alternarCorte}>
          {completa ? 'Mostrar menos' : `Mostrar mais ${linhas.length - visiveis.length}`}</button>}
    </section>
  );
}
