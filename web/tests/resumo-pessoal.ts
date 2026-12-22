interface Pessoa { id: string; nome: string }

/** O resumo que a API entrega na aba de uma pessoa, para os servidores fictícios com só compras do mês. */
export function resumoPessoal(aba: string | null | undefined, partes: { responsavel: Pessoa; centavos: number }[],
  dinheiro: (centavos: number) => { decimal: string; formatado: string }) {
  if (!aba) return null;
  const pessoas = partes.filter(parte => parte.centavos)
    .sort((uma, outra) => Number(outra.responsavel.id === aba) - Number(uma.responsavel.id === aba) || outra.centavos - uma.centavos);
  const daAba = partes.find(parte => parte.responsavel.id === aba)?.centavos ?? 0;
  return {
    distribuicao: pessoas.length < 2 ? [] : pessoas.map(({ responsavel, centavos }) =>
      ({ responsavelId: responsavel.id, nome: responsavel.nome, valor: dinheiro(centavos) })),
    restante: null,
    gastos: [{ nome: 'Parcelados e recorrentes', valor: dinheiro(0) }, { nome: 'Compras do mês', valor: dinheiro(daAba) }],
  };
}
