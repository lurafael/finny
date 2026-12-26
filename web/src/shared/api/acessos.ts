import { escrever, requisitar } from './cliente';
import type { components } from './esquema';
import { comPrazo } from './fatura';

export type Acesso = components['schemas']['AcessoLiberado'];

/** Os e-mails que a ADM liberou, de todos os responsáveis. */
export function consultarAcessos(signal: AbortSignal) {
  return comPrazo<Acesso[]>(signal, limite => requisitar('/api/acessos', { signal: limite }));
}

export function liberarAcesso(responsavelId: string, email: string, signal: AbortSignal) {
  return comPrazo<Acesso>(signal, limite => escrever('/api/acessos', limite, 'POST', { responsavelId, email }));
}

export function removerAcesso({ id, versao }: Acesso, signal: AbortSignal) {
  return comPrazo<null>(signal, async limite => {
    await escrever(`/api/acessos/${id}/remover`, limite, 'POST', { versaoEsperada: versao });
    return Response.json(null);
  });
}
