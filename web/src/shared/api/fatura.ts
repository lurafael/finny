import { escrever, requisitar } from './cliente';
import type { components } from './esquema';

export type Fatura = components['schemas']['FaturaAberta'];
export type Mes = components['schemas']['MesDaTela'];
export type CartaoDaVisao = components['schemas']['CartaoDaVisao'];
export type Cartao = components['schemas']['CartaoExibido'];
export type Banco = components['schemas']['BancoDaLista'];
export type CompraSemVencimento = components['schemas']['CompraSemVencimento'];
type EscolhaDoVencimento = components['schemas']['EscolhaDoVencimento'];
export type Lancamento = components['schemas']['LancamentoExibido'];
export type ResumoPessoal = components['schemas']['ResumoPessoal'];
export type UsoDoLimite = components['schemas']['UsoDoLimite'];
export type GrupoDeUltimasParcelas = components['schemas']['GrupoDeUltimasParcelas'];
export type Categoria = components['schemas']['CategoriaExibida'];
export type Responsavel = components['schemas']['Responsavel'];
/** Um responsável já disponível ou o nome de um novo. */
export type Escolha = { responsavelId: string } | { nome: string };
export type PixEOutros = components['schemas']['PixEOutrosExibido'];
export type OutrosCartoes = components['schemas']['OutrosCartoesExibido'];
export type ParteEmOutroCartao = components['schemas']['ParteEmOutroCartao'];
export type CadastroDeGasto = components['schemas']['CadastroDeGasto'];
export type Revisao = components['schemas']['RevisaoExibida'];
/** De onde vem o que a lista mostra. `da-pessoa` só existe na aba de alguém e deixa a parte dessa pessoa. */
export type Origem = 'tudo' | 'cartoes' | 'pix-e-outros' | 'da-pessoa';
/** O que a ADM procura na lista. `categoria` é `todos` ou a chave de uma categoria da revisão. */
export interface Criterios { busca: string; categoria: string; origem: Origem }
export type DivisaoConfirmada = components['schemas']['DivisaoConfirmada'];
export type OperacaoDeParcelas = components['schemas']['OperacaoDeParcelas'];
export type PedidoDeParcelas = components['schemas']['PedidoDeParcelas'];
export type EdicaoDeParcelas = components['schemas']['EdicaoDeParcelas'];
type EscolhaDeTipo = components['schemas']['EscolhaDeTipo'];
type TipoConfirmado = components['schemas']['TipoConfirmado'];
type EscolhaDeDivisao = components['schemas']['EscolhaDeDivisao'];
type DesfazimentoDaDivisao = components['schemas']['DesfazimentoDaDivisao'];
type EscolhaDeResponsavel = components['schemas']['EscolhaDeResponsavel'];
type DesfazimentoDoAlcance = components['schemas']['DesfazimentoDoAlcance'];
type RemocaoDoGasto = components['schemas']['RemocaoDoGasto'];

const PRAZO_DA_RESPOSTA = 20_000;

/** Desiste de esperar depois do prazo. O servidor ainda pode concluir a operação. */
export async function comPrazo<Resposta = Fatura>(signal: AbortSignal, chamar: (signal: AbortSignal) => Promise<Response>) {
  const prazo = new AbortController();
  const espera = setTimeout(() => prazo.abort(), PRAZO_DA_RESPOSTA);
  try {
    return await (await chamar(AbortSignal.any([signal, prazo.signal]))).json() as Resposta;
  } finally {
    clearTimeout(espera);
  }
}

/** A visão pedida. Sem `mes`, vale o mês inicial. Sem `responsavelId`, é a Geral. Sem `cartoes`, vale a visão inteira. */
export interface Recorte { mes?: string; responsavelId?: string; cartoes?: string[] }

const VOCE = '00000000-0000-0000-0000-000000000000';

/** Por enquanto, a aba de outra pessoa mostra Lucas no lugar de Você. Os botões das abas não mudam. */
function comLucas(fatura: Fatura): Fatura {
  const trocada: Fatura = JSON.parse(JSON.stringify(fatura), (campo, valor) =>
    ['nome', 'responsavel', 'dono'].includes(campo) && typeof valor === 'string' ? valor.replace(/^Você(?= e |$)|(?<= e )Você$/, 'Lucas') : valor);
  return { ...trocada, abas: fatura.abas };
}

/** O aviso de uma gravação usa a resposta da Geral, então troca o nome aqui. */
export const avisoDaAba = (mensagem: string, responsavelId?: string) =>
  responsavelId && responsavelId !== VOCE ? mensagem.replace(/(?<= (?:de|com|para) )Você$/, 'Lucas') : mensagem;

/** O recorte define os valores e a lista. Com critérios, só a lista muda. */
export async function consultarFatura(signal: AbortSignal, { mes, responsavelId, cartoes, criterios }: Recorte & { criterios?: Criterios } = {}) {
  const { origem = 'tudo', ...daLista } = criterios ?? {};
  const consulta = new URLSearchParams({ ...daLista, ...(origem !== 'tudo' && { origem }), ...(mes && { mes }), ...(responsavelId && { responsavelId }) });
  cartoes?.forEach(id => consulta.append('cartaoId', id));
  const parametros = consulta.toString();
  const fatura = await comPrazo(signal, limite => requisitar('/api/faturas/aberta' + (parametros && '?' + parametros), { signal: limite }));
  return responsavelId && responsavelId !== VOCE ? comLucas(fatura) : fatura;
}

/**
 * A tela que pediu a gravação, para a resposta trazer o mesmo mês. Sem `mes`, vale o inicial. A `aba` só vem na conta da
 * convidada, que recebe a própria aba. A ADM recebe sempre a Geral.
 */
export interface Tela { mes?: string; aba?: string }

function naTela(rota: string, { mes, aba }: Tela) {
  const consulta = new URLSearchParams({ ...(mes && { mes }), ...(aba && { responsavelId: aba }) }).toString();
  return rota + (consulta && '?' + consulta);
}

export async function atualizarFatura(signal: AbortSignal, tela: Tela = {}) {
  return (await escrever(naTela('/api/pluggy/atualizacoes', tela), signal)).json() as Promise<Fatura>;
}

export async function confirmarEstornoSugerido(id: string, signal: AbortSignal, tela: Tela = {}) {
  return (await escrever(naTela('/api/faturas/aberta/estornos-sugeridos/' + encodeURIComponent(id), tela), signal)).json() as Promise<Fatura>;
}

/** Diz se a compra é do vencimento mostrado. `daFatura` nulo desfaz a resposta. */
export function responderVencimento(id: string, escolha: EscolhaDoVencimento, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo(signal, limite => escrever(
    naTela('/api/faturas/aberta/sem-vencimento/' + encodeURIComponent(id), tela), limite, 'POST', escolha));
}

export function atribuirResponsavel(id: string, escolha: EscolhaDeResponsavel, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo(signal, limite => escrever(
    naTela('/api/faturas/aberta/lancamentos/' + encodeURIComponent(id) + '/atribuicao', tela), limite, 'POST', escolha));
}

const rotaDasParcelas = (id: string) => '/api/faturas/aberta/lancamentos/' + encodeURIComponent(id) + '/parcelas';

/** Repetir o mesmo pedido devolve a confirmação já gravada. */
export function editarParcelas(id: string, pedido: PedidoDeParcelas, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo<OperacaoDeParcelas>(signal, limite => escrever(naTela(rotaDasParcelas(id), tela), limite, 'POST', pedido));
}

/** Restaura todas as parcelas da operação ou nenhuma. Repetir devolve o desfazimento já gravado. */
export function desfazerParcelas(operacao: string, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo<OperacaoDeParcelas>(signal, limite => escrever(
    naTela('/api/faturas/aberta/operacoes-de-parcelas/' + encodeURIComponent(operacao) + '/desfazer', tela), limite));
}

export function dividirLancamento(id: string, escolha: EscolhaDeDivisao, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo<DivisaoConfirmada>(signal, limite => escrever(
    naTela('/api/faturas/aberta/lancamentos/' + encodeURIComponent(id) + '/divisao', tela), limite, 'POST', escolha));
}

export function desfazerDivisao(id: string, pedido: DesfazimentoDaDivisao, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo<DivisaoConfirmada>(signal, limite => escrever(
    naTela('/api/faturas/aberta/lancamentos/' + encodeURIComponent(id) + '/divisao/desfazer', tela), limite, 'POST', pedido));
}

/** A resposta só confirma a gravação. Quem chama consulta de novo a visão ativa. */
export function classificarLancamento(id: string, escolha: EscolhaDeTipo, signal: AbortSignal) {
  return comPrazo<TipoConfirmado>(signal, limite => escrever(
    '/api/faturas/aberta/lancamentos/' + encodeURIComponent(id) + '/tipo', limite, 'POST', escolha));
}

/** Repetir o mesmo cadastro, com o mesmo ID, confirma o gasto sem gravar de novo. */
export function cadastrarGasto(gasto: CadastroDeGasto, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo(signal, limite => escrever(naTela('/api/pix-e-outros', tela), limite, 'POST', gasto));
}

/** Cadastra uma pessoa sem atribuir nada a ela. */
export function cadastrarResponsavel(nome: string, signal: AbortSignal) {
  return comPrazo<Responsavel>(signal, limite => escrever('/api/responsaveis', limite, 'POST', { nome }));
}

/** Volta um gasto que se repete e os próximos ao que eram antes da edição que gravou esta versão. */
export function desfazerAlcance(id: string, pedido: DesfazimentoDoAlcance, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo(signal, limite => escrever(naTela('/api/pix-e-outros/' + encodeURIComponent(id) + '/alcance/desfazer', tela), limite, 'POST', pedido));
}

/** Remover e restaurar aceitam repetição. O gasto restaurado volta com o mesmo responsável, a mesma divisão e, se for o caso, a repetição. */
export function removerGasto(id: string, pedido: RemocaoDoGasto, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo(signal, limite => escrever(naTela('/api/pix-e-outros/' + encodeURIComponent(id) + '/remover', tela), limite, 'POST', pedido));
}

export function restaurarGasto(id: string, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo(signal, limite => escrever(naTela('/api/pix-e-outros/' + encodeURIComponent(id) + '/restaurar', tela), limite));
}

export async function desfazerEstorno(id: string, signal: AbortSignal, tela: Tela = {}) {
  return (await escrever(naTela('/api/faturas/aberta/estornos-sugeridos/' + encodeURIComponent(id), tela), signal, 'DELETE')).json() as Promise<Fatura>;
}

export type PedidoDePrevia = components['schemas']['PedidoDePrevia'];
export type PreviaDoLote = components['schemas']['PreviaDoLote'];
export type ConfirmacaoDoLote = components['schemas']['ConfirmacaoDoLote'];

const rotaDoLote = '/api/faturas/aberta/lancamentos/lote';

export function prepararLote(pedido: PedidoDePrevia, signal: AbortSignal) {
  return comPrazo<PreviaDoLote>(signal, limite => escrever(rotaDoLote + '/previa', limite, 'POST', pedido));
}

export function gravarLote(pedido: ConfirmacaoDoLote, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo<OperacaoDeParcelas>(signal, limite => escrever(naTela(rotaDoLote, tela), limite, 'POST', pedido));
}

/** O `comprovante` só é preciso quando a convidada passou os lançamentos a outra pessoa. */
export function desfazerLote(id: string, comprovante: string | undefined, signal: AbortSignal, tela: Tela = {}) {
  return comPrazo<OperacaoDeParcelas>(signal, limite => escrever(naTela(rotaDoLote + '/' + encodeURIComponent(id) + '/desfazer', tela), limite,
    'POST', comprovante ? { comprovante } : undefined));
}
