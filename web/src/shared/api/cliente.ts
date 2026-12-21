import type { components } from './esquema';

export type Sessao = components['schemas']['SessaoAtual'];

/** O servidor deixou de aceitar a sessão durante uma chamada privada. */
export class SessaoPerdida extends Error {}

const aoPerderSessao = new Set<() => void>();

/** Avisa quem controla a área privada quando uma chamada recebe 401. */
export function ouvirSessaoPerdida(ouvinte: () => void) {
  aoPerderSessao.add(ouvinte);
  return () => { aoPerderSessao.delete(ouvinte); };
}

export async function requisitar(caminho: string, init: RequestInit = {}): Promise<Response> {
  const resposta = await fetch(caminho, { ...init, headers: { accept: 'application/json', ...init.headers } });
  if (resposta.status === 401) {
    if (!init.signal?.aborted) aoPerderSessao.forEach(avisar => avisar());
    throw new SessaoPerdida('A sessão terminou.');
  }
  if (!resposta.ok) throw new Error('O Finny não concluiu a operação.');
  return resposta;
}

export async function consultarSessao(signal?: AbortSignal): Promise<Sessao> {
  return (await requisitar('/api/auth/sessao', { signal })).json() as Promise<Sessao>;
}

/** O token antifalsificação pertence à identidade atual, que muda no login e na saída. Cada escrita busca o seu. */
export async function escrever(caminho: string, signal?: AbortSignal, method: 'POST' | 'DELETE' = 'POST',
  corpo?: object): Promise<Response> {
  const { antifalsificacao } = await consultarSessao(signal);
  const headers = { 'X-Finny-Antifalsificacao': antifalsificacao };
  return requisitar(caminho, corpo
    ? { method, signal, headers: { ...headers, 'content-type': 'application/json' }, body: JSON.stringify(corpo) }
    : { method, signal, headers });
}
