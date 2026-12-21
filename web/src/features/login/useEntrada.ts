import { useEffect, useRef, useState } from 'react';
import { abrirTentativa, cancelarTentativa, concluirTentativa, consultarTentativa, encerrarSessao } from '../../shared/api/login';
import type { Aviso } from './AvisoDeEntrada';

const INTERVALO = 700;

type Tentativa = { janela: Window; id?: string; conclusao?: Promise<void> };

/** Coordena a janela do Google. O resultado vem sempre da API, nunca da janela. */
export function useEntrada(aoEntrar: () => void, avisoInicial?: Aviso) {
  const [esperando, definirEsperando] = useState(false);
  const [aviso, definirAviso] = useState(avisoInicial);
  const atual = useRef<Tentativa>(undefined);

  useEffect(() => () => {
    atual.current?.janela.close();
    atual.current = undefined;
  }, []);

  async function entrar() {
    // A janela abre no próprio clique. Depois de uma espera, o navegador a bloquearia.
    const janela = window.open('', '_blank', 'popup,width=480,height=640');
    if (!janela) return definirAviso('falha');
    const tentativa: Tentativa = { janela };
    atual.current = tentativa;
    definirAviso(undefined);
    definirEsperando(true);

    const resultado = await acompanhar(tentativa).catch(() => 'falha' as const);
    janela.close();
    if (atual.current !== tentativa) return;
    atual.current = undefined;
    definirEsperando(false);
    if (resultado === 'entrou') aoEntrar();
    else definirAviso(resultado);
  }

  async function acompanhar(tentativa: Tentativa): Promise<Aviso | 'entrou'> {
    const { id, janela: endereco, expiraEm } = await abrirTentativa();
    tentativa.id = id;
    if (atual.current !== tentativa) {
      await cancelarTentativa(id);
      return 'cancelado';
    }
    tentativa.janela.location.href = endereco;

    const prazo = Date.parse(expiraEm);
    while (atual.current === tentativa) {
      // Lido antes da consulta: a janela também fecha sozinha depois que o servidor processa o retorno.
      const fechada = tentativa.janela.closed;
      try {
        let estado = await consultarTentativa(id);
        if (atual.current !== tentativa) break;
        if (estado === 'aguardando' && fechada) estado = await cancelarTentativa(id);
        switch (estado) {
          case 'autorizada':
            tentativa.conclusao = concluirTentativa(id);
            await tentativa.conclusao;
            return 'entrou';
          case 'concluida': return 'entrou';
          case 'recusada': return 'recusado';
          case 'cancelada': return 'cancelado';
          case 'falha': return 'falha';
        }
      } catch (erro) {
        // O fetch lança TypeError quando a rede cai. A tentativa continua valendo até o prazo.
        if (!(erro instanceof TypeError) || Date.now() >= prazo) return 'falha';
      }
      await new Promise(resolver => setTimeout(resolver, INTERVALO));
    }
    return 'cancelado';
  }

  async function cancelar() {
    const tentativa = atual.current;
    if (!tentativa) return;
    atual.current = undefined;
    tentativa.janela.close();
    definirEsperando(false);
    definirAviso('cancelado');
    if (!tentativa.id) return;
    // Se a rede falhar, a tentativa vence no servidor. Só esta aba poderia concluí-la.
    const estado = await cancelarTentativa(tentativa.id).catch(() => undefined);
    // A conclusão pode ter chegado ao servidor antes do cancelamento. A sessão que ela abriu é encerrada.
    const concluiu = await tentativa.conclusao?.then(() => true, () => false);
    // Se nem a saída funcionar, a tela mostra o acesso que o servidor confirmar.
    if (concluiu || estado === 'concluida') await encerrarSessao().catch(aoEntrar);
  }

  return { esperando, aviso, entrar, cancelar };
}
