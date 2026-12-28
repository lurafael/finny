import type { components } from './esquema';

export type Sessao = components['schemas']['SessaoAtual'];

/** O servidor deixou de aceitar a sessão, ou tirou o acesso dela, durante uma chamada privada. */
export class SessaoPerdida extends Error {}

/** O servidor respondeu e recusou o pedido. `campos` traz o motivo de cada campo inválido, e `detalhe`, o do conflito. */
export class PedidoRecusado extends Error {
  constructor(readonly status: number, readonly campos: Record<string, string[]>, readonly detalhe?: string) {
    super('O Finny não concluiu a operação.');
  }
}

const aoPerderSessao = new Set<() => void>();

/** Avisa quem controla a área privada quando uma chamada recebe 401 ou 403. */
export function ouvirSessaoPerdida(ouvinte: () => void) {
  aoPerderSessao.add(ouvinte);
  return () => { aoPerderSessao.delete(ouvinte); };
}

export async function requisitar(caminho: string, init: RequestInit = {}): Promise<Response> {
  const resposta = await fetch(caminho, { ...init, headers: { accept: 'application/json', ...init.headers } });
  // Com 403, a sessão continua, mas a ADM pode ter tirado o acesso. A nova consulta à sessão decide a tela.
  if (resposta.status === 401 || resposta.status === 403) {
    if (!init.signal?.aborted) aoPerderSessao.forEach(avisar => avisar());
    throw new SessaoPerdida('A sessão terminou.');
  }
  if (!resposta.ok) {
    const problema: { errors?: Record<string, string[]>; detail?: string } | null = await resposta.json().catch(() => null);
    throw new PedidoRecusado(resposta.status, problema?.errors ?? {}, problema?.detail);
  }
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
