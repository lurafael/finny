const mesesEntre = (dia: Date, vencimento: string) => {
  const [ano, mes] = vencimento.split('-').map(Number);
  return (ano - dia.getUTCFullYear()) * 12 + mes - 1 - dia.getUTCMonth();
};
const escrever = (dia: Date, opcoes: Intl.DateTimeFormatOptions) => dia.toLocaleDateString('pt-BR', { ...opcoes, timeZone: 'UTC' });

/** O dia e o mês à esquerda do lançamento. O ano só aparece quando a compra tem um ano ou mais e o mês sozinho confundiria. */
export function DataEmDestaque({ dia, vencimento, repetida }: {
  /** Ausente quando o banco não informou a data da compra. */
  dia?: string | null; vencimento?: string | null;
  /** A linha de cima já mostra este dia. Ele continua disponível para leitores de tela. */
  repetida: boolean;
}) {
  if (!dia) return <span className="data" />;
  const data = new Date(dia + 'T00:00:00Z');
  const porExtenso = escrever(data, { day: 'numeric', month: 'long', year: 'numeric' });
  const ano = vencimento && mesesEntre(data, vencimento) >= 12 ? ' ' + escrever(data, { year: '2-digit' }) : '';
  return (
    <time className={repetida ? 'data repetida' : 'data'} dateTime={dia} title={repetida ? undefined : porExtenso}>
      <span className="visualmente-oculto">{porExtenso}</span>
      {!repetida && <><b aria-hidden="true">{data.getUTCDate()}</b><span aria-hidden="true">{escrever(data, { month: 'short' }).replace('.', '')}{ano}</span></>}
    </time>
  );
}
