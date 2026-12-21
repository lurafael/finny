import { escrever, requisitar } from './cliente';
import type { components } from './esquema';

export type Tentativa = components['schemas']['TentativaCriada'];
export type EstadoDaTentativa = 'aguardando' | 'autorizada' | 'recusada' | 'falha' | 'cancelada' | 'concluida';

export async function abrirTentativa() {
  return (await escrever('/api/auth/tentativas')).json() as Promise<Tentativa>;
}

export async function consultarTentativa(id: string) {
  const { estado } = await (await requisitar(`/api/auth/tentativas/${id}`)).json() as { estado: EstadoDaTentativa };
  return estado;
}

export async function cancelarTentativa(id: string) {
  const { estado } = await (await escrever(`/api/auth/tentativas/${id}/cancelar`)).json() as { estado: EstadoDaTentativa };
  return estado;
}

export async function encerrarSessao() {
  await escrever('/api/auth/sair');
}

export async function concluirTentativa(id: string) {
  await escrever(`/api/auth/tentativas/${id}/concluir`);
}
