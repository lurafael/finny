import { escrever, requisitar } from './cliente';
import type { components } from './esquema';
import { comPrazo } from './fatura';

export type CartoesConfigurados = components['schemas']['CartoesConfigurados'];
export type CartoesDoResponsavel = components['schemas']['CartoesDoResponsavel'];
export type CartaoConfigurado = components['schemas']['CartaoConfigurado'];
type PedidoDeVinculo = components['schemas']['PedidoDeVinculo'];
type VinculoConfirmado = components['schemas']['VinculoConfirmado'];

/** Lê os cartões já importados. Não consulta o banco. */
export function consultarCartoes(signal: AbortSignal) {
  return comPrazo<CartoesConfigurados>(signal, limite => requisitar('/api/configuracoes/cartoes', { signal: limite }));
}

/** Repetir o mesmo destino devolve o vínculo já gravado. */
export function vincularCartao(pedido: PedidoDeVinculo, signal: AbortSignal) {
  return comPrazo<VinculoConfirmado>(signal, limite => escrever('/api/configuracoes/cartoes/vinculo', limite, 'POST', pedido));
}
