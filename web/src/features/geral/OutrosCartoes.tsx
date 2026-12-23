import type { ReactNode } from 'react';
import type { Fatura, OutrosCartoes, ParteEmOutroCartao, PixEOutros } from '../../shared/api/fatura';
import { Seta } from '../../shared/ui/Menu';
import { Bolinhas, idsDoNome } from '../../shared/ui/Pessoa';
import { ListaComDatas, ResponsavelFixo, Valor, type AcoesDaFatura } from './CartaoDaFatura';
import { EM_OUTROS_CARTOES, PIX_E_OUTROS } from './gastos';
import type { Escolhas } from './ListaPorBanco';
import { LancamentosDePixEOutros } from './PixEOutros';
import { corDoTipo } from './tipos';
import { Total } from './Total';

/**
 * Na aba de uma pessoa, a parte dela em outros cartões e os gastos de Pix e outros. Cada bloco tem o próprio mês e subtotal, porque
 * a fatura segue o vencimento, e os gastos seguem a data. O bloco sem linhas não aparece.
 */
export function BlocosForaDaFatura({ outros, pix, vencimento, filtrado, acoes, escolhas, escolher }: {
  outros: OutrosCartoes; pix?: PixEOutros | null; vencimento: Fatura['vencimento']; filtrado: boolean; acoes: AcoesDaFatura;
  escolhas: Escolhas; escolher: (mudanca: Partial<Escolhas>) => void;
}) {
  const blocoDe = (nome: string) => ({
    nome, filtrado, aberto: escolhas.cartoes[nome] ?? true,
    alternar: () => escolher({ cartoes: { ...escolhas.cartoes, [nome]: !(escolhas.cartoes[nome] ?? true) }, completos: { ...escolhas.completos, [nome]: false } }),
  });
  const listaDe = (nome: string) => ({
    filtrado, completa: escolhas.completos[nome] ?? false,
    completar: (completa: boolean) => escolher({ completos: { ...escolhas.completos, [nome]: completa } }),
  });
  return (
    <div className="cartoes-do-banco">
      {outros.lancamentos.length > 0 && <Bloco {...blocoDe(EM_OUTROS_CARTOES)} detalhe={`Fatura de ${outros.mesExibicao}`} total={outros.total} visivel={outros.totalVisivel}>
        <ListaComDatas {...listaDe(EM_OUTROS_CARTOES)} nome={EM_OUTROS_CARTOES} linhas={outros.lancamentos} partes={outros.partes} vencimento={vencimento}
          desenhar={(parte, data) => <LinhaDaParte key={parte.id} parte={parte} acoes={acoes} data={data} />} />
      </Bloco>}
      {pix && pix.lancamentos.length > 0 && <Bloco {...blocoDe(PIX_E_OUTROS)} detalhe={`Gastos de ${pix.mesExibicao}`} total={pix.total} visivel={pix.totalVisivel}>
        <LancamentosDePixEOutros {...listaDe(PIX_E_OUTROS)} pix={pix} acoes={acoes} />
      </Bloco>}
    </div>
  );
}

function Bloco({ nome, detalhe, total, visivel, filtrado, aberto, alternar, children }: {
  nome: string; detalhe: string; total: OutrosCartoes['total']; visivel: OutrosCartoes['totalVisivel']; filtrado: boolean;
  aberto: boolean; alternar: () => void; children: ReactNode;
}) {
  return (
    <div className="cartao-bloco">
      <div className="cartao-topo">
        <h4><button className="cartao-abre" type="button" aria-expanded={aberto} onClick={alternar}>{nome}</button></h4>
        <span className="cartao-dono">{detalhe}</span>
        <span className="cartao-total"><Total total={total} visivel={visivel} filtrado={filtrado} /></span>
        <Seta />
      </div>
      {aberto && children}
    </div>
  );
}

/** Uma compra de outro cartão, só para consulta. O valor é a parte da pessoa, e o da compra inteira aparece quando é diferente. */
function LinhaDaParte({ parte, acoes, data }: { parte: ParteEmOutroCartao; acoes: AcoesDaFatura; data: ReactNode }) {
  // Na largura estreita, a compra dividida diz só Dividida. O leitor de tela continua com os nomes.
  const pessoas = idsDoNome(parte.responsavel, acoes.responsaveis);
  return (
    <li className="lanc lanc-consulta">
      {data}
      <div className="lanc-nome">
        <span className="lancamento-nome">{parte.descricao}</span>
        {parte.valorDaCompra && <div className="lancamento-info"><span>Compra de <strong>{parte.valorDaCompra.formatado}</strong></span></div>}
        <div className="lancamento-info"><span>{parte.cartao}</span>{!parte.dia && <span>{parte.data}</span>}</div>
      </div>
      <Valor valor={parte.valor} />
      <div className="lanc-campos">
        <div className="lanc-tipo"><span className={'etiqueta ' + corDoTipo(parte.tipo)}>{parte.tipo}</span></div>
        <div className="lanc-resp">{pessoas.length > 1 ? <span className="responsavel-fixo"><span className="com-pessoa">
          <Bolinhas ids={pessoas} responsaveis={acoes.responsaveis} />
          <span className="nome-da-pessoa">{parte.responsavel}</span><span className="nome-curto" aria-hidden="true">Dividida</span>
        </span></span> : <ResponsavelFixo item={parte} acoes={acoes} />}</div>
      </div>
    </li>
  );
}
