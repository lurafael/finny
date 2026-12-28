import { memo, useEffect, useRef, useState } from 'react';
import { createPortal, flushSync } from 'react-dom';
import { useSearchParams } from 'react-router';
import { PedidoRecusado } from '../../shared/api/cliente';
import { atualizarFatura, avisoDaAba, confirmarEstornoSugerido, consultarFatura, desfazerEstorno, responderVencimento, type CadastroDeGasto, type Categoria, type Fatura, type Tela } from '../../shared/api/fatura';
import { AvisoDeGravacao } from '../../shared/ui/AvisoDeGravacao';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { Pessoa } from '../../shared/ui/Pessoa';
import { AdicionarLancamento } from './AdicionarLancamento';
import { AdicionarResponsavel } from './AdicionarResponsavel';
import { FalhaDaDivisao, FalhaDoDesfazimento } from './AvisosDaDivisao';
import type { AcoesDaFatura } from './CartaoDaFatura';
import { ComprasSemVencimento, ID_DAS_PERGUNTAS } from './ComprasSemVencimento';
import { versaoDe } from './divisao';
import { FiltroDeCartoes } from './FiltroDeCartoes';
import { ID_DA_LISTA, ListaDeLancamentos } from './ListaDeLancamentos';
import { NavegacaoDaFatura, type Navegacao } from './NavegacaoDaFatura';
import { focarNovo } from './Novo';
import { ResumoDePixEOutros } from './PixEOutros';
import { mesPorExtenso, PIX_E_OUTROS, temParte, type AlvoDoPix, type Gasto } from './gastos';
import { mesmaSelecao, selecaoDe } from './recorte';
import { faturaSemLancamentos, ResumoFatura } from './ResumoFatura';
import { GastosDaPessoa } from './ResumoPessoal';
import { UltimasParcelas } from './UltimasParcelas';
import { AvisoDoTipo } from './AvisoDoTipo';
import { idDoControle } from './MenuDoResponsavel';
import { focarTipo } from './MenuDoTipo';
import { NOMES_DOS_TIPOS, type Tipo } from './tipos';
import { useTipos, type Troca } from './useTipos';
import { useGastos, type GastoGravado, type MudancaDoGasto } from './useGastos';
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
  const pix = fatura.pixEOutros;
  const vazia = !pix && faturaSemLancamentos(fatura);
  const categorias = fatura.categorias ?? [];
  const celulas = (valores: Categoria[]) => valores.map(categoria => (
    <td key={categoria.nome} className={categoria.valor.decimal.startsWith('-') ? 'numero negativo' : 'numero'}
      data-rotulo={categoria.nome}>{categoria.valor.formatado}</td>
  ));
  return (
    <section className="painel painel-totais" aria-label="Totais">
      <h2>Totais</h2>
      {vazia ? <p className="vazio">Nenhum lançamento neste vencimento. Total de {fatura.total?.formatado}.</p> : fatura.total || pix ? (
        <table className="totais">
          <thead><tr><th scope="col">Responsável</th>
            {categorias.map(categoria => <th scope="col" className="numero" key={categoria.nome}>{categoria.nome}</th>)}
            {fatura.total && <th scope="col" className="numero">Total das faturas</th>}
            {pix && <th scope="col" className="numero coluna-pix">{PIX_E_OUTROS}</th>}</tr></thead>
          <tbody>{fatura.totaisPorResponsavel?.map(({ responsavel, categorias: valores, valor, pixEOutros }) => (
            <tr key={responsavel.id}><th scope="row"><Pessoa nome={responsavel.nome} ids={[responsavel.id]} responsaveis={fatura.responsaveis ?? []} /></th>{celulas(valores)}
              {valor && <td className={valor.decimal.startsWith('-') ? 'numero negativo' : 'numero'} data-rotulo="Total das faturas"><strong>{valor.formatado}</strong></td>}
              {pix && <td className="numero coluna-pix" data-rotulo={PIX_E_OUTROS}>{pixEOutros ? <strong>{pixEOutros.formatado}</strong> : '—'}</td>}</tr>
          ))}</tbody>
          <tfoot><tr><th scope="row">{selecaoDe(fatura) ? 'Total do recorte' : 'Total'}</th>{celulas(categorias)}
            {fatura.total && <td className="numero" data-rotulo="Total das faturas">{fatura.total.formatado}</td>}
            {pix && <td className="numero coluna-pix" data-rotulo={PIX_E_OUTROS}>{pix.total.formatado}</td>}</tr></tfoot>
        </table>
      ) : <p className="vazio">Sem lançamentos recebidos, não dá para calcular quanto cabe a cada um nas faturas.</p>}
    </section>
  );
});

const listaDeOrigens = new Intl.ListFormat('pt-BR');

function AvisoDeCobertura({ fatura, atualizando, tentar }: {
  fatura: Fatura; atualizando: boolean;
  tentar: () => void;
}) {
  const pendentes = fatura.cobertura?.filter(origem => origem.situacao !== 'completa') ?? [];
  // O que só depende de resposta já aparece em ComprasSemVencimento, e tentar de novo não resolve.
  const incompletas = pendentes.filter(origem => !origem.dependeDeResposta);
  if (fatura.situacao === 'completa' || (fatura.situacao === 'parcial' && pendentes.length > 0 && !incompletas.length)) return null;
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
          <strong>{fatura.mes ? 'Não deu para carregar a fatura de ' + fatura.mes.nomeComAno + '.' : 'Não deu para carregar a fatura.'}</strong>{' '}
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

/** A pessoa liberada pode não ter cartão no mês. As setas continuam na navegação. */
function SemCartoesNoMes({ mes }: { mes: Fatura['mes'] }) {
  return (
    <section className="revisao-vazia" role="status"><div>
      <strong>Nenhum cartão seu {mes ? 'em ' + mes.nome.toLowerCase() : 'por enquanto'}</strong>
      {mes && <p>Use as setas para ver outro mês.</p>}
    </div></section>
  );
}

function AvisoDoRecorte({ fatura, bloqueado, mostrarTodos }: { fatura: Fatura; bloqueado: boolean; mostrarTodos: () => void }) {
  const cartoes = fatura.cartoesDaVisao ?? [];
  const fora = cartoes.filter(cartao => !cartao.selecionado).map(cartao => cartao.nome);
  if (!fora.length) return null;
  return (
    <section className="aviso aviso-recorte" role="status">
      <IconeCanvas nome="info" />
      <div>
        <strong>Você está vendo {cartoes.length - fora.length} de {cartoes.length} cartões.</strong>{' '}
        {listaDeOrigens.format(fora)} {fora.length === 1 ? 'ficou' : 'ficaram'} fora do recorte.{' '}
        {fatura.abaAtiva ? 'Os valores e a lista' : 'A lista e Totais'} usam só os cartões marcados.
      </div>
      <button className="tentar" type="button" disabled={bloqueado} onClick={mostrarTodos}>Mostrar todos os cartões</button>
    </section>
  );
}

/** A Geral ou a aba de uma pessoa, em um mês. Os dois fazem parte do endereço, por isso continuam abertos depois de recarregar. A convidada só tem as abas que alcança, e o servidor escolhe a primeira. */
export function Geral({ convidada }: { convidada: boolean }) {
  const [parametros, definirParametros] = useSearchParams();
  const responsavelId = parametros.get('responsavel') ?? undefined;
  // Sem mês no endereço, o servidor escolhe o inicial.
  const mes = parametros.get('mes') ?? undefined;
  const [navegacao, definirNavegacao] = useState<Navegacao>();
  const [ocupado, definirOcupado] = useState(false);
  const [lugarDoFiltro, definirLugarDoFiltro] = useState<HTMLElement | null>(null);
  // Ficam aqui porque o cadastro pode trocar a aba pela Geral, e o aviso e o foco acompanham o gasto.
  const [gastoGravado, definirGastoGravado] = useState<GastoGravado>();
  const [alvoDoPix, definirAlvoDoPix] = useState<AlvoDoPix>();

  /** A aba e o mês mudam separados: trocar um mantém o outro. */
  function abrir(visao: { responsavelId?: string; mes?: string }, substituir = false) {
    definirParametros({ ...(visao.responsavelId && { responsavel: visao.responsavelId }), ...(visao.mes && { mes: visao.mes }) }, { replace: substituir });
  }

  // Quando a atualização muda o mês inicial, a tela continua no que mostrava. Trocar de aba também.
  const mesDaVisao = mes ?? (navegacao?.mes?.inicial === false ? navegacao.mes.id : undefined);

  function escolher(visao: { responsavelId?: string; mes?: string }) {
    definirGastoGravado(undefined);
    definirAlvoDoPix(undefined);
    abrir(visao);
  }

  return (
    <main className="largura geral">
      <h1 className="visualmente-oculto">{convidada ? 'Fatura' : 'Geral'}</h1>
      {navegacao && <NavegacaoDaFatura navegacao={navegacao} semGeral={convidada}
        ativa={responsavelId ?? (convidada ? navegacao.abaAtiva ?? undefined : undefined)} bloqueada={ocupado}
        mes={mes} escolherMes={id => escolher({ responsavelId, mes: id })} escolher={id => escolher({ responsavelId: id, mes: mesDaVisao })} lugarDoFiltro={definirLugarDoFiltro} />}
      {/* Cada aba e cada mês começam do zero, sem mostrar os dados nem receber as respostas da visão anterior. */}
      <FaturaDaVisao key={`${mes ?? 'inicial'}:${responsavelId ?? 'geral'}`} mes={mes} responsavelId={responsavelId} convidada={convidada} lugarDoFiltro={lugarDoFiltro} aoLer={definirNavegacao} aoOcupar={definirOcupado}
        aoPerderAba={() => abrir({ mes }, true)} aoPerderMes={() => abrir({ responsavelId }, true)}
        irParaGeral={() => abrir({ mes: mesDaVisao })} abrirMes={id => escolher({ responsavelId, mes: id })}
        gastoGravado={gastoGravado} aoGravarGasto={definirGastoGravado} alvoDoPix={alvoDoPix} mostrarPix={definirAlvoDoPix} />
    </main>
  );
}

/** O banco da compra pode estar fechado. Nesse caso, o foco vai para a lista. */
const focarCompra = (id: string) => (document.getElementById(idDoControle(id)) ?? document.getElementById(ID_DA_LISTA))?.focus();

/** O recorte pedido não existe mais: um cartão saiu da visão ou o endereço está errado. */
const recorteIndisponivel = (erro: unknown) => erro instanceof PedidoRecusado && (erro.status === 404 || erro.status === 400);

/** O mês do endereço não pode ser aberto. A aba sem cartão no mês também responde 404, mas sem detalhe. */
const mesIndisponivel = (erro: unknown) => erro instanceof PedidoRecusado
  && ((erro.status === 404 && erro.detalhe !== undefined) || (erro.status === 400 && erro.campos.mes !== undefined));

function FaturaDaVisao({ mes, responsavelId, convidada, lugarDoFiltro, aoLer, aoOcupar, aoPerderAba, aoPerderMes, irParaGeral, abrirMes,
  gastoGravado, aoGravarGasto, alvoDoPix, mostrarPix }: {
  /** O mês do endereço. Sem ele, o servidor escolhe o inicial. */
  mes?: string;
  /** A aba do endereço. Ausente na Geral e quando o servidor escolhe a aba da convidada. */
  responsavelId?: string;
  convidada: boolean;
  /** O filtro aparece junto das abas, mas a seleção pertence a esta visão e recomeça com ela. */
  lugarDoFiltro: HTMLElement | null;
  aoLer: (navegacao: Navegacao) => void;
  aoOcupar: (ocupado: boolean) => void;
  aoPerderAba: () => void;
  aoPerderMes: () => void;
  irParaGeral: () => void;
  abrirMes: (id: string) => void;
  gastoGravado?: GastoGravado;
  aoGravarGasto: (gravado?: GastoGravado) => void;
  alvoDoPix?: AlvoDoPix;
  mostrarPix: (alvo?: AlvoDoPix) => void;
}) {
  // A leitura do recorte sem busca nem categoria. Ela também diz quais cartões estão confirmados.
  const [integral, definirIntegral] = useState<Fatura>();
  const mesDaTela = mes ?? integral?.mes?.id;
  // Sem aba no endereço, a da convidada vem na leitura. Na Geral da ADM, ela é nula.
  const abaDaTela = responsavelId ?? integral?.abaAtiva ?? undefined;
  // As gravações da convidada devolvem a aba dela. As da ADM devolvem a Geral.
  const tela: Tela = { mes: mesDaTela, aba: convidada ? abaDaTela : undefined };
  // A consulta filtrada também traz os valores integrais, mais novos que os da última leitura integral.
  const [filtrada, definirFiltrada] = useState<Fatura>();
  const confirmada = integral && selecaoDe(integral);
  const fatura = filtrada && mesmaSelecao(selecaoDe(filtrada), confirmada) ? filtrada : integral;
  // Os cartões marcados, que podem estar à frente da leitura confirmada. Sem seleção, valem todos.
  const [marcados, definirMarcados] = useState<string[]>();
  // As operações assíncronas leem daqui a seleção mais recente e a última confirmada.
  const selecao = useRef<{ marcada?: string[]; confirmada?: string[] }>({});
  const [selecaoComFalha, definirSelecaoComFalha] = useState<{ cartoes?: string[] }>();
  const [erro, definirErro] = useState(false);
  const [atualizando, definirAtualizando] = useState(false);
  const [ajustando, definirAjustando] = useState<string | null>(null);
  const [falhaDoAjuste, definirFalhaDoAjuste] = useState<string | null>(null);
  const [focoDaResposta, definirFocoDaResposta] = useState(false);
  const contexto = useRef<AbortController>(undefined);
  const consulta = useRef<AbortController>(undefined);
  const botaoDoFiltro = useRef<HTMLButtonElement>(null);
  const atribuicoes = useAtribuicoes(contexto, exibirResposta, tela);
  // A falha desta releitura aparece junto da confirmação do tipo.
  const tipos = useTipos(contexto, () => consultarRecorte(() => {}), tela);
  const gastos = useGastos(contexto, exibirResposta, tela);
  const [adicionando, definirAdicionando] = useState<'lancamento' | 'responsavel'>();
  const [responsavelAdicionado, definirResponsavelAdicionado] = useState<string>();
  const [lugarDosOcultos, definirLugarDosOcultos] = useState<HTMLDivElement | null>(null);
  const [gravandoLote, definirGravandoLote] = useState(false);
  const [mudancaDosCartoes, contarMudancaDosCartoes] = useState(0);
  const ocupado = gravandoLote || atualizando || ajustando !== null || atribuicoes.emAndamento || tipos.salvando || gastos.salvando !== undefined;

  useEffect(() => {
    aoOcupar(ocupado);
    return () => aoOcupar(false);
  }, [ocupado]);

  function marcar(cartoes?: string[]) {
    selecao.current.marcada = cartoes;
    definirMarcados(cartoes);
  }

  function exibirIntegral(leitura: Fatura) {
    selecao.current.confirmada = selecaoDe(leitura);
    definirIntegral(leitura);
    definirFiltrada(undefined);
    aoLer(leitura);
  }

  /** Quem atualiza ou edita recebe a Geral do mês da tela, e a convidada, a aba dela. Em outra aba ou seleção de cartões, a tela consulta o recorte de novo. */
  function exibirResposta(leitura: Fatura): void | Promise<void> {
    consulta.current?.abort();
    // Um mês que deixou de abrir volta como o inicial. A consulta descobre isso e leva a tela para ele.
    const outroMes = mesDaTela !== undefined && leitura.mes?.id !== mesDaTela;
    if (outroMes || (responsavelId && !convidada) || selecao.current.marcada) return consultarRecorte().then(() => {});
    exibirIntegral(leitura);
    definirSelecaoComFalha(undefined);
    definirErro(false);
  }

  /** Consulta os cartões marcados. Uma consulta nova descarta a anterior, e uma falha volta à seleção confirmada. Devolve se a leitura deu certo. */
  async function consultarRecorte(aoFalhar = () => definirErro(true)): Promise<boolean> {
    consulta.current?.abort();
    const atual = new AbortController();
    consulta.current = atual;
    const signal = AbortSignal.any([contexto.current!.signal, atual.signal]);
    const cartoes = selecao.current.marcada;
    try {
      const leitura = await consultarFatura(signal, { mes: mesDaTela, responsavelId, cartoes });
      if (signal.aborted) return true;
      exibirIntegral(leitura);
      marcar(selecaoDe(leitura));
      definirSelecaoComFalha(undefined);
      definirErro(false);
      return true;
    } catch (erro) {
      if (signal.aborted) return true;
      if (mes && mesIndisponivel(erro)) {
        aoPerderMes();
        return true;
      }
      if (recorteIndisponivel(erro) && cartoes) {
        marcar(undefined);
        return consultarRecorte(aoFalhar);
      }
      if (recorteIndisponivel(erro) && responsavelId) {
        aoPerderAba();
        return true;
      }
      marcar(selecao.current.confirmada);
      aoFalhar();
      return false;
    }
  }

  function selecionar(cartoes?: string[]) {
    if (ocupado) return;
    definirSelecaoComFalha(undefined);
    contarMudancaDosCartoes(vez => vez + 1);
    marcar(cartoes?.length === integral?.cartoesDaVisao?.length ? undefined : cartoes);
    void consultarRecorte(() => definirSelecaoComFalha({ cartoes }));
  }

  /** O botão que chamou pode sumir com o aviso, então o foco vai para o filtro. */
  function mostrarTodos() {
    botaoDoFiltro.current?.focus();
    selecionar();
  }

  /** Limpar a busca relê a lista. A resposta não vale se a seleção confirmada mudou enquanto isso. */
  function exibirReleitura(leitura: Fatura) {
    if (mesmaSelecao(selecaoDe(leitura), selecao.current.confirmada)) exibirIntegral(leitura);
  }

  useEffect(() => {
    // Vale para todas as chamadas desta montagem. Ao sair da área privada, as respostas pendentes são descartadas.
    const requisicao = new AbortController();
    contexto.current = requisicao;

    async function abrir() {
      if (mes || responsavelId || convidada) return void await consultarRecorte();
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

  /** Uma nova operação retira os avisos da anterior. */
  function limparAvisos() {
    definirFalhaDoAjuste(null);
    definirResponsavelAdicionado(undefined);
    aoGravarGasto(undefined);
    gastos.limpar();
    tipos.limpar();
    atribuicoes.limparAvisos();
  }

  async function atualizar() {
    const signal = contexto.current?.signal;
    if (ocupado || !signal) return;
    definirAtualizando(true);
    limparAvisos();
    try {
      const leitura = await atualizarFatura(signal, tela);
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

  async function ajustar(id: string, salvar: (id: string, signal: AbortSignal, tela: Tela) => Promise<Fatura>) {
    const signal = contexto.current?.signal;
    if (ocupado || !signal) return;
    definirAjustando(id);
    limparAvisos();
    try {
      const leitura = await salvar(id, signal, tela);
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

  /** A linha respondida muda de lugar, então o foco vai para as perguntas ou, sem elas, para a lista. */
  async function responder(id: string, daFatura: boolean | null) {
    const vencimento = integral?.vencimento;
    if (ocupado || !vencimento) return;
    await ajustar(id, (compra, signal, tela) => responderVencimento(compra, { vencimento, daFatura }, signal, tela));
    definirFocoDaResposta(true);
  }

  // Espera a tela mostrar o resultado, porque só então a linha respondida saiu do lugar.
  useEffect(() => {
    if (!focoDaResposta) return;
    definirFocoDaResposta(false);
    (document.getElementById(ID_DAS_PERGUNTAS) ?? document.getElementById(ID_DA_LISTA))?.focus({ preventScroll: true });
  }, [focoDaResposta]);

  function fecharCadastro() {
    // Atrás da janela aberta, o botão não recebe foco.
    flushSync(() => definirAdicionando(undefined));
    focarNovo();
  }

  async function adicionarGasto(pedido: CadastroDeGasto) {
    limparAvisos();
    const leitura = await gastos.cadastrar(pedido);
    if (!leitura) return;
    const doMes = encontrar(leitura, pedido.id) !== undefined;
    // Para a convidada, o gasto de outra pessoa não volta na resposta, em mês nenhum.
    const deOutra = convidada && !leitura.abas?.some(aba => aba.id === pedido.responsavelId);
    const nome = leitura.responsaveis?.find(pessoa => pessoa.id === pedido.responsavelId)?.nome ?? 'outra pessoa';
    aoGravarGasto({ gasto: pedido, desfazer: pedido.tipo === 'recorrente' ? 'encerrar' : 'remover',
      comprovante: deOutra ? leitura.comprovante ?? undefined : undefined,
      mensagem: deOutra ? `${pedido.descricao} adicionado para ${nome}`
        : `${pedido.descricao} adicionado em ${PIX_E_OUTROS}${doMes ? '' : ' de ' + mesPorExtenso(pedido.data)}` });
    fecharCadastro();
    if (doMes) revelarGasto(leitura, pedido.id);
  }

  /** Relê a fatura para os menus oferecerem a pessoa. A janela fecha mesmo se a releitura falhar, porque o cadastro já foi salvo. */
  async function mostrarResponsavel(nome: string) {
    limparAvisos();
    await consultarRecorte();
    if (contexto.current?.signal.aborted) return;
    fecharCadastro();
    definirResponsavelAdicionado(nome);
  }

  /** Mostra o gasto na lista. Se ele não é da pessoa desta aba, abre a Geral. */
  function revelarGasto(leitura: Fatura, id: string) {
    const gasto = encontrar(leitura, id);
    if (!gasto) return document.getElementById(ID_DA_LISTA)?.focus({ preventScroll: true });
    if (responsavelId && !temParte(gasto, responsavelId)) irParaGeral();
    mostrarPix(id);
  }

  async function mudarGasto(mudanca: MudancaDoGasto, gasto: Gasto, comprovante?: string) {
    if (ocupado) return;
    limparAvisos();
    const resultado = await gastos.mudar(mudanca, gasto, comprovante);
    if (!resultado) return;
    aoGravarGasto(resultado.gravado);
    // O gasto removido saiu com o botão, então o foco vai para a lista.
    revelarGasto(resultado.fatura, gasto.id);
  }

  // Uma operação por vez nesta aba, para que as respostas sejam exibidas na ordem em que foram pedidas.
  async function editar(envio: Envio) {
    if (ocupado) return;
    limparAvisos();
    return atribuicoes.editar(envio);
  }

  function gravarLote(gravando: boolean) {
    if (gravando) limparAvisos();
    definirGravandoLote(gravando);
  }

  function desfazerLote(lote: Lote) {
    if (ocupado) return;
    limparAvisos();
    focarCompra(lote.ancora);
    void atribuicoes.desfazerLote(lote);
  }

  function reverter({ reversao, lote }: GravacaoConfirmada) {
    if (lote) return desfazerLote(lote);
    if (!reversao) return;
    // O aviso some com o botão, então o foco vai para a compra.
    focarCompra(reversao.id);
    void editar(reversao);
  }

  function trocarTipo(troca: Troca, repetida?: boolean) {
    if (ocupado) return;
    limparAvisos();
    void tipos.trocar(troca, repetida);
  }

  function desfazerTipo({ id, descricao, versao }: Troca, tipo: Tipo) {
    focarTipo(id);
    trocarTipo({ id, descricao, tipo, versao: versao + 1 });
  }

  // Com filtro ativo, a leitura mais nova é a filtrada, mas a compra pode estar fora dela.
  const compraAtual = (id: string) => encontrar(filtrada, id) ?? encontrar(integral, id);
  // Um gasto de Pix e outros sai da aba quando deixa de ter parte da pessoa, e o aviso ainda precisa trazê-lo de volta. A
  // convidada só consegue com o comprovante.
  const saiuDaAba = ({ id, compra, comprovante }: Envio) => !compraAtual(id) &&
    (convidada ? comprovante !== undefined : responsavelId !== undefined && compra.manual);
  const podeReverter = ({ reversao, lote }: GravacaoConfirmada) =>
    reversao ? saiuDaAba(reversao) || versaoDe(compraAtual(reversao.id)) === reversao.versao
      : lote !== undefined && versaoDe(compraAtual(lote.ancora)) === lote.versao;
  const trocaSalva = tipos.resultado?.situacao === 'salva' ? tipos.resultado.troca : undefined;
  const podeDesfazerTipo = trocaSalva && Number(compraAtual(trocaSalva.id)?.versaoTipo) === trocaSalva.versao + 1;
  const divisoesComFalha = Object.values(atribuicoes.acompanhamentos).flatMap(item => {
    const atual = item?.situacao === 'falha' && item.envio.edicao.tipo !== 'atribuir' && compraAtual(item.envio.id);
    return atual ? [{ envio: item!.envio, atual }] : [];
  });

  const proximoMes = fatura?.mes?.proximo;
  const acoes: AcoesDaFatura = {
    responsaveis: fatura?.responsaveis ?? [],
    convidada,
    bloqueado: ocupado,
    proximoMes: proximoMes ? { nome: proximoMes.nome, bloqueado: ocupado, abrir: () => abrirMes(proximoMes.id) } : undefined,
    salvando: ajustando ?? gastos.salvando ?? null,
    falha: falhaDoAjuste,
    recem: gastoGravado?.gasto.id,
    confirmar: id => ajustar(id, confirmarEstornoSugerido),
    desfazer: id => ajustar(id, desfazerEstorno),
    remover: (gasto, mudanca) => void mudarGasto(mudanca, gasto),
    desfazerVencimento: id => void responder(id, null),
    acompanhamentos: atribuicoes.acompanhamentos,
    editar: (compra, edicao) => editar({ id: compra.id, versao: versaoDe(compra)!, compra, edicao }),
    editarParcelas: async (id, pedido, resultado) => {
      limparAvisos();
      await atribuicoes.editarParcelas(id, pedido, resultado);
    },
    trocarTipo: (compra, tipo) => trocarTipo({ id: compra.id, descricao: compra.descricao, tipo, versao: Number(compra.versaoTipo) }),
    tipoAConferir: tipos.resultado && ['conflito', 'falha', 'incerta'].includes(tipos.resultado.situacao) ? tipos.resultado.troca.id : undefined,
    reler: () => void atribuicoes.reler(),
    repetir: envio => void editar(envio),
    conferir: envio => { if (!ocupado) void atribuicoes.conferir(envio); },
  };

  const cartoesDaVisao = integral?.cartoesDaVisao ?? [];

  return (
    <>
      {lugarDoFiltro && fatura?.situacao !== 'semCartoesNoMes' && createPortal(<FiltroDeCartoes cartoes={cartoesDaVisao} marcados={marcados ?? cartoesDaVisao.map(cartao => cartao.id)}
        consultando={!mesmaSelecao(marcados, confirmada)} falhou={selecaoComFalha !== undefined} bloqueado={ocupado} botao={botaoDoFiltro} selecionar={selecionar} />, lugarDoFiltro)}
      {selecaoComFalha && <section className="aviso aviso-erro" role="alert">
        <div><strong>Não deu para trocar os cartões.</strong> Os valores e a lista continuam com a seleção anterior.</div>
        <button className="tentar" type="button" disabled={ocupado} onClick={() => {
          botaoDoFiltro.current?.focus();
          selecionar(selecaoComFalha.cartoes);
        }}>Tentar de novo</button>
      </section>}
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
        !fatura ? (mes || responsavelId || convidada ? <p className="abrindo" role="status"><span className="giro" aria-hidden="true" />Abrindo a fatura…</p> : <PrimeiraLeitura />) :
        fatura.situacao === 'semCartoesNoMes' ? <SemCartoesNoMes mes={fatura.mes} /> :
          <>
            <div className={fatura.pixEOutros && !abaDaTela ? 'resumos com-pix' : 'resumos'}>
              <ResumoFatura fatura={fatura} atualizando={atualizando} bloqueado={ocupado} atualizar={atualizar} lugarDosOcultos={definirLugarDosOcultos} />
              {fatura.pixEOutros && !abaDaTela && <ResumoDePixEOutros pix={fatura.pixEOutros} ver={() => mostrarPix('grupo')} />}
            </div>
            {!erro && <AvisoDeCobertura fatura={fatura} atualizando={atualizando} tentar={atualizar} />}
            <AvisoDoRecorte fatura={fatura} bloqueado={ocupado} mostrarTodos={mostrarTodos} />
            {atribuicoes.saiuDaFatura && <section className="aviso aviso-parcial" role="alert">
              <IconeCanvas nome="aviso" />
              <div><strong>{convidada ? 'O lançamento saiu da sua fatura.' : 'A compra saiu desta fatura.'}</strong> Estes são os valores atuais.</div>
            </section>}
            {atribuicoes.semVolta && <section className="aviso aviso-erro" role="alert">
              <IconeCanvas nome="aviso" />
              <div><strong>Não deu para desfazer.</strong> {atribuicoes.semVolta}</div>
            </section>}
            {divisoesComFalha.map(({ envio, atual }) => <FalhaDaDivisao key={envio.id} envio={envio} atual={atual}
              bloqueado={ocupado} repetir={acoes.repetir} />)}
            {atribuicoes.desfazimento && <FalhaDoDesfazimento desfazimento={atribuicoes.desfazimento} bloqueado={ocupado}
              repetir={desfazerLote} />}
            {gastos.falha && <section className="aviso aviso-erro" role="alert">
              <div>{gastos.falha.motivo ? <><strong>{gastos.falha.gasto.descricao} {gastos.falha.mudanca === 'restaurar' ? 'não voltou para a lista' : 'não foi removido'}.</strong> {gastos.falha.motivo}</>
                : <strong>{gastos.falha.mudanca === 'restaurar' ? `Não deu para confirmar se ${gastos.falha.gasto.descricao} voltou para a lista.`
                : `Não deu para confirmar se ${gastos.falha.gasto.descricao} foi removido.`}</strong>}</div>
              {!gastos.falha.motivo && <button className="tentar" type="button" disabled={ocupado}
                onClick={() => void mudarGasto(gastos.falha!.mudanca, gastos.falha!.gasto, gastos.falha!.comprovante)}>Tentar de novo</button>}
            </section>}
            {tipos.resultado && <AvisoDoTipo resultado={tipos.resultado} bloqueado={ocupado} repetir={troca => trocarTipo(troca, true)}
              conferir={tipos.conferir} recarregar={tipos.recarregar} />}
            {fatura.resumoPessoal ? <GastosDaPessoa fatura={fatura} gastos={fatura.resumoPessoal.gastos} verPix={() => mostrarPix('grupo')} /> : <Totais fatura={fatura} />}
            {fatura.ultimasParcelas && <UltimasParcelas grupos={fatura.ultimasParcelas} />}
            <ComprasSemVencimento fatura={fatura} bloqueado={ocupado} salvando={ajustando} falha={falhaDoAjuste} convidada={convidada}
              responder={(id, daFatura) => void responder(id, daFatura)} />
            {fatura.situacao !== 'primeiraLeitura' && integral && <ListaDeLancamentos integral={integral} tela={tela} responsavelId={abaDaTela} convidada={convidada} acoes={acoes} contexto={contexto}
              lugarDosOcultos={lugarDosOcultos} gravandoLote={gravandoLote} mudancaDosCartoes={mudancaDosCartoes} trocandoCartoes={!mesmaSelecao(marcados, confirmada)}
              aoGravarLote={gravarLote} aoConcluirLote={exibirResposta} aoConflitoDoLote={consultarRecorte}
              aoConsultar={definirFiltrada} aoReler={exibirReleitura}
              aoPerderRecorte={() => void consultarRecorte()} mostrarTodos={mostrarTodos}
              alvo={alvoDoPix} aoMostrar={() => mostrarPix(undefined)} adicionarLancamento={() => definirAdicionando('lancamento')}
              adicionarResponsavel={() => definirAdicionando('responsavel')} />}
          </>}
      {adicionando === 'lancamento' && fatura?.responsaveis && <AdicionarLancamento responsaveis={fatura.responsaveis} inicial={convidada ? abaDaTela : undefined} adicionar={adicionarGasto}
        fechar={fecharCadastro} reler={() => void consultarRecorte()} />}
      {adicionando === 'responsavel' && fatura?.responsaveis && <AdicionarResponsavel responsaveis={fatura.responsaveis} contexto={contexto}
        aoAdicionar={mostrarResponsavel} fechar={fecharCadastro} reler={() => void consultarRecorte()} />}
      {responsavelAdicionado && <AvisoDeGravacao mensagem={`${responsavelAdicionado} adicionado`} fechar={() => definirResponsavelAdicionado(undefined)} />}
      {gastoGravado && <AvisoDeGravacao key={gastoGravado.gasto.id + gastoGravado.mensagem} mensagem={gastoGravado.mensagem} fechar={() => aoGravarGasto(undefined)}>
        {gastoGravado.desfazer && <button type="button" disabled={ocupado}
          onClick={() => void mudarGasto(gastoGravado.desfazer!, gastoGravado.gasto, gastoGravado.comprovante)}>Desfazer</button>}
      </AvisoDeGravacao>}
      {atribuicoes.confirmada && <AvisoDeGravacao mensagem={avisoDaAba(atribuicoes.confirmada.mensagem, responsavelId)} fechar={atribuicoes.fecharConfirmada}>
        {podeReverter(atribuicoes.confirmada) && <button type="button" disabled={ocupado}
          onClick={() => reverter(atribuicoes.confirmada!)}>Desfazer</button>}
      </AvisoDeGravacao>}
      {trocaSalva && <AvisoDeGravacao key={trocaSalva.id + trocaSalva.versao} fechar={tipos.limpar}
        mensagem={`${trocaSalva.descricao} agora é ${NOMES_DOS_TIPOS[trocaSalva.tipo].toLowerCase()}`}>
        {podeDesfazerTipo && <button type="button" disabled={ocupado}
          onClick={() => desfazerTipo(trocaSalva, trocaSalva.tipo === 'recorrente' ? 'compra-do-mes' : 'recorrente')}>Desfazer</button>}
      </AvisoDeGravacao>}
    </>
  );
}
