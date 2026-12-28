import { useEffect, useRef, useState } from 'react';
import { consultarAcessos, esquecerConta, liberarAcesso, removerAcesso, type Acesso, type ContaQueEntrou, type QuemAcessa } from '../../shared/api/acessos';
import { PedidoRecusado } from '../../shared/api/cliente';
import type { Responsavel } from '../../shared/api/fatura';

const chave = (email: string) => email.trim().toLowerCase();

/** Lê e grava quem acessa os cartões de cada pessoa. Uma falha aqui não impede mover cartões. */
export function useAcessos(avisar: (mensagem: string) => void) {
  const [quemAcessa, definirQuemAcessa] = useState<QuemAcessa>();
  const [falhou, definirFalhou] = useState(false);
  const contexto = useRef<AbortController>(undefined);
  const leituras = useRef(0);

  useEffect(() => {
    const tela = new AbortController();
    contexto.current = tela;
    void ler(tela.signal);
    return () => tela.abort();
  }, []);

  /** Devolve a lista lida ou nada quando a leitura falha ou a tela já fechou. */
  async function ler(signal: AbortSignal) {
    leituras.current++;
    try {
      const lidos = await consultarAcessos(signal);
      if (signal.aborted) return;
      definirQuemAcessa(lidos);
      definirFalhou(false);
      return lidos;
    } catch {
      if (signal.aborted) return;
      definirQuemAcessa(undefined);
      definirFalhou(true);
    }
  }

  /** Procura quem entrou depois que a tela abriu. Uma falha mantém a lista atual, e uma leitura mais nova vale no lugar desta. */
  async function atualizar() {
    const signal = contexto.current!.signal;
    const vez = leituras.current;
    const lidos = await consultarAcessos(signal).catch(() => undefined);
    if (lidos && !signal.aborted && vez === leituras.current) definirQuemAcessa(lidos);
  }

  /** Devolve o motivo quando o e-mail não foi liberado. */
  async function liberar({ id, nome }: Responsavel, email: string, escolhida?: ContaQueEntrou): Promise<string | undefined> {
    const signal = contexto.current!.signal;
    let recusa: PedidoRecusado | undefined;
    try {
      await liberarAcesso(id, email, escolhida?.id, signal);
    } catch (falha) {
      if (falha instanceof PedidoRecusado) recusa = falha;
    }
    if (signal.aborted) return;
    // Sem resposta, a gravação ainda pode ter acontecido. A lista mostra o que ficou salvo.
    const lidos = await ler(signal);
    if (signal.aborted) return;
    if (recusa) return recusa.campos.email?.[0] ?? recusa.detalhe ?? 'Não deu para liberar. Tente de novo.';
    if (!lidos) return 'Não deu para confirmar se foi liberado. Confira os acessos.';
    const salvo = lidos.liberados.find(acesso => acesso.responsavelId === id && acesso.email === chave(email));
    if (!salvo) return 'Não deu para liberar. Tente de novo.';
    avisar(salvo.jaEntrou ? `${salvo.email} já acessa os cartões de ${nome}` : `${salvo.email} vai acessar os cartões de ${nome} quando entrar`);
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
    if (lidos.liberados.some(({ id }) => id === acesso.id))
      return mudou ? `${acesso.email} acabou de entrar no Finny. Tire o acesso de novo.` : `Não deu para tirar o acesso de ${acesso.email}. Tente de novo.`;
    avisar(`${acesso.email} não acessa mais os cartões de ${nome}`);
  }

  /** Devolve o motivo quando a conta continua na lista. */
  async function esquecer(conta: ContaQueEntrou): Promise<string | undefined> {
    const signal = contexto.current!.signal;
    await esquecerConta(conta, signal).catch(() => {});
    if (signal.aborted) return;
    const lidos = await ler(signal);
    if (signal.aborted) return;
    if (!lidos) return 'Não deu para confirmar se o e-mail saiu da lista. Confira os acessos.';
    if (lidos.entraram.some(({ id }) => id === conta.id)) return `Não deu para tirar ${conta.email} da lista. Tente de novo.`;
    avisar(`${conta.email} saiu da lista`);
  }

  function tentarDeNovo() {
    definirFalhou(false);
    void ler(contexto.current!.signal);
  }

  return { quemAcessa, falhou, liberar, remover, esquecer, atualizar, tentarDeNovo };
}
