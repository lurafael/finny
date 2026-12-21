import { useEffect, useRef, useState } from 'react';
import { atualizarFatura, consultarFatura, type Cartao, type Fatura } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { faturaSemLancamentos, ResumoFatura } from './ResumoFatura';

function PrimeiraLeitura() {
  return (
    <>
      <section className="fatura fatura-inicial" aria-label="Primeira leitura">
        <h2>Primeira leitura dos seus cartões</h2>
        <p role="status"><span className="giro" aria-hidden="true" />Buscando a fatura em aberto no banco…</p>
        <span>O total aparece quando os lançamentos chegarem.</span>
      </section>
      <section className="painel totais-esqueleto" aria-label="Totais" aria-busy="true">
        <h2>Totais</h2>
        <div className="ossos"><span className="esqueleto" /><span className="esqueleto oitenta-seis" /></div>
      </section>
      {[1, 2].map(numero => (
        <div className="painel painel-esqueleto" aria-hidden="true" key={numero}>
          <div className="ossos-cabecalho">
            <span className="esqueleto osso-icone" /><span className="esqueleto osso-titulo" />
            <span className="esqueleto osso-subtotal" />
          </div>
          <div className="ossos ossos-linhas">
            <span className="esqueleto" /><span className="esqueleto noventa-dois" /><span className="esqueleto noventa-seis" />
          </div>
        </div>
      ))}
    </>
  );
}

function Totais({ fatura }: { fatura: Fatura }) {
  const vazia = faturaSemLancamentos(fatura);
  const categorias = fatura.categorias ?? [];
  const valores = categorias.map(categoria => (
    <td key={categoria.nome} className={categoria.valor?.decimal?.startsWith('-') ? 'numero negativo' : 'numero'}
      data-rotulo={categoria.nome}>{categoria.valor?.formatado}</td>
  ));
  return (
    <section className="painel painel-totais" aria-label="Totais">
      <h2>Totais</h2>
      {vazia ? <p className="vazio">Nenhum lançamento neste vencimento. Total de {fatura.total?.formatado}.</p> : fatura.total ? (
        <table className="totais">
          <thead><tr><th scope="col">Responsável</th>
            {categorias.map(categoria => <th scope="col" className="numero" key={categoria.nome}>{categoria.nome}</th>)}
            <th scope="col" className="numero">Total das faturas</th></tr></thead>
          <tbody><tr><th scope="row">Você</th>{valores}<td className="numero"><strong>{fatura.total.formatado}</strong></td></tr></tbody>
          <tfoot><tr><th scope="row">{fatura.situacao === 'parcial' ? 'Subtotal parcial' : 'Total'}</th>{valores}<td className="numero">{fatura.total.formatado}</td></tr></tfoot>
        </table>
      ) : <p className="vazio">Sem lançamentos recebidos, não dá para calcular quanto cabe a cada um nas faturas.</p>}
    </section>
  );
}

const listaDeOrigens = new Intl.ListFormat('pt-BR');

function AvisoDeCobertura({ fatura, atualizando, tentar }: {
  fatura: Fatura; atualizando: boolean; tentar: () => void;
}) {
  const incompletas = fatura.cobertura?.filter(origem => origem.situacao !== 'completa') ?? [];
  if (fatura.situacao === 'completa') return null;
  const parcial = fatura.situacao === 'parcial';
  const comDados = fatura.situacao === 'falhaComDados';
  const ausentes = [...new Set(incompletas.filter(origem => origem.situacao === 'indisponivel').map(origem => origem.origem))];
  const origens = [...new Set(incompletas.map(origem => origem.origem))];
  const tituloParcial = ausentes.length
    ? 'Faltam lançamentos de ' + listaDeOrigens.format(ausentes) + '.'
    : origens.length ? 'Dados incompletos de ' + listaDeOrigens.format(origens) + '.' : 'Leitura parcial.';
  return (
    <section className={parcial ? 'aviso aviso-parcial' : 'aviso aviso-erro'} role="alert">
      <IconeCanvas nome="aviso" />
      <div>
        {parcial ? <>
          <strong>{tituloParcial}</strong>{' '}
          {[...new Set(incompletas.map(origem => origem.motivo))].filter(Boolean).join(' ')}{' '}
          O que já chegou continua na lista.
        </> : <>
          <strong>{fatura.vencimentoExibicao ? 'Não deu para carregar a fatura de ' + fatura.vencimentoExibicao + '.' : 'Não deu para carregar a fatura.'}</strong>{' '}
          {[...new Set(incompletas.map(origem => origem.motivo))].filter(Boolean).join(' ')}{' '}
          {!comDados && 'Isso não quer dizer fatura zerada.'}
        </>}
        {comDados && <p>Última leitura útil: {fatura.ultimaLeituraExibicao}.</p>}
      </div>
      <button className="tentar" type="button" onClick={tentar} disabled={atualizando}>
        {atualizando ? 'Tentando…' : 'Tentar de novo'}
      </button>
    </section>
  );
}

function Bandeira({ nome }: { nome: string }) {
  switch (nome.toLowerCase()) {
    case 'mastercard':
      return <span className="bandeira mastercard" role="img" aria-label="Mastercard"><i /><i /></span>;
    case 'visa':
      return <span className="bandeira visa">VISA</span>;
    case 'elo':
      return <span className="bandeira elo">elo</span>;
    default:
      return <span className="bandeira">{nome}</span>;
  }
}

const coresCartao: Record<string, string> = {
  itau: 'itau', nubank: 'nubank', santander: 'santander', inter: 'inter', c6: 'c6',
};

function CartaoDaFatura({ cartao }: { cartao: Cartao }) {
  const quantidade = cartao.lancamentos?.length ?? 0;
  const indisponivel = cartao.situacao === 'indisponivel';
  const banco = cartao.nome?.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().split(' ')[0] ?? '';
  const cor = coresCartao[banco] ?? 'outro';
  return (
    <section className={'painel cartao banco-' + cor} aria-label={cartao.nome}>
      <header className="cartao-cabecalho">
        <span className="icone-cartao" aria-hidden="true" />
        <div>
          <h3>{cartao.nome} {cartao.bandeira && <Bandeira nome={cartao.bandeira} />}
            {cartao.semResponsavel && <span className="sem-responsavel">Sem responsável</span>}
            {indisponivel && <span className="sem-responsavel">Não chegou</span>}
          </h3>
          <p>{indisponivel ? 'aguardando o banco' : <>{quantidade} {quantidade === 1 ? 'lançamento' : 'lançamentos'}</>}
            {cartao.vencimentoExibicao && <> · vence em {cartao.vencimentoExibicao}</>}</p>
        </div>
        <div className="subtotal"><small>Subtotal</small><strong>{cartao.subtotal?.formatado ?? 'Indisponível'}</strong></div>
      </header>
      {quantidade ? (
        <table className="linhas">
          <thead><tr><th scope="col">Lançamento</th><th scope="col" className="numero">Valor</th><th scope="col">Tipo</th><th scope="col">Responsável</th></tr></thead>
          <tbody>
            {cartao.lancamentos?.map(item => (
              <tr key={item.id}>
                <th scope="row">{item.descricao}<small>{item.data}</small></th>
                <td className={item.valor?.decimal?.startsWith('-') ? 'numero negativo' : 'numero'} data-rotulo="Valor"><strong>{item.valor?.formatado}</strong></td>
                <td data-rotulo="Tipo">{item.tipo === 'Compra do mês' || item.tipo === 'Compra' || item.tipo === 'Recorrente'
                  ? item.tipo : <span className="tipo-lancamento">{item.tipo}</span>}</td>
                <td data-rotulo="Responsável">Você</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : <p className="vazio">{cartao.subtotal
        ? 'Sem lançamentos neste vencimento.'
        : 'Os lançamentos deste cartão ainda não chegaram. O valor dele está fora do subtotal.'}</p>}
    </section>
  );
}

export function Geral() {
  const [fatura, definirFatura] = useState<Fatura>();
  const [erro, definirErro] = useState(false);
  const [atualizando, definirAtualizando] = useState(false);
  const contexto = useRef<AbortController>(undefined);

  useEffect(() => {
    // Vale para todas as chamadas desta montagem. Ao sair da área privada, as respostas pendentes são descartadas.
    const requisicao = new AbortController();
    contexto.current = requisicao;

    async function abrir() {
      const anterior = await consultarFatura(requisicao.signal);
      const leitura = anterior.situacao === 'primeiraLeitura'
        ? await atualizarFatura(requisicao.signal)
        : anterior;
      if (!requisicao.signal.aborted) definirFatura(leitura);
    }

    abrir().catch(() => {
      if (!requisicao.signal.aborted) definirErro(true);
    });
    return () => requisicao.abort();
  }, []);

  async function atualizar() {
    const signal = contexto.current?.signal;
    if (atualizando || !signal) return;
    definirAtualizando(true);
    try {
      const leitura = await atualizarFatura(signal);
      if (signal.aborted) return;
      definirFatura(leitura);
      definirErro(false);
    } catch {
      if (!signal.aborted) definirErro(true);
    } finally {
      if (!signal.aborted) definirAtualizando(false);
    }
  }

  return (
    <main className="largura geral">
      <h1 className="visualmente-oculto">Geral</h1>
      {erro && <section className="aviso aviso-erro" role="alert">
        <div>
          <strong>Não deu para consultar a fatura.</strong>
          {fatura?.ultimaLeituraExibicao && <p>Última leitura útil: {fatura.ultimaLeituraExibicao}.</p>}
        </div>
        <button className="tentar" type="button" onClick={atualizar} disabled={atualizando}>
          {atualizando ? 'Tentando…' : 'Tentar de novo'}
        </button>
      </section>}
      {erro && !fatura ? null :
        !fatura ? <PrimeiraLeitura /> :
          <>
            {fatura.vencimentoExibicao && (
              <div className="vencimento"><small>Vencimento</small><strong>{fatura.vencimentoExibicao}</strong></div>
            )}
            <ResumoFatura fatura={fatura} atualizando={atualizando} atualizar={atualizar} />
            {!erro && <AvisoDeCobertura fatura={fatura} atualizando={atualizando} tentar={atualizar} />}
            <Totais fatura={fatura} />
            {fatura.total && <div className="lista-cartoes">
              {fatura.cartoes?.map(cartao => <CartaoDaFatura key={cartao.id} cartao={cartao} />)}
            </div>}
          </>}
    </main>
  );
}
