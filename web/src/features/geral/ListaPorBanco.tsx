import { memo, useEffect, useState } from 'react';
import type { Banco, Cartao, Fatura } from '../../shared/api/fatura';
import { Link } from 'react-router';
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
  /** Por cartão: mostra todos os lançamentos. Trocar de cartão volta ao começo da lista. */
  completos: Record<string, boolean>;
}

const INICIAL: Escolhas = { paineis: {}, cartoes: {}, completos: {} };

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
      if (!cartao.lancamentos.some(item => (item.itens ?? [item]).some(({ id }) => id === procurado))) continue;
      escolher({ paineis: { ...escolhas.paineis, [cartao.banco]: true }, cartoes: { ...escolhas.cartoes, [cartao.banco]: cartao.id } });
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
  const mostrarCartao = (id: string) => escolher({ cartoes: { ...escolhas.cartoes, [banco.nome]: id }, completos: { ...escolhas.completos, [atual.id]: false } });

  return (
    <section className={'painel banco ' + classeDoBanco(banco.nome)} aria-label={banco.nome}>
      <header className="banco-topo">
        {/* O botão do nome cobre o cabeçalho inteiro, e o link de Sem responsável fica por cima dele. */}
        <div className="banco-cabeca">
          <span className="icone-cartao" aria-hidden="true" />
          <div className="banco-quem">
            <h3>
              <button className="banco-abre" type="button" aria-expanded={aberto}
                onClick={() => escolher({ paineis: { ...escolhas.paineis, [banco.nome]: !aberto } })}>
                <span className="banco-nome">{banco.nome}</span>
                {cartoes.length === 1 && <> <span className="banco-final">{finalDe(atual)}</span></>}
              </button>
            </h3>
            <p className="banco-dono">{donoEVencimento(atual)}</p>
          </div>
          <SelosDoBanco cartoes={cartoes} atual={atual} acoes={acoes} />
          <TotalDoBanco banco={banco} filtrado={filtrado} />
          <Seta />
        </div>
        {aberto && cartoes.length > 1 && <div className="cartoes-do-banco" role="group" aria-label={`Cartões do ${banco.nome}`}>
          {cartoes.map(cartao => <AbaDoCartao key={cartao.id} cartao={cartao} atual={cartao === atual} filtrado={filtrado} acoes={acoes}
            escolher={() => mostrarCartao(cartao.id)} />)}
        </div>}
      </header>
      {aberto && <CartaoDaFatura key={atual.id} cartao={atual} acoes={acoes} filtrado={filtrado} vencimento={vencimento}
        completa={escolhas.completos[atual.id] ?? false}
        completar={completa => escolher({ completos: { ...escolhas.completos, [atual.id]: completa } })} />}
    </section>
  );
}

const finalDe = ({ final }: Cartao) => final ? `•• ${final}` : 'Sem final';

/** "Seu cartão · vence em 28/12". Sem dono, começa pelo vencimento. */
function donoEVencimento({ dono, vencimentoExibicao }: Cartao) {
  const vence = vencimentoExibicao && `ence\u00a0em\u00a0${vencimentoExibicao}`;
  if (!dono) return vence && 'V' + vence;
  return [dono === 'Você' ? 'Seu cartão' : `Cartão de ${dono}`, vence && 'v' + vence].filter(Boolean).join(' · ');
}

/** O que falta resolver em qualquer cartão do banco, e se o cartão mostrado está sem responsável. */
function SelosDoBanco({ cartoes, atual, acoes }: { cartoes: Cartao[]; atual: Cartao; acoes: AcoesDaFatura }) {
  const { estornos, alteracoes } = sinaisDe(cartoes.flatMap(cartao => cartao.lancamentos), acoes);
  const naoChegou = cartoes.some(cartao => cartao.situacao === 'indisponivel');
  if (!naoChegou && !estornos && !alteracoes && !atual.semResponsavel) return null;
  return (
    <div className="banco-selos">
      {naoChegou && <span className="sem-responsavel">Não chegou</span>}
      {estornos > 0 && <span className="sem-responsavel">{estornos} a confirmar</span>}
      {alteracoes > 0 && <span className="sem-responsavel">Conferir alteração</span>}
      {atual.semResponsavel && <Link className="sem-responsavel" to="/configuracoes" title="Definir em Configurações">Sem responsável</Link>}
    </div>
  );
}

function TotalDoBanco({ banco: { total, totalVisivel }, filtrado }: { banco: Banco; filtrado: boolean }) {
  if (!filtrado) return <span className="banco-total"><strong>{total?.formatado ?? 'Indisponível'}</strong></span>;
  return (
    <span className="banco-total"><strong>{totalVisivel.formatado}</strong>
      {total && total.decimal !== totalVisivel.decimal && <small>de {total.formatado}</small>}</span>
  );
}

function AbaDoCartao({ cartao, atual, filtrado, acoes, escolher }: {
  cartao: Cartao; atual: boolean; filtrado: boolean; acoes: AcoesDaFatura; escolher: () => void;
}) {
  const valor = !cartao.subtotal ? 'Não chegou' : (filtrado && cartao.subtotalVisivel || cartao.subtotal).formatado;
  return (
    <button className="cartao-aba" type="button" aria-pressed={atual} onClick={escolher}>
      {finalDe(cartao)} · {valor}<Sinal lancamentos={cartao.lancamentos} acoes={acoes} />
    </button>
  );
}
