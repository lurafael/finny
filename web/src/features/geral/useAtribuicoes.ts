import { useState, type RefObject } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { atribuirResponsavel, confirmarParcelas, consultarFatura, desfazerDivisao, dividirLancamento,
  type ConfirmacaoDeParcelas, type Escolha, type Fatura, type Lancamento } from '../../shared/api/fatura';
import { centavosDe, mesmasPartes, partesDe, versaoDe, type Partes } from './divisao';

export type Edicao =
  | { tipo: 'atribuir'; escolha: Escolha }
  | { tipo: 'dividir'; partes: Partes }
  | { tipo: 'desfazer' };

/** O que foi enviado. Uma repetição usa a mesma edição e a mesma versão, por isso não produz outro efeito. */
export interface Envio {
  id: string;
  versao: NonNullable<ReturnType<typeof versaoDe>>;
  /** A compra como a ADM a via ao pedir a edição. */
  compra: Lancamento;
  edicao: Edicao;
}

export interface Acompanhamento {
  envio: Envio;
  /** `indeterminada`: o servidor pode ter gravado, mas a tela ainda não conseguiu confirmar. */
  situacao: 'salvando' | 'conferindo' | 'indeterminada' | 'conflito' | 'falha';
}

/** Uma edição gravada. `reversao` volta ao estado anterior e só vale sobre a versão que esta gravação produziu. */
export interface GravacaoConfirmada {
  mensagem: string;
  reversao?: Envio;
}

type Acompanhamentos = Record<string, Acompanhamento | undefined>;

/** Grava atribuições e divisões e descobre o estado confirmado quando a resposta não basta. */
export function useAtribuicoes(contexto: RefObject<AbortController | undefined>, exibir: (fatura: Fatura) => void) {
  const [acompanhamentos, definirAcompanhamentos] = useState<Acompanhamentos>({});
  const [saiuDaFatura, definirSaiuDaFatura] = useState(false);
  const [confirmada, definirConfirmada] = useState<GravacaoConfirmada>();
  const [salvandoParcelas, definirSalvandoParcelas] = useState(false);

  const acompanhar = (envio: Envio, situacao?: Acompanhamento['situacao']) =>
    definirAcompanhamentos(atuais => ({ ...atuais, [envio.id]: situacao && { envio, situacao } }));

  /** Uma nova operação retira os avisos já resolvidos. O resultado indeterminado permanece até ser conferido. */
  function limparAvisos() {
    definirSaiuDaFatura(false);
    definirConfirmada(undefined);
    definirAcompanhamentos(atuais => Object.fromEntries(
      Object.entries(atuais).filter(([, item]) => item?.situacao === 'indeterminada')));
  }

  /** Uma leitura obtida por outra operação também pode resolver um resultado indeterminado. */
  function reavaliar(fatura: Fatura) {
    for (const item of Object.values(acompanhamentos))
      if (item?.situacao === 'indeterminada') concluir(item.envio, fatura);
  }

  function concluir(envio: Envio, fatura: Fatura, erro?: PedidoRecusado) {
    const compra = encontrar(fatura, envio.id);
    const versao = versaoDe(compra);
    if (!compra) definirSaiuDaFatura(true);
    acompanhar(envio, !compra ? undefined
      : erro?.status === 409 || versao === undefined ? 'conflito'
        // O servidor respondeu que falhou, e a compra não mudou. Sem resposta, a gravação ainda pode chegar.
        : versao === envio.versao ? (erro && envio.edicao.tipo !== 'atribuir' ? 'falha' : 'indeterminada')
          : chegouAoDestino(compra, envio.edicao) ? undefined : 'conflito');
  }

  function receber(fatura: Fatura) {
    exibir(fatura);
    reavaliar(fatura);
  }

  async function consultarEstado(envio: Envio, signal: AbortSignal, erro?: PedidoRecusado) {
    try {
      const fatura = await consultarFatura(signal);
      if (signal.aborted) return;
      receber(fatura);
      concluir(envio, fatura, erro);
    } catch {
      if (!signal.aborted) acompanhar(envio, 'indeterminada');
    }
  }

  /** Devolve o motivo quando o servidor recusa o nome digitado. */
  async function editar(envio: Envio): Promise<string | undefined> {
    const signal = contexto.current?.signal;
    if (!signal) return;
    const repetido = acompanhamentos[envio.id]?.situacao === 'indeterminada';
    limparAvisos();
    acompanhar(envio, 'salvando');
    try {
      const { fatura, versaoConfirmada } = await gravar(envio, signal);
      if (signal.aborted) return;
      receber(fatura);
      acompanhar(envio);
      const compra = encontrar(fatura, envio.id);
      // Se outra aba já gravou por cima, o aviso falaria de um estado que a tela não mostra.
      if (compra && versaoConfirmada !== undefined && versaoDe(compra) === versaoConfirmada)
        definirConfirmada(confirmar(envio, compra, versaoConfirmada));
    } catch (erro) {
      if (signal.aborted) return;
      const recusado = erro instanceof PedidoRecusado ? erro : undefined;
      if (recusado?.campos.nome) {
        acompanhar(envio);
        return recusado.campos.nome[0];
      }
      if (recusado && recusado.status < 500 && recusado.status !== 409) acompanhar(envio, 'falha');
      // Uma falha interna ou de rede pode ter acontecido depois da gravação. Na repetição, o conflito pode ser a
      // primeira tentativa, que foi gravada sem a tela saber.
      else await consultarEstado(envio, signal, recusado?.status === 409 && repetido ? undefined : recusado);
    }
  }

  /** Uma falha segue para a janela, que guarda o pedido e pode repeti-lo sem gravar duas vezes. */
  async function editarParcelas(id: string, pedido: ConfirmacaoDeParcelas, nome: string) {
    const signal = contexto.current?.signal;
    if (!signal) return;
    limparAvisos();
    definirSalvandoParcelas(true);
    try {
      const { fatura, quantidadeAlterada } = await confirmarParcelas(id, pedido, signal);
      if (signal.aborted) return;
      receber(fatura);
      const quantidade = Number(quantidadeAlterada);
      definirConfirmada({ mensagem: `${quantidade} ${quantidade === 1 ? 'parcela atribuída' : 'parcelas atribuídas'} a ${nome}` });
    } finally {
      if (!signal.aborted) definirSalvandoParcelas(false);
    }
  }

  /** Mostra o estado salvo quando a ADM desiste de um pedido em conflito ou sem resposta. */
  async function reler() {
    const signal = contexto.current?.signal;
    if (!signal) return;
    const fatura = await consultarFatura(signal).catch(() => undefined);
    if (fatura && !signal.aborted) receber(fatura);
  }

  async function conferir(envio: Envio) {
    const signal = contexto.current?.signal;
    if (!signal) return;
    acompanhar(envio, 'conferindo');
    await consultarEstado(envio, signal);
  }

  const emAndamento = salvandoParcelas || Object.values(acompanhamentos)
    .some(item => item?.situacao === 'salvando' || item?.situacao === 'conferindo');
  return { acompanhamentos, saiuDaFatura, confirmada, emAndamento, editar, editarParcelas, reler, conferir, reavaliar, limparAvisos,
    fecharConfirmada: () => definirConfirmada(undefined) };
}

async function gravar({ id, versao, compra, edicao }: Envio, signal: AbortSignal):
  Promise<{ fatura: Fatura; versaoConfirmada?: Envio['versao'] }> {
  if (edicao.tipo === 'atribuir') return { fatura: await atribuirResponsavel(id, { versao, ...edicao.escolha }, signal) };
  const exibida = { versao, valorDoLancamentoCentavos: centavosDe(compra.valor) };
  return edicao.tipo === 'dividir'
    ? dividirLancamento(id, { ...exibida, ...edicao.partes }, signal) : desfazerDivisao(id, exibida, signal);
}

function confirmar({ id, compra: anterior, edicao }: Envio, compra: Lancamento, versao: Envio['versao']): GravacaoConfirmada {
  const partes = partesDe(anterior);
  const mensagem = edicao.tipo === 'desfazer' ? `Divisão desfeita. ${compra.descricao} voltou para ${compra.responsavel}`
    : partes ? 'Divisão salva' : `${compra.descricao}: dividida com ${compra.divisao?.partes[1].nome}`;
  return { mensagem, reversao: { id, versao, compra, edicao: partes ? { tipo: 'dividir', partes } : { tipo: 'desfazer' } } };
}

export function encontrar(fatura: Fatura | undefined, id: string) {
  return fatura?.cartoes.flatMap(cartao => cartao.lancamentos).flatMap(item => item.itens ?? [item])
    .find(item => item.id === id);
}

function chegouAoDestino(compra: Lancamento, edicao: Edicao) {
  if (edicao.tipo === 'dividir') return mesmasPartes(partesDe(compra), edicao.partes);
  if (edicao.tipo === 'desfazer') return !compra.divisao;
  const chave = (nome?: string | null) => nome?.normalize('NFC').trim().toUpperCase();
  return 'nome' in edicao.escolha ? !compra.divisao && chave(compra.responsavel) === chave(edicao.escolha.nome)
    : compra.atribuicao?.responsavelId === edicao.escolha.responsavelId;
}
