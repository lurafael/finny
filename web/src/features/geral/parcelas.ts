import type { EdicaoDeParcelas, Responsavel } from '../../shared/api/fatura';
import type { Edicao } from './useAtribuicoes';

/** Uma edição que pode valer para uma parcela ou para todas, com os textos que a descrevem. */
export interface EdicaoComAlcance {
  /** Para **Só esta parcela**. */
  individual: Edicao;
  /** Para **Todas as parcelas**. */
  serie: EdicaoDeParcelas;
  acao: string;
  /** Completa a contagem no aviso de sucesso, no singular e no plural. */
  resultado: [string, string];
}

export function atribuir(escolha: { responsavelId: string } | { nome: string }, nome: string): EdicaoComAlcance {
  return {
    individual: { tipo: 'atribuir', escolha }, serie: { acao: 'atribuir', ...escolha }, acao: `Atribuir a ${nome}`,
    resultado: [`parcela atribuída a ${nome}`, `parcelas atribuídas a ${nome}`],
  };
}

/** Metade para cada pessoa, no valor de cada parcela. */
export function dividirAoMeio(individual: Edicao & { tipo: 'dividir' }, pessoas: Responsavel[]): EdicaoComAlcance {
  const { primeiroResponsavelId, segundoResponsavelId } = individual.partes;
  const { nome } = pessoas.find(pessoa => pessoa.id === segundoResponsavelId)!;
  return {
    individual, serie: { acao: 'dividir', primeiroResponsavelId, segundoResponsavelId }, acao: `Dividir com ${nome}`,
    resultado: [`parcela dividida com ${nome}`, `parcelas divididas com ${nome}`],
  };
}

export const desfazerDivisao: EdicaoComAlcance = {
  individual: { tipo: 'desfazer' }, serie: { acao: 'desfazerDivisao' }, acao: 'Desfazer divisão',
  resultado: ['parcela com a divisão desfeita', 'parcelas com a divisão desfeita'],
};

export const contarParcelas = (quantidade: number) => `${quantidade} ${quantidade === 1 ? 'parcela' : 'parcelas'}`;
