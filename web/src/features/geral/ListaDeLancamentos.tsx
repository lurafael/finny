import { useMemo, useRef, type RefObject } from 'react';
import type { Cartao, Criterios, Fatura, Revisao } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { CartaoDaFatura, contar, type AcoesDaFatura } from './CartaoDaFatura';
import { useRevisao } from './useRevisao';

/** Os lançamentos por cartão, com a busca e as categorias. Digitar atualiza só os controles. */
export function ListaDeLancamentos({ integral, responsavelId, acoes, contexto, aoConsultar, aoReler }: {
  /** A leitura sem busca nem categoria, da Geral ou da aba. */
  integral: Fatura;
  responsavelId?: string;
  acoes: AcoesDaFatura;
  contexto: RefObject<AbortController | undefined>;
  aoConsultar: (fatura: Fatura | undefined) => void;
  aoReler: (fatura: Fatura) => void;
}) {
  const { criterios, situacao, resultado, desatualizada, digitar, escolherCategoria, limpar, repetir } =
    useRevisao(integral, contexto, aoConsultar, aoReler, responsavelId);
  const campo = useRef<HTMLInputElement>(null);
  const { cartoes, revisao } = resultado?.fatura ?? integral;
  const filtro = resultado && `${resultado.criterios.categoria}:${resultado.criterios.busca}`;
  const acoesDaLista = useMemo(() => desatualizada ? { ...acoes, bloqueado: true } : acoes, [acoes, desatualizada]);

  // Depois de uma edição, as contagens novas já estão na fatura integral.
  const contagens = (desatualizada && integral.revisao) || revisao;
  const oculto = situacao === 'falha' || resultado
    ? alteracaoOculta(integral, situacao === 'falha' ? [] : cartoes, acoes) : undefined;

  function limparEVoltar() {
    limpar();
    campo.current?.focus();
  }

  return (
    <section className="revisao" aria-label="Lançamentos">
      <h2 className="visualmente-oculto">Lançamentos</h2>
      {revisao && <>
        <div className="categorias" role="group" aria-label="Categoria">
          {[{ chave: 'todos', nome: 'Todos', quantidade: contagens!.quantidadeTotal }, ...contagens!.categorias].map(({ chave, nome, quantidade }) => (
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
            <button className="tentar" type="button" onClick={() => { repetir(); campo.current?.focus(); }}>Tentar de novo</button>
            <button className="tentar" type="button" onClick={limparEVoltar}>Limpar filtros</button>
          </div>
        ) : (situacao === 'consultando' || resultado) && (
          <Situacao consultando={situacao === 'consultando'} revisao={revisao} criterios={criterios} limpar={limparEVoltar} />
        )}
        {oculto && <div className="aviso aviso-erro" role="alert">
          <div><strong>Não deu para concluir a alteração em {oculto.descricao}.</strong> O filtro esconde esse lançamento.</div>
          <button className="tentar" type="button" onClick={limparEVoltar}>Mostrar lançamento</button>
        </div>}
      </>}
      {situacao !== 'falha' && (
        <div className="lista-cartoes" aria-busy={situacao === 'consultando'}>
          {cartoes.map(cartao => <CartaoDaFatura key={cartao.id} cartao={cartao} acoes={acoesDaLista} filtro={filtro} />)}
        </div>
      )}
    </section>
  );
}

const lancamentosDe = (cartoes: Cartao[]) => cartoes.flatMap(cartao => cartao.lancamentos).flatMap(item => item.itens ?? [item]);

/** O aviso de uma alteração fica na linha dela. Com a linha fora da lista, o problema passaria despercebido. */
function alteracaoOculta(integral: Fatura, visiveis: Cartao[], { acompanhamentos, falha }: AcoesDaFatura) {
  const problemas = Object.values(acompanhamentos)
    // A falha de uma divisão já aparece acima de Totais.
    .filter(item => (item?.situacao === 'falha' && item.envio.edicao.tipo === 'atribuir') || item?.situacao === 'conflito' || item?.situacao === 'indeterminada')
    .map(item => item!.envio.id);
  if (falha) problemas.push(falha);
  if (!problemas.length) return undefined;
  const naLista = new Set(lancamentosDe(visiveis).map(item => item.id));
  return lancamentosDe(integral.cartoes).find(item => problemas.includes(item.id) && !naLista.has(item.id));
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
