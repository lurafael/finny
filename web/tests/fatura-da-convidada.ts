import { fatura, gabi } from './fatura-do-canvas';

/** A aba da Gabi como o servidor a entrega à própria Gabi: sem as outras abas nem os totais de todos, e com Lucas no lugar de Você. */
export function faturaDaGabi() {
  const daGabi = JSON.parse(JSON.stringify(fatura(gabi.id)).replaceAll('Você', 'Lucas')) as ReturnType<typeof fatura>;
  return { ...daGabi, abas: [gabi], totaisPorResponsavel: null, pixEOutros: null };
}

/** O mês em que ela não tem cartão: só o mês e a aba. */
export const semCartoes = (mes: object | null) => ({ situacao: 'semCartoesNoMes', mes, cobertura: [], cartoes: [], total: null,
  abas: [gabi], abaAtiva: gabi.id });

