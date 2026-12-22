import { memo, useEffect, useRef, useState } from 'react';
import { useSearchParams } from 'react-router';
import { PedidoRecusado } from '../../shared/api/cliente';
import { atualizarFatura, confirmarEstornoSugerido, consultarFatura, desfazerEstorno, type Categoria, type Fatura } from '../../shared/api/fatura';
import { AvisoDeGravacao } from '../../shared/ui/AvisoDeGravacao';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { FalhaDaDivisao, FalhaDoDesfazimento } from './AvisosDaDivisao';
import type { AcoesDaFatura } from './CartaoDaFatura';
import { versaoDe } from './divisao';
import { ListaDeLancamentos } from './ListaDeLancamentos';
import { NavegacaoDaFatura, type Navegacao } from './NavegacaoDaFatura';
import { faturaSemLancamentos, ResumoFatura } from './ResumoFatura';
import { idDoControle } from './MenuDoResponsavel';
import { encontrar, useAtribuicoes, type Envio, type GravacaoConfirmada, type Lote } from './useAtribuicoes';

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

/** A Geral ou a aba de uma pessoa. A aba faz parte do endereço, por isso continua aberta depois de recarregar. */
export function Geral() {
  const [parametros, definirParametros] = useSearchParams();
  const responsavelId = parametros.get('responsavel') ?? undefined;
  const [navegacao, definirNavegacao] = useState<Navegacao>();
  const [ocupado, definirOcupado] = useState(false);

  return (
    <main className="largura geral">
      <h1 className="visualmente-oculto">Geral</h1>
      {navegacao && <NavegacaoDaFatura navegacao={navegacao} ativa={responsavelId} bloqueada={ocupado}
        escolher={id => definirParametros(id ? { responsavel: id } : {})} />}
      {/* Cada aba começa do zero, sem mostrar os dados nem receber as respostas da anterior. */}
      <FaturaDaVisao key={responsavelId ?? 'geral'} responsavelId={responsavelId} aoLer={definirNavegacao} aoOcupar={definirOcupado}
        aoPerderAba={() => definirParametros({}, { replace: true })} />
    </main>
  );
}

/** A aba pedida não existe mais: o último cartão saiu dela ou o endereço está errado. */
const abaIndisponivel = (erro: unknown) => erro instanceof PedidoRecusado && (erro.status === 404 || erro.status === 400);

function FaturaDaVisao({ responsavelId, aoLer, aoOcupar, aoPerderAba }: {
  /** Ausente na Geral. */
  responsavelId?: string;
  aoLer: (navegacao: Navegacao) => void;
  aoOcupar: (ocupado: boolean) => void;
  aoPerderAba: () => void;
}) {
  // A leitura desta visão sem busca nem categoria.
  const [integral, definirIntegral] = useState<Fatura>();
  // A consulta filtrada também traz os valores integrais, mais novos que os da última leitura integral.
  const [filtrada, definirFiltrada] = useState<Fatura>();
  const fatura = filtrada ?? integral;
  const [erro, definirErro] = useState(false);
  const [atualizando, definirAtualizando] = useState(false);
  const [ajustando, definirAjustando] = useState<string | null>(null);
  const [falhaDoAjuste, definirFalhaDoAjuste] = useState<string | null>(null);
  const contexto = useRef<AbortController>(undefined);
  const atribuicoes = useAtribuicoes(contexto, exibirResposta);
  const ocupado = atualizando || ajustando !== null || atribuicoes.emAndamento;

  useEffect(() => {
    aoOcupar(ocupado);
    return () => aoOcupar(false);
  }, [ocupado]);

  function exibirIntegral(leitura: Fatura) {
    definirIntegral(leitura);
    definirFiltrada(undefined);
    aoLer(leitura);
  }

  /** Quem atualiza ou edita recebe a fatura da Geral. Na aba de uma pessoa, a tela consulta de novo os cartões dela. */
  function exibirResposta(leitura: Fatura): void | Promise<void> {
    if (responsavelId) return consultarAba();
    exibirIntegral(leitura);
    definirErro(false);
  }

  async function consultarAba() {
    const signal = contexto.current!.signal;
    try {
      const leitura = await consultarFatura(signal, { responsavelId });
      if (signal.aborted) return;
      exibirIntegral(leitura);
      definirErro(false);
    } catch (erro) {
      if (signal.aborted) return;
      if (abaIndisponivel(erro)) aoPerderAba();
      else definirErro(true);
    }
  }

  useEffect(() => {
    // Vale para todas as chamadas desta montagem. Ao sair da área privada, as respostas pendentes são descartadas.
    const requisicao = new AbortController();
    contexto.current = requisicao;

    async function abrir() {
      if (responsavelId) return consultarAba();
      const anterior = await consultarFatura(requisicao.signal);
      const leitura = anterior.situacao === 'primeiraLeitura'
        ? await atualizarFatura(requisicao.signal)
        : anterior;
      if (!requisicao.signal.aborted) exibirIntegral(leitura);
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
      const consulta = exibirResposta(leitura);
      if (consulta) await consulta;
      if (signal.aborted) return;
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
      const consulta = exibirResposta(leitura);
      if (consulta) await consulta;
      if (signal.aborted) return;
      atribuicoes.reavaliar(leitura);
    } catch {
      if (!signal.aborted) definirFalhaDoAjuste(id);
    } finally {
      if (!signal.aborted) definirAjustando(null);
    }
  }

  // Uma operação por vez nesta aba, para que as respostas sejam exibidas na ordem em que foram pedidas.
  async function editar(envio: Envio) {
    if (ocupado) return;
    definirFalhaDoAjuste(null);
    return atribuicoes.editar(envio);
  }

  function desfazerLote(lote: Lote) {
    if (ocupado) return;
    definirFalhaDoAjuste(null);
    document.getElementById(idDoControle(lote.ancora))?.focus();
    void atribuicoes.desfazerLote(lote);
  }

  function reverter({ reversao, lote }: GravacaoConfirmada) {
    if (lote) return desfazerLote(lote);
    if (!reversao) return;
    // O aviso some com o botão, então o foco vai para a compra.
    document.getElementById(idDoControle(reversao.id))?.focus();
    void editar(reversao);
  }

  // Com filtro ativo, a leitura mais nova é a filtrada, mas a compra pode estar fora dela.
  const compraAtual = (id: string) => encontrar(filtrada, id) ?? encontrar(integral, id);
  const podeReverter = ({ reversao, lote }: GravacaoConfirmada) =>
    reversao ? versaoDe(compraAtual(reversao.id)) === reversao.versao
      : lote !== undefined && versaoDe(compraAtual(lote.ancora)) === lote.versao;
  const divisoesComFalha = Object.values(atribuicoes.acompanhamentos).flatMap(item => {
    const atual = item?.situacao === 'falha' && item.envio.edicao.tipo !== 'atribuir' && compraAtual(item.envio.id);
    return atual ? [{ envio: item!.envio, atual }] : [];
  });

  const acoes: AcoesDaFatura = {
    responsaveis: fatura?.responsaveis ?? [],
    bloqueado: ocupado,
    salvando: ajustando,
    falha: falhaDoAjuste,
    confirmar: id => ajustar(id, confirmarEstornoSugerido),
    desfazer: id => ajustar(id, desfazerEstorno),
    acompanhamentos: atribuicoes.acompanhamentos,
    editar: (compra, edicao) => editar({ id: compra.id, versao: versaoDe(compra)!, compra, edicao }),
    editarParcelas: async (id, pedido, resultado) => {
      definirFalhaDoAjuste(null);
      await atribuicoes.editarParcelas(id, pedido, resultado);
    },
    reler: () => void atribuicoes.reler(),
    repetir: envio => void editar(envio),
    conferir: envio => { if (!ocupado) void atribuicoes.conferir(envio); },
  };

  return (
    <>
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
        !fatura ? (responsavelId ? <p className="abrindo" role="status"><span className="giro" aria-hidden="true" />Abrindo a fatura…</p> : <PrimeiraLeitura />) :
          <>
            <ResumoFatura fatura={fatura} atualizando={atualizando} bloqueado={ocupado} atualizar={atualizar} />
            {!erro && <AvisoDeCobertura fatura={fatura} atualizando={atualizando} tentar={atualizar} />}
            {atribuicoes.saiuDaFatura && <section className="aviso aviso-parcial" role="alert">
              <IconeCanvas nome="aviso" />
              <div><strong>A compra saiu da fatura em aberto.</strong> Estes são os valores atuais.</div>
            </section>}
            {divisoesComFalha.map(({ envio, atual }) => <FalhaDaDivisao key={envio.id} envio={envio} atual={atual}
              bloqueado={ocupado} repetir={acoes.repetir} />)}
            {atribuicoes.desfazimento && <FalhaDoDesfazimento desfazimento={atribuicoes.desfazimento} bloqueado={ocupado}
              repetir={desfazerLote} />}
            <Totais fatura={fatura} />
            {fatura.total && integral && <ListaDeLancamentos integral={integral} responsavelId={responsavelId} acoes={acoes} contexto={contexto}
              aoConsultar={definirFiltrada} aoReler={exibirIntegral} />}
          </>}
      {atribuicoes.confirmada && <AvisoDeGravacao mensagem={atribuicoes.confirmada.mensagem} fechar={atribuicoes.fecharConfirmada}>
        {podeReverter(atribuicoes.confirmada) && <button type="button" disabled={ocupado}
          onClick={() => reverter(atribuicoes.confirmada!)}>Desfazer</button>}
      </AvisoDeGravacao>}
    </>
  );
}
