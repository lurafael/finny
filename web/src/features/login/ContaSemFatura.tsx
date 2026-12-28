import { useEffect, useRef, useState } from 'react';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import './login.css';

/**
 * O que vê uma conta que não é a ADM. `nome` diz de quem são os cartões liberados e fica vazio quando não há nenhum. A fatura
 * da pessoa chega na S2 da Spec 09.
 */
export function ContaSemFatura({ email, nome, verificar, sair }: {
  email: string;
  nome?: string;
  /** Confere o acesso no servidor. Devolve `false` quando ele não responde. */
  verificar: () => Promise<boolean>;
  sair: () => void;
}) {
  const [verificando, definirVerificando] = useState(false);
  const [falhou, definirFalhou] = useState(false);
  const acao = useRef<HTMLButtonElement>(null);
  const verificava = useRef(false);

  // O botão fica indisponível na espera. Ao terminar, o foco do teclado volta para ele.
  useEffect(() => {
    if (verificava.current && !verificando) acao.current?.focus();
    verificava.current = verificando;
  }, [verificando]);

  async function verificarDeNovo() {
    definirVerificando(true);
    definirFalhou(!await verificar());
    definirVerificando(false);
  }

  return (
    <>
      <header className="topo">
        <div className="largura topo-conteudo"><div className="marca"><span><IconeCanvas nome="cartao" /></span> Finny</div></div>
      </header>
      <main className="largura">
        <section className="painel conta-sem-fatura">
          <h1>{nome ? 'Seu acesso está liberado' : 'Nenhum cartão liberado para você'}</h1>
          <p>Você entrou com {email}. {nome ? `Os cartões de ${nome} vão aparecer aqui em breve.`
            : 'Peça a quem cuida dos cartões para liberar esse e-mail.'}</p>
          {falhou && <p className="erro-do-campo" role="alert"><IconeCanvas nome="erro" />Não deu para verificar. Confira a internet e tente de novo.</p>}
          <div>
            <button ref={acao} className="novo-botao" type="button" disabled={verificando} aria-busy={verificando} onClick={() => void verificarDeNovo()}>
              {verificando ? <><span className="giro" aria-hidden="true" />Verificando…</> : 'Verificar de novo'}</button>
            <button className="novo-botao outra-conta" type="button" onClick={sair}>Usar outra conta</button>
          </div>
        </section>
      </main>
    </>
  );
}
