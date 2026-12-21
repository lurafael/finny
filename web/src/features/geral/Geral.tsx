import { memo, useEffect, useRef, useState } from 'react';
import { atualizarFatura, confirmarEstornoSugerido, consultarFatura, desfazerEstorno, type Cartao, type Categoria, type Escolha, type Fatura, type Lancamento, type Responsavel } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { MenuDoResponsavel } from './MenuDoResponsavel';
import { faturaSemLancamentos, ResumoFatura } from './ResumoFatura';
import { useAtribuicoes, type Acompanhamento, type Envio } from './useAtribuicoes';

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

const Totais = memo(function Totais({ fatura }: { fatura: Fatura }) {
  const vazia = faturaSemLancamentos(fatura);
  const categorias = fatura.categorias ?? [];
  const celulas = (valores: Categoria[]) => valores.map(categoria => (
    <td key={categoria.nome} className={categoria.valor.decimal.startsWith('-') ? 'numero negativo' : 'numero'}
      data-rotulo={categoria.nome}>{categoria.valor.formatado}</td>
  ));
  return (
    <section className="painel painel-totais" aria-label="Totais">
      <h2>Totais</h2>
      {vazia ? <p className="vazio">Nenhum lançamento neste vencimento. Total de {fatura.total?.formatado}.</p> : fatura.total ? (
        <table className="totais">
          <thead><tr><th scope="col">Responsável</th>
            {categorias.map(categoria => <th scope="col" className="numero" key={categoria.nome}>{categoria.nome}</th>)}
            <th scope="col" className="numero">Total das faturas</th></tr></thead>
          <tbody>{fatura.totaisPorResponsavel?.map(({ responsavel, categorias: valores, valor }) => (
            <tr key={responsavel.id}><th scope="row">{responsavel.nome}</th>{celulas(valores)}
              <td className={valor.decimal.startsWith('-') ? 'numero negativo' : 'numero'} data-rotulo="Total das faturas"><strong>{valor.formatado}</strong></td></tr>
          ))}</tbody>
          <tfoot><tr><th scope="row">{fatura.situacao === 'parcial' ? 'Subtotal parcial' : 'Total'}</th>{celulas(categorias)}<td className="numero" data-rotulo="Total das faturas">{fatura.total.formatado}</td></tr></tfoot>
        </table>
      ) : <p className="vazio">Sem lançamentos recebidos, não dá para calcular quanto cabe a cada um nas faturas.</p>}
    </section>
  );
});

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

interface AcoesDaFatura {
  responsaveis: Responsavel[];
  bloqueado: boolean;
  salvando: string | null;
  falha: string | null;
  confirmar: (id: string) => void;
  desfazer: (id: string) => void;
  acompanhamentos: Record<string, Acompanhamento | undefined>;
  atribuir: (item: Lancamento, escolha: Escolha) => Promise<string | undefined>;
  repetir: (envio: Envio) => void;
  conferir: (envio: Envio) => void;
}

function descreverLancamento(item: Lancamento) {
  if (item.sugestao) return 'O banco ainda não enviou este crédito. Se ele já aparece na sua fatura, confirme para descontar do total.';
  if (item.emConferencia) return 'Em conferência. O banco enviou mais de um crédito igual, por isso este ajuste está fora do total.';
  return item.data;
}

function AvisoDaAtribuicao({ acompanhamento: { envio, situacao }, acoes }: {
  acompanhamento: Acompanhamento; acoes: AcoesDaFatura;
}) {
  if (situacao === 'salvando') return null;
  if (situacao === 'conflito') return <small role="alert">A atribuição mudou. Revise a compra e tente de novo.</small>;
  if (situacao === 'falha') return <small role="alert">Não deu para salvar. Recarregue a Geral e tente de novo.</small>;
  return (
    <div className="aviso-atribuicao">
      <small role="alert">Não deu para confirmar a alteração.</small>
      <button className="desfazer-ajuste" type="button" disabled={acoes.bloqueado}
        onClick={() => acoes.conferir(envio)}>{situacao === 'conferindo' ? 'Conferindo…' : 'Conferir alteração'}</button>
      <button className="desfazer-ajuste" type="button" disabled={acoes.bloqueado}
        onClick={() => acoes.repetir(envio)}>Repetir alteração</button>
    </div>
  );
}

function LinhaDoLancamento({ item, acoes, agrupado = false }: { item: Lancamento; acoes: AcoesDaFatura; agrupado?: boolean }) {
  const classes = [agrupado && 'linha-agrupada', item.sugestao && 'estorno-sugerido', item.emConferencia && 'ajuste-em-conferencia'];
  const semEtiqueta = item.tipo === 'Compra do mês' || item.tipo === 'Compra' || item.tipo === 'Recorrente';
  const salvando = acoes.salvando === item.id;
  const acompanhamento = acoes.acompanhamentos[item.id];
  const semResultado = acompanhamento?.situacao === 'indeterminada' || acompanhamento?.situacao === 'conferindo';
  return (
    <tr className={classes.filter(Boolean).join(' ') || undefined}>
      <th scope="row">
        {item.descricao}{item.manual && <span className="estorno-manual">Manual</span>}
        <small>{descreverLancamento(item)}</small>
        {item.manual && <button className="desfazer-ajuste" type="button" disabled={acoes.bloqueado}
          onClick={() => acoes.desfazer(item.id)}>{salvando ? 'Desfazendo…' : 'Desfazer'}</button>}
        {acoes.falha === item.id && <small role="alert">Não deu para salvar. Recarregue a Geral e tente de novo.</small>}
        {acompanhamento && <AvisoDaAtribuicao acompanhamento={acompanhamento} acoes={acoes} />}
      </th>
      <td className={item.valor.decimal.startsWith('-') ? 'numero negativo' : 'numero'} data-rotulo="Valor"><strong>{item.valor.formatado}</strong></td>
      <td data-rotulo="Tipo">{semEtiqueta ? item.tipo
        : <span className={item.tipo.startsWith('Estorno') ? 'tipo-lancamento tipo-estorno' : 'tipo-lancamento'}>{item.tipo}</span>}</td>
      <td data-rotulo={item.sugestao ? 'Ação' : 'Responsável'}>
        {item.sugestao
          ? <button className="confirmar-estorno" type="button" disabled={acoes.bloqueado}
              onClick={() => acoes.confirmar(item.id)}>{salvando ? 'Confirmando…' : 'Confirmar'}</button>
          : item.atribuicao
            ? <MenuDoResponsavel item={item} responsaveis={acoes.responsaveis} bloqueado={acoes.bloqueado || semResultado}
                salvando={acompanhamento?.situacao === 'salvando'} escolher={escolha => acoes.atribuir(item, escolha)} />
            : item.responsavel}
      </td>
    </tr>
  );
}

function CompraAgrupada({ compra, acoes }: { compra: Lancamento; acoes: AcoesDaFatura }) {
  const [aberta, definirAberta] = useState(compra.pendente ?? false);
  useEffect(() => {
    if (compra.pendente) definirAberta(true);
  }, [compra.pendente]);
  return (
    <>
      <tr className="compra-agrupada">
        <th scope="row">
          <button type="button" aria-expanded={aberta} onClick={() => definirAberta(!aberta)}>{compra.descricao}</button>
          <small>{compra.data}</small>
        </th>
        <td className={compra.valor.decimal.startsWith('-') ? 'numero negativo' : 'numero'} data-rotulo="Valor"><strong>{compra.valor.formatado}</strong></td>
        <td data-rotulo="Tipo">{compra.tipo}</td>
        <td data-rotulo="Responsável">{compra.responsavel}</td>
      </tr>
      {aberta && compra.itens?.map(item => <LinhaDoLancamento key={item.id} item={item} acoes={acoes} agrupado />)}
    </>
  );
}

function CartaoDaFatura({ cartao, acoes }: { cartao: Cartao; acoes: AcoesDaFatura }) {
  const linhas = cartao.lancamentos?.length ?? 0;
  const quantidade = cartao.lancamentos?.flatMap(item => item.itens ?? [item])
    .filter(item => !item.sugestao && !item.emConferencia).length ?? 0;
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
      {linhas ? (
        <table className="linhas">
          <thead><tr><th scope="col">Lançamento</th><th scope="col" className="numero">Valor</th><th scope="col">Tipo</th><th scope="col">Responsável</th></tr></thead>
          <tbody>
            {cartao.lancamentos?.map(item => item.itens
              ? <CompraAgrupada key={'compra-' + item.id} compra={item} acoes={acoes} />
              : <LinhaDoLancamento key={item.id} item={item} acoes={acoes} />)}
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
  const [ajustando, definirAjustando] = useState<string | null>(null);
  const [falhaDoAjuste, definirFalhaDoAjuste] = useState<string | null>(null);
  const contexto = useRef<AbortController>(undefined);
  const atribuicoes = useAtribuicoes(contexto, leitura => {
    definirFatura(leitura);
    definirErro(false);
  });
  const ocupado = atualizando || ajustando !== null || atribuicoes.emAndamento;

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
    if (ocupado || !signal) return;
    definirAtualizando(true);
    definirFalhaDoAjuste(null);
    atribuicoes.limparAvisos();
    try {
      const leitura = await atualizarFatura(signal);
      if (signal.aborted) return;
      definirFatura(leitura);
      definirErro(false);
      atribuicoes.reavaliar(leitura);
    } catch {
      if (!signal.aborted) definirErro(true);
    } finally {
      if (!signal.aborted) definirAtualizando(false);
    }
  }

  async function ajustar(id: string, salvar: (id: string, signal: AbortSignal) => Promise<Fatura>) {
    const signal = contexto.current?.signal;
    if (ocupado || !signal) return;
    definirAjustando(id);
    definirFalhaDoAjuste(null);
    atribuicoes.limparAvisos();
    try {
      const leitura = await salvar(id, signal);
      if (signal.aborted) return;
      definirFatura(leitura);
      definirErro(false);
      atribuicoes.reavaliar(leitura);
    } catch {
      if (!signal.aborted) definirFalhaDoAjuste(id);
    } finally {
      if (!signal.aborted) definirAjustando(null);
    }
  }

  // Uma operação por vez nesta aba, para que as respostas sejam exibidas na ordem em que foram pedidas.
  async function atribuir(envio: Envio) {
    if (ocupado) return;
    definirFalhaDoAjuste(null);
    return atribuicoes.atribuir(envio);
  }

  const acoes: AcoesDaFatura = {
    responsaveis: fatura?.responsaveis ?? [],
    bloqueado: ocupado,
    salvando: ajustando,
    falha: falhaDoAjuste,
    confirmar: id => ajustar(id, confirmarEstornoSugerido),
    desfazer: id => ajustar(id, desfazerEstorno),
    acompanhamentos: atribuicoes.acompanhamentos,
    atribuir: (item, escolha) => atribuir({ id: item.id, versao: item.atribuicao!.versao, escolha }),
    repetir: envio => void atribuir(envio),
    conferir: envio => { if (!ocupado) void atribuicoes.conferir(envio); },
  };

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
            <ResumoFatura fatura={fatura} atualizando={atualizando} bloqueado={ocupado} atualizar={atualizar} />
            {!erro && <AvisoDeCobertura fatura={fatura} atualizando={atualizando} tentar={atualizar} />}
            {atribuicoes.saiuDaFatura && <section className="aviso aviso-parcial" role="alert">
              <IconeCanvas nome="aviso" />
              <div><strong>A compra saiu da fatura em aberto.</strong> Estes são os valores atuais.</div>
            </section>}
            <Totais fatura={fatura} />
            {fatura.total && <div className="lista-cartoes">
              {fatura.cartoes?.map(cartao => <CartaoDaFatura key={cartao.id} cartao={cartao} acoes={acoes} />)}
            </div>}
          </>}
    </main>
  );
}
