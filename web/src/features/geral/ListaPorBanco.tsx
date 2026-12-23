import { memo, useEffect, useState, type ReactNode } from 'react';
import type { Banco, Cartao, Fatura } from '../../shared/api/fatura';
import { Link } from 'react-router';
import { classeDoBanco, finalDoCartao } from '../../shared/ui/Banco';
import { Seta } from '../../shared/ui/Menu';
import { idsDoNome, Pessoa } from '../../shared/ui/Pessoa';
import { CartaoDaFatura, type AcoesDaFatura } from './CartaoDaFatura';
import { GrupoDePixEOutros } from './PixEOutros';
import { PIX_E_OUTROS, type AlvoDoPix } from './gastos';
import { MarcadosNoGrupo, MarcarGrupo } from './SelecaoEmLote';
import { sinaisDe } from './sinais';

/** O que a ADM abriu ou escolheu. O que ela não tocou segue a posição inicial da lista. */
interface Escolhas {
  /** Por banco: aberto ou fechado. */
  paineis: Record<string, boolean>;
  /** Por cartão: aberto ou fechado. */
  cartoes: Record<string, boolean>;
  /** Por cartão: mostra todos os lançamentos. Fechar o cartão volta ao começo da lista. */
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

/** Um painel por banco, fechado no começo e aberto na busca, e, nele, um bloco por cartão, com o primeiro aberto. No fim, Pix e outros. A ordem e os valores vêm prontos do servidor. */
export const ListaPorBanco = memo(function ListaPorBanco({ fatura, acoes, filtro, procurado, aoEncontrar, alvo, aoMostrar }: {
  fatura: Fatura; acoes: AcoesDaFatura;
  /** Identifica a busca e a categoria. Fica ausente na lista integral. */
  filtro?: string;
  /** O lançamento que a ADM pediu para ver. Ele pode chegar só na próxima leitura. */
  procurado?: string; aoEncontrar: () => void;
  /** O que mostrar de Pix e outros. Um gasto só é procurado na lista integral. */
  alvo?: AlvoDoPix; aoMostrar: () => void;
}) {
  // Sem o total da fatura, os cartões não têm o que mostrar, mas Pix e outros continua valendo.
  const bancos = (fatura.total && fatura.bancos) || [];
  const pix = fatura.pixEOutros;
  const [escolhas, escolher] = useEscolhas(filtro);

  useEffect(() => {
    if (!procurado || filtro !== undefined) return;
    if (pix?.lancamentos.some(({ id }) => id === procurado)) {
      escolher({ paineis: { ...escolhas.paineis, [PIX_E_OUTROS]: true }, completos: { ...escolhas.completos, [PIX_E_OUTROS]: true } });
      aoEncontrar();
    }
    for (const cartao of fatura.cartoes) {
      if (!cartao.lancamentos.some(item => (item.itens ?? [item]).some(({ id }) => id === procurado))) continue;
      escolher({ paineis: { ...escolhas.paineis, [cartao.banco]: true }, cartoes: { ...escolhas.cartoes, [cartao.id]: true } });
      aoEncontrar();
    }
  }, [procurado, filtro, fatura]);

  useEffect(() => {
    const naLista = alvo === 'grupo' ? pix?.lancamentos.length : filtro === undefined && pix?.lancamentos.some(({ id }) => id === alvo);
    if (!alvo || !naLista) return;
    escolher({ paineis: { ...escolhas.paineis, [PIX_E_OUTROS]: true },
      // O gasto pode estar depois do corte da lista.
      ...(alvo !== 'grupo' && { completos: { ...escolhas.completos, [PIX_E_OUTROS]: true } }) });
  }, [alvo, filtro, pix]);

  const pixAberto = escolhas.paineis[PIX_E_OUTROS] ?? filtro !== undefined;
  return <>{bancos.map(banco => (
    <PainelDoBanco key={banco.nome + (filtro ?? '')} banco={banco} filtrado={filtro !== undefined} acoes={acoes} vencimento={fatura.vencimento}
      cartoes={banco.cartaoIds.map(id => fatura.cartoes.find(cartao => cartao.id === id)!)}
      aberto={escolhas.paineis[banco.nome] ?? filtro !== undefined}
      escolhas={escolhas} escolher={escolher} />
  ))}
    {pix && pix.lancamentos.length > 0 && <GrupoDePixEOutros key={PIX_E_OUTROS + (filtro ?? '')} pix={pix} filtrado={filtro !== undefined} acoes={acoes}
      aberto={pixAberto} completa={escolhas.completos[PIX_E_OUTROS] ?? false} alvo={alvo} aoMostrar={aoMostrar}
      alternar={() => escolher({ paineis: { ...escolhas.paineis, [PIX_E_OUTROS]: !pixAberto }, completos: { ...escolhas.completos, [PIX_E_OUTROS]: false } })}
      completar={completa => escolher({ completos: { ...escolhas.completos, [PIX_E_OUTROS]: completa } })} />}
  </>;
});

function PainelDoBanco({ banco, cartoes, aberto, filtrado, acoes, vencimento, escolhas, escolher }: {
  banco: Banco; cartoes: Cartao[]; aberto: boolean; filtrado: boolean; acoes: AcoesDaFatura; vencimento: Fatura['vencimento'];
  escolhas: Escolhas; escolher: (mudanca: Partial<Escolhas>) => void;
}) {
  // Uma edição pode mudar a ordem dos cartões, e o que estava aberto não pode fechar por isso.
  const [primeiro] = useState(cartoes[0].id);
  const linhas = cartoes.flatMap(cartao => cartao.lancamentos);
  const inicial = cartoes.some(({ id }) => id === primeiro) ? primeiro : cartoes[0].id;

  return (
    <section className={`painel banco ${classeDoBanco(banco.nome)}`} aria-label={banco.nome}>
      <header className="banco-topo">
        {/* O botão do nome cobre o cabeçalho inteiro. */}
        <div className="banco-cabeca">
          <MarcarGrupo linhas={linhas} nome={banco.nome} marcacao={acoes.marcacao} />
          <span className="icone-cartao" aria-hidden="true" />
          <div className="banco-quem">
            <h3>
              <button className="banco-abre" type="button" aria-expanded={aberto}
                onClick={() => escolher({ paineis: { ...escolhas.paineis, [banco.nome]: !aberto } })}>
                <span className="banco-nome">{banco.nome}</span>
              </button>
            </h3>
            <p className="banco-dono">{cartoes.length === 1 ? '1 cartão' : `${cartoes.length} cartões`} <MarcadosNoGrupo linhas={linhas} marcacao={acoes.marcacao} /></p>
          </div>
          <Selos cartoes={cartoes} acoes={acoes} />
          <span className="banco-total"><Total total={banco.total} visivel={banco.totalVisivel} filtrado={filtrado} /></span>
          <Seta />
        </div>
      </header>
      {aberto && <div className="cartoes-do-banco">
        {cartoes.map(cartao => {
          const cartaoAberto = escolhas.cartoes[cartao.id] ?? (filtrado || cartao.id === inicial);
          return (
            <BlocoDoCartao key={cartao.id} cartao={cartao} aberto={cartaoAberto} filtrado={filtrado} acoes={acoes}
              alternar={() => escolher({ cartoes: { ...escolhas.cartoes, [cartao.id]: !cartaoAberto },
                completos: { ...escolhas.completos, [cartao.id]: false } })}>
              <CartaoDaFatura cartao={cartao} acoes={acoes} filtrado={filtrado} vencimento={vencimento}
                completa={escolhas.completos[cartao.id] ?? false}
                completar={completa => escolher({ completos: { ...escolhas.completos, [cartao.id]: completa } })} />
            </BlocoDoCartao>
          );
        })}
      </div>}
    </section>
  );
}

/** Um cartão do banco, com final, responsável e vencimento. Ele abre e fecha sem mexer nos outros. */
function BlocoDoCartao({ cartao, aberto, filtrado, acoes, alternar, children }: {
  cartao: Cartao; aberto: boolean; filtrado: boolean; acoes: AcoesDaFatura; alternar: () => void; children: ReactNode;
}) {
  return (
    <div className="cartao-bloco">
      <div className="cartao-topo">
        <MarcarGrupo linhas={cartao.lancamentos} nome={finalDoCartao(cartao.final)} marcacao={acoes.marcacao} />
        <h4><button className="cartao-abre" type="button" aria-expanded={aberto} onClick={alternar}>{finalDoCartao(cartao.final)}</button></h4>
        <span className="cartao-dono"><Pessoa nome={donoEVencimento(cartao)} ids={idsDoNome(cartao.dono, acoes.responsaveis)} responsaveis={acoes.responsaveis} /> <MarcadosNoGrupo linhas={cartao.lancamentos} marcacao={acoes.marcacao} /></span>
        <Selos cartoes={[cartao]} semResponsavel={cartao.semResponsavel} acoes={acoes} />
        <span className="cartao-total"><Total total={cartao.subtotal} visivel={cartao.subtotalVisivel} filtrado={filtrado} /></span>
        <Seta />
      </div>
      {aberto && children}
    </div>
  );
}

/** "Seu cartão · vence em 28/12". Sem dono, começa pelo vencimento. */
function donoEVencimento({ dono, vencimentoExibicao }: Cartao) {
  const vence = vencimentoExibicao && `ence\u00a0em\u00a0${vencimentoExibicao}`;
  if (!dono) return vence && 'V' + vence;
  return [dono === 'Você' ? 'Seu cartão' : `Cartão de ${dono}`, vence && 'v' + vence].filter(Boolean).join(' · ');
}

/** O que falta resolver nestes cartões. Aparece no banco e no cartão, mesmo fechados. */
function Selos({ cartoes, semResponsavel, acoes }: { cartoes: Cartao[]; semResponsavel?: boolean; acoes: AcoesDaFatura }) {
  const { estornos, alteracoes } = sinaisDe(cartoes.flatMap(cartao => cartao.lancamentos), acoes);
  const naoChegou = cartoes.some(cartao => cartao.situacao === 'indisponivel');
  if (!naoChegou && !estornos && !alteracoes && !semResponsavel) return null;
  return (
    <div className="banco-selos">
      {naoChegou && <span className="sem-responsavel">Não chegou</span>}
      {estornos > 0 && <span className="sem-responsavel">{estornos} a confirmar</span>}
      {alteracoes > 0 && <span className="sem-responsavel">Conferir alteração</span>}
      {semResponsavel && <Link className="sem-responsavel" to="/configuracoes" title="Definir em Configurações">Sem responsável</Link>}
    </div>
  );
}

/** O valor do banco ou do cartão. Com busca, mostra o que está visível e, se for diferente, o total. */
function Total({ total, visivel, filtrado }: { total?: Banco['total']; visivel?: Banco['totalVisivel'] | null; filtrado: boolean }) {
  if (!filtrado || !visivel) return <strong>{total?.formatado ?? 'Indisponível'}</strong>;
  return <><strong>{visivel.formatado}</strong>{total && total.decimal !== visivel.decimal && <small>de {total.formatado}</small>}</>;
}
