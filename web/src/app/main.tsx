import '@fontsource-variable/inter';
import '@fontsource-variable/inter-tight';
import { createRoot } from 'react-dom/client';
import { BrowserRouter, Route, Routes } from 'react-router';
import { Geral } from '../features/geral/Geral';
import { Entrada } from '../features/login/Entrada';
import { useSessao } from '../features/login/useSessao';
import { IconeCanvas } from '../shared/ui/IconeCanvas';
import './style.css';

function AreaPrivada({ sair }: { sair: () => void }) {
  return (
    <>
      <header className="topo">
        <div className="largura topo-conteudo">
          <div className="marca"><span><IconeCanvas nome="cartao" /></span> Finny</div>
          <nav aria-label="Principal"><a href="/" aria-current="page">Geral</a></nav>
          <button className="tentar sair" type="button" onClick={sair}>Sair</button>
        </div>
      </header>
      <BrowserRouter>
        <Routes><Route path="/" element={<Geral />} /></Routes>
      </BrowserRouter>
    </>
  );
}

function App() {
  const { acesso, confirmar, entrou, sair } = useSessao();
  switch (acesso.estado) {
    case 'autenticada':
      // Uma sessão nova recomeça a área privada, sem dados da anterior.
      return <AreaPrivada key={acesso.expiraEm} sair={sair} />;
    case 'verificando':
      return <main className="largura conferindo" role="status">Conferindo seu acesso…</main>;
    case 'saindo':
      return <main className="largura conferindo" role="status">Saindo…</main>;
    case 'indisponivel':
      return (
        <main className="largura conferindo">
          <section className="aviso aviso-erro" role="alert">
            <div><strong>Não deu para conferir seu acesso.</strong></div>
            <button className="tentar" type="button" onClick={confirmar}>Tentar de novo</button>
          </section>
        </main>
      );
    case 'expirada':
      return <Entrada key="expirada" aoEntrar={entrou} avisoInicial="expirado" />;
    case 'ausente':
      return <Entrada key="ausente" aoEntrar={entrou} />;
  }
}

createRoot(document.getElementById('root')!).render(<App />);
