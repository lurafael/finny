import type { Responsavel } from '../api/fatura';

const CORES = 6;

/** Compara nomes sem diferenciar acentos nem maiúsculas. */
export const semAcento = (texto: string) => texto.normalize('NFD').replace(/[\u0300-\u036f]/g, '').trim().toLowerCase();

const letras = (nome: string) => [...nome.normalize('NFC')];
/** A primeira letra, sem acento e em maiúscula, para comparar uma pessoa com a outra. */
const inicialDe = (nome: string) => nome.normalize('NFD').replace(/[\u0300-\u036f]/g, '')[0]?.toUpperCase();

/** A cor segue a posição na lista de responsáveis. Quem divide a inicial com outra pessoa mostra duas letras. */
function aparenciaDe(id: string, responsaveis: Responsavel[]) {
  const posicao = responsaveis.findIndex(pessoa => pessoa.id === id);
  if (posicao < 0) return undefined;
  const { nome } = responsaveis[posicao];
  const repetida = responsaveis.some(outra => outra.id !== id && inicialDe(outra.nome) === inicialDe(nome));
  const [primeira = '', segunda = ''] = letras(nome);
  return { cor: 'pessoa-' + (posicao % CORES + 1), inicial: primeira.toUpperCase() + (repetida ? segunda.toLowerCase() : '') };
}

/**
 * As bolinhas de uma ou mais pessoas, sempre ao lado do nome. `responsaveis` é a lista completa que o servidor envia, com
 * Você primeiro, igual em todas as telas. Quem não está nela fica sem bolinha.
 */
export function Bolinhas({ ids, responsaveis }: { ids: string[]; responsaveis: Responsavel[] }) {
  const pessoas = ids.flatMap(id => aparenciaDe(id, responsaveis) ?? []);
  if (!pessoas.length) return null;
  // A letra vem do CSS, para o texto da tela continuar sendo só o nome.
  return (
    <span className="bolinhas" aria-hidden="true">
      {pessoas.map(({ cor, inicial }, posicao) => <span key={posicao} className={'bolinha ' + cor} data-inicial={inicial} />)}
    </span>
  );
}

/** A bolinha e o nome de quem responde por algo. `ids` fica vazio em Sem responsável e em Vários responsáveis. */
export function Pessoa({ nome, ids, responsaveis }: { nome?: string | null; ids: string[]; responsaveis: Responsavel[] }) {
  return <span className="com-pessoa"><Bolinhas ids={ids} responsaveis={responsaveis} /><span className="nome-da-pessoa">{nome}</span></span>;
}

/**
 * Os IDs por trás de um nome que o servidor já montou, como "Gabi" ou "Você e Gabi". Se o nome servir para mais de um caso,
 * como uma pessoa chamada "Ana e Gabi", a lista volta vazia, para não mostrar a bolinha de outra pessoa.
 */
export function idsDoNome(nome: string | null | undefined, responsaveis: Responsavel[]) {
  const sozinhas = responsaveis.filter(pessoa => pessoa.nome === nome).map(pessoa => [pessoa.id]);
  const duplas = responsaveis.flatMap(primeira => responsaveis
    .filter(segunda => segunda !== primeira && `${primeira.nome} e ${segunda.nome}` === nome)
    .map(segunda => [primeira.id, segunda.id]));
  const possiveis = [...sozinhas, ...duplas];
  return possiveis.length === 1 ? possiveis[0] : [];
}
