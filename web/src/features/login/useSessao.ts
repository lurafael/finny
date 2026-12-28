import { useCallback, useEffect, useRef, useState } from 'react';
import { flushSync } from 'react-dom';
import { consultarSessao, escrever, ouvirSessaoPerdida, type Sessao } from '../../shared/api/cliente';

/** Só `autenticada` monta a área privada, e só a API leva a esse estado. */
export type Acesso =
  | { estado: 'verificando' | 'saindo' | 'indisponivel' | 'ausente' | 'expirada' }
  | { estado: 'autenticada'; expiraEm: string; papel: Sessao['papel']; nome: Sessao['nome']; email: Sessao['email'] };

const CANAL = 'finny.sessao';

export function useSessao() {
  const [acesso, definirAcesso] = useState<Acesso>({ estado: 'verificando' });
  const ultimaConsulta = useRef(0);
  const saindo = useRef(false);
  const canal = useRef<BroadcastChannel>(undefined);

  /** Desmonta a área privada, o que apaga os dados e cancela as chamadas, e só volta a montá-la se a API confirmar. */
  const confirmar = useCallback(async () => {
    if (saindo.current) return;
    definirAcesso({ estado: 'verificando' });
    await consultar(() => definirAcesso({ estado: 'indisponivel' }));
  }, []);

  /** Consulta sem esconder a tela. Uma falha de rede não diz que a sessão terminou. Devolve `false` quando ela acontece. */
  const revalidar = useCallback(async () => {
    let respondeu = true;
    if (!saindo.current) await consultar(() => { respondeu = false; });
    return respondeu;
  }, []);

  async function consultar(aoFalhar: () => void) {
    const consulta = ++ultimaConsulta.current;
    try {
      const sessao = await consultarSessao();
      if (consulta !== ultimaConsulta.current) return;
      definirAcesso(sessao.estado === 'autenticada' && sessao.expiraEm
        ? { estado: 'autenticada', expiraEm: sessao.expiraEm, papel: sessao.papel, nome: sessao.nome, email: sessao.email }
        : { estado: sessao.estado === 'expirada' ? 'expirada' : 'ausente' });
    } catch {
      if (consulta === ultimaConsulta.current) aoFalhar();
    }
  }

  const avisarOutrasAbas = () => canal.current?.postMessage('mudou');

  async function entrou() {
    avisarOutrasAbas();
    await confirmar();
  }

  async function sair() {
    // Até o servidor responder, nenhum outro evento pode remontar a área privada.
    saindo.current = true;
    ultimaConsulta.current++;
    definirAcesso({ estado: 'saindo' });
    // Se o pedido falhar, a consulta mostra se a sessão continua ativa. Nesse caso, a Geral volta com Sair disponível.
    await escrever('/api/auth/sair').catch(() => {});
    saindo.current = false;
    avisarOutrasAbas();
    await confirmar();
  }

  useEffect(() => {
    void confirmar();
    const pararDeOuvir = ouvirSessaoPerdida(() => void confirmar());
    canal.current = new BroadcastChannel(CANAL);
    // O aviso não traz dados nem vale como prova: a aba confere na API.
    canal.current.onmessage = () => void confirmar();

    const aoVoltar = () => { if (document.visibilityState === 'visible') void revalidar(); };
    // O histórico restaura a página como ela estava. Ela é guardada já sem dados e conferida na volta.
    const aoGuardar = (evento: PageTransitionEvent) => {
      if (evento.persisted) flushSync(() => definirAcesso({ estado: 'verificando' }));
    };
    const aoRestaurar = (evento: PageTransitionEvent) => { if (evento.persisted) void confirmar(); };
    document.addEventListener('visibilitychange', aoVoltar);
    window.addEventListener('pagehide', aoGuardar);
    window.addEventListener('pageshow', aoRestaurar);
    return () => {
      pararDeOuvir();
      canal.current?.close();
      document.removeEventListener('visibilitychange', aoVoltar);
      window.removeEventListener('pagehide', aoGuardar);
      window.removeEventListener('pageshow', aoRestaurar);
    };
  }, [confirmar, revalidar]);

  const expiraEm = acesso.estado === 'autenticada' ? acesso.expiraEm : undefined;
  useEffect(() => {
    if (!expiraEm) return;
    const restante = Date.parse(expiraEm) - Date.now();
    // O relógio do servidor decide. Se o deste aparelho estiver adiantado, a consulta se repete com folga.
    const conferencia = setTimeout(confirmar, restante > 0 ? restante + 1_000 : 30_000);
    return () => clearTimeout(conferencia);
  }, [expiraEm, confirmar]);

  return { acesso, confirmar, revalidar, entrou, sair };
}
