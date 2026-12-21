import { escrever, requisitar } from './cliente';
import type { components } from './esquema';

export type Fatura = components['schemas']['FaturaAberta'];
export type Cartao = components['schemas']['CartaoExibido'];
export type Lancamento = components['schemas']['LancamentoExibido'];
export type Categoria = components['schemas']['CategoriaExibida'];
export type Responsavel = components['schemas']['Responsavel'];
export type EscolhaDeResponsavel = components['schemas']['EscolhaDeResponsavel'];

export async function consultarFatura(signal: AbortSignal) {
  return (await requisitar('/api/faturas/aberta', { signal })).json() as Promise<Fatura>;
}

export async function atualizarFatura(signal: AbortSignal) {
  return (await escrever('/api/pluggy/atualizacoes', signal)).json() as Promise<Fatura>;
}

export async function confirmarEstornoSugerido(id: string, signal: AbortSignal) {
  return (await escrever('/api/faturas/aberta/estornos-sugeridos/' + encodeURIComponent(id), signal)).json() as Promise<Fatura>;
}

export async function atribuirResponsavel(id: string, escolha: EscolhaDeResponsavel, signal: AbortSignal) {
  return (await escrever('/api/faturas/aberta/lancamentos/' + encodeURIComponent(id) + '/atribuicao',
    signal, 'POST', escolha)).json() as Promise<Fatura>;
}

export async function desfazerEstorno(id: string, signal: AbortSignal) {
  return (await escrever('/api/faturas/aberta/estornos-sugeridos/' + encodeURIComponent(id), signal, 'DELETE')).json() as Promise<Fatura>;
}
