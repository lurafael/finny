import type { components } from './esquema';

export type Fatura = components['schemas']['FaturaAberta'];
export type Cartao = components['schemas']['CartaoExibido'];
export type Lancamento = components['schemas']['LancamentoExibido'];

async function requisitar(caminho: string, init: RequestInit): Promise<Fatura> {
  const resposta = await fetch(caminho, { ...init, headers: { accept: 'application/json' } });
  if (!resposta.ok) throw new Error('Não deu para consultar a fatura.');
  return resposta.json() as Promise<Fatura>;
}

export function consultarFatura(signal: AbortSignal) {
  return requisitar('/api/faturas/aberta', { signal });
}

export function atualizarFatura(signal?: AbortSignal) {
  return requisitar('/api/pluggy/atualizacoes', { method: 'POST', signal });
}

export function confirmarEstornoSugerido(id: string) {
  return requisitar('/api/faturas/aberta/estornos-sugeridos/' + encodeURIComponent(id), { method: 'POST' });
}

export function desfazerEstorno(id: string) {
  return requisitar('/api/faturas/aberta/estornos-sugeridos/' + encodeURIComponent(id), { method: 'DELETE' });
}
