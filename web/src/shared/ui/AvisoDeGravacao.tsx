import { useEffect, useState, type ReactNode } from 'react';

const DURACAO_DO_AVISO = 9_000;

/** Uma gravação confirmada, com a ação opcional para voltar atrás. O tempo para enquanto a pessoa está no aviso. */
export function AvisoDeGravacao({ mensagem, fechar, children }: { mensagem: string; fechar: () => void; children?: ReactNode }) {
  const [pausado, definirPausado] = useState(false);
  useEffect(() => {
    if (pausado) return;
    const espera = setTimeout(fechar, DURACAO_DO_AVISO);
    return () => clearTimeout(espera);
    // `fechar` muda a cada renderização, e reiniciar a contagem por isso prolongaria o aviso.
  }, [pausado]);

  return (
    <div className="aviso-gravacao" role="status" onPointerEnter={() => definirPausado(true)} onPointerLeave={() => definirPausado(false)}
      onFocus={() => definirPausado(true)} onBlur={() => definirPausado(false)}>
      <span className="gravado" aria-hidden="true">
        <svg className="icone-canvas" viewBox="0 0 24 24"><path d="M5 12l5 5 9-10" /></svg></span>
      <span>{mensagem}</span>
      {children}
    </div>
  );
}
