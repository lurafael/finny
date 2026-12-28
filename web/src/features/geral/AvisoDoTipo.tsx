import { focarTipo } from './MenuDoTipo';
import { NOMES_DOS_TIPOS } from './tipos';
import type { ResultadoDaTroca, Troca } from './useTipos';

/** O que a pessoa precisa saber quando a troca de tipo não terminou como esperado. A troca salva aparece no aviso de gravação. */
export function AvisoDoTipo({ resultado, bloqueado, repetir, conferir, recarregar }: {
  resultado: ResultadoDaTroca; bloqueado: boolean;
  repetir: (troca: Troca) => void; conferir: (troca: Troca) => void; recarregar: (resultado: ResultadoDaTroca) => void;
}) {
  const { troca, situacao, relida, motivo } = resultado;
  if (situacao === 'salva') return null;
  const { descricao } = troca;
  const tipo = NOMES_DOS_TIPOS[troca.tipo];
  const botao = (texto: string, acao: () => void) =>
    <button className="tentar" type="button" disabled={bloqueado} onClick={() => { focarTipo(troca.id); acao(); }}>{texto}</button>;

  return (
    <section className="aviso aviso-erro" role="alert">
      {situacao === 'semLista' && <>
        <div><strong>{descricao} agora é {tipo.toLowerCase()}, mas a lista não foi atualizada.</strong> Recarregue para ver os valores atuais.</div>
        {botao('Recarregar lista', () => recarregar(resultado))}
      </>}
      {situacao === 'conflito' && <>
        <div><strong>O tipo de {descricao} não foi trocado.</strong> A compra mudou depois que você abriu a lista.{' '}
          {relida ? 'Confira o tipo atual e tente de novo.' : 'Recarregue para ver o tipo atual.'}</div>
        {!relida && botao('Recarregar lista', () => recarregar(resultado))}
      </>}
      {situacao === 'recusada' && <div><strong>O tipo de {descricao} não foi trocado.</strong> {motivo}</div>}
      {situacao === 'falha' && <>
        <div><strong>Não deu para mudar {descricao} para {tipo}.</strong> O tipo anterior continua valendo.</div>
        {botao('Tentar de novo', () => repetir(troca))}
      </>}
      {situacao === 'incerta' && <>
        <div><strong>Não deu para confirmar o tipo de {descricao}.</strong> A troca para {tipo} pode ter sido salva.</div>
        {botao('Conferir tipo', () => conferir(troca))}{botao('Repetir troca', () => repetir(troca))}
      </>}
    </section>
  );
}
