import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import type { Lancamento, PedidoDeParcelas } from '../../shared/api/fatura';
import { versaoDe } from './divisao';
import type { EdicaoComAlcance } from './parcelas';

type Etapa =
  /** Com `motivo`, o servidor recusou editar todas, e nada foi gravado. */
  | { tipo: 'escolhendo'; motivo?: string }
  | { tipo: 'salvando' }
  /** O servidor pode ter gravado. Repetir o mesmo pedido recupera o resultado. */
  | { tipo: 'indeterminada'; pedido: PedidoDeParcelas };

/** Pergunta se a edição vale para uma parcela ou para todas. A escolha já grava. */
export function JanelaDoAlcance({ compra, edicao: { acao, serie, resultado }, bloqueado, gravarTodas, soEsta, recusarNome, reler, fechar }: {
  /** A compra como estava ao abrir o menu. A versão dela impede gravar sobre uma edição mais nova. */
  compra: Lancamento;
  edicao: EdicaoComAlcance;
  bloqueado: boolean;
  /** Rejeita quando a gravação falha ou fica sem resposta. */
  gravarTodas: (id: string, pedido: PedidoDeParcelas, resultado: EdicaoComAlcance['resultado']) => Promise<void>;
  soEsta: () => void;
  recusarNome: (motivo: string) => void;
  reler: () => void;
  fechar: () => void;
}) {
  const [etapa, definirEtapa] = useState<Etapa>({ tipo: 'escolhendo' });
  const janela = useRef<HTMLDialogElement>(null);
  const primeiraAcao = useRef<HTMLButtonElement>(null);
  const id = useId();
  const salvando = etapa.tipo === 'salvando';
  const motivo = etapa.tipo === 'escolhendo' ? etapa.motivo
    : etapa.tipo === 'indeterminada' ? 'Não deu para confirmar a alteração. Tente de novo para concluir ou conferir.' : undefined;

  useLayoutEffect(() => { janela.current!.showModal(); }, []);
  useEffect(() => { primeiraAcao.current?.focus(); }, [etapa]);

  async function enviar(pedido: PedidoDeParcelas) {
    definirEtapa({ tipo: 'salvando' });
    try {
      await gravarTodas(compra.id, pedido, resultado);
      fechar();
    } catch (erro) {
      const recusado = erro instanceof PedidoRecusado && erro.status < 500 ? erro : undefined;
      if (recusado?.campos.nome) recusarNome(recusado.campos.nome[0]);
      else definirEtapa(recusado
        ? { tipo: 'escolhendo', motivo: recusado.detalhe ?? 'A compra não está mais disponível para edição.' }
        : { tipo: 'indeterminada', pedido });
    }
  }

  function sair() {
    if (salvando) return;
    fechar();
    if (motivo) reler();
  }

  return (
    <dialog className="janela-divisao janela-alcance" ref={janela} aria-labelledby={id + '-titulo'} aria-describedby={id + '-compra'}
      onCancel={evento => { evento.preventDefault(); sair(); }}
      // O Chrome fecha a janela no segundo Escape, mesmo com o cancelamento impedido.
      onClose={() => { if (salvando) janela.current?.showModal(); else sair(); }}>
      <header><h2 id={id + '-titulo'}>{acao}</h2></header>
      <div className="janela-corpo">
        <div className="janela-compra" id={id + '-compra'}>
          <div><strong>{compra.descricao}</strong><span>{compra.tipo}</span></div>
          <strong>{compra.valor.formatado}</strong>
        </div>
        {motivo && <p className="motivo-alcance" role="alert">{motivo}</p>}
        {etapa.tipo === 'indeterminada'
          ? <button className="aplicar-divisao" type="button" ref={primeiraAcao} disabled={bloqueado}
              onClick={() => void enviar(etapa.pedido)}>Tentar de novo</button>
          : <>
            <button className="opcao-alcance" type="button" ref={primeiraAcao} disabled={bloqueado || salvando} onClick={soEsta}>
              <Icone desenho="M3 6h18v12H3z M3 10h18 M7 15h4" />
              <span><strong>Só esta parcela</strong><small>As outras ficam como estão</small></span>
            </button>
            <button className="opcao-alcance" type="button" disabled={bloqueado || salvando}
              onClick={() => void enviar({ operacaoId: crypto.randomUUID(), versao: versaoDe(compra)!, edicao: serie })}>
              <Icone desenho="M3 10h13v9H3z M3 13.5h13 M6 7h13v9 M9 4h12v9" />
              <span><strong>{salvando ? 'Salvando…' : 'Todas as parcelas'}</strong><small>As que já estão em faturas abertas</small></span>
            </button>
          </>}
      </div>
      <footer><button className="tentar" type="button" disabled={salvando} onClick={sair}>Cancelar</button></footer>
    </dialog>
  );
}

function Icone({ desenho }: { desenho: string }) {
  return <svg viewBox="0 0 24 24" aria-hidden="true"><path d={desenho} /></svg>;
}
