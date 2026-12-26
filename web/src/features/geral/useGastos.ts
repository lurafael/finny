import { useState, type RefObject } from 'react';
import { cadastrarGasto, removerGasto, restaurarGasto, type CadastroDeGasto, type Fatura } from '../../shared/api/fatura';
import { PIX_E_OUTROS, type Gasto } from './gastos';

/** `encerrar` remove o gasto e os próximos. */
export type MudancaDoGasto = 'remover' | 'encerrar' | 'restaurar';

/** Um gasto gravado, com o caminho de volta que o aviso oferece. */
export interface GastoGravado { gasto: Gasto; mensagem: string; desfazer?: MudancaDoGasto }

/** Uma mudança sem confirmação. Repetir é seguro, porque o servidor aceita a mesma mudança de novo. */
export interface FalhaDoGasto { gasto: Gasto; mudanca: MudancaDoGasto }

const CONFIRMACOES: Record<MudancaDoGasto, Omit<GastoGravado, 'gasto'>> = {
  remover: { mensagem: `removido de ${PIX_E_OUTROS}`, desfazer: 'restaurar' },
  encerrar: { mensagem: `e os próximos removidos de ${PIX_E_OUTROS}`, desfazer: 'restaurar' },
  restaurar: { mensagem: `voltou para ${PIX_E_OUTROS}` },
};

/** Cadastra, remove e restaura gastos fora do cartão. `exibir` mostra a fatura que cada gravação devolve. */
export function useGastos(contexto: RefObject<AbortController | undefined>, exibir: (fatura: Fatura) => void | Promise<void>, mes?: string) {
  const [salvando, definirSalvando] = useState<string>();
  const [falha, definirFalha] = useState<FalhaDoGasto>();

  /** Devolve a Geral do mês da tela ou nada quando a tela já saiu. */
  async function gravar(id: string, enviar: (signal: AbortSignal) => Promise<Fatura>) {
    const signal = contexto.current?.signal;
    if (!signal) return undefined;
    definirFalha(undefined);
    definirSalvando(id);
    try {
      const fatura = await enviar(signal);
      if (signal.aborted) return undefined;
      const consulta = exibir(fatura);
      if (consulta) await consulta;
      return signal.aborted ? undefined : fatura;
    } catch (erro) {
      if (signal.aborted) return undefined;
      throw erro;
    } finally {
      if (!signal.aborted) definirSalvando(undefined);
    }
  }

  /** Uma recusa ou falta de resposta segue para a janela, que guarda o pedido e pode repeti-lo. */
  const cadastrar = (gasto: CadastroDeGasto) => gravar(gasto.id, signal => cadastrarGasto(gasto, signal, mes));

  async function mudar(mudanca: MudancaDoGasto, gasto: Gasto) {
    try {
      const fatura = await gravar(gasto.id, signal => mudanca === 'restaurar' ? restaurarGasto(gasto.id, signal, mes)
        : removerGasto(gasto.id, { alcance: mudanca === 'encerrar' ? 'este-e-proximos' : 'este' }, signal, mes));
      const { mensagem, desfazer } = CONFIRMACOES[mudanca];
      return fatura && { fatura, gravado: { gasto, mensagem: `${gasto.descricao} ${mensagem}`, desfazer } };
    } catch {
      definirFalha({ gasto, mudanca });
      return undefined;
    }
  }

  return { salvando, falha, cadastrar, mudar, limpar: () => definirFalha(undefined) };
}
