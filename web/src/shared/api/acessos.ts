import { escrever, requisitar } from './cliente';
import type { components } from './esquema';
import { comPrazo } from './fatura';

export type Acesso = components['schemas']['AcessoLiberado'];
/** Uma conta que já entrou no Finny. Não quer dizer que ela acessa algum cartão. */
export type ContaQueEntrou = components['schemas']['ContaQueEntrou'];
export type QuemAcessa = components['schemas']['QuemAcessa'];

/** Os e-mails que a ADM liberou, de todos os responsáveis, e as contas que já entraram. */
export function consultarAcessos(signal: AbortSignal) {
  return comPrazo<QuemAcessa>(signal, limite => requisitar('/api/acessos', { signal: limite }));
}

/** Com `contaQueEntrou`, só essa conta usa a liberação. */
export function liberarAcesso(responsavelId: string, email: string, contaQueEntrou: string | undefined, signal: AbortSignal) {
  return comPrazo<Acesso>(signal, limite => escrever('/api/acessos', limite, 'POST', { responsavelId, email, contaQueEntrou }));
}

/** Apaga da lista quem entrou e não acessa nada. */
export function esquecerConta({ id }: ContaQueEntrou, signal: AbortSignal) {
  return comPrazo<null>(signal, async limite => {
    await escrever(`/api/acessos/contas/${id}/remover`, limite);
    return Response.json(null);
  });
}

export function removerAcesso({ id, versao }: Acesso, signal: AbortSignal) {
  return comPrazo<null>(signal, async limite => {
    await escrever(`/api/acessos/${id}/remover`, limite, 'POST', { versaoEsperada: versao });
    return Response.json(null);
  });
}
