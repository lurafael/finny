import { useEffect, useRef, useState } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { consultarCartoes, gravarLimites, vincularCartao, type CartaoConfigurado, type CartoesConfigurados, type PedidoDeLimites } from '../../shared/api/configuracoes';
import type { Responsavel } from '../../shared/api/fatura';
import type { Destino } from './FaixaDoCartao';

/** Lê o catálogo e grava um vínculo ou os limites de uma pessoa por vez. A tela só muda com o estado que o servidor confirmou. */
export function useCartoes() {
  const [catalogo, definirCatalogo] = useState<CartoesConfigurados>();
  const [falhou, definirFalhou] = useState(false);
  const [movendo, definirMovendo] = useState<string>();
  const [recusa, definirRecusa] = useState<{ titulo: string; motivo: string }>();
  const [confirmado, definirConfirmado] = useState<{ cartaoId?: string; mensagem: string }>();
  const contexto = useRef<AbortController>(undefined);

  useEffect(() => {
    const tela = new AbortController();
    contexto.current = tela;
    void ler(tela.signal);
    return () => tela.abort();
  }, []);

  /** Devolve o catálogo lido ou nada quando a leitura falha ou a tela já fechou. */
  async function ler(signal: AbortSignal) {
    try {
      const lido = await consultarCartoes(signal);
      if (signal.aborted) return;
      definirCatalogo(lido);
      definirFalhou(false);
      return lido;
    } catch {
      if (!signal.aborted) definirFalhou(true);
    }
  }

  function tentarDeNovo() {
    definirFalhou(false);
    definirCatalogo(undefined);
    definirRecusa(undefined);
    void ler(contexto.current!.signal);
  }

  async function mover(cartao: CartaoConfigurado, { id, nome }: Destino) {
    const signal = contexto.current!.signal;
    definirMovendo(cartao.id);
    definirRecusa(undefined);
    definirConfirmado(undefined);
    let erro: unknown;
    try {
      await vincularCartao({ cartaoId: cartao.id, responsavelId: id, versaoEsperada: cartao.versao }, signal);
    } catch (falha) {
      erro = falha;
    }
    if (signal.aborted) return;
    // Sem resposta, a gravação ainda pode ter acontecido. O catálogo mostra o que ficou salvo.
    const lido = await ler(signal);
    if (signal.aborted) return;
    definirMovendo(undefined);
    if (!lido) return;
    const atual = vinculoDe(lido, cartao.id);
    const mudouEmOutraTela = atual !== cartao.responsavelId || (erro instanceof PedidoRecusado && erro.status === 409);
    if (atual === id)
      definirConfirmado({ cartaoId: cartao.id, mensagem: id === null ? `${cartao.nome} ficou sem responsável` : `${cartao.nome} agora é de ${nome}` });
    else definirRecusa({ titulo: `Não deu para mover ${cartao.nome}.`, motivo: mudouEmOutraTela
      ? 'O vínculo mudou em outra tela. Confira onde o cartão está agora.' : 'O vínculo continua como estava. Tente de novo.' });
  }

  /**
   * Devolve os limites atuais quando eles mudaram em outra janela, sem gravar. Rejeita sem mudar a tela quando o servidor
   * recusa os valores ou não responde. Nos outros casos, a janela já pode fechar.
   */
  async function limitar({ id, nome }: Responsavel, pedido: PedidoDeLimites) {
    const signal = contexto.current!.signal;
    definirRecusa(undefined);
    definirConfirmado(undefined);
    let conflito = false;
    try {
      await gravarLimites(id, pedido, signal);
    } catch (falha) {
      if (signal.aborted) return;
      if (!(falha instanceof PedidoRecusado && falha.status === 409)) throw falha;
      conflito = true;
    }
    const lido = await ler(signal);
    if (signal.aborted) return;
    if (!conflito) {
      definirConfirmado({ mensagem: `${nome} atualizado` });
      return;
    }
    const atuais = lido?.responsaveis.find(coluna => coluna.responsavel.id === id)?.limites;
    if (lido && !atuais) definirRecusa({ titulo: `Não deu para salvar os limites de ${nome}.`,
      motivo: 'O cartão mudou de responsável em outra tela. Só quem tem cartão vinculado tem limite.' });
    return atuais ?? undefined;
  }

  return { catalogo, falhou, movendo, recusa, confirmado, tentarDeNovo, mover, limitar, reler: () => void ler(contexto.current!.signal),
    avisar: (mensagem: string) => definirConfirmado({ mensagem }), fecharConfirmado: () => definirConfirmado(undefined) };
}

/** O responsável do cartão no catálogo. Indefinido quando o cartão não está nele. */
const vinculoDe = ({ semResponsavel, responsaveis }: CartoesConfigurados, cartaoId: string) =>
  [...semResponsavel, ...responsaveis.flatMap(coluna => coluna.cartoes)].find(cartao => cartao.id === cartaoId)?.responsavelId;
