import { useEffect, useRef } from 'react';
import { Link } from 'react-router';
import type { CartoesConfigurados, CartoesDoResponsavel } from '../../shared/api/configuracoes';
import { AvisoDeGravacao } from '../../shared/ui/AvisoDeGravacao';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { FaixaDoCartao, FaixaParaMover, idDaFaixa } from './FaixaDoCartao';
import { useCartoes } from './useCartoes';
import './configuracoes.css';

/** Os cartões importados e quem costuma pagar cada um. */
export function Configuracoes() {
  const { catalogo, falhou, movendo, recusa, confirmado, tentarDeNovo, mover, fecharConfirmado } = useCartoes();
  const aviso = useRef<HTMLElement>(null);

  // O cartão muda de lugar na tela, e o foco vai com ele.
  useEffect(() => {
    if (confirmado) document.getElementById(idDaFaixa(confirmado.cartaoId))?.focus();
  }, [confirmado]);
  useEffect(() => {
    if (recusa) void aviso.current?.scrollIntoView({ block: 'nearest' });
  }, [recusa]);

  return (
    <main className="largura configuracoes">
      <div>
        <h1>Configurações</h1>
        <p>Clique em um cartão sem responsável e escolha quem costuma pagar.</p>
      </div>
      {recusa && <section className="aviso aviso-erro" role="alert" ref={aviso}>
        <IconeCanvas nome="aviso" />
        <div><strong>Não deu para mover {recusa.nome}.</strong> {recusa.motivo}</div>
      </section>}
      {falhou ? (
        <section className="aviso aviso-erro" role="alert">
          <IconeCanvas nome="aviso" />
          <div><strong>Não deu para abrir as configurações.</strong> Os vínculos salvos continuam valendo na Geral.</div>
          <button className="tentar" type="button" onClick={tentarDeNovo}>Tentar de novo</button>
        </section>
      ) : !catalogo ? <Abrindo /> : semCartoes(catalogo) ? (
        <section className="painel sem-cartoes">
          <h2>Nenhum cartão importado</h2>
          <p>Os cartões aparecem aqui depois da primeira leitura do banco.</p>
          <Link className="tentar" to="/">Abrir a Geral</Link>
        </section>
      ) : <>
        {catalogo.semResponsavel.length > 0 && <section className="sem-dono" aria-label="Sem responsável">
          <div>
            <h2>Sem responsável</h2>
            <p>As compras já entram como Você. Clique no cartão e escolha quem costuma pagar.</p>
          </div>
          <div className="sem-dono-cartoes">
            {catalogo.semResponsavel.map(cartao => <FaixaParaMover key={cartao.id} cartao={cartao}
              responsaveis={catalogo.responsaveis.map(coluna => coluna.responsavel)} movendo={movendo === cartao.id}
              bloqueado={movendo !== undefined} mover={responsavel => mover(cartao, responsavel)} />)}
          </div>
        </section>}
        <div className="donos">
          {catalogo.responsaveis.map(coluna => <ColunaDoResponsavel key={coluna.responsavel.id} coluna={coluna} />)}
        </div>
      </>}
      {confirmado && <AvisoDeGravacao key={confirmado.cartaoId} mensagem={confirmado.mensagem} fechar={fecharConfirmado} />}
    </main>
  );
}

const semCartoes = ({ semResponsavel, responsaveis }: CartoesConfigurados) =>
  !semResponsavel.length && responsaveis.every(coluna => !coluna.cartoes.length);

function ColunaDoResponsavel({ coluna: { responsavel, total, totalParcial, cartoesNaFatura, cartoes } }: { coluna: CartoesDoResponsavel }) {
  const quantidade = Number(cartoesNaFatura);
  return (
    <section className="painel dono" aria-label={`Cartões de ${responsavel.nome}`}>
      <h2>{responsavel.nome}</h2>
      <div className="dono-total">
        <strong className={total ? undefined : 'dono-indisponivel'}>{total?.formatado ?? 'Total indisponível'}</strong>
        <span>{totalParcial && 'Subtotal parcial · '}cobrados em {quantidade} {quantidade === 1 ? 'cartão' : 'cartões'}</span>
      </div>
      <div className="dono-cartoes">
        {cartoes.length ? cartoes.map(cartao => <FaixaDoCartao key={cartao.id} cartao={cartao} />)
          : <p className="sem-cartao">Nenhum cartão vinculado.</p>}
      </div>
    </section>
  );
}

function Abrindo() {
  return (
    <>
      <p className="abrindo" role="status"><span className="giro" aria-hidden="true" />Abrindo cartões…</p>
      <div className="donos" aria-hidden="true">
        {[3, 2, 1].map(quantidade => (
          <section className="painel dono" key={quantidade}>
            <span className="esqueleto osso-dono" />
            <div className="dono-cartoes">{Array.from({ length: quantidade }, (_, indice) => <span className="esqueleto osso-faixa" key={indice} />)}</div>
          </section>
        ))}
      </div>
    </>
  );
}
