import { useEffect, useRef, useState } from 'react';
import { abrirTentativa, concluirTentativa, consultarTentativa } from '../../shared/api/login';
import type { Aviso } from './AvisoDeEntrada';

const INTERVALO = 700;

/** Coordena a janela do Google. O resultado vem sempre da API, nunca da janela. */
export function useEntrada(aoEntrar: () => void) {
  const [esperando, definirEsperando] = useState(false);
  const [aviso, definirAviso] = useState<Aviso>();
  const emCurso = useRef<{ janela: Window | null }>(undefined);

  useEffect(() => () => { emCurso.current = undefined; }, []);

  async function entrar() {
    // A janela abre no próprio clique. Depois de uma espera, o navegador a bloquearia.
    const curso = { janela: window.open('', '_blank', 'popup,width=480,height=640') };
    emCurso.current = curso;
    definirEsperando(true);
    definirAviso(undefined);
    try {
      const tentativa = await abrirTentativa();
      if (curso.janela) curso.janela.location.href = tentativa.janela;
      while (emCurso.current === curso) {
        const estado = await consultarTentativa(tentativa.id);
        if (estado === 'autorizada') {
          await concluirTentativa(tentativa.id);
          aoEntrar();
          return;
        }
        if (estado === 'recusada') definirAviso('recusado');
        if (estado !== 'aguardando') break;
        await new Promise(resolver => setTimeout(resolver, INTERVALO));
      }
    } finally {
      curso.janela?.close();
      if (emCurso.current === curso) definirEsperando(false);
    }
  }

  return { esperando, aviso, entrar };
}
