interface Linha { id: string; data: string; valor: { decimal: string; formatado: string } }

/** Monta `lancamentos` e `grupos` como o servidor. As linhas chegam na ordem de exibição, com a data escrita em `data`. */
export function agrupar<Item extends Linha>(lancamentos: Item[]) {
  const porData = new Map<string, Item[]>();
  for (const item of lancamentos) {
    const chave = item.data.startsWith('Compra') ? 'parcelas' : item.data;
    porData.set(chave, [...porData.get(chave) ?? [], item]);
  }
  const grupos = [...porData].map(([chave, linhas]) => {
    const soma = linhas.reduce((total, item) => total + Number(item.valor.decimal), 0);
    const comum = { lancamentoIds: linhas.map(item => item.id), subtotalVisivel: { decimal: soma.toFixed(2),
      formatado: `${soma < 0 ? '-' : ''}R$ ${Math.abs(soma).toFixed(2).replace('.', ',')}` } };
    if (chave === 'parcelas') return { tipo: 'parcelas', data: null, titulo: 'Parcelas', apoio: 'de compras anteriores', ...comum };
    const data = chave.split('/').reverse().join('-');
    const escrever = (opcoes: Intl.DateTimeFormatOptions) => new Date(data + 'T12:00:00Z').toLocaleDateString('pt-BR', { ...opcoes, timeZone: 'UTC' });
    return { tipo: 'dia', data, titulo: escrever({ day: 'numeric', month: 'long' }), apoio: escrever({ weekday: 'long' }), ...comum };
  });
  return { lancamentos, grupos };
}
