import { useEffect, useLayoutEffect, useRef, useState, type RefObject } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { desfazerLote, gravarLote, prepararLote, type ConfirmacaoDoLote, type Criterios, type Escolha,
  type Fatura, type Lancamento, type PedidoDePrevia, type PreviaDoLote, type Responsavel } from '../../shared/api/fatura';
import { AvisoDeGravacao } from '../../shared/ui/AvisoDeGravacao';
import { Seta, useCliqueFora } from '../../shared/ui/Menu';
import { Opcoes } from './MenuDoResponsavel';
import { selecaoDe } from './recorte';

const reais = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

export interface Marcacao {
  ids: ReadonlySet<string>;
  bloqueada: boolean;
  alternar: (itens: Lancamento[], marcar: boolean) => void;
}

export function Marcar({ itens, marcacao, rotulo, linha }: {
  itens: Lancamento[]; marcacao: Marcacao; rotulo: string; linha?: boolean;
}) {
  const campo = useRef<HTMLInputElement>(null);
  const quantidade = itens.filter(item => marcacao.ids.has(item.id)).length;
  useLayoutEffect(() => { campo.current!.indeterminate = quantidade > 0 && quantidade < itens.length; }, [quantidade, itens.length]);
  return <label className={linha ? 'marcar-linha' : 'marcar-lote'}>
    <input type="checkbox" ref={campo} checked={quantidade === itens.length} disabled={marcacao.bloqueada}
      aria-label={linha ? rotulo : undefined} onChange={evento => marcacao.alternar(itens, evento.target.checked)} />
    {!linha && rotulo}
  </label>;
}

interface ContextoDoLote {
  exibida: Fatura;
  criterios: Criterios;
  responsavelId?: string;
  mudancaDosCartoes: number;
  pronta: boolean;
  bloqueada: boolean;
  contexto: RefObject<AbortController | undefined>;
  aoGravarLote: (gravando: boolean) => void;
  aoConcluirLote: (fatura: Fatura) => void | Promise<void>;
  aoConflitoDoLote: () => Promise<boolean>;
}

export function useSelecaoEmLote({ exibida, criterios, responsavelId, mudancaDosCartoes, pronta,
  bloqueada, contexto, aoGravarLote, aoConcluirLote, aoConflitoDoLote }: ContextoDoLote) {
  const [marcas, definirMarcas] = useState<ReadonlySet<string>>(new Set());
  const [previa, definirPrevia] = useState<PreviaDoLote>();
  const [falha, definirFalha] = useState<string>();
  const [pendente, definirPendente] = useState<ConfirmacaoDoLote>();
  const [confirmada, definirConfirmada] = useState<{ id: string; mensagem: string }>();
  const emAndamento = useRef(false);
  const cartoes = selecaoDe(exibida);
  const chave = JSON.stringify(cartoes ?? []);
  const grupos = [...exibida.cartoes.map(cartao => cartao.lancamentos), exibida.pixEOutros?.lancamentos ?? []]
    .map(linhas => linhas.flatMap(item => item.itens ?? [item]).filter(item => item.selecao));
  const todos = grupos.flat();
  const selecionados = todos.filter(item => marcas.has(item.id));
  const temPixMarcado = grupos.at(-1)!.some(item => marcas.has(item.id));
  const gruposMarcados = grupos.filter(grupo => grupo.some(item => marcas.has(item.id)));
  const bloqueio = !pronta || bloqueada || Boolean(pendente);
  const impedidos = selecionados.filter(item => !item.selecao!.podeAtribuir);

  useEffect(() => { definirMarcas(new Set()); definirPrevia(undefined); }, [chave, mudancaDosCartoes]);
  useEffect(() => {
    if (!pronta) return;
    const ids = new Set(todos.map(item => item.id));
    definirMarcas(antes => [...antes].every(id => ids.has(id)) ? antes : new Set([...antes].filter(id => ids.has(id))));
  }, [exibida, pronta]);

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
      if (erro instanceof PedidoRecusado) {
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

  async function gravar(pedido: ConfirmacaoDoLote, signal: AbortSignal) {
    definirPendente(pedido);
    const gravada = await gravarLote(pedido, signal);
    if (signal.aborted) return;
    definirPendente(undefined);
    definirPrevia(undefined);
    definirMarcas(new Set());
    definirConfirmada({ id: gravada.operacaoId, mensagem: 'Atribuição em lote salva' });
    await aoConcluirLote(gravada.fatura);
  }

  function comando(referencia: string, confirmada: boolean): ConfirmacaoDoLote {
    return { referencia, confirmada, operacaoId: crypto.randomUUID() };
  }

  function atribuir(escolha: Escolha) {
    if (bloqueio || impedidos.length || !selecionados.length) return;
    const pedido: PedidoDePrevia = {
      ...escolha, acao: 'atribuir', filtros: { ...criterios, responsavelId: responsavelId ?? null, cartoes: cartoes ?? null },
      itens: selecionados.map(item => ({ id: item.id, estado: item.selecao! })),
    };
    void operar(async signal => {
      const resposta = await prepararLote(pedido, signal);
      if (signal.aborted) return;
      if (resposta.exigeConfirmacao) definirPrevia(resposta);
      else await gravar(comando(resposta.nesteMes.referencia, false), signal);
    });
  }

  return {
    todos, selecionados, gruposMarcados, temPixMarcado, impedidos, falha, previa, pendente, confirmada, bloqueada,
    marcacao: { ids: marcas, bloqueada: bloqueio, alternar } satisfies Marcacao,
    limpar: () => definirMarcas(new Set()), atribuir,
    fecharPrevia: () => definirPrevia(undefined),
    aplicar: (referencia: string) => void operar(signal => gravar(comando(referencia, true), signal)),
    repetir: () => { if (pendente) void operar(signal => gravar(pendente, signal)); },
    fecharAviso: () => definirConfirmada(undefined),
    desfazer: () => {
      if (!confirmada) return;
      void operar(async signal => {
        const resposta = await desfazerLote(confirmada.id, signal);
        if (signal.aborted) return;
        definirConfirmada(undefined);
        await aoConcluirLote(resposta.fatura);
      });
    },
  };
}

export function BarraDaSelecao({ lote, responsaveis }: { lote: ReturnType<typeof useSelecaoEmLote>; responsaveis: Responsavel[] }) {
  const { selecionados, gruposMarcados, impedidos, marcacao, previa, pendente, confirmada, falha } = lote;
  const [menu, definirMenu] = useState(false);
  const ancora = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  useCliqueFora(ancora, menu, () => definirMenu(false));
  useEffect(() => { if (marcacao.bloqueada || !selecionados.length) definirMenu(false); }, [marcacao.bloqueada, selecionados.length]);

  function fecharMenu() { definirMenu(false); botao.current?.focus(); }
  function escolher(escolha: Escolha) { fecharMenu(); lote.atribuir(escolha); }
  const quantidade = selecionados.length;
  const total = reais.format(selecionados.reduce((soma, item) => soma + Number(item.selecao!.centavos), 0) / 100);
  const grupos = gruposMarcados.length;

  return <>
    {quantidade > 0 && <section className="barra-lote" aria-label="Ações da seleção">
      <span className="contagem-lote" role="status"><strong>{quantidade} {quantidade === 1 ? 'selecionado' : 'selecionados'}</strong> · {total}</span>
      <Marcar itens={gruposMarcados.flat()} marcacao={marcacao} rotulo={grupos === 1 ? (lote.temPixMarcado ? 'Selecionar todos de Pix e outros' : 'Selecionar todos do cartão')
        : `Selecionar todos dos ${grupos} ${lote.temPixMarcado ? 'grupos' : 'cartões'}`} />
      <div className="responsavel" ref={ancora}>
        <button ref={botao} type="button" className="tentar" aria-haspopup="menu" aria-expanded={menu}
          aria-disabled={marcacao.bloqueada || impedidos.length > 0} aria-describedby={impedidos.length ? 'recusa-do-lote' : undefined}
          onClick={() => { if (!marcacao.bloqueada && !impedidos.length) definirMenu(!menu); }}>Atribuir a <Seta /></button>
        {menu && <Opcoes rotulo="Atribuir a" responsaveis={responsaveis} bloqueado={marcacao.bloqueada}
          selecionar={responsavelId => escolher({ responsavelId })} criar={nome => escolher({ nome })}
          fechar={fecharMenu} sair={() => definirMenu(false)} />}
      </div>
      <button type="button" className="tentar" disabled={lote.bloqueada} onClick={() => {
        lote.limpar();
        document.getElementById('lancamentos')?.focus({ preventScroll: true });
      }}>Limpar seleção</button>
      {impedidos.length > 0 && <small id="recusa-do-lote">Desmarque {impedidos.map(item => item.descricao).join(', ')} para atribuir.</small>}
    </section>}
    {previa && <AvisoDeAlcance previa={previa} lote={lote} voltar={() => {
      lote.fecharPrevia();
      requestAnimationFrame(() => botao.current?.focus());
    }} />}
    {!previa && falha && <div className="aviso aviso-erro" role="alert">{falha}
      {pendente && <button type="button" className="tentar" disabled={lote.bloqueada} onClick={lote.repetir}>Tentar de novo</button>}
    </div>}
    {confirmada && <AvisoDeGravacao mensagem={confirmada.mensagem} fechar={lote.fecharAviso}>
      <button type="button" disabled={lote.bloqueada} onClick={lote.desfazer}>Desfazer</button>
    </AvisoDeGravacao>}
  </>;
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
