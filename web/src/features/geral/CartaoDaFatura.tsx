import { memo, useEffect, useState } from 'react';
import { Link } from 'react-router';
import type { Cartao, GrupoDeLancamentos, Lancamento, PedidoDeParcelas, Responsavel } from '../../shared/api/fatura';
import { Bandeira, classeDoBanco } from '../../shared/ui/Banco';
import { MenuDoResponsavel } from './MenuDoResponsavel';
import type { EdicaoComAlcance } from './parcelas';
import type { Acompanhamento, Edicao, Envio } from './useAtribuicoes';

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
  reler: () => void;
  repetir: (envio: Envio) => void;
  conferir: (envio: Envio) => void;
}

function descreverLancamento(item: Lancamento) {
  if (item.sugestao) return 'O banco ainda não enviou este crédito. Se ele já aparece na sua fatura, confirme para descontar do total.';
  if (item.emConferencia) return 'Em conferência. O banco enviou mais de um crédito igual, por isso este ajuste está fora do total.';
  return item.data;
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

/** `noDia` indica que o cabeçalho do grupo já mostra a data da linha. */
function LinhaDoLancamento({ item, cartao, acoes, agrupado = false, noDia = false }: {
  item: Lancamento; cartao: string; acoes: AcoesDaFatura; agrupado?: boolean; noDia?: boolean;
}) {
  const classes = [agrupado && 'linha-agrupada', item.sugestao && 'estorno-sugerido', item.emConferencia && 'ajuste-em-conferencia'];
  const semEtiqueta = item.tipo === 'Compra do mês' || item.tipo === 'Compra' || item.tipo === 'Recorrente';
  const salvando = acoes.salvando === item.id;
  const acompanhamento = acoes.acompanhamentos[item.id];
  const semResultado = acompanhamento?.situacao === 'indeterminada' || acompanhamento?.situacao === 'conferindo';
  return (
    <tr className={classes.filter(Boolean).join(' ') || undefined}>
      <th scope="row">
        {item.descricao}{item.manual && <span className="estorno-manual">Manual</span>}
        {!noDia && <small>{descreverLancamento(item)}</small>}
        {item.manual && <button className="desfazer-ajuste" type="button" disabled={acoes.bloqueado}
          onClick={() => acoes.desfazer(item.id)}>{salvando ? 'Desfazendo…' : 'Desfazer'}</button>}
        {acoes.falha === item.id && <small role="alert">Não deu para salvar. Recarregue a Geral e tente de novo.</small>}
        {acompanhamento && <AvisoDaAtribuicao acompanhamento={acompanhamento} acoes={acoes} />}
      </th>
      <td className={item.valor.decimal.startsWith('-') ? 'numero negativo' : 'numero'} data-rotulo="Valor"><strong>{item.valor.formatado}</strong></td>
      <td data-rotulo="Tipo">{semEtiqueta ? item.tipo
        : <span className={item.tipo.startsWith('Estorno') ? 'tipo-lancamento tipo-estorno' : 'tipo-lancamento'}>{item.tipo}</span>}</td>
      <td data-rotulo={item.sugestao ? 'Ação' : 'Responsável'}>
        {item.sugestao
          ? <button className="confirmar-estorno" type="button" disabled={acoes.bloqueado}
              onClick={() => acoes.confirmar(item.id)}>{salvando ? 'Confirmando…' : 'Confirmar'}</button>
          : item.atribuicao || item.divisao
            ? <MenuDoResponsavel item={item} cartao={cartao} responsaveis={acoes.responsaveis} bloqueado={acoes.bloqueado || semResultado}
                salvando={acompanhamento?.situacao === 'salvando'} editar={acoes.editar}
                editarParcelas={acoes.editarParcelas} reler={acoes.reler} />
            : item.responsavel}
      </td>
    </tr>
  );
}

function CompraAgrupada({ compra, cartao, acoes }: { compra: Lancamento; cartao: string; acoes: AcoesDaFatura }) {
  const [aberta, definirAberta] = useState((compra.pendente || compra.abertoPelaBusca) ?? false);
  useEffect(() => {
    if (compra.pendente) definirAberta(true);
  }, [compra.pendente]);
  return (
    <>
      <tr className="compra-agrupada">
        <th scope="row">
          <button type="button" aria-expanded={aberta} onClick={() => definirAberta(!aberta)}>{compra.descricao}</button>
          <small>{compra.data}</small>
        </th>
        <td className={compra.valor.decimal.startsWith('-') ? 'numero negativo' : 'numero'} data-rotulo="Valor"><strong>{compra.valor.formatado}</strong></td>
        <td data-rotulo="Tipo">{compra.tipo}</td>
        <td data-rotulo="Responsável">{compra.responsavel}</td>
      </tr>
      {aberta && compra.itens?.map(item => <LinhaDoLancamento key={item.id} item={item} cartao={cartao} acoes={acoes} agrupado />)}
    </>
  );
}

/** As linhas de um dia ou das parcelas, com o valor visível no cabeçalho. A ordem e a soma vêm prontas do servidor. */
function Grupo({ grupo, lancamentos, cartao, acoes, filtro }: {
  grupo: GrupoDeLancamentos; lancamentos: Lancamento[]; cartao: string; acoes: AcoesDaFatura; filtro?: string;
}) {
  return (
    <tbody>
      <tr className="cabecalho-do-grupo">
        <th scope="rowgroup" colSpan={4}>
          <div><strong>{grupo.titulo}</strong> <span>{grupo.apoio}</span> <span className="subtotal-do-grupo">{grupo.subtotalVisivel.formatado}</span></div>
        </th>
      </tr>
      {lancamentos.map(item => item.itens
        ? <CompraAgrupada key={'compra-' + item.id + (item.abertoPelaBusca ? '-' + filtro : '')} compra={item} cartao={cartao} acoes={acoes} />
        : <LinhaDoLancamento key={item.id} item={item} cartao={cartao} acoes={acoes} noDia={grupo.tipo === 'dia'} />)}
    </tbody>
  );
}

export const contar = (quantidade: number) => `${quantidade} ${quantidade === 1 ? 'lançamento' : 'lançamentos'}`;

function contarVisiveis({ quantidadeVisivel, quantidadeTotal }: Cartao) {
  const total = contar(Number(quantidadeTotal));
  return quantidadeVisivel === quantidadeTotal ? total : `${quantidadeVisivel} de ${total}`;
}

function SubtotalDoCartao({ cartao: { subtotal, subtotalVisivel }, filtrado }: { cartao: Cartao; filtrado: boolean }) {
  if (!filtrado || !subtotalVisivel)
    return <div className="subtotal"><small>Subtotal</small><strong>{subtotal?.formatado ?? 'Indisponível'}</strong></div>;
  return (
    <div className="subtotal">
      <small>Subtotal visível</small><strong>{subtotalVisivel.formatado}</strong>
      {subtotal && subtotal.decimal !== subtotalVisivel.decimal && <small>de {subtotal.formatado}</small>}
    </div>
  );
}

/** `filtro` identifica os critérios da lista e fica ausente na lista integral. `dono` é a pessoa da aba e fica ausente na Geral. */
export const CartaoDaFatura = memo(function CartaoDaFatura({ cartao, acoes, filtro, dono }: {
  cartao: Cartao; acoes: AcoesDaFatura; filtro?: string; dono?: string;
}) {
  const linhas = cartao.lancamentos?.length ?? 0;
  const quantidade = cartao.lancamentos?.flatMap(item => item.itens ?? [item])
    .filter(item => !item.sugestao && !item.emConferencia).length ?? 0;
  const indisponivel = cartao.situacao === 'indisponivel';
  return (
    <section className={'painel cartao ' + classeDoBanco(cartao.nome)} aria-label={cartao.nome}>
      <header className="cartao-cabecalho">
        <span className="icone-cartao" aria-hidden="true" />
        <div>
          <h3>{cartao.nome} {cartao.bandeira && <Bandeira nome={cartao.bandeira} />}
            {cartao.semResponsavel && <Link className="sem-responsavel" to="/configuracoes" title="Definir em Configurações">Sem responsável</Link>}
            {indisponivel && <span className="sem-responsavel">Não chegou</span>}
          </h3>
          <p>{dono && <>{dono === 'Você' ? 'Seu cartão' : `Cartão de ${dono}`} · </>}{indisponivel ? 'aguardando o banco' : <>{filtro === undefined ? contar(quantidade) : contarVisiveis(cartao)}</>}
            {cartao.vencimentoExibicao && <> · vence em {cartao.vencimentoExibicao}</>}</p>
        </div>
        <SubtotalDoCartao cartao={cartao} filtrado={filtro !== undefined} />
      </header>
      {linhas ? (
        <table className="linhas">
          <thead><tr><th scope="col">Lançamento</th><th scope="col" className="numero">Valor</th><th scope="col">Tipo</th><th scope="col">Responsável</th></tr></thead>
          {cartao.grupos.map(grupo => <Grupo key={grupo.data ?? grupo.tipo} grupo={grupo} cartao={cartao.nome} acoes={acoes} filtro={filtro}
            lancamentos={cartao.lancamentos.filter(item => grupo.lancamentoIds.includes(item.id))} />)}
        </table>
      ) : <p className="vazio">{cartao.subtotal
        ? 'Sem lançamentos neste vencimento.'
        : 'Os lançamentos deste cartão ainda não chegaram. O valor dele está fora do subtotal.'}</p>}
    </section>
  );
});
