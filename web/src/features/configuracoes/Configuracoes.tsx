import { Fragment, useEffect, useRef, useState, type ReactNode } from 'react';
import { Link } from 'react-router';
import type { Responsavel } from '../../shared/api/fatura';
import type { CartaoConfigurado, CartoesConfigurados, CartoesDoResponsavel } from '../../shared/api/configuracoes';
import { AvisoDeGravacao } from '../../shared/ui/AvisoDeGravacao';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { Bolinhas } from '../../shared/ui/Pessoa';
import { EditarLimites } from './EditarLimites';
import { FaixaDoCartao, FaixaNoAr, idDaFaixa, semResponsavel, type Destino } from './FaixaDoCartao';
import { QuemAcessa } from './QuemAcessa';
import { useAcessos } from './useAcessos';
import { recebeCartoes, useArraste, type CartaoNoAr } from './useArraste';
import { useCartoes } from './useCartoes';
import './configuracoes.css';

const focarCartao = (id: string) => document.getElementById(idDaFaixa(id))?.focus();

/** Os cartões importados, quem costuma pagar cada um, quem pode acessar e os limites de cada pessoa. */
export function Configuracoes() {
  const { catalogo, falhou, movendo, recusa, confirmado, tentarDeNovo, mover, limitar, reler, avisar, fecharConfirmado } = useCartoes();
  const { quemAcessa, falhou: semAcessos, liberar, remover, esquecer, atualizar, tentarDeNovo: relerAcessos } = useAcessos(avisar);
  const [editando, definirEditando] = useState<string>();
  const { noAr, area, voando, pegar } = useArraste({
    soltar: (cartao, destino) => void mover(cartao, destinoDe(catalogo!, destino)),
    terminar: cartao => focarCartao(cartao.id),
  });
  const aviso = useRef<HTMLElement>(null);

  // O cartão muda de lugar na tela, e o foco vai com ele.
  useEffect(() => {
    if (confirmado?.cartaoId) focarCartao(confirmado.cartaoId);
  }, [confirmado]);
  useEffect(() => {
    if (recusa) void aviso.current?.scrollIntoView({ block: 'nearest' });
  }, [recusa]);

  const responsaveis = catalogo?.responsaveis.map(coluna => coluna.responsavel) ?? [];
  const editada = catalogo?.responsaveis.find(coluna => coluna.responsavel.id === editando);
  const desenhar = (cartao: CartaoConfigurado) => <FaixaDoCartao cartao={cartao}
    responsaveis={responsaveis} movendo={movendo === cartao.id}
    bloqueado={movendo !== undefined} noAr={noAr?.cartao.id === cartao.id} mover={mover} pegar={pegar} />;

  return (
    <main className={'largura configuracoes' + (noAr ? ' arrastando-cartao' : '')} ref={area}>
      <div>
        <h1>Configurações</h1>
        <p>Arraste cada cartão para quem costuma pagar e diga quem pode acessar.</p>
      </div>
      {recusa && <section className="aviso aviso-erro" role="alert" ref={aviso}>
        <IconeCanvas nome="aviso" />
        <div><strong>{recusa.titulo}</strong> {recusa.motivo}</div>
        <button className="tentar" type="button" onClick={tentarDeNovo}>Recarregar</button>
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
        {semAcessos && <section className="aviso aviso-parcial" role="alert">
          <IconeCanvas nome="aviso" />
          <div><strong>Os acessos não carregaram.</strong> Dá para mover cartões. Para ver quem acessa, tente de novo.</div>
          <button className="tentar" type="button" onClick={relerAcessos}>Tentar de novo</button>
        </section>}
        {catalogo.semResponsavel.length > 0 && <section className="sem-dono" aria-label="Sem responsável" {...recebeCartoes(null)}>
          <div>
            <h2>Sem responsável</h2>
            <p>As compras já entram como Você. Arraste o cartão para a coluna de quem costuma pagar.</p>
          </div>
          <div className="sem-dono-cartoes">
            <CartoesDaColuna dono={semResponsavel} cartoes={catalogo.semResponsavel} noAr={noAr} desenhar={desenhar} />
          </div>
        </section>}
        <div className="donos">
          {catalogo.responsaveis.map(coluna => <ColunaQueRecebe key={coluna.responsavel.id} coluna={coluna} responsaveis={responsaveis} noAr={noAr} desenhar={desenhar}
            configurar={() => definirEditando(coluna.responsavel.id)} acessos={<QuemAcessa responsavel={coluna.responsavel} acessos={quemAcessa?.liberados.filter(acesso => acesso.responsavelId === coluna.responsavel.id)}
              entraram={quemAcessa?.entraram.filter(conta => !conta.alcanca.includes(coluna.responsavel.id)) ?? []}
              falhou={semAcessos} liberar={liberar} remover={remover} esquecer={esquecer} atualizar={atualizar} />} />)}
        </div>
      </>}
      {confirmado && <AvisoDeGravacao key={confirmado.cartaoId ?? confirmado.mensagem} mensagem={confirmado.mensagem} fechar={fecharConfirmado} />}
      {editada?.limites && <EditarLimites key={editando} responsavel={editada.responsavel} limites={editada.limites}
        salvar={async pedido => {
          const atuais = await limitar(editada.responsavel, pedido);
          if (!atuais) definirEditando(undefined);
          return atuais;
        }}
        fechar={() => definirEditando(undefined)} reler={reler} />}
      {noAr && <FaixaNoAr cartao={noAr.cartao} origem={noAr.origem} ref={voando} />}
    </main>
  );
}

const semCartoes = ({ semResponsavel, responsaveis }: CartoesConfigurados) =>
  !semResponsavel.length && responsaveis.every(coluna => !coluna.cartoes.length);

const destinoDe = ({ responsaveis }: CartoesConfigurados, id: string | null): Destino =>
  responsaveis.find(coluna => coluna.responsavel.id === id)?.responsavel ?? semResponsavel;

interface ArrasteNaColuna { noAr?: CartaoNoAr; desenhar: (cartao: CartaoConfigurado) => ReactNode }

/** Os cartões na ordem do Finny. A vaga ocupa o lugar do cartão arrastado ou o topo da coluna de destino. */
function CartoesDaColuna({ dono, cartoes, noAr, desenhar }: ArrasteNaColuna & { dono: Destino; cartoes: CartaoConfigurado[] }) {
  const vaga = noAr?.destino === dono.id && <div className="vaga">Soltar em {dono.nome}</div>;
  const saiuDaqui = noAr?.cartao.responsavelId === dono.id;
  return (
    <>
      {!saiuDaqui && vaga}
      {cartoes.map(cartao => (
        <Fragment key={cartao.id}>{noAr?.cartao.id === cartao.id && vaga}{desenhar(cartao)}</Fragment>
      ))}
    </>
  );
}

interface Coluna { coluna: CartoesDoResponsavel; responsaveis: Responsavel[]; configurar: () => void; acessos?: ReactNode }

/** A coluna em que a ADM solta os cartões. */
function ColunaQueRecebe({ noAr, desenhar, ...resto }: ArrasteNaColuna & Coluna) {
  const { responsavel, cartoes } = resto.coluna;
  const vazia = noAr?.destino !== responsavel.id && cartoes.every(cartao => cartao.id === noAr?.cartao.id);
  return (
    <ColunaDoResponsavel {...resto}>
      <CartoesDaColuna dono={responsavel} cartoes={cartoes} noAr={noAr} desenhar={desenhar} />
      {vazia && <p className="sem-cartao">Arraste um cartão para cá.</p>}
    </ColunaDoResponsavel>
  );
}

/** O total, os cartões e os limites de uma pessoa. */
export function ColunaDoResponsavel({ coluna: { responsavel, total, cartoesNaFatura, limites }, responsaveis, configurar, acessos, children }: Coluna & { children: ReactNode }) {
  const quantidade = Number(cartoesNaFatura);
  return (
    <section className="painel dono" aria-label={`Cartões de ${responsavel.nome}`} {...recebeCartoes(responsavel.id)}>
      <div className="dono-topo"><Bolinhas ids={[responsavel.id]} responsaveis={responsaveis} /><h2>{responsavel.nome}</h2>
        {limites && <button className="dono-configurar" type="button" aria-label={`Configurar ${responsavel.nome}`} title="Nome e limites" onClick={configurar}>
          <IconeCanvas nome="config" /></button>}
      </div>
      <div className="dono-total">
        <strong className={total ? undefined : 'dono-indisponivel'}>{total?.formatado ?? 'Total indisponível'}</strong>
        <span>cobrados em {quantidade} {quantidade === 1 ? 'cartão' : 'cartões'}</span>
      </div>
      {acessos}
      <div className="dono-cartoes">{children}</div>
      {limites && <dl className="dono-limites">
        <dt>Parcelados e recorrentes</dt><dd>{limites.parcelados?.formatado ?? 'Sem limite'}</dd>
        <dt>Compras do mês</dt><dd>{limites.comprasDoMes?.formatado ?? 'Sem limite'}</dd>
      </dl>}
    </section>
  );
}

export function Abrindo({ texto = 'Abrindo cartões e acessos…', colunas = [3, 2, 1] }: { texto?: string; colunas?: number[] }) {
  return (
    <>
      <p className="abrindo" role="status"><span className="giro" aria-hidden="true" />{texto}</p>
      <div className="donos" aria-hidden="true">
        {colunas.map(quantidade => (
          <section className="painel dono" key={quantidade}>
            <span className="esqueleto osso-dono" />
            <div className="dono-cartoes">{Array.from({ length: quantidade }, (_, indice) => <span className="esqueleto osso-faixa" key={indice} />)}</div>
          </section>
        ))}
      </div>
    </>
  );
}
