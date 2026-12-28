import type { CompraSemVencimento, Fatura } from '../../shared/api/fatura';

export const ID_DAS_PERGUNTAS = 'sem-vencimento';

/** `null` desfaz a resposta. */
export type Responder = (id: string, daFatura: boolean | null) => void;

function Linha({ compra, bloqueado, salvando, falhou, responder }: {
  compra: CompraSemVencimento; bloqueado: boolean; salvando: boolean; falhou: boolean; responder?: Responder;
}) {
  const detalhes = [compra.data, compra.cartao, compra.parcela].filter(Boolean).join(' · ');
  return (
    <li className={compra.outraFatura ? 'pergunta-vencimento respondida' : 'pergunta-vencimento'}>
      <div className="pergunta-compra">
        <span className="lancamento-nome">{compra.descricao}</span>
        <div className="lancamento-info">{detalhes}</div>
        {falhou && <small role="alert">Não deu para salvar. Recarregue a Geral e tente de novo.</small>}
      </div>
      <strong className="lanc-valor">{compra.valor.formatado}</strong>
      <div className="pergunta-respostas" role="group" aria-label={compra.descricao}>
        {compra.outraFatura ? <>
          <span>De outra fatura</span>
          {responder && <button className="tentar" type="button" disabled={bloqueado} onClick={() => responder(compra.id, null)}>{salvando ? 'Desfazendo…' : 'Desfazer'}</button>}
        </> : responder && <>
          <button className="confirmar-estorno" type="button" disabled={bloqueado} onClick={() => responder(compra.id, true)}>{salvando ? 'Salvando…' : 'É desta fatura'}</button>
          <button className="tentar" type="button" disabled={bloqueado} onClick={() => responder(compra.id, false)}>É de outra</button>
        </>}
      </div>
    </li>
  );
}

/** As compras que o banco enviou sem dizer em qual fatura entram. Elas ficam fora do total até a resposta. */
export function ComprasSemVencimento({ fatura, bloqueado, salvando, falha, responder }: {
  fatura: Fatura; bloqueado: boolean; salvando: string | null; falha: string | null;
  /** Ausente para quem só consulta. */
  responder?: Responder;
}) {
  const compras = fatura.semVencimento ?? [];
  if (!compras.length) return null;
  const aResponder = compras.filter(compra => !compra.outraFatura).length;
  return (
    <section className="painel sem-vencimento" id={ID_DAS_PERGUNTAS} aria-label="Compras sem vencimento" tabIndex={-1}>
      <h2>{aResponder ? `Entram na fatura de ${fatura.mes?.nomeComAno.toLowerCase()}?` : 'Compras de outra fatura'}</h2>
      <p>{aResponder ? 'O banco não informou o vencimento destas compras. Elas ficam fora do total até ' + (responder ? 'você responder.' : 'alguém confirmar.')
        : (responder ? 'Você marcou estas compras' : 'Estas compras foram marcadas') + ' como de outra fatura. Elas estão fora do total.'}</p>
      <ul>{compras.map(compra => <Linha key={compra.id} compra={compra} bloqueado={bloqueado} salvando={salvando === compra.id}
        falhou={falha === compra.id} responder={responder} />)}</ul>
    </section>
  );
}
