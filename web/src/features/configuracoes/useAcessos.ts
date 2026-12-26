import { useEffect, useRef, useState } from 'react';
import { consultarAcessos, liberarAcesso, removerAcesso, type Acesso } from '../../shared/api/acessos';
import { PedidoRecusado } from '../../shared/api/cliente';
import type { Responsavel } from '../../shared/api/fatura';

const chave = (email: string) => email.trim().toLowerCase();

/** Lê e grava quem acessa os cartões de cada pessoa. Uma falha aqui não impede mover cartões. */
export function useAcessos(avisar: (mensagem: string) => void) {
  const [acessos, definirAcessos] = useState<Acesso[]>();
  const [falhou, definirFalhou] = useState(false);
  const contexto = useRef<AbortController>(undefined);

  useEffect(() => {
    const tela = new AbortController();
    contexto.current = tela;
    void ler(tela.signal);
    return () => tela.abort();
  }, []);

  /** Devolve a lista lida ou nada quando a leitura falha ou a tela já fechou. */
  async function ler(signal: AbortSignal) {
    try {
      const lidos = await consultarAcessos(signal);
      if (signal.aborted) return;
      definirAcessos(lidos);
      definirFalhou(false);
      return lidos;
    } catch {
      if (signal.aborted) return;
      definirAcessos(undefined);
      definirFalhou(true);
    }
  }

  /** Devolve o motivo quando o e-mail não foi liberado. */
  async function liberar({ id, nome }: Responsavel, email: string): Promise<string | undefined> {
    const signal = contexto.current!.signal;
    let recusa: PedidoRecusado | undefined;
    try {
      await liberarAcesso(id, email, signal);
    } catch (falha) {
      if (falha instanceof PedidoRecusado) recusa = falha;
    }
    if (signal.aborted) return;
    // Sem resposta, a gravação ainda pode ter acontecido. A lista mostra o que ficou salvo.
    const lidos = await ler(signal);
    if (signal.aborted) return;
    if (recusa) return recusa.campos.email?.[0] ?? recusa.detalhe ?? 'Não deu para liberar. Tente de novo.';
    if (!lidos) return 'Não deu para confirmar se foi liberado. Confira os acessos.';
    const salvo = lidos.find(acesso => acesso.responsavelId === id && acesso.email === chave(email));
    if (!salvo) return 'Não deu para liberar. Tente de novo.';
    avisar(`${salvo.email} vai acessar os cartões de ${nome} quando entrar`);
  }

  /** Devolve o motivo quando o acesso continua valendo. */
  async function remover(acesso: Acesso, { nome }: Responsavel): Promise<string | undefined> {
    const signal = contexto.current!.signal;
    let mudou = false;
    try {
      await removerAcesso(acesso, signal);
    } catch (falha) {
      mudou = falha instanceof PedidoRecusado && falha.status === 409;
    }
    if (signal.aborted) return;
    const lidos = await ler(signal);
    if (signal.aborted) return;
    if (!lidos) return 'Não deu para confirmar se o acesso foi tirado. Confira os acessos.';
    if (lidos.some(({ id }) => id === acesso.id))
      return mudou ? `${acesso.email} acabou de entrar no Finny. Tire o acesso de novo.` : `Não deu para tirar o acesso de ${acesso.email}. Tente de novo.`;
    avisar(`${acesso.email} não acessa mais os cartões de ${nome}`);
  }

  function tentarDeNovo() {
    definirFalhou(false);
    void ler(contexto.current!.signal);
  }

  return { acessos, falhou, liberar, remover, tentarDeNovo };
}
