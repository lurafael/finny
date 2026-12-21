import { useMemo, useRef, type RefObject } from 'react';
import type { Criterios, Fatura, Revisao } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { CartaoDaFatura, contar, type AcoesDaFatura } from './CartaoDaFatura';
import { useRevisao } from './useRevisao';

/** Os lançamentos por cartão, com a busca e as categorias. Digitar atualiza só os controles. */
export function ListaDeLancamentos({ integral, acoes, contexto, aoConsultar }: {
  integral: Fatura;
  acoes: AcoesDaFatura;
  contexto: RefObject<AbortController | undefined>;
  aoConsultar: (fatura: Fatura | undefined) => void;
}) {
  const { criterios, situacao, resultado, desatualizada, digitar, escolherCategoria, limpar, repetir } =
    useRevisao(integral, contexto, aoConsultar);
  const campo = useRef<HTMLInputElement>(null);
  const { cartoes, revisao } = resultado?.fatura ?? integral;
  const filtro = resultado && `${resultado.criterios.categoria}:${resultado.criterios.busca}`;
  const acoesDaLista = useMemo(() => desatualizada ? { ...acoes, bloqueado: true } : acoes, [acoes, desatualizada]);

  function limparEVoltar() {
    limpar();
    campo.current?.focus();
  }

  return (
    <section className="revisao" aria-label="Lançamentos">
      <h2 className="visualmente-oculto">Lançamentos</h2>
      {revisao && <>
        <div className="categorias" role="group" aria-label="Categoria">
          {[{ chave: 'todos', nome: 'Todos', quantidade: revisao.quantidadeTotal }, ...revisao.categorias].map(({ chave, nome, quantidade }) => (
            <button key={chave} type="button" aria-pressed={criterios.categoria === chave}
              onClick={() => escolherCategoria(chave)}>{nome} <span>{quantidade}</span></button>
          ))}
        </div>
        <div className="campo-busca">
          <IconeCanvas nome="buscar" />
          <input type="search" ref={campo} aria-label="Buscar por valor ou lançamento" placeholder="Buscar por valor ou lançamento"
            autoComplete="off" value={criterios.busca} onChange={evento => digitar(evento.target.value)} />
        </div>
        {situacao === 'falha' ? (
          <div className="aviso aviso-erro" role="alert">
            <div><strong>Não deu para buscar os lançamentos.</strong> A busca e a categoria continuam selecionadas.</div>
            <button className="tentar" type="button" onClick={repetir}>Tentar de novo</button>
            <button className="tentar" type="button" onClick={limparEVoltar}>Limpar filtros</button>
          </div>
        ) : (situacao === 'consultando' || resultado) && (
          <Situacao consultando={situacao === 'consultando'} revisao={revisao} criterios={criterios} limpar={limparEVoltar} />
        )}
      </>}
      {situacao !== 'falha' && (
        <div className="lista-cartoes" aria-busy={situacao === 'consultando'}>
          {cartoes.map(cartao => <CartaoDaFatura key={cartao.id} cartao={cartao} acoes={acoesDaLista} filtro={filtro} />)}
        </div>
      )}
    </section>
  );
}

function Situacao({ consultando, revisao, criterios: { busca, categoria }, limpar }: {
  consultando: boolean; revisao: Revisao; criterios: Criterios; limpar: () => void;
}) {
  const botao = <button className="tentar" type="button" onClick={limpar}>Limpar filtros</button>;
  if (consultando)
    return <div className="situacao-revisao"><p role="status"><span className="giro" aria-hidden="true" />Buscando lançamentos…</p>{botao}</div>;
  if (revisao.quantidadeVisivel === 0) {
    const nome = revisao.categorias.find(item => item.chave === categoria)?.nome;
    const procurado = [busca.trim() && `com “${busca.trim()}”`, nome && `em ${nome}`].filter(Boolean).join(' ');
    return (
      <div className="revisao-vazia">
        <div role="status"><strong>Nenhum lançamento encontrado</strong>
          <p>Nada {procurado} neste vencimento. O total da fatura não muda.</p></div>
        {botao}
      </div>
    );
  }
  return (
    <div className="situacao-revisao">
      <p role="status">Mostrando <strong>{revisao.quantidadeVisivel} de {contar(Number(revisao.quantidadeTotal))}</strong>
        {' '}· subtotal visível <strong>{revisao.subtotalVisivel.formatado}</strong></p>
      {botao}
    </div>
  );
}
