import { useEffect, useRef } from 'react';
import { AvisoDeEntrada, type Aviso } from './AvisoDeEntrada';
import { PilhaDeCartoes } from './PilhaDeCartoes';
import { useEntrada } from './useEntrada';
import './login.css';

function LogoGoogle() {
  return (
    <svg className="logo-google" viewBox="0 0 48 48" aria-hidden="true">
      <path fill="#EA4335" d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z" />
      <path fill="#4285F4" d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z" />
      <path fill="#FBBC05" d="M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z" />
      <path fill="#34A853" d="M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z" />
    </svg>
  );
}

export function Entrada({ aoEntrar, avisoInicial }: { aoEntrar: () => void; avisoInicial?: Aviso }) {
  const { esperando, aviso, entrar, cancelar } = useEntrada(aoEntrar, avisoInicial);
  const acao = useRef<HTMLButtonElement>(null);
  const esperava = useRef(false);

  // O botão da entrada fica indisponível na espera. Ao terminar, o foco do teclado volta para ele.
  useEffect(() => {
    if (esperava.current && !esperando) acao.current?.focus();
    esperava.current = esperando;
  }, [esperando]);

  return (
    <main className="tela-entrada">
      <section className="largura entrada" aria-labelledby="entrada-titulo">
        <div>
          <h1 id="entrada-titulo">Quanto deu a fatura?</h1>
          <p>Entre para ver o total do mês e a parte de cada um.</p>
          {aviso && <AvisoDeEntrada aviso={aviso} />}
          <div className="entrada-acao">
            <button ref={acao} className="botao-google" type="button" onClick={entrar} disabled={esperando} aria-busy={esperando}>
              {esperando ? <><span className="giro" aria-hidden="true" />Aguardando o Google…</> : <><LogoGoogle />Entrar com o Google</>}
            </button>
            {esperando && <p role="status">Termine na janela que abriu.{' '}
              <button className="entrada-link" type="button" onClick={cancelar} autoFocus>Cancelar</button>
            </p>}
          </div>
        </div>
        <PilhaDeCartoes />
      </section>
    </main>
  );
}
