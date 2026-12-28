import { useState, type RefObject } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { atribuirResponsavel, consultarFatura, desfazerAlcance, desfazerDivisao, desfazerParcelas, dividirLancamento,
  editarParcelas as gravarParcelas,
  type Escolha, type Fatura, type Lancamento, type PedidoDeParcelas, type Tela } from '../../shared/api/fatura';
import { centavosDe } from '../../shared/ui/dinheiro';
import { mesmasPartes, partesDe, reais, versaoDe, type Partes } from './divisao';
import { lancamentosDe, type Alcance } from './gastos';
import { contarParcelas, type EdicaoComAlcance } from './parcelas';

export type Edicao =
  /** O alcance só vem no gasto que se repete. */
  | { tipo: 'atribuir'; escolha: Escolha; alcance?: Alcance }
  | { tipo: 'dividir'; partes: Partes; alcance?: Alcance }
  | { tipo: 'desfazer' }
  /** Desfaz uma edição de **Este e os próximos**. O gasto volta inteiro para este responsável. */
  | { tipo: 'desfazer-alcance'; responsavelId: string };

/** O que foi enviado. Uma repetição usa a mesma edição e a mesma versão, por isso não produz outro efeito. */
export interface Envio {
  id: string;
  versao: NonNullable<ReturnType<typeof versaoDe>>;
  /** A compra como a ADM a via ao pedir a edição. */
  compra: Lancamento;
  edicao: Edicao;
  /** Permite à convidada trazer de volta o que ela passou a outra pessoa. */
  comprovante?: string;
}

export interface Acompanhamento {
  envio: Envio;
  /** `indeterminada`: o servidor pode ter gravado, mas a tela ainda não conseguiu confirmar. */
  situacao: 'salvando' | 'conferindo' | 'indeterminada' | 'conflito' | 'falha';
  /** Por que o servidor recusou, quando ele explica. */
  motivo?: string;
}

/** Uma edição gravada. `reversao` volta ao estado anterior e só vale sobre a versão que esta gravação produziu. */
export interface GravacaoConfirmada {
  mensagem: string;
  reversao?: Envio;
  /** O lote de parcelas que o aviso pode desfazer. */
  lote?: Lote;
}

export interface Lote {
  operacao: string;
  /** A parcela em que a ADM abriu o menu, com a versão que ela tinha depois da gravação. */
  ancora: string;
  versao?: Envio['versao'];
}

/** Um desfazimento que não terminou. Sem `motivo`, a resposta se perdeu, e repetir recupera o resultado. */
export interface DesfazimentoPendente { lote: Lote; motivo?: string }

type Acompanhamentos = Record<string, Acompanhamento | undefined>;

/**
 * Grava atribuições e divisões e descobre o estado confirmado quando a resposta não basta. As respostas trazem a
 * Geral do mês da tela ou, na conta da convidada, a aba dela. `exibir` devolve uma promessa quando a tela precisa de outra consulta para mostrar o resultado.
 */
export function useAtribuicoes(contexto: RefObject<AbortController | undefined>, exibir: (fatura: Fatura) => void | Promise<void>, tela: Tela) {
  const [acompanhamentos, definirAcompanhamentos] = useState<Acompanhamentos>({});
  const [saiuDaFatura, definirSaiuDaFatura] = useState(false);
  const [confirmada, definirConfirmada] = useState<GravacaoConfirmada>();
  const [desfazimento, definirDesfazimento] = useState<DesfazimentoPendente>();
  /** Por que o que saiu da aba da convidada não voltou. */
  const [semVolta, definirSemVolta] = useState<string>();
  const [salvandoParcelas, definirSalvandoParcelas] = useState(false);

  const acompanhar = (envio: Envio, situacao?: Acompanhamento['situacao'], motivo?: string) =>
    definirAcompanhamentos(atuais => ({ ...atuais, [envio.id]: situacao && { envio, situacao, motivo } }));

  /** Uma nova operação retira os avisos já resolvidos. O resultado indeterminado permanece até ser conferido. */
  function limparAvisos() {
    definirSaiuDaFatura(false);
    definirConfirmada(undefined);
    definirDesfazimento(undefined);
    definirSemVolta(undefined);
    definirAcompanhamentos(atuais => Object.fromEntries(
      Object.entries(atuais).filter(([, item]) => item?.situacao === 'indeterminada')));
  }

  /** Uma leitura obtida por outra operação também pode resolver um resultado indeterminado. */
  function reavaliar(fatura: Fatura) {
    for (const item of Object.values(acompanhamentos))
      if (item?.situacao === 'indeterminada') concluir(item.envio, fatura);
  }

  function concluir(envio: Envio, fatura: Fatura, erro?: PedidoRecusado) {
    const compra = encontrar(fatura, envio.id);
    const versao = versaoDe(compra);
    if (!compra) definirSaiuDaFatura(true);
    acompanhar(envio, !compra ? undefined
      : erro?.status === 409 || versao === undefined ? 'conflito'
        // O servidor respondeu que falhou, e a compra não mudou. Sem resposta, a gravação ainda pode chegar.
        : versao === envio.versao ? (erro && envio.edicao.tipo !== 'atribuir' ? 'falha' : 'indeterminada')
          : chegouAoDestino(compra, envio.edicao) ? undefined : 'conflito');
  }

  function receber(fatura: Fatura) {
    reavaliar(fatura);
    return exibir(fatura);
  }

  async function consultarEstado(envio: Envio, signal: AbortSignal, erro?: PedidoRecusado) {
    try {
      const fatura = await consultarFatura(signal, { mes: tela.mes, responsavelId: tela.aba });
      if (signal.aborted) return;
      const consulta = receber(fatura);
      if (consulta) await consulta;
      if (signal.aborted) return;
      concluir(envio, fatura, erro);
    } catch {
      if (!signal.aborted) acompanhar(envio, 'indeterminada');
    }
  }

  /** Devolve o motivo quando o servidor recusa o nome digitado. */
  async function editar(envio: Envio): Promise<string | undefined> {
    const signal = contexto.current?.signal;
    if (!signal) return;
    const repetido = acompanhamentos[envio.id]?.situacao === 'indeterminada';
    limparAvisos();
    acompanhar(envio, 'salvando');
    try {
      const { fatura, versaoConfirmada, quantidade, comProximos } = await gravar(envio, signal, tela);
      if (signal.aborted) return;
      const consulta = receber(fatura);
      if (consulta) await consulta;
      if (signal.aborted) return;
      acompanhar(envio);
      const compra = encontrar(fatura, envio.id);
      // Se outra aba já gravou por cima, o aviso falaria de um estado que a tela não mostra.
      if (compra && versaoConfirmada !== undefined && versaoDe(compra) === versaoConfirmada)
        definirConfirmada(confirmar(envio, compra, versaoConfirmada, Number(quantidade), comProximos));
      else if (!compra && versaoConfirmada !== undefined && fatura.comprovante)
        definirConfirmada(confirmarSaida(envio, fatura, versaoConfirmada, Number(quantidade), comProximos));
    } catch (erro) {
      if (signal.aborted) return;
      const recusado = erro instanceof PedidoRecusado ? erro : undefined;
      if (recusado?.campos.nome) {
        acompanhar(envio);
        return recusado.campos.nome[0];
      }
      if (recusado?.status === 409 && recusado.detalhe) acompanhar(envio, 'conflito', recusado.detalhe);
      else if (envio.comprovante && (recusado?.status === 409 || recusado?.status === 404)) {
        acompanhar(envio);
        const { descricao } = envio.compra;
        definirSemVolta(recusado.status === 409 ? `${descricao} mudou depois da sua edição.` : `O prazo para desfazer a edição de ${descricao} terminou.`);
        await reler();
      } else if (recusado && recusado.status < 500 && recusado.status !== 409) acompanhar(envio, 'falha');
      // Uma falha interna ou de rede pode ter acontecido depois da gravação. Na repetição, o conflito pode ser a
      // primeira tentativa, que foi gravada sem a tela saber.
      else await consultarEstado(envio, signal, recusado?.status === 409 && repetido ? undefined : recusado);
    }
  }

  /** Uma falha segue para a janela, que guarda o pedido e pode repeti-lo sem gravar duas vezes. */
  async function editarParcelas(id: string, pedido: PedidoDeParcelas, [singular, plural]: EdicaoComAlcance['resultado']) {
    const signal = contexto.current?.signal;
    if (!signal) return;
    limparAvisos();
    definirSalvandoParcelas(true);
    try {
      const { fatura, quantidadeAlterada, estado, operacaoId } = await gravarParcelas(id, pedido, signal, tela);
      if (signal.aborted) return;
      const consulta = receber(fatura);
      if (consulta) await consulta;
      if (signal.aborted) return;
      const quantidade = Number(quantidadeAlterada);
      // Uma repetição pode encontrar o lote já desfeito em outra aba.
      definirConfirmada(estado === 'desfeita' ? { mensagem: 'Esta edição já foi desfeita' }
        : { mensagem: `${quantidade} ${quantidade === 1 ? singular : plural}`,
          lote: { operacao: operacaoId, ancora: id, versao: versaoDe(encontrar(fatura, id)) } });
    } finally {
      if (!signal.aborted) definirSalvandoParcelas(false);
    }
  }

  async function desfazerLote(lote: Lote) {
    const signal = contexto.current?.signal;
    if (!signal) return;
    limparAvisos();
    definirSalvandoParcelas(true);
    try {
      const { fatura, quantidadeAlterada } = await desfazerParcelas(lote.operacao, signal, tela);
      if (signal.aborted) return;
      const consulta = receber(fatura);
      if (consulta) await consulta;
      if (signal.aborted) return;
      definirConfirmada({ mensagem: `Edição desfeita em ${contarParcelas(Number(quantidadeAlterada))}` });
    } catch (erro) {
      if (signal.aborted) return;
      const recusado = erro instanceof PedidoRecusado && erro.status < 500 ? erro : undefined;
      definirDesfazimento({ lote, motivo: recusado && (recusado.detalhe ?? 'Esta edição não está mais disponível.') });
      await reler();
    } finally {
      if (!signal.aborted) definirSalvandoParcelas(false);
    }
  }

  /** Mostra o estado salvo quando a ADM desiste de um pedido em conflito ou sem resposta. */
  async function reler() {
    const signal = contexto.current?.signal;
    if (!signal) return;
    const fatura = await consultarFatura(signal, { mes: tela.mes, responsavelId: tela.aba }).catch(() => undefined);
    if (fatura && !signal.aborted) await receber(fatura);
  }

  async function conferir(envio: Envio) {
    const signal = contexto.current?.signal;
    if (!signal) return;
    acompanhar(envio, 'conferindo');
    await consultarEstado(envio, signal);
  }

  const emAndamento = salvandoParcelas || Object.values(acompanhamentos)
    .some(item => item?.situacao === 'salvando' || item?.situacao === 'conferindo');
  return { acompanhamentos, saiuDaFatura, confirmada, desfazimento, semVolta, emAndamento, editar, editarParcelas, desfazerLote, reler, conferir, reavaliar, limparAvisos,
    fecharConfirmada: () => definirConfirmada(undefined) };
}

async function gravar({ id, versao, compra, edicao, comprovante }: Envio, signal: AbortSignal, tela: Tela):
  Promise<{ fatura: Fatura; versaoConfirmada?: Envio['versao']; quantidade?: number | string; comProximos?: boolean }> {
  if (edicao.tipo === 'atribuir') {
    const fatura = await atribuirResponsavel(id, { versao, ...edicao.escolha, alcance: edicao.alcance, comprovante }, signal, tela);
    // Trocar o responsável só tem aviso no gasto que se repete, no filtro da pessoa, em que a linha sai da lista, e na conta
    // da convidada, em que o gasto pode sair da tela.
    // A resposta não traz a versão, que sempre avança um.
    return { fatura, versaoConfirmada: edicao.alcance || compra.parteDaPessoa || tela.aba ? Number(versao) + 1 : undefined };
  }
  if (edicao.tipo === 'desfazer-alcance')
    return { fatura: await desfazerAlcance(id, { versao, comprovante }, signal, tela), versaoConfirmada: Number(versao) + 1, comProximos: true };
  const exibida = { versao, valorDoLancamentoCentavos: centavosDe(compra.valor), comprovante };
  return edicao.tipo === 'dividir'
    ? dividirLancamento(id, { ...exibida, ...edicao.partes, alcance: edicao.alcance }, signal, tela) : desfazerDivisao(id, exibida, signal, tela);
}

function confirmar({ id, compra: anterior, edicao }: Envio, compra: Lancamento, versao: Envio['versao'], quantidade: number,
  comProximos?: boolean): GravacaoConfirmada {
  const { descricao, responsavel, divisao, repeticao } = compra;
  if (edicao.tipo === 'desfazer-alcance') return { mensagem: `Edição desfeita em ${descricao} e nos próximos` };
  if (edicao.tipo !== 'desfazer' && edicao.alcance === 'este-e-proximos') return {
    mensagem: edicao.tipo === 'dividir' ? `${descricao} e os próximos: divididos com ${divisao?.partes[1].nome}`
      : `${descricao} e os próximos agora são de ${responsavel}`,
    // O gasto estava inteiro, porque só assim o menu oferece atribuir e dividir.
    reversao: { id, versao, compra, edicao: { tipo: 'desfazer-alcance', responsavelId: anterior.atribuicao!.responsavelId } },
  };
  if (edicao.tipo === 'atribuir') return { mensagem: `${descricao} agora é de ${responsavel}`,
    reversao: { id, versao, compra, edicao: { tipo: 'atribuir', escolha: { responsavelId: anterior.atribuicao!.responsavelId }, alcance: edicao.alcance && 'este' } } };
  // Dividir só este mês de novo também não traria os próximos de volta.
  if (comProximos) return { mensagem: `Divisão desfeita em ${descricao} e nos próximos` };
  // As parcelas divididas juntas voltam juntas. Dividir só esta de novo não seria o caminho de volta.
  if (quantidade > 1) return { mensagem: `Divisão desfeita em ${contarParcelas(quantidade)}` };
  const partes = partesDe(anterior);
  const mensagem = edicao.tipo === 'desfazer' ? `Divisão desfeita. ${descricao} voltou para ${responsavel}`
    : partes ? 'Divisão salva' : `${descricao}: dividida com ${divisao?.partes[1].nome}`;
  return { mensagem, reversao: { id, versao, compra, edicao: partes ? { tipo: 'dividir', partes, alcance: repeticao ? 'este' : undefined } : { tipo: 'desfazer' } } };
}

/**
 * O gasto saiu da aba da convidada e não vem mais na resposta. O aviso usa o que ela pediu, e **Desfazer** leva o comprovante.
 */
function confirmarSaida(envio: Envio, fatura: Fatura, versao: Envio['versao'], quantidade: number, comProximos?: boolean): GravacaoConfirmada {
  const { mensagem, reversao } = confirmar(envio, comoFicou(envio, fatura, versao), versao, quantidade, comProximos);
  return { mensagem: envio.edicao.tipo === 'desfazer' && !comProximos ? `Divisão desfeita em ${envio.compra.descricao}` : mensagem,
    reversao: reversao && { ...reversao, comprovante: fatura.comprovante! } };
}

function comoFicou({ compra, edicao }: Envio, { responsaveis = [] }: Fatura, versao: Envio['versao']): Lancamento {
  const pessoa = (id: string) => responsaveis?.find(item => item.id === id);
  if (edicao.tipo === 'dividir') {
    const { primeiroResponsavelId, segundoResponsavelId, primeiraParteCentavos } = edicao.partes;
    const parte = (responsavelId: string, centavos: number) => ({ responsavelId, nome: pessoa(responsavelId)?.nome ?? '',
      valor: { decimal: (centavos / 100).toFixed(2), formatado: reais(centavos) } });
    return { ...compra, atribuicao: null, divisao: { versao, categoria: compra.divisao?.categoria ?? '', partes: [parte(primeiroResponsavelId, primeiraParteCentavos),
      parte(segundoResponsavelId, centavosDe(compra.valor) - primeiraParteCentavos)] } };
  }
  const escolha = edicao.tipo === 'atribuir' ? edicao.escolha : undefined;
  const destino = !escolha ? undefined : 'nome' in escolha ? responsaveis?.find(item => chaveDoNome(item.nome) === chaveDoNome(escolha.nome)) : pessoa(escolha.responsavelId);
  return { ...compra, divisao: null, responsavel: destino?.nome ?? 'outra pessoa', atribuicao: { versao, responsavelId: destino?.id ?? '' } };
}

/** Procura nos cartões e em Pix e outros. */
export function encontrar(fatura: Fatura | undefined, id: string) {
  return fatura && lancamentosDe(fatura).find(item => item.id === id);
}

/** Maiúsculas e espaços nas pontas não diferenciam duas pessoas. */
const chaveDoNome = (nome?: string | null) => nome?.normalize('NFC').trim().toUpperCase();

function chegouAoDestino(compra: Lancamento, edicao: Edicao) {
  if (edicao.tipo === 'dividir') return mesmasPartes(partesDe(compra), edicao.partes);
  if (edicao.tipo === 'desfazer') return !compra.divisao;
  if (edicao.tipo === 'desfazer-alcance') return compra.atribuicao?.responsavelId === edicao.responsavelId;
  return 'nome' in edicao.escolha ? !compra.divisao && chaveDoNome(compra.responsavel) === chaveDoNome(edicao.escolha.nome)
    : compra.atribuicao?.responsavelId === edicao.escolha.responsavelId;
}
