import type { EdicaoDeParcelas, Lancamento, Responsavel } from '../../shared/api/fatura';
import { centavosDe } from './divisao';
import type { Edicao } from './useAtribuicoes';

/** Uma edição que ainda pode valer para uma parcela ou para todas, com os textos que a descrevem. */
export interface EdicaoComAlcance {
  /** Para **Só esta parcela**. */
  individual: Edicao;
  /** Para **Todas as parcelas**. */
  serie: EdicaoDeParcelas;
  /** O cabeçalho do seletor de alcance. */
  acao: string;
  titulo: string;
  explicacao: string;
  verbo: string;
  /** Completa a contagem no aviso de sucesso, no singular e no plural. */
  resultado: [string, string];
}

export function atribuir(escolha: { responsavelId: string } | { nome: string }, nome: string): EdicaoComAlcance {
  return {
    individual: { tipo: 'atribuir', escolha }, serie: { acao: 'atribuir', ...escolha },
    acao: `Atribuir a ${nome}`, titulo: 'Atribuir todas as parcelas', explicacao: `Cada parcela passa inteira para ${nome}.`,
    verbo: 'Atribuir', resultado: [`parcela atribuída a ${nome}`, `parcelas atribuídas a ${nome}`],
  };
}

/** Metade para cada pessoa, no valor de cada parcela. */
export function dividirAoMeio(individual: Edicao & { tipo: 'dividir' }, pessoas: Responsavel[]): EdicaoComAlcance {
  const { primeiroResponsavelId, segundoResponsavelId } = individual.partes;
  const nome = nomeDe(pessoas, segundoResponsavelId);
  return {
    individual, serie: { acao: 'dividir', primeiroResponsavelId, segundoResponsavelId },
    acao: `Dividir com ${nome}`, titulo: 'Dividir todas as parcelas',
    explicacao: 'Metade de cada parcela para cada pessoa. O centavo ímpar fica com a primeira.',
    verbo: 'Dividir', resultado: [`parcela dividida com ${nome}`, `parcelas divididas com ${nome}`],
  };
}

/** A proporção escolhida nesta parcela, aplicada ao valor de cada uma. */
export function editarDivisao(individual: Edicao & { tipo: 'dividir' }, compra: Lancamento): EdicaoComAlcance {
  return {
    individual, serie: { acao: 'editarDivisao', ...individual.partes, valorDoLancamentoCentavos: centavosDe(compra.valor) },
    acao: 'Editar divisão', titulo: 'Editar a divisão de todas as parcelas',
    explicacao: 'A proporção escolhida vale para o valor de cada parcela.',
    verbo: 'Aplicar em', resultado: ['parcela com a nova divisão', 'parcelas com a nova divisão'],
  };
}

export function desfazerDivisao(): EdicaoComAlcance {
  return {
    individual: { tipo: 'desfazer' }, serie: { acao: 'desfazerDivisao' },
    acao: 'Desfazer divisão', titulo: 'Desfazer a divisão de todas as parcelas',
    explicacao: 'Cada parcela volta inteira para quem a tinha antes.',
    verbo: 'Desfazer em', resultado: ['parcela com a divisão desfeita', 'parcelas com a divisão desfeita'],
  };
}

export const contarParcelas = (quantidade: number) => `${quantidade} ${quantidade === 1 ? 'parcela' : 'parcelas'}`;

const nomeDe = (pessoas: Responsavel[], id: string) => pessoas.find(pessoa => pessoa.id === id)!.nome;
