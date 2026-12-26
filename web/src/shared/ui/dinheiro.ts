const campo = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2 });

/** O valor como aparece no campo, sem o símbolo da moeda. */
export const paraCampo = (centavos: number) => campo.format(centavos / 100);
export const centavosDe = (valor: { decimal: string }) => Math.round(Number(valor.decimal) * 100);

/** Lê um valor em reais, como `60`, `60,5` ou `1.234,56`. */
export function lerReais(texto: string) {
  const partes = /^(\d{1,3}(?:\.\d{3})+|\d+)(?:,(\d{1,2}))?$/.exec(texto.trim());
  return partes ? Number(partes[1].replace(/\./g, '')) * 100 + Number((partes[2] ?? '').padEnd(2, '0')) : undefined;
}
