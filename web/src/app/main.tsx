import '@fontsource-variable/inter';
import '@fontsource-variable/inter-tight';
import { createRoot } from 'react-dom/client';
import { BrowserRouter, Route, Routes } from 'react-router';
import { Geral } from '../features/geral/Geral';
import { IconeCanvas } from '../shared/ui/IconeCanvas';
import './style.css';

function App() {
  return (
    <>
      <header className="topo">
        <div className="largura topo-conteudo">
          <div className="marca"><span><IconeCanvas nome="cartao" /></span> Finny</div>
          <nav aria-label="Principal"><a href="/" aria-current="page">Geral</a></nav>
        </div>
      </header>
      <BrowserRouter>
        <Routes><Route path="/" element={<Geral />} /></Routes>
      </BrowserRouter>
    </>
  );
}

createRoot(document.getElementById('root')!).render(<App />);
