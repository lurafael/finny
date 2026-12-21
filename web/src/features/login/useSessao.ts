import { useCallback, useEffect, useRef, useState } from 'react';
import { consultarSessao, ouvirSessaoPerdida } from '../../shared/api/cliente';

/** Só `autenticada` monta a área privada, e só a API leva a esse estado. */
export type Acesso =
  | { estado: 'verificando' | 'indisponivel' | 'ausente' | 'expirada' }
  | { estado: 'autenticada'; expiraEm: string };

export function useSessao() {
  const [acesso, definirAcesso] = useState<Acesso>({ estado: 'verificando' });
  const ultimaConsulta = useRef(0);

  const confirmar = useCallback(async () => {
    const consulta = ++ultimaConsulta.current;
    definirAcesso({ estado: 'verificando' });
    let novo: Acesso;
    try {
      const sessao = await consultarSessao();
      novo = sessao.estado === 'autenticada' && sessao.expiraEm
        ? { estado: 'autenticada', expiraEm: sessao.expiraEm }
        : { estado: sessao.estado === 'expirada' ? 'expirada' : 'ausente' };
    } catch {
      novo = { estado: 'indisponivel' };
    }
    if (consulta === ultimaConsulta.current) definirAcesso(novo);
  }, []);

  useEffect(() => {
    void confirmar();
    return ouvirSessaoPerdida(() => void confirmar());
  }, [confirmar]);

  return { acesso, confirmar };
}
