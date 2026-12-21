import { useState, type RefObject } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { atribuirResponsavel, consultarFatura, type Escolha, type Fatura, type Lancamento } from '../../shared/api/fatura';

/** O que foi enviado. Uma repetição usa a mesma escolha e a mesma versão, por isso não produz outro efeito. */
export interface Envio {
  id: string;
  versao: NonNullable<Lancamento['atribuicao']>['versao'];
  escolha: Escolha;
}

export interface Acompanhamento {
  envio: Envio;
  /** `indeterminada`: o servidor pode ter gravado, mas a tela ainda não conseguiu confirmar. */
  situacao: 'salvando' | 'conferindo' | 'indeterminada' | 'conflito' | 'falha';
}

type Acompanhamentos = Record<string, Acompanhamento | undefined>;

/** Grava atribuições e descobre o estado confirmado quando a resposta não basta. */
export function useAtribuicoes(contexto: RefObject<AbortController | undefined>, exibir: (fatura: Fatura) => void) {
  const [acompanhamentos, definirAcompanhamentos] = useState<Acompanhamentos>({});
  const [saiuDaFatura, definirSaiuDaFatura] = useState(false);

  const acompanhar = (envio: Envio, situacao?: Acompanhamento['situacao']) =>
    definirAcompanhamentos(atuais => ({ ...atuais, [envio.id]: situacao && { envio, situacao } }));

  /** Uma nova operação retira os avisos já resolvidos. O resultado indeterminado permanece até ser conferido. */
  function limparAvisos() {
    definirSaiuDaFatura(false);
    definirAcompanhamentos(atuais => Object.fromEntries(
      Object.entries(atuais).filter(([, item]) => item?.situacao === 'indeterminada')));
  }

  /** Uma leitura obtida por outra operação também pode resolver um resultado indeterminado. */
  function reavaliar(fatura: Fatura) {
    for (const item of Object.values(acompanhamentos))
      if (item?.situacao === 'indeterminada') concluir(item.envio, fatura);
  }

  function concluir(envio: Envio, fatura: Fatura, recusada = false) {
    const compra = encontrar(fatura, envio.id);
    if (!compra) definirSaiuDaFatura(true);
    acompanhar(envio, !compra ? undefined
      : recusada || !compra.atribuicao ? 'conflito'
        : compra.atribuicao.versao === envio.versao ? 'indeterminada'
          : chegouAoDestino(compra, envio.escolha) ? undefined : 'conflito');
  }

  function receber(fatura: Fatura) {
    exibir(fatura);
    reavaliar(fatura);
  }

  async function consultarEstado(envio: Envio, signal: AbortSignal, recusada = false) {
    try {
      const fatura = await consultarFatura(signal);
      if (signal.aborted) return;
      receber(fatura);
      concluir(envio, fatura, recusada);
    } catch {
      if (!signal.aborted) acompanhar(envio, 'indeterminada');
    }
  }

  /** Devolve o motivo quando o servidor recusa o nome digitado. */
  async function atribuir(envio: Envio): Promise<string | undefined> {
    const signal = contexto.current?.signal;
    if (!signal) return;
    const repetido = acompanhamentos[envio.id]?.situacao === 'indeterminada';
    limparAvisos();
    acompanhar(envio, 'salvando');
    try {
      const fatura = await atribuirResponsavel(envio.id, { versao: envio.versao, ...envio.escolha }, signal);
      if (signal.aborted) return;
      receber(fatura);
      acompanhar(envio);
    } catch (erro) {
      if (signal.aborted) return;
      // Uma falha interna ou de rede pode ter acontecido depois da gravação.
      const recusado = erro instanceof PedidoRecusado && erro.status < 500 ? erro : undefined;
      if (recusado?.campos.nome) {
        acompanhar(envio);
        return recusado.campos.nome[0];
      }
      if (recusado && recusado.status !== 409) acompanhar(envio, 'falha');
      // Na repetição, o conflito pode ser a primeira tentativa, que foi gravada sem a tela saber.
      else await consultarEstado(envio, signal, recusado !== undefined && !repetido);
    }
  }

  async function conferir(envio: Envio) {
    const signal = contexto.current?.signal;
    if (!signal) return;
    acompanhar(envio, 'conferindo');
    await consultarEstado(envio, signal);
  }

  const emAndamento = Object.values(acompanhamentos)
    .some(item => item?.situacao === 'salvando' || item?.situacao === 'conferindo');
  return { acompanhamentos, saiuDaFatura, emAndamento, atribuir, conferir, reavaliar, limparAvisos };
}

function encontrar(fatura: Fatura, id: string) {
  return fatura.cartoes.flatMap(cartao => cartao.lancamentos).flatMap(item => item.itens ?? [item])
    .find(item => item.id === id);
}

function chegouAoDestino(compra: Lancamento, escolha: Escolha) {
  const chave = (nome?: string | null) => nome?.normalize('NFC').trim().toUpperCase();
  return 'nome' in escolha ? chave(compra.responsavel) === chave(escolha.nome)
    : compra.atribuicao?.responsavelId === escolha.responsavelId;
}
