import { useEffect, useRef, useState } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { consultarCartoes, vincularCartao, type CartaoConfigurado, type CartoesConfigurados } from '../../shared/api/configuracoes';
import type { Destino } from './FaixaDoCartao';

/** Lê o catálogo e grava um vínculo por vez. A tela só muda o cartão de lugar com o estado que o servidor confirmou. */
export function useCartoes() {
  const [catalogo, definirCatalogo] = useState<CartoesConfigurados>();
  const [falhou, definirFalhou] = useState(false);
  const [movendo, definirMovendo] = useState<string>();
  const [recusa, definirRecusa] = useState<{ nome: string; motivo: string }>();
  const [confirmado, definirConfirmado] = useState<{ cartaoId: string; mensagem: string }>();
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
    else definirRecusa({ nome: cartao.nome, motivo: mudouEmOutraTela
      ? 'O vínculo mudou em outra tela. Confira onde o cartão está agora.' : 'O vínculo continua como estava. Tente de novo.' });
  }

  return { catalogo, falhou, movendo, recusa, confirmado, tentarDeNovo, mover, fecharConfirmado: () => definirConfirmado(undefined) };
}

/** O responsável do cartão no catálogo. Indefinido quando o cartão não está nele. */
const vinculoDe = ({ semResponsavel, responsaveis }: CartoesConfigurados, cartaoId: string) =>
  [...semResponsavel, ...responsaveis.flatMap(coluna => coluna.cartoes)].find(cartao => cartao.id === cartaoId)?.responsavelId;
