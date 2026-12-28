import { useEffect, useMemo, useRef, useState, type RefObject } from 'react';
import { createPortal } from 'react-dom';
import type { Criterios, Fatura, Lancamento } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { contar, type AcoesDaFatura } from './CartaoDaFatura';
import { ListaPorBanco } from './ListaPorBanco';
import { useSelecaoEmLote, BarraDaSelecao, Marcar } from './SelecaoEmLote';
import { Novo } from './Novo';
import { lancamentosDe, nomeDoGrupo, origensDe, temGastos, temGastosVisiveis, type AlvoDoPix } from './gastos';
import { selecaoDe } from './recorte';
import { OCULTOS, temFiltro, useRevisao } from './useRevisao';

/** Permite levar o foco à lista quando a compra não está à vista. */
export const ID_DA_LISTA = 'lancamentos';

/** Os lançamentos por banco e cartão, com a busca e as categorias. Digitar atualiza só os controles. */
export function ListaDeLancamentos({ integral, mes, responsavelId, convidada, acoes, contexto, aoConsultar, aoReler, aoPerderRecorte, mostrarTodos, alvo, aoMostrar, adicionarLancamento, adicionarResponsavel, mudancaDosCartoes, trocandoCartoes, gravandoLote, lugarDosOcultos, aoGravarLote, aoConcluirLote, aoConflitoDoLote }: {
  /** A leitura do recorte sem busca nem categoria. */
  integral: Fatura;
  convidada: boolean;
  mudancaDosCartoes: number;
  trocandoCartoes: boolean;
  gravandoLote: boolean;
  lugarDosOcultos: HTMLDivElement | null;
  aoGravarLote: (gravando: boolean) => void;
  aoConcluirLote: (fatura: Fatura) => void | Promise<void>;
  aoConflitoDoLote: () => Promise<boolean>;
  /** O mês da tela. */
  mes?: string;
  responsavelId?: string;
  acoes: AcoesDaFatura;
  contexto: RefObject<AbortController | undefined>;
  aoConsultar: (fatura: Fatura | undefined) => void;
  aoReler: (fatura: Fatura) => void;
  aoPerderRecorte: () => void;
  /** Volta a mostrar todos os cartões da visão. */
  mostrarTodos: () => void;
  /** O que mostrar de Pix e outros. O filtro que esconde o alvo é limpo. */
  alvo?: AlvoDoPix;
  aoMostrar: () => void;
  adicionarLancamento: () => void;
  adicionarResponsavel: () => void;
}) {
  const { criterios, situacao, resultado, desatualizada, relendoIntegral, digitar, escolherCategoria, escolherOrigem, limpar, repetir } =
    useRevisao(integral, contexto, aoConsultar, aoReler, aoPerderRecorte, responsavelId, mes);
  const campo = useRef<HTMLInputElement>(null);
  const [procurado, definirProcurado] = useState<string>();
  const exibida = resultado?.fatura ?? integral;
  const origens = origensDe(integral, responsavelId, convidada);
  const { revisao, pixEOutros } = exibida;
  // Sem o total da fatura e sem nada à parte dela, não há o que listar nem buscar.
  const temLista = Boolean(exibida.total || pixEOutros || temGastos(exibida));
  const filtro = resultado && `${resultado.criterios.origem}:${resultado.criterios.categoria}:${resultado.criterios.busca}`;
  const lote = useSelecaoEmLote({
    exibida, criterios, responsavelId, mes, mudancaDosCartoes, contexto,
    soOcultos: resultado?.criterios.categoria === OCULTOS,
    pronta: situacao === 'pronta' && !desatualizada && !trocandoCartoes && !relendoIntegral && (!temFiltro(criterios) || resultado?.criterios === criterios),
    bloqueada: acoes.bloqueado, aoGravarLote, aoConcluirLote, aoConflitoDoLote,
  });
  const acoesDaLista = useMemo(() => ({
    ...acoes, bloqueado: acoes.bloqueado || desatualizada,
    marcacao: acoes.soConsulta ? undefined : lote.marcacao,
    mostrarNoTotal: (linha: Lancamento) => lote.mostrar([linha]),
    atribuirCompra: lote.atribuirCompra,
  }), [acoes, desatualizada, lote.marcacao]);

  // Depois de uma edição, as contagens novas já estão na fatura integral.
  const contagens = (desatualizada && integral.revisao) || revisao;
  const oculto = alteracaoOculta(integral, situacao === 'falha' ? undefined : exibida, acoes);

  useEffect(() => {
    if (!alvo || (alvo === 'grupo' && situacao === 'pronta' && temGastosVisiveis(exibida))) return;
    if (temFiltro(criterios)) limpar();
  }, [alvo]);

  function limparEVoltar() {
    limpar();
    campo.current?.focus();
  }

  function mostrarOculto() {
    definirProcurado(oculto!.id);
    if (oculto!.foraDoRecorte) mostrarTodos();
    limparEVoltar();
  }

  return (
    <section className="revisao" id={ID_DA_LISTA} aria-label="Lançamentos" tabIndex={-1}>
      <h2 className="visualmente-oculto">Lançamentos</h2>
      <div className="revisao-topo">
        {temLista && revisao && <div className="categorias" role="group" aria-label="Categoria">
          {[{ chave: 'todos', nome: 'Todos', quantidade: contagens!.quantidadeTotal }, ...contagens!.categorias].map(({ chave, nome, quantidade }) => (
            <button key={chave} type="button" aria-pressed={criterios.categoria === chave}
              disabled={gravandoLote || Boolean(lote.pendente)} onClick={() => escolherCategoria(chave)}>{nome} <span>{quantidade}</span></button>
          ))}
        </div>}
        {!acoes.soConsulta && <Novo bloqueado={acoes.bloqueado} adicionarLancamento={adicionarLancamento} adicionarResponsavel={adicionarResponsavel} />}
      </div>
      {temLista && revisao && <>
        <div className="filtros">
          <div className="campo-busca">
            <IconeCanvas nome="buscar" />
            <input type="search" ref={campo} aria-label="Buscar por valor ou lançamento" placeholder="Buscar por valor ou lançamento"
              autoComplete="off" disabled={gravandoLote || Boolean(lote.pendente)} value={criterios.busca} onChange={evento => digitar(evento.target.value)} />
          </div>
          {origens.length > 0 && <div className="origens" role="group" aria-label={responsavelId ? 'Lançamentos na lista' : 'Origem'}>
            {origens.map(([chave, nome]) => <button key={chave} type="button" aria-pressed={criterios.origem === chave}
              disabled={gravandoLote || Boolean(lote.pendente)} onClick={() => escolherOrigem(chave)}>{nome}</button>)}
          </div>}
          {!acoes.soConsulta && lote.todos.length > 0 && <Marcar itens={lote.todos} marcacao={lote.marcacao}
            rotulo={temFiltro(criterios) && !lote.marcacao.soOcultos ? 'Selecionar visíveis' : 'Selecionar todos'} />}
        </div>
        {situacao === 'falha' ? (
          <div className="aviso aviso-erro" role="alert">
            <div><strong>Não deu para buscar os lançamentos.</strong> Os filtros continuam selecionados.</div>
            <button className="tentar" type="button" onClick={() => { repetir(); campo.current?.focus(); }}>Tentar de novo</button>
            <button className="tentar" type="button" onClick={limparEVoltar}>Limpar filtros</button>
          </div>
        ) : (situacao === 'consultando' || resultado) && (
          <Situacao consultando={situacao === 'consultando'} fatura={exibida} criterios={criterios} limpar={limparEVoltar} />
        )}
        {oculto && <div className="aviso aviso-erro" role="alert">
          <div><strong>Não deu para concluir a alteração em {oculto.descricao}.</strong> O filtro esconde esse lançamento.</div>
          <button className="tentar" type="button" onClick={mostrarOculto}>Mostrar lançamento</button>
        </div>}
      </>}
      {lugarDosOcultos && revisao?.ocultos && lote.ocultos.length > 0 && createPortal(
        <p className="fora-do-total-resumo">
          {revisao.ocultos.quantidade} {Number(revisao.ocultos.quantidade) === 1 ? 'oculto' : 'ocultos'} · {revisao.ocultos.valor.formatado} fora do total
          {!acoes.soConsulta && <>{' '}<button type="button" className="desfazer-ajuste" disabled={lote.marcacao.bloqueada}
            onClick={() => lote.mostrar(lote.ocultos)}>Mostrar todos</button></>}
        </p>, lugarDosOcultos)}
      <BarraDaSelecao lote={lote} responsaveis={acoes.responsaveis} />
      {/* A lista só se esconde na falha, para lembrar o que estava aberto quando a busca for limpa. */}
      {temLista && <div className="lista-cartoes" aria-busy={situacao === 'consultando'} hidden={situacao === 'falha'}>
        <ListaPorBanco fatura={exibida} acoes={acoesDaLista} filtro={filtro} procurado={procurado} aoEncontrar={() => definirProcurado(undefined)}
          alvo={alvo} aoMostrar={aoMostrar} />
        {!filtro && exibida.total && !exibida.bancos?.length && !temGastosVisiveis(exibida) && <div className="revisao-vazia" role="status"><div>
          <strong>Sem lançamentos neste vencimento</strong><p>Os lançamentos aparecem aqui quando chegarem do banco.</p></div></div>}
      </div>}
    </section>
  );
}

/** O aviso de uma alteração fica na linha dela. Com a linha fora da lista, o problema passaria despercebido. */
function alteracaoOculta(integral: Fatura, visivel: Fatura | undefined, { acompanhamentos, falha }: AcoesDaFatura) {
  const problemas = Object.values(acompanhamentos)
    .filter(item => item?.situacao === 'falha' || item?.situacao === 'conflito' || item?.situacao === 'indeterminada')
    .map(item => ({ id: item!.envio.id, descricao: item!.envio.compra.descricao,
      // A falha de uma divisão já aparece acima de Totais enquanto a compra está no recorte.
      soForaDoRecorte: item!.situacao === 'falha' && item!.envio.edicao.tipo !== 'atribuir' }));
  if (falha) problemas.push({ id: falha, descricao: 'um estorno', soForaDoRecorte: false });
  if (!problemas.length) return undefined;
  const naLista = new Set((visivel ? lancamentosDe(visivel) : []).map(item => item.id));
  const noRecorte = new Map(lancamentosDe(integral).map(item => [item.id, item]));
  const recortada = selecaoDe(integral) !== undefined;
  for (const { id, descricao, soForaDoRecorte } of problemas) {
    const item = noRecorte.get(id);
    if (item && !soForaDoRecorte && !naLista.has(id)) return { id, descricao: item.descricao, foraDoRecorte: false };
    if (!item && recortada) return { id, descricao, foraDoRecorte: true };
  }
  return undefined;
}

/** Quanto a lista mostra. O subtotal da fatura e o do que fica à parte dela ficam separados, e cada um só aparece com lançamentos à vista. */
function Situacao({ consultando, fatura, criterios: { busca, categoria, origem }, limpar }: {
  consultando: boolean; fatura: Fatura; criterios: Criterios; limpar: () => void;
}) {
  const { pixEOutros, outrosCartoes } = fatura;
  const revisao = fatura.revisao!;
  const foraDaFatura = Number(pixEOutros?.quantidadeVisivel ?? 0) + Number(outrosCartoes?.quantidadeVisivel ?? 0);
  const visivelForaDaFatura = outrosCartoes ? outrosCartoes.totalVisivelComPix : pixEOutros?.totalVisivel;
  const botao = <button className="tentar" type="button" onClick={limpar}>Limpar filtros</button>;
  if (consultando)
    return <div className="situacao-revisao"><p role="status"><span className="giro" aria-hidden="true" />Buscando lançamentos…</p>{botao}</div>;
  if (revisao.quantidadeVisivel === 0) {
    const nome = revisao.categorias.find(item => item.chave === categoria)?.nome;
    const procurado = [busca.trim() && `com “${busca.trim()}”`, nome && `em ${nome}`].filter(Boolean).join(' ');
    return (
      <div className="revisao-vazia">
        <div role="status"><strong>Nenhum lançamento encontrado</strong>
          <p>{origem === 'tudo' ? `Nada ${procurado} neste vencimento.` : 'Nada com esses filtros nesta visão.'} O total da fatura não muda.</p></div>
        {botao}
      </div>
    );
  }
  return (
    <div className="situacao-revisao">
      <p role="status">Mostrando <strong>{revisao.quantidadeVisivel} de {contar(Number(revisao.quantidadeTotal))}</strong>
        {categoria === OCULTOS ? revisao.ocultos && <> · <strong>{revisao.ocultos.valor.formatado}</strong> fora do total</> : <>
        {Number(revisao.quantidadeVisivel) > foraDaFatura && <> · subtotal visível na fatura <strong>{revisao.subtotalVisivel.formatado}</strong></>}
        {foraDaFatura > 0 && <> · {nomeDoGrupo(fatura)} <strong>{visivelForaDaFatura!.formatado}</strong></>}</>}</p>
      {botao}
    </div>
  );
}
