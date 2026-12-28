import { useEffect, useLayoutEffect, useRef, useState, type RefObject } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { desfazerLote, gravarLote, prepararLote, type ConfirmacaoDoLote, type Criterios, type Escolha,
  type Fatura, type Lancamento, type PedidoDePrevia, type PreviaDoLote, type Responsavel, type Tela } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { AvisoDeGravacao } from '../../shared/ui/AvisoDeGravacao';
import { Seta, useCliqueFora } from '../../shared/ui/Menu';
import { Opcoes } from './MenuDoResponsavel';
import { selecaoDe } from './recorte';

const reais = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

export interface Marcacao {
  /** As linhas da lista. A compra com estorno é uma linha só. */
  ids: ReadonlySet<string>;
  bloqueada: boolean;
  /** No filtro Ocultos, as caixas marcam o que está fora do total. */
  soOcultos: boolean;
  alternar: (itens: Lancamento[], marcar: boolean) => void;
}

const contar = (quantidade: number, um: string, varios: string) => `${quantidade} ${quantidade === 1 ? um : varios}`;
const somar = (linhas: Lancamento[], soOcultos: boolean) => reais.format((soOcultos ? foraDoTotal : noTotal)(linhas).reduce((soma, item) => soma + Number(item.selecao!.centavos), 0) / 100);

/** O que a linha reúne: ela mesma ou as parcelas e os estornos da compra, que mudam sempre juntos. */
const ocorrenciasDe = (linhas: Lancamento[]) => linhas.flatMap(linha => linha.itens ?? [linha]).filter(item => item.selecao);
const noTotal = (linhas: Lancamento[]) => ocorrenciasDe(linhas).filter(item => !item.ocultaDoTotal);
const foraDoTotal = (linhas: Lancamento[]) => ocorrenciasDe(linhas).filter(item => item.ocultaDoTotal);
export const temNoTotal = (linha: Lancamento) => noTotal([linha]).length > 0;
export const temOculto = (linha: Lancamento) => foraDoTotal([linha]).length > 0;
/** A linha oculta só ganha caixa no filtro Ocultos, para nunca se misturar com as visíveis. */
export const selecionavel = (linha: Lancamento, soOcultos: boolean) => soOcultos ? temOculto(linha) : temNoTotal(linha);
const selecionaveis = (linhas: Lancamento[], soOcultos = false) => linhas.filter(linha => selecionavel(linha, soOcultos));
const ehCompra = (linha: Lancamento) => Boolean(linha.itens) || linha.selecao!.ehCompra;

/** A caixa no cabeçalho de um banco, cartão ou Pix e outros. Marca o que está visível nele, mesmo fechado. */
export function MarcarGrupo({ linhas, nome, marcacao }: { linhas: Lancamento[]; nome: string; marcacao?: Marcacao }) {
  const itens = selecionaveis(linhas, marcacao?.soOcultos);
  return marcacao && itens.length > 0 && <Marcar itens={itens} marcacao={marcacao} rotulo={`Selecionar ${nome}`} lugar="grupo" />;
}

/** Quantos estão marcados no grupo, para a seleção aparecer com ele fechado. */
export function MarcadosNoGrupo({ linhas, marcacao }: { linhas: Lancamento[]; marcacao?: Marcacao }) {
  const itens = selecionaveis(linhas, marcacao?.soOcultos);
  const marcados = itens.filter(item => marcacao?.ids.has(item.id)).length;
  return marcados > 0 && <span className="marcados-no-grupo">{marcados} de {itens.length}<span className="visualmente-oculto"> selecionados</span></span>;
}

export function Marcar({ itens, marcacao, rotulo, lugar }: {
  itens: Lancamento[]; marcacao: Marcacao; rotulo: string; lugar?: 'linha' | 'grupo';
}) {
  const campo = useRef<HTMLInputElement>(null);
  const quantidade = itens.filter(item => marcacao.ids.has(item.id)).length;
  useLayoutEffect(() => { campo.current!.indeterminate = quantidade > 0 && quantidade < itens.length; }, [quantidade, itens.length]);
  return <label className={`marcar-${lugar ?? 'lote'}`}>
    <input type="checkbox" ref={campo} checked={quantidade === itens.length} disabled={marcacao.bloqueada}
      aria-label={lugar && rotulo} onChange={evento => marcacao.alternar(itens, evento.target.checked)} />
    {!lugar && rotulo}
  </label>;
}

type AcaoDoLote = 'atribuir' | 'ocultar' | 'mostrar';
interface EnvioDoLote { comando: ConfirmacaoDoLote; acao: AcaoDoLote; linhas: string[] }

const MENSAGENS: Record<AcaoDoLote, string> = {
  atribuir: 'Atribuição em lote salva', ocultar: 'Lançamentos fora do total', mostrar: 'Lançamentos de volta ao total',
};

interface ContextoDoLote {
  exibida: Fatura;
  criterios: Criterios;
  responsavelId?: string;
  tela: Tela;
  mudancaDosCartoes: number;
  soOcultos: boolean;
  pronta: boolean;
  bloqueada: boolean;
  contexto: RefObject<AbortController | undefined>;
  aoGravarLote: (gravando: boolean) => void;
  aoConcluirLote: (fatura: Fatura) => void | Promise<void>;
  aoConflitoDoLote: () => Promise<boolean>;
}

export function useSelecaoEmLote({ exibida, criterios, responsavelId, tela, mudancaDosCartoes, soOcultos, pronta,
  bloqueada, contexto, aoGravarLote, aoConcluirLote, aoConflitoDoLote }: ContextoDoLote) {
  const [marcas, definirMarcas] = useState<ReadonlySet<string>>(new Set());
  const [previa, definirPrevia] = useState<PreviaDoLote>();
  const [falha, definirFalha] = useState<string>();
  const [pendente, definirPendente] = useState<EnvioDoLote>();
  const [confirmada, definirConfirmada] = useState<{ id: string; mensagem: string; comprovante?: string }>();
  const emAndamento = useRef(false);
  const linhasDaPrevia = useRef<string[]>([]);
  /** O botão que abriu o menu, para devolver o foco a ele. */
  const origem = useRef<HTMLElement>(null);
  const cartoes = selecaoDe(exibida);
  const chave = JSON.stringify(cartoes ?? []);
  const linhas = [...exibida.cartoes.flatMap(cartao => cartao.lancamentos), ...exibida.pixEOutros?.lancamentos ?? []];
  const ocultos = linhas.filter(temOculto);
  const todos = selecionaveis(linhas, soOcultos);
  const selecionados = todos.filter(item => marcas.has(item.id));
  const bloqueio = !pronta || bloqueada || Boolean(pendente);
  const compras = selecionados.filter(ehCompra);
  const creditosEEncargos = selecionados.filter(linha => !ehCompra(linha));

  useEffect(() => { definirMarcas(new Set()); definirPrevia(undefined); }, [chave, mudancaDosCartoes]);
  useEffect(() => {
    if (!pronta) return;
    const ids = new Set(todos.map(item => item.id));
    definirMarcas(antes => [...antes].every(id => ids.has(id)) ? antes : new Set([...antes].filter(id => ids.has(id))));
  }, [exibida, pronta]);

  // Outra operação da tela retira o aviso do lote, que ficaria embaixo do dela.
  useEffect(() => { if (bloqueada && !emAndamento.current) definirConfirmada(undefined); }, [bloqueada]);

  function alternar(itens: Lancamento[], marcar: boolean) {
    if (bloqueio) return;
    definirMarcas(antes => {
      const ids = new Set(antes);
      itens.forEach(item => marcar ? ids.add(item.id) : ids.delete(item.id));
      return ids;
    });
  }

  async function operar(acao: (signal: AbortSignal) => Promise<void>) {
    const signal = contexto.current?.signal;
    if (emAndamento.current || !signal) return;
    emAndamento.current = true;
    aoGravarLote(true);
    definirFalha(undefined);
    try {
      await acao(signal);
    } catch (erro) {
      if (signal.aborted) return;
      if (erro instanceof PedidoRecusado && erro.status < 500) {
        definirPendente(undefined);
        definirPrevia(undefined);
        definirFalha(erro.detalhe ?? Object.values(erro.campos).flat()[0] ?? 'Não deu para concluir a edição em lote.');
        if (erro.status === 409 || erro.status === 404) await aoConflitoDoLote();
      } else definirFalha('Não deu para confirmar a edição em lote. Tente de novo.');
    } finally {
      emAndamento.current = false;
      if (!signal.aborted) aoGravarLote(false);
    }
  }

  async function gravar(envio: EnvioDoLote, signal: AbortSignal) {
    definirPendente(envio);
    const gravada = await gravarLote(envio.comando, signal, tela);
    if (signal.aborted) return;
    definirPendente(undefined);
    definirPrevia(undefined);
    // O que estava marcado e não entrou nesta edição continua marcado.
    definirMarcas(antes => new Set([...antes].filter(id => !envio.linhas.includes(id))));
    definirConfirmada({ id: gravada.operacaoId, mensagem: MENSAGENS[envio.acao], comprovante: gravada.fatura.comprovante ?? undefined });
    await aoConcluirLote(gravada.fatura);
  }

  function comando(referencia: string, confirmada: boolean): ConfirmacaoDoLote {
    return { referencia, confirmada, operacaoId: crypto.randomUUID() };
  }

  function preparar(acao: AcaoDoLote, alteradas: Lancamento[], escolha?: Escolha) {
    const itens = acao === 'mostrar' ? foraDoTotal(alteradas) : noTotal(alteradas);
    if (bloqueio || !itens.length) return;
    const ids = alteradas.map(linha => linha.id);
    linhasDaPrevia.current = ids;
    origem.current = document.activeElement as HTMLElement | null;
    const pedido: PedidoDePrevia = {
      ...escolha, acao, filtros: { ...criterios, responsavelId: responsavelId ?? null, cartoes: cartoes ?? null, mes: tela.mes ?? null },
      itens: itens.map(item => ({ id: item.id, estado: item.selecao! })),
    };
    void operar(async signal => {
      const resposta = await prepararLote(pedido, signal);
      if (signal.aborted) return;
      if (resposta.exigeConfirmacao) definirPrevia(resposta);
      else await gravar({ comando: comando(resposta.nesteMes.referencia, false), acao, linhas: ids }, signal);
    });
  }

  return {
    todos, ocultos, selecionados, compras, creditosEEncargos, falha, previa, pendente, confirmada, bloqueada,
    marcacao: { ids: marcas, bloqueada: bloqueio, soOcultos, alternar } satisfies Marcacao,
    limpar: () => definirMarcas(new Set()),
    atribuir: (escolha: Escolha) => preparar('atribuir', selecionados, escolha),
    atribuirCompra: (compra: Lancamento, escolha: Escolha) => preparar('atribuir', [compra], escolha),
    ocultar: () => preparar('ocultar', selecionados),
    mostrarMarcados: () => preparar('mostrar', selecionados),
    mostrar: (linhas: Lancamento[]) => preparar('mostrar', linhas),
    fecharPrevia: () => {
      definirPrevia(undefined);
      requestAnimationFrame(() => origem.current?.focus());
    },
    aplicar: (referencia: string) => void operar(signal =>
      gravar({ comando: comando(referencia, true), acao: 'atribuir', linhas: linhasDaPrevia.current }, signal)),
    repetir: () => { if (pendente) void operar(signal => gravar(pendente, signal)); },
    fecharAviso: () => definirConfirmada(undefined),
    desfazer: () => {
      if (!confirmada) return;
      void operar(async signal => {
        const resposta = await desfazerLote(confirmada.id, confirmada.comprovante, signal, tela);
        if (signal.aborted) return;
        definirConfirmada(undefined);
        await aoConcluirLote(resposta.fatura);
      });
    },
  };
}

export function BarraDaSelecao({ lote, responsaveis }: { lote: ReturnType<typeof useSelecaoEmLote>; responsaveis: Responsavel[] }) {
  const { selecionados, compras, creditosEEncargos, marcacao, previa, pendente, confirmada, falha } = lote;
  const [menu, definirMenu] = useState(false);
  const ancora = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  useCliqueFora(ancora, menu, () => definirMenu(false));
  useEffect(() => { if (marcacao.bloqueada || !selecionados.length) definirMenu(false); }, [marcacao.bloqueada, selecionados.length]);

  function fecharMenu() { definirMenu(false); botao.current?.focus(); }
  function escolher(escolha: Escolha) { fecharMenu(); lote.atribuir(escolha); }
  // As linhas por tipo continuam enquanto há mais de um marcado, mesmo que sejam do mesmo tipo.
  const separada = selecionados.length > 1;

  return <>
    {selecionados.length > 0 && <section className="barra-lote" aria-label="Ações da seleção">
      <div className="linha-lote">
        <span className="contagem-lote" role="status">
          <strong>{contar(selecionados.length, 'selecionado', 'selecionados')}</strong> · <span>{somar(selecionados, marcacao.soOcultos)}</span>
        </span>
        {marcacao.soOcultos ? <button type="button" className="tentar" disabled={marcacao.bloqueada}
          onClick={lote.mostrarMarcados}><IconeCanvas nome="mostrar" /> Mostrar no total</button> : <>
        <div className="responsavel" ref={ancora}>
          <button ref={botao} type="button" className="tentar" aria-haspopup="menu" aria-expanded={menu} disabled={marcacao.bloqueada}
            onClick={() => definirMenu(!menu)}>Atribuir a <Seta /></button>
          {menu && <Opcoes rotulo="Atribuir a" responsaveis={responsaveis} bloqueado={marcacao.bloqueada}
            selecionar={responsavelId => escolher({ responsavelId })} criar={nome => escolher({ nome })}
            fechar={fecharMenu} sair={() => definirMenu(false)} />}
        </div>
        <button type="button" className="tentar" disabled={marcacao.bloqueada} onClick={lote.ocultar}>
          <IconeCanvas nome="ocultar" /> Ocultar do total
        </button></>}
        <button type="button" className="tentar" disabled={lote.bloqueada} onClick={() => {
          lote.limpar();
          document.getElementById('lancamentos')?.focus({ preventScroll: true });
        }}>Limpar seleção</button>
      </div>
      {separada && <>
        {compras.length > 0 && <LinhaDoTipo itens={compras} um="compra" varios="compras" marcacao={marcacao} />}
        {creditosEEncargos.length > 0 && <LinhaDoTipo itens={creditosEEncargos} um="estorno ou encargo" varios="estornos e encargos" marcacao={marcacao} />}
      </>}
    </section>}
    {previa && <AvisoDeAlcance previa={previa} lote={lote} voltar={lote.fecharPrevia} />}
    {!previa && falha && <div className="aviso aviso-erro" role="alert">{falha}
      {pendente && <button type="button" className="tentar" disabled={lote.bloqueada} onClick={lote.repetir}>Tentar de novo</button>}
    </div>}
    {confirmada && <AvisoDeGravacao mensagem={confirmada.mensagem} fechar={lote.fecharAviso}>
      <button type="button" disabled={lote.bloqueada} onClick={lote.desfazer}>Desfazer</button>
    </AvisoDeGravacao>}
  </>;
}

/** Quantos deste tipo estão marcados, com o atalho para tirar todos da seleção. */
function LinhaDoTipo({ itens, um, varios, marcacao }: { itens: Lancamento[]; um: string; varios: string; marcacao: Marcacao }) {
  const contagem = contar(itens.length, um, varios);
  return <div className="linha-lote">
    <span className="contagem-lote">{contagem} · <span>{somar(itens, marcacao.soOcultos)}</span></span>
    <button type="button" className="tentar" aria-label={`Desmarcar ${contagem}`} disabled={marcacao.bloqueada}
      onClick={() => marcacao.alternar(itens, false)}>Desmarcar</button>
  </div>;
}

function AvisoDeAlcance({ previa, lote, voltar }: {
  previa: PreviaDoLote; lote: ReturnType<typeof useSelecaoEmLote>; voltar: () => void;
}) {
  const janela = useRef<HTMLDialogElement>(null);
  useLayoutEffect(() => { if (!janela.current!.open) janela.current!.showModal(); }, []);
  const { nesteMes, completa, motivoDoAlcance } = previa;
  const divididos = (completa ?? nesteMes).alvos.filter(alvo => alvo.estado.divisao);
  return <dialog className="janela-divisao janela-alcance janela-lote" ref={janela} aria-labelledby="alcance-do-lote"
    onCancel={evento => { evento.preventDefault(); if (!lote.bloqueada && !lote.pendente) voltar(); }}>
    <header><h2 id="alcance-do-lote">Atribuir lançamentos</h2></header>
    <div className="janela-corpo">
      {completa && <p>Confirmar atribui {completa.alvos.length} lançamentos, incluindo as parcelas elegíveis
        {Number(completa.recorrencias) > 0 && ` e os próximos gastos de ${completa.recorrencias} recorrência(s)`}.</p>}
      {divididos.length > 0 && <p>Os lançamentos divididos no alcance escolhido passam inteiros para a pessoa.
        {' '}{divididos.length} no alcance completo e {nesteMes.alvos.filter(alvo => alvo.estado.divisao).length} só neste mês.</p>}
      {motivoDoAlcance && <p role="status">{motivoDoAlcance}</p>}
      {lote.falha && <p role="alert">{lote.falha}</p>}
    </div>
    <footer>
      {lote.pendente ? <button className="tentar" type="button" disabled={lote.bloqueada} onClick={lote.repetir}>Tentar de novo</button> : <>
        <button className="tentar" type="button" disabled={lote.bloqueada} onClick={voltar}>Cancelar</button>
        <button className="tentar" type="button" disabled={lote.bloqueada}
          onClick={() => lote.aplicar(nesteMes.referencia)}>Aplicar só neste mês</button>
        {completa && <button className="aplicar-divisao" type="button" disabled={lote.bloqueada}
          onClick={() => lote.aplicar(completa.referencia)}>Confirmar</button>}
      </>}
    </footer>
  </dialog>;
}
