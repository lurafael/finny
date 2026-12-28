import { useRef, useState, type RefObject } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { classificarLancamento, consultarFatura, type Tela } from '../../shared/api/fatura';
import { tipoDe, type Tipo } from './tipos';
import { encontrar } from './useAtribuicoes';

/** O que foi pedido. `versao` é a que a ADM via, e o servidor recusa o pedido se ela já mudou. */
export interface Troca { id: string; descricao: string; tipo: Tipo; versao: number }

export interface ResultadoDaTroca {
  troca: Troca;
  /** A lista na tela já é posterior à troca. */
  relida: boolean;
  /**
   * `salva`: gravada, com a lista atualizada. `semLista`: gravada, mas a lista não foi relida. `conflito`: outra edição veio antes.
   * `recusada`: o servidor explicou por que não gravou. `falha`: não gravou. `incerta`: a tela não conseguiu descobrir se gravou.
   */
  situacao: 'salva' | 'semLista' | 'conflito' | 'recusada' | 'falha' | 'incerta';
  motivo?: string;
}

/**
 * Grava o tipo de uma compra e descobre o que aconteceu quando a resposta não basta. `consultarSelecao` relê a visão ativa
 * e devolve se conseguiu. Só ela alimenta a tela: a leitura de conferência serve para achar a compra que o filtro esconde.
 */
export function useTipos(contexto: RefObject<AbortController | undefined>, consultarSelecao: () => Promise<boolean>, tela: Tela) {
  const [salvando, definirSalvando] = useState(false);
  const [resultado, definirResultado] = useState<ResultadoDaTroca>();
  const motivo = useRef<string>(undefined);

  async function descobrir(troca: Troca, signal: AbortSignal, erro?: PedidoRecusado): Promise<ResultadoDaTroca['situacao']> {
    const fatura = await consultarFatura(signal, { mes: tela.mes, responsavelId: tela.aba }).catch(() => undefined);
    const compra = encontrar(fatura, troca.id);
    if (erro?.status === 409) return 'conflito';
    if (compra?.versaoTipo == null) return 'incerta';
    const versao = Number(compra.versaoTipo);
    // O servidor respondeu que falhou, e nada mudou. Sem resposta, a gravação ainda pode chegar.
    if (versao === troca.versao) return erro ? 'falha' : 'incerta';
    return versao === troca.versao + 1 && tipoDe(compra) === troca.tipo ? 'salva' : 'conflito';
  }

  async function executar(troca: Troca, concluir: (signal: AbortSignal) => Promise<ResultadoDaTroca['situacao']>) {
    const signal = contexto.current?.signal;
    if (!signal) return;
    definirResultado(undefined);
    motivo.current = undefined;
    definirSalvando(true);
    try {
      const situacao = await concluir(signal);
      if (signal.aborted) return;
      const relida = await consultarSelecao();
      if (signal.aborted) return;
      definirResultado({ troca, relida, motivo: motivo.current, situacao: situacao === 'salva' && !relida ? 'semLista' : situacao });
    } finally {
      if (!signal.aborted) definirSalvando(false);
    }
  }

  const trocar = (troca: Troca, repetida = false) => executar(troca, async signal => {
    try {
      await classificarLancamento(troca.id, { tipo: troca.tipo, versaoEsperada: troca.versao }, signal);
      return 'salva';
    } catch (erro) {
      const recusado = erro instanceof PedidoRecusado ? erro : undefined;
      if (recusado?.status === 409 && recusado.detalhe) {
        motivo.current = recusado.detalhe;
        return 'recusada';
      }
      if (recusado && recusado.status < 500 && recusado.status !== 409) return 'falha';
      // Na repetição, o conflito pode ser a primeira tentativa, que foi gravada sem a tela saber.
      return descobrir(troca, signal, recusado?.status === 409 && repetida ? undefined : recusado);
    }
  });

  return { salvando, resultado, trocar, conferir: (troca: Troca) => executar(troca, signal => descobrir(troca, signal)),
    /** O resultado da troca já é conhecido. Falta só mostrar a lista atual. */
    recarregar: ({ troca, situacao }: ResultadoDaTroca) => executar(troca, async () => situacao === 'semLista' ? 'salva' : situacao),
    limpar: () => definirResultado(undefined) };
}
