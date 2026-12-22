import { useRef, useState } from 'react';
import type { CartaoConfigurado } from '../../shared/api/configuracoes';
import type { Responsavel } from '../../shared/api/fatura';
import { Bandeira, classeDoBanco } from '../../shared/ui/Banco';
import { Menu, useCliqueFora } from '../../shared/ui/Menu';

/** Permite levar o foco ao cartão depois que ele muda de coluna. */
export const idDaFaixa = (cartao: string) => 'cartao-' + cartao;

/** Um cartão já vinculado. */
export function FaixaDoCartao({ cartao }: { cartao: CartaoConfigurado }) {
  return (
    <div className={'faixa ' + classeDoBanco(cartao.instituicao)} id={idDaFaixa(cartao.id)} role="group" aria-label={cartao.nome} tabIndex={-1}>
      <Conteudo cartao={cartao} />
    </div>
  );
}

/** Um cartão sem responsável, com o menu Mover para. */
export function FaixaParaMover({ cartao, responsaveis, movendo, bloqueado, mover }: {
  cartao: CartaoConfigurado; responsaveis: Responsavel[]; movendo: boolean; bloqueado: boolean;
  mover: (responsavel: Responsavel) => void;
}) {
  const [aberto, definirAberto] = useState(false);
  const area = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  useCliqueFora(area, aberto, () => definirAberto(false));

  function fechar() {
    definirAberto(false);
    botao.current?.focus();
  }

  return (
    <div className="faixa-caixa" ref={area}>
      <button className={'faixa ' + classeDoBanco(cartao.instituicao)} type="button" ref={botao} id={idDaFaixa(cartao.id)}
        aria-haspopup="menu" aria-expanded={aberto} aria-disabled={bloqueado} onClick={() => { if (!bloqueado) definirAberto(!aberto); }}>
        <Conteudo cartao={cartao} />
        <span className="visualmente-oculto">Mover cartão</span>
      </button>
      {movendo && <span className="visualmente-oculto" role="status">Movendo {cartao.nome}…</span>}
      {aberto && <Menu rotulo={`Mover ${cartao.nome} para`} fechar={fechar} sair={() => definirAberto(false)}>
        <span className="menu-rotulo" role="presentation">Mover para</span>
        {responsaveis.map(responsavel => (
          <button key={responsavel.id} className="menu-opcao" type="button" role="menuitemradio" aria-checked={false} tabIndex={-1}
            onClick={() => { fechar(); mover(responsavel); }}><span>{responsavel.nome}</span></button>
        ))}
      </Menu>}
    </div>
  );
}

function Conteudo({ cartao: { instituicao, final, bandeira, quantidade, subtotal } }: { cartao: CartaoConfigurado }) {
  const lancamentos = Number(quantidade);
  return (
    <>
      <span className="faixa-linha"><strong>{instituicao}</strong>{bandeira && <Bandeira nome={bandeira} />}</span>
      <span className="faixa-linha">
        <span className="faixa-final">{final ? `•• ${final}` : 'Sem final'}
          <span>{quantidade === null ? 'Fora da fatura em aberto' : `${lancamentos} ${lancamentos === 1 ? 'lançamento' : 'lançamentos'}`}</span></span>
        {quantidade !== null && <span className="faixa-valor">{subtotal?.formatado ?? 'Indisponível'}</span>}
      </span>
    </>
  );
}
