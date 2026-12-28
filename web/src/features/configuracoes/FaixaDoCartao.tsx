import { useEffect, useRef, useState, type CSSProperties, type PointerEvent, type Ref } from 'react';
import type { CartaoConfigurado } from '../../shared/api/configuracoes';
import type { Responsavel } from '../../shared/api/fatura';
import { Bandeira, classeDoBanco, finalDoCartao } from '../../shared/ui/Banco';
import { Pessoa } from '../../shared/ui/Pessoa';
import { Menu, useCliqueFora } from '../../shared/ui/Menu';

/** Permite levar o foco ao cartão depois que ele muda de coluna. */
export const idDaFaixa = (cartao: string) => 'cartao-' + cartao;

/** O destino de um cartão. O ID nulo indica Sem responsável. */
export interface Destino { id: string | null; nome: string }
export const semResponsavel: Destino = { id: null, nome: 'Sem responsável' };

/** Um cartão, que muda de responsável pelo menu Mover para ou arrastado. */
export function FaixaDoCartao({ cartao, responsaveis, movendo, bloqueado, noAr, mover, pegar }: {
  cartao: CartaoConfigurado; responsaveis: Responsavel[]; movendo: boolean; bloqueado: boolean;
  /** O cartão está sendo arrastado e deixa o lugar para a vaga. */
  noAr: boolean;
  mover: (cartao: CartaoConfigurado, destino: Destino) => void;
  pegar: (evento: PointerEvent<HTMLElement>, cartao: CartaoConfigurado) => void;
}) {
  const [aberto, definirAberto] = useState(false);
  const area = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const destinos: Destino[] = cartao.responsavelId === null ? responsaveis : [...responsaveis, semResponsavel];
  useCliqueFora(area, aberto, () => definirAberto(false));
  useEffect(() => { if (noAr) definirAberto(false); }, [noAr]);

  function fechar() {
    definirAberto(false);
    botao.current?.focus();
  }

  return (
    <div className="faixa-caixa" ref={area} hidden={noAr}>
      <button className={'faixa ' + classeDoBanco(cartao.instituicao)} type="button" ref={botao} id={idDaFaixa(cartao.id)}
        aria-haspopup="menu" aria-expanded={aberto} aria-disabled={bloqueado}
        onPointerDown={evento => { if (!bloqueado) pegar(evento, cartao); }}
        onClick={() => { if (!bloqueado) definirAberto(!aberto); }}>
        <Pontinhos /><Conteudo cartao={cartao} />
        <span className="visualmente-oculto">Mover cartão</span>
      </button>
      {movendo && <span className="visualmente-oculto" role="status">Movendo {cartao.nome}…</span>}
      {aberto && <Menu rotulo={`Mover ${cartao.nome} para`} fechar={fechar} sair={() => definirAberto(false)}>
        <span className="menu-rotulo" role="presentation">Mover para</span>
        {destinos.map(destino => {
          const atual = destino.id === cartao.responsavelId;
          return (
            <button key={destino.id} className="menu-opcao" type="button" role="menuitemradio" aria-checked={atual} tabIndex={-1}
              onClick={() => { fechar(); if (!atual) mover(cartao, destino); }}>
              <Pessoa nome={destino.nome} ids={destino.id === null ? [] : [destino.id]} responsaveis={responsaveis} />{atual && <Marca />}
            </button>
          );
        })}
      </Menu>}
    </div>
  );
}

/** A cópia do cartão que segue o ponteiro. */
export function FaixaNoAr({ cartao, origem, ref }: { cartao: CartaoConfigurado; origem: CSSProperties; ref: Ref<HTMLDivElement> }) {
  return (
    <div className="voando" aria-hidden="true" style={origem} ref={ref}>
      <div className={'faixa arrastando ' + classeDoBanco(cartao.instituicao)}><Pontinhos /><Conteudo cartao={cartao} /></div>
    </div>
  );
}

/** Um cartão que só a ADM pode mudar de responsável. */
export const FaixaFixa = ({ cartao }: { cartao: CartaoConfigurado }) =>
  <div className={'faixa faixa-fixa ' + classeDoBanco(cartao.instituicao)}><Conteudo cartao={cartao} /></div>;

function Conteudo({ cartao: { instituicao, final, bandeira, quantidade, subtotal } }: { cartao: CartaoConfigurado }) {
  const lancamentos = Number(quantidade);
  return (
    <>
      <span className="faixa-linha"><strong>{instituicao}</strong>{bandeira && <Bandeira nome={bandeira} />}</span>
      <span className="faixa-linha">
        <span className="faixa-final">{finalDoCartao(final)}
          <span>{quantidade === null ? 'Fora da fatura em aberto' : `${lancamentos} ${lancamentos === 1 ? 'lançamento' : 'lançamentos'}`}</span></span>
        {quantidade !== null && <span className="faixa-valor">{subtotal?.formatado ?? 'Indisponível'}</span>}
      </span>
    </>
  );
}

/** Mostra que o cartão pode ser arrastado. No toque, o arraste começa aqui. */
const Pontinhos = () => (
  <svg className="pega" viewBox="0 0 14 22" aria-hidden="true">
    {[4, 11, 18].flatMap(y => [4, 10].map(x => <circle key={`${x}-${y}`} cx={x} cy={y} r="1.6" />))}
  </svg>
);
const Marca = () => <svg className="icone-menu marca" viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12l5 5 9-10" /></svg>;
