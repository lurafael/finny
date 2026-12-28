import '@fontsource-variable/inter';
import '@fontsource-variable/inter-tight';
import { createRoot } from 'react-dom/client';
import { BrowserRouter, Navigate, NavLink, Route, Routes } from 'react-router';
import { Configuracoes } from '../features/configuracoes/Configuracoes';
import { ConfiguracoesDaConvidada } from '../features/configuracoes/ConfiguracoesDaConvidada';
import { Geral } from '../features/geral/Geral';
import { ContaSemFatura } from '../features/login/ContaSemFatura';
import { Entrada } from '../features/login/Entrada';
import { useSessao } from '../features/login/useSessao';
import { IconeCanvas } from '../shared/ui/IconeCanvas';
import './style.css';

function AreaPrivada({ convidada, sair }: { convidada: boolean; sair: () => void }) {
  return (
    <BrowserRouter>
      <header className="topo">
        <div className="largura topo-conteudo">
          <div className="marca"><span><IconeCanvas nome="cartao" /></span> Finny</div>
          <nav aria-label="Principal"><NavLink to="/" end>{convidada ? 'Fatura' : 'Geral'}</NavLink>
            <NavLink to="/configuracoes">Configurações</NavLink></nav>
          <button className="tentar sair" type="button" onClick={sair}>Sair</button>
        </div>
      </header>
      <Routes>
        <Route path="/" element={<Geral convidada={convidada} />} />
        <Route path="/configuracoes" element={convidada ? <ConfiguracoesDaConvidada /> : <Configuracoes />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  );
}

function App() {
  const { acesso, confirmar, revalidar, entrou, sair } = useSessao();
  switch (acesso.estado) {
    case 'autenticada':
      if (acesso.papel !== 'adm' && !acesso.nome) return <ContaSemFatura email={acesso.email ?? 'outra conta'} verificar={revalidar} sair={sair} />;
      // Uma sessão nova recomeça a área privada, sem dados da anterior.
      return <AreaPrivada key={acesso.expiraEm} convidada={acesso.papel !== 'adm'} sair={sair} />;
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
