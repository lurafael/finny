import type { Lancamento } from '../../shared/api/fatura';
import type { AcoesDaFatura } from './CartaoDaFatura';

type Alteracoes = Pick<AcoesDaFatura, 'acompanhamentos' | 'falha' | 'tipoAConferir'>;

/** A gravação falhou, encontrou outra versão ou ficou sem resposta. */
function alteracaoAConferir({ id }: Lancamento, { acompanhamentos, falha, tipoAConferir }: Alteracoes) {
  const situacao = acompanhamentos[id]?.situacao;
  return falha === id || tipoAConferir === id || (situacao !== undefined && situacao !== 'salvando');
}

/** O que precisa da atenção da ADM mesmo com o cartão fechado ou depois do corte da lista. */
export function sinaisDe(lancamentos: Lancamento[], acoes: Alteracoes) {
  return {
    estornos: lancamentos.filter(item => item.pendente).length,
    alteracoes: lancamentos.flatMap(item => item.itens ?? [item]).filter(item => alteracaoAConferir(item, acoes)).length,
  };
}

export function temSinal(lancamento: Lancamento, acoes: Alteracoes) {
  const { estornos, alteracoes } = sinaisDe([lancamento], acoes);
  return estornos + alteracoes > 0;
}
