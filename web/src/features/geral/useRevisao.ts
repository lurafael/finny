import { useEffect, useRef, useState, type RefObject } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { consultarFatura, type Criterios, type Fatura, type Origem } from '../../shared/api/fatura';
import { origensDe } from './gastos';
import { mesmaSelecao, selecaoDe } from './recorte';

const SEM_FILTRO: Criterios = { busca: '', categoria: 'todos', origem: 'tudo' };
/** A chave do filtro que mostra só o que está fora do total. */
export const OCULTOS = 'ocultos';
const PAUSA_DA_DIGITACAO = 300;

interface Resultado {
  fatura: Fatura;
  criterios: Criterios;
  /** A leitura integral vigente quando a consulta começou. */
  integral: Fatura;
}

export const temFiltro = ({ busca, categoria, origem }: Criterios) => busca.trim() !== '' || categoria !== 'todos' || origem !== 'tudo';

/**
 * Consulta a lista com os critérios da ADM. Um critério novo cancela a consulta anterior, e uma leitura integral
 * nova, que chega ao atualizar, editar ou trocar os cartões, repete a consulta atual. A busca acontece no recorte da
 * leitura integral. `aoPerderRecorte` avisa que o servidor não o reconhece mais.
 */
export function useRevisao(integral: Fatura, contexto: RefObject<AbortController | undefined>,
  aoConsultar: (fatura: Fatura | undefined) => void, aoReler: (fatura: Fatura) => void, aoPerderRecorte: () => void, responsavelId?: string, mes?: string) {
  const [criterios, definirCriterios] = useState(SEM_FILTRO);
  const [ultimo, definirResultado] = useState<Resultado>();
  const [relendoIntegral, definirRelendoIntegral] = useState(false);
  const [situacao, definirSituacao] = useState<'pronta' | 'consultando' | 'falha'>('pronta');
  const cartoes = selecaoDe(integral);
  // O resultado de outra seleção não pode aparecer junto do resumo atual.
  const resultado = ultimo && mesmaSelecao(selecaoDe(ultimo.fatura), cartoes) ? ultimo : undefined;
  const consulta = useRef<AbortController>(undefined);
  const pausa = useRef<ReturnType<typeof setTimeout>>(undefined);
  const digitando = useRef(false);

  function cancelar() {
    clearTimeout(pausa.current);
    consulta.current?.abort();
    definirRelendoIntegral(false);
  }

  async function consultar(procurados: Criterios) {
    digitando.current = false;
    const tela = contexto.current;
    if (!tela) return;
    const atual = new AbortController();
    consulta.current = atual;
    const signal = AbortSignal.any([tela.signal, atual.signal]);
    try {
      const fatura = await consultarFatura(signal, { mes, responsavelId, cartoes, criterios: procurados });
      if (signal.aborted) return;
      definirResultado({ fatura, criterios: procurados, integral });
      definirSituacao('pronta');
      aoConsultar(fatura);
    } catch (erro) {
      if (signal.aborted) return;
      definirSituacao('falha');
      if (erro instanceof PedidoRecusado && (erro.status === 400 || erro.status === 404)) aoPerderRecorte();
    }
  }

  function iniciar(procurados: Criterios) {
    cancelar();
    definirSituacao('consultando');
    void consultar(procurados);
  }

  function agendar(procurados: Criterios) {
    cancelar();
    digitando.current = true;
    definirSituacao('consultando');
    pausa.current = setTimeout(() => void consultar(procurados), PAUSA_DA_DIGITACAO);
  }

  /** A lista integral guardada volta na hora, mas pode ser anterior à da busca. Por isso é lida de novo. */
  async function reler() {
    const tela = contexto.current;
    if (!tela) return;
    const atual = new AbortController();
    consulta.current = atual;
    const signal = AbortSignal.any([tela.signal, atual.signal]);
    definirRelendoIntegral(true);
    const fatura = await consultarFatura(signal, { mes, responsavelId, cartoes }).catch(() => undefined);
    if (signal.aborted) return;
    if (fatura) aoReler(fatura);
    definirRelendoIntegral(false);
  }

  function limpar() {
    cancelar();
    digitando.current = false;
    definirCriterios(SEM_FILTRO);
    definirResultado(undefined);
    definirSituacao('pronta');
    aoConsultar(undefined);
    if (ultimo) void reler();
  }

  function digitar(busca: string) {
    const novos = { ...criterios, busca };
    if (!temFiltro(novos)) limpar();
    else agendar(novos);
    definirCriterios(novos);
  }

  const escolherCategoria = (categoria: Criterios['categoria']) => escolher({ ...criterios, categoria });
  const escolherOrigem = (origem: Origem) => escolher({ ...criterios, origem });

  function escolher(novos: Criterios) {
    if (!temFiltro(novos)) return limpar();
    definirCriterios(novos);
    iniciar(novos);
  }

  useEffect(() => {
    // A escolha que some da tela não pode continuar filtrando: a origem sem gasto na Geral e Ocultos sem nenhum oculto.
    const origem = origensDe(integral, responsavelId).some(([chave]) => chave === criterios.origem) ? criterios.origem : 'tudo';
    const semOcultos = !integral.revisao?.categorias.some(item => item.chave === OCULTOS);
    const categoria = criterios.categoria === OCULTOS && semOcultos ? 'todos' : criterios.categoria;
    if (origem !== criterios.origem || categoria !== criterios.categoria) escolher({ ...criterios, origem, categoria });
    else if (temFiltro(criterios)) (digitando.current ? agendar : iniciar)(criterios);
    return cancelar;
    // Os critérios têm o próprio caminho. Aqui só interessa a chegada de uma leitura integral.
  }, [integral]);

  return {
    criterios, situacao, resultado, relendoIntegral, digitar, escolherCategoria, escolherOrigem, limpar,
    repetir: () => iniciar(criterios),
    /** A lista na tela é anterior à última atualização ou edição. */
    desatualizada: resultado !== undefined && resultado.integral !== integral,
  };
}
