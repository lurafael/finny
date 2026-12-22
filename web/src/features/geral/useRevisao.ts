import { useEffect, useRef, useState, type RefObject } from 'react';
import { consultarFatura, type Criterios, type Fatura } from '../../shared/api/fatura';

const SEM_FILTRO: Criterios = { busca: '', categoria: 'todos' };
const PAUSA_DA_DIGITACAO = 300;

interface Resultado {
  fatura: Fatura;
  criterios: Criterios;
  /** A leitura integral vigente quando a consulta começou. */
  integral: Fatura;
}

const temFiltro = ({ busca, categoria }: Criterios) => busca.trim() !== '' || categoria !== 'todos';

/**
 * Consulta a lista com os critérios da ADM. Um critério novo cancela a consulta anterior, e uma leitura integral
 * nova, que chega ao atualizar ou editar, repete a consulta atual. Com `responsavelId`, tudo vale para a aba dele.
 */
export function useRevisao(integral: Fatura, contexto: RefObject<AbortController | undefined>,
  aoConsultar: (fatura: Fatura | undefined) => void, aoReler: (fatura: Fatura) => void, responsavelId?: string) {
  const [criterios, definirCriterios] = useState(SEM_FILTRO);
  const [resultado, definirResultado] = useState<Resultado>();
  const [situacao, definirSituacao] = useState<'pronta' | 'consultando' | 'falha'>('pronta');
  const consulta = useRef<AbortController>(undefined);
  const pausa = useRef<ReturnType<typeof setTimeout>>(undefined);
  const digitando = useRef(false);

  function cancelar() {
    clearTimeout(pausa.current);
    consulta.current?.abort();
  }

  async function consultar(procurados: Criterios) {
    digitando.current = false;
    const tela = contexto.current;
    if (!tela) return;
    const atual = new AbortController();
    consulta.current = atual;
    const signal = AbortSignal.any([tela.signal, atual.signal]);
    try {
      const fatura = await consultarFatura(signal, { responsavelId, criterios: procurados });
      if (signal.aborted) return;
      definirResultado({ fatura, criterios: procurados, integral });
      definirSituacao('pronta');
      aoConsultar(fatura);
    } catch {
      if (!signal.aborted) definirSituacao('falha');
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
    const fatura = await consultarFatura(signal, { responsavelId }).catch(() => undefined);
    if (fatura && !signal.aborted) aoReler(fatura);
  }

  function limpar() {
    cancelar();
    digitando.current = false;
    definirCriterios(SEM_FILTRO);
    definirResultado(undefined);
    definirSituacao('pronta');
    aoConsultar(undefined);
    if (resultado) void reler();
  }

  function digitar(busca: string) {
    const novos = { ...criterios, busca };
    if (!temFiltro(novos)) limpar();
    else agendar(novos);
    definirCriterios(novos);
  }

  function escolherCategoria(categoria: Criterios['categoria']) {
    const novos = { ...criterios, categoria };
    if (!temFiltro(novos)) return limpar();
    definirCriterios(novos);
    iniciar(novos);
  }

  useEffect(() => {
    if (temFiltro(criterios)) (digitando.current ? agendar : iniciar)(criterios);
    return cancelar;
    // Os critérios têm o próprio caminho. Aqui só interessa a chegada de uma leitura integral.
  }, [integral]);

  return {
    criterios, situacao, resultado, digitar, escolherCategoria, limpar,
    repetir: () => iniciar(criterios),
    /** A lista na tela é anterior à última atualização ou edição. */
    desatualizada: resultado !== undefined && resultado.integral !== integral,
  };
}
