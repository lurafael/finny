import { escrever, requisitar } from './cliente';
import type { components } from './esquema';

export type Tentativa = components['schemas']['TentativaCriada'];
export type EstadoDaTentativa = 'aguardando' | 'autorizada' | 'recusada' | 'falha' | 'concluida';

export async function abrirTentativa() {
  return (await escrever('/api/auth/tentativas')).json() as Promise<Tentativa>;
}

export async function consultarTentativa(id: string) {
  const { estado } = await (await requisitar(`/api/auth/tentativas/${id}`)).json() as { estado: EstadoDaTentativa };
  return estado;
}

export async function concluirTentativa(id: string) {
  await escrever(`/api/auth/tentativas/${id}/concluir`);
}
