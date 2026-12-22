import { memo, useEffect, useState } from 'react';
import type { Banco, Cartao, Fatura } from '../../shared/api/fatura';
import { classeDoBanco } from '../../shared/ui/Banco';
import { Seta } from '../../shared/ui/Menu';
import { CartaoDaFatura, Sinal, type AcoesDaFatura } from './CartaoDaFatura';
import { sinaisDe } from './sinais';

/** O que a ADM abriu ou escolheu. O que ela não tocou segue a posição inicial da lista. */
interface Escolhas {
  /** Por banco: aberto ou fechado. */
  paineis: Record<string, boolean>;
  /** Por banco: o cartão mostrado. */
  cartoes: Record<string, string>;
  /** Por cartão: Compras ou Parcelas. */
  partes: Record<string, string>;
  /** Por cartão: mostra todos os lançamentos da parte. Trocar de cartão ou de parte volta ao começo da lista. */
  completos: Record<string, boolean>;
}

const INICIAL: Escolhas = { paineis: {}, cartoes: {}, partes: {}, completos: {} };

/**
 * As escolhas da busca ficam separadas das escolhas da lista integral. Um filtro novo começa do zero, e limpar
 * a busca volta ao que estava aberto.
 */
function useEscolhas(filtro?: string) {
  const [integral, definirIntegral] = useState(INICIAL);
  const [daBusca, definirDaBusca] = useState(INICIAL);
  const [filtroAnterior, definirFiltroAnterior] = useState(filtro);
  if (filtro !== filtroAnterior) {
    definirFiltroAnterior(filtro);
    definirDaBusca(INICIAL);
  }
  const escolhas = filtro === undefined ? integral : daBusca;
  function escolher(mudanca: Partial<Escolhas>) {
    (filtro === undefined ? definirIntegral : definirDaBusca)({ ...escolhas, ...mudanca });
  }
  return [escolhas, escolher] as const;
}

/** Um painel por banco e, nele, a lista de um cartão por vez. A ordem e os valores vêm prontos do servidor. */
export const ListaPorBanco = memo(function ListaPorBanco({ fatura, acoes, filtro, procurado, aoEncontrar }: {
  fatura: Fatura; acoes: AcoesDaFatura;
  /** Identifica a busca e a categoria. Fica ausente na lista integral. */
  filtro?: string;
  /** O lançamento que a ADM pediu para ver. Ele pode chegar só na próxima leitura. */
  procurado?: string; aoEncontrar: () => void;
}) {
  const bancos = fatura.bancos ?? [];
  const [escolhas, escolher] = useEscolhas(filtro);
  // Um estorno confirmado pode mudar a ordem dos bancos, e o painel em uso não pode fechar por isso.
  const [aberto] = useState(bancos[0]?.nome);
  const inicial = bancos.some(banco => banco.nome === aberto) ? aberto : bancos[0]?.nome;

  useEffect(() => {
    if (!procurado || filtro !== undefined) return;
    for (const cartao of fatura.cartoes) {
      const linha = cartao.lancamentos.find(item => (item.itens ?? [item]).some(({ id }) => id === procurado));
      const parte = linha && cartao.partes.find(({ lancamentoIds }) => lancamentoIds.includes(linha.id));
      if (!parte) continue;
      escolher({ paineis: { ...escolhas.paineis, [cartao.banco]: true }, cartoes: { ...escolhas.cartoes, [cartao.banco]: cartao.id },
        partes: { ...escolhas.partes, [cartao.id]: parte.tipo } });
      aoEncontrar();
    }
  }, [procurado, filtro, fatura]);

  return bancos.map(banco => (
    <PainelDoBanco key={banco.nome + (filtro ?? '')} banco={banco} filtrado={filtro !== undefined} acoes={acoes} vencimento={fatura.vencimento}
      cartoes={banco.cartaoIds.map(id => fatura.cartoes.find(cartao => cartao.id === id)!)}
      aberto={escolhas.paineis[banco.nome] ?? (filtro !== undefined || banco.nome === inicial)}
      escolhas={escolhas} escolher={escolher} />
  ));
});

function PainelDoBanco({ banco, cartoes, aberto, filtrado, acoes, vencimento, escolhas, escolher }: {
  banco: Banco; cartoes: Cartao[]; aberto: boolean; filtrado: boolean; acoes: AcoesDaFatura; vencimento: Fatura['vencimento'];
  escolhas: Escolhas; escolher: (mudanca: Partial<Escolhas>) => void;
}) {
  // O primeiro cartão é o de maior subtotal. Ele continua escolhido se uma edição mudar a ordem.
  const [inicial] = useState(cartoes[0].id);
  const encontrar = (id?: string) => cartoes.find(cartao => cartao.id === id);
  const atual = encontrar(escolhas.cartoes[banco.nome]) ?? encontrar(inicial) ?? cartoes[0];
  const recolhido = { ...escolhas.completos, [atual.id]: false };
  const sinais = sinaisDe(cartoes.flatMap(cartao => cartao.lancamentos), acoes);

  return (
    <section className={'painel banco ' + classeDoBanco(banco.nome)} aria-label={banco.nome}>
      <header className="banco-topo">
        <h3>
          <button className="banco-abre" type="button" aria-expanded={aberto}
            onClick={() => escolher({ paineis: { ...escolhas.paineis, [banco.nome]: !aberto } })}>
            <span className="icone-cartao" aria-hidden="true" />
            <span className="banco-titulo">
              <span className="banco-nome">{banco.nome}</span>
              {cartoes.some(cartao => cartao.situacao === 'indisponivel') && <span className="sem-responsavel">Não chegou</span>}
              {sinais.estornos > 0 && <span className="sem-responsavel">{sinais.estornos} a confirmar</span>}
              {sinais.alteracoes > 0 && <span className="sem-responsavel">Conferir alteração</span>}
            </span>
            <TotalDoBanco banco={banco} filtrado={filtrado} />
            <Seta />
          </button>
        </h3>
        {aberto && <div className="cartoes-do-banco" role="group" aria-label={`Cartões do ${banco.nome}`}>
          {cartoes.map(cartao => <BotaoDoCartao key={cartao.id} cartao={cartao} atual={cartao === atual} filtrado={filtrado} acoes={acoes}
            escolher={() => escolher({ cartoes: { ...escolhas.cartoes, [banco.nome]: cartao.id }, completos: recolhido })} />)}
        </div>}
      </header>
      {aberto && <CartaoDaFatura key={atual.id} cartao={atual} acoes={acoes} filtrado={filtrado} vencimento={vencimento}
        parteEscolhida={escolhas.partes[atual.id]} completa={escolhas.completos[atual.id] ?? false}
        escolherParte={parte => escolher({ partes: { ...escolhas.partes, [atual.id]: parte }, completos: recolhido })}
        completar={completa => escolher({ completos: { ...escolhas.completos, [atual.id]: completa } })} />}
    </section>
  );
}

function TotalDoBanco({ banco: { total, totalVisivel }, filtrado }: { banco: Banco; filtrado: boolean }) {
  if (!filtrado) return <span className="banco-total"><strong>{total?.formatado ?? 'Indisponível'}</strong></span>;
  return (
    <span className="banco-total"><strong>{totalVisivel.formatado}</strong>
      {total && total.decimal !== totalVisivel.decimal && <small>de {total.formatado}</small>}</span>
  );
}

function BotaoDoCartao({ cartao, atual, filtrado, acoes, escolher }: {
  cartao: Cartao; atual: boolean; filtrado: boolean; acoes: AcoesDaFatura; escolher: () => void;
}) {
  const valor = !cartao.subtotal ? 'Não chegou' : !cartao.lancamentos.length ? 'Sem lançamentos'
    : (filtrado && cartao.subtotalVisivel || cartao.subtotal).formatado;
  return (
    <button className="cartao-botao" type="button" aria-pressed={atual} onClick={escolher}>
      <strong>{cartao.final ? `•• ${cartao.final}` : 'Sem final'}
        <Sinal lancamentos={cartao.lancamentos} acoes={acoes} /></strong>
      <span>{valor}</span>
    </button>
  );
}
