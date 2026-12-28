import { useEffect, useId, useLayoutEffect, useRef, useState, type FormEvent } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import type { CadastroDeGasto, Responsavel } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { lerReais } from '../../shared/ui/dinheiro';
import { FREQUENCIAS, hojeEmSaoPaulo, lerData, paraCampoDeData } from './gastos';
import type { Tipo } from './tipos';

type Campo = 'descricao' | 'valorCentavos' | 'data';
const CAMPOS: Campo[] = ['descricao', 'valorCentavos', 'data'];

/** Os nomes do canvas nesta janela. Na lista, o gasto por Pix é uma compra do mês. */
const TIPOS: [Tipo, string][] = [['compra-do-mes', 'Gasto por Pix'], ['recorrente', 'Recorrente']];

type Etapa =
  /** `recusa` é um motivo que não pertence a nenhum campo. Nada foi gravado. */
  | { tipo: 'editando'; recusa?: string }
  | { tipo: 'salvando' }
  /** O servidor pode ter gravado. Só dá para repetir o mesmo pedido ou fechar e conferir. */
  | { tipo: 'incerta'; pedido: CadastroDeGasto }
  /** O gasto já foi gravado antes e mudou ou foi removido depois. */
  | { tipo: 'mudou' };

/** Cadastra um gasto fora do cartão. O ID nasce com a janela, para uma repetição não criar outro gasto. */
export function AdicionarLancamento({ responsaveis, inicial, adicionar, fechar, reler }: {
  /** Com Você primeiro, como o servidor envia. */
  responsaveis: Responsavel[];
  /** Quem já vem escolhido. */
  inicial?: string;
  /** Rejeita quando o servidor recusa ou não responde. Quando dá certo, quem chamou fecha a janela. */
  adicionar: (gasto: CadastroDeGasto) => Promise<void>;
  fechar: () => void;
  /** Mostra o que está salvo quando a ADM desiste sem saber se gravou. */
  reler: () => void;
}) {
  const [id] = useState(() => crypto.randomUUID());
  const [tipo, definirTipo] = useState<Tipo>('compra-do-mes');
  const [frequencia, definirFrequencia] = useState('mes');
  const [descricao, definirDescricao] = useState('');
  const [valor, definirValor] = useState('');
  const [data, definirData] = useState(() => paraCampoDeData(hojeEmSaoPaulo()));
  const [responsavelId, definirResponsavelId] = useState(inicial ?? responsaveis[0].id);
  // O erro de um campo só aparece depois que a pessoa passa por ele.
  const [visitados, definirVisitados] = useState<Partial<Record<Campo, boolean>>>({});
  const [recusas, definirRecusas] = useState<Partial<Record<Campo, string>>>({});
  const [etapa, definirEtapa] = useState<Etapa>({ tipo: 'editando' });
  const janela = useRef<HTMLDialogElement>(null);
  const repetir = useRef<HTMLButtonElement>(null);
  const cancelar = useRef<HTMLButtonElement>(null);
  const prefixo = useId();
  const idDe = (campo: Campo) => `${prefixo}-${campo}`;

  const centavos = lerReais(valor);
  const dia = lerData(data);
  const recorrente = tipo === 'recorrente';
  const mesPassado = recorrente && dia !== undefined && dia.slice(0, 7) < hojeEmSaoPaulo().slice(0, 7);
  const invalidos: Partial<Record<Campo, string>> = {
    descricao: descricao.trim() ? undefined : 'Digite uma descrição.',
    valorCentavos: centavos ? undefined
      : centavos === undefined && valor.trim() && !valor.trim().startsWith('-') ? 'Digite um valor como 90,00.' : 'Informe um valor maior que zero.',
    data: !dia ? 'Informe uma data como 22/12/2026.' : mesPassado ? 'Informe uma data a partir deste mês.' : undefined,
  };
  const pronto = CAMPOS.every(campo => !invalidos[campo]);
  const erroDe = (campo: Campo) => recusas[campo] ?? (visitados[campo] ? invalidos[campo] : undefined);
  const salvando = etapa.tipo === 'salvando';

  useLayoutEffect(() => {
    janela.current!.showModal();
    document.getElementById(idDe('descricao'))!.focus();
  }, []);

  // Com os campos travados, o foco vai para a única saída. Depois de uma recusa, volta ao campo.
  useEffect(() => {
    const recusado = CAMPOS.find(campo => recusas[campo]);
    if (etapa.tipo === 'incerta') repetir.current!.focus();
    else if (etapa.tipo === 'mudou') cancelar.current!.focus();
    else if (etapa.tipo === 'editando' && recusado) document.getElementById(idDe(recusado))!.focus();
  }, [etapa]);

  function editar(campo: Campo, definir: (texto: string) => void, texto: string) {
    definir(texto);
    definirRecusas(atuais => ({ ...atuais, [campo]: undefined }));
  }

  async function gravar(pedido: CadastroDeGasto) {
    definirEtapa({ tipo: 'salvando' });
    try {
      await adicionar(pedido);
    } catch (erro) {
      const recusado = erro instanceof PedidoRecusado && erro.status < 500 ? erro : undefined;
      if (!recusado) return definirEtapa({ tipo: 'incerta', pedido });
      if (recusado.status === 409) return definirEtapa({ tipo: 'mudou' });
      const motivos = Object.fromEntries(CAMPOS.flatMap(campo => recusado.campos[campo] ? [[campo, recusado.campos[campo][0]]] : []));
      definirRecusas(motivos);
      definirEtapa({ tipo: 'editando', recusa: Object.keys(motivos).length ? undefined : 'Não deu para salvar. Confira os dados e tente de novo.' });
    }
  }

  function enviar(evento: FormEvent) {
    evento.preventDefault();
    if (etapa.tipo === 'incerta') void gravar(etapa.pedido);
    else if (etapa.tipo === 'editando' && pronto)
      void gravar({ id, tipo, descricao: descricao.trim(), valorCentavos: centavos!, data: dia!, responsavelId, frequencia: recorrente ? frequencia : undefined });
  }

  function sair() {
    if (salvando) return;
    fechar();
    if (etapa.tipo !== 'editando') reler();
  }

  const aviso = etapa.tipo === 'incerta' ? <><strong>Não deu para confirmar se foi salvo.</strong> Tentar de novo não duplica o lançamento.</>
    : etapa.tipo === 'mudou' ? <><strong>Este lançamento já foi salvo e mudou depois.</strong> Feche para conferir a lista.</>
      : etapa.tipo === 'editando' ? etapa.recusa : undefined;
  const propsDe = (campo: Campo) => ({
    id: idDe(campo), autoComplete: 'off', 'aria-invalid': erroDe(campo) !== undefined, 'aria-describedby': erroDe(campo) && idDe(campo) + '-erro',
    onBlur: () => definirVisitados(atuais => ({ ...atuais, [campo]: true })),
  });
  const erro = (campo: Campo) => erroDe(campo) &&
    <p className="erro-do-campo" id={idDe(campo) + '-erro'} role="alert"><IconeCanvas nome="erro" />{erroDe(campo)}</p>;

  return (
    <dialog className="janela-divisao" ref={janela} aria-labelledby={prefixo + '-titulo'}
      onCancel={evento => { evento.preventDefault(); sair(); }}>
      <form onSubmit={enviar} noValidate>
        <header>
          <div>
            <h2 id={prefixo + '-titulo'}>Adicionar lançamento</h2>
            <p>Para o que foi pago sem cartão.</p>
          </div>
          <button className="fechar-janela" type="button" aria-label="Fechar" disabled={salvando} onClick={sair}>
            <svg className="icone-canvas" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12 M18 6L6 18" /></svg>
          </button>
        </header>
        <div className="janela-corpo">
          <fieldset className="partes campos-do-lancamento" disabled={etapa.tipo !== 'editando'}>
            <fieldset className="segmento"><legend>Tipo</legend>
              <div>{TIPOS.map(([chave, nome]) => <label key={chave}>
                <input type="radio" name={prefixo + '-tipo'} value={chave} checked={tipo === chave}
                  onChange={() => { definirTipo(chave); definirRecusas(atuais => ({ ...atuais, data: undefined })); }} />{nome}</label>)}</div>
            </fieldset>
            <div><label htmlFor={idDe('descricao')}>Descrição</label>
              <input {...propsDe('descricao')} value={descricao} onChange={evento => editar('descricao', definirDescricao, evento.target.value)} />
              {erro('descricao')}
            </div>
            <div><label htmlFor={idDe('valorCentavos')}>{recorrente ? 'Valor de cada vez' : 'Valor'}</label>
              <span className="campo-dinheiro"><span aria-hidden="true">R$</span>
                <input {...propsDe('valorCentavos')} inputMode="decimal" maxLength={15} value={valor}
                  onChange={evento => editar('valorCentavos', definirValor, evento.target.value)} /></span>
              {erro('valorCentavos')}
            </div>
            <div className="quando">
              <div><label htmlFor={idDe('data')}>{recorrente ? 'Próxima data' : 'Data do gasto'}</label>
                <input {...propsDe('data')} inputMode="numeric" value={data} onChange={evento => editar('data', definirData, evento.target.value)} />
                {erro('data')}
              </div>
              {recorrente && <div><label htmlFor={prefixo + '-frequencia'}>Frequência</label>
                <select id={prefixo + '-frequencia'} value={frequencia} onChange={evento => definirFrequencia(evento.target.value)}>
                  {Object.entries(FREQUENCIAS).map(([chave, nome]) => <option key={chave} value={chave}>{nome}</option>)}
                </select>
              </div>}
            </div>
            <div><label htmlFor={prefixo + '-responsavel'}>Responsável</label>
              <select id={prefixo + '-responsavel'} value={responsavelId} onChange={evento => definirResponsavelId(evento.target.value)}>
                {responsaveis.map(pessoa => <option key={pessoa.id} value={pessoa.id}>{pessoa.nome}</option>)}
              </select>
            </div>
          </fieldset>
          <p className="dica-do-lancamento">Fica à parte e não soma no total da fatura.</p>
          {aviso && <p className="motivo-alcance" role="alert">{aviso}</p>}
        </div>
        <footer>
          <button className="tentar" type="button" ref={cancelar} disabled={salvando} onClick={sair}>{etapa.tipo === 'mudou' ? 'Fechar' : 'Cancelar'}</button>
          {etapa.tipo !== 'mudou' && <button className="aplicar-divisao" type="submit" ref={repetir} aria-busy={salvando}
            disabled={salvando || (etapa.tipo === 'editando' && !pronto)}>
            {salvando ? <><span className="giro" aria-hidden="true" />Salvando…</> : etapa.tipo === 'incerta' ? 'Tentar de novo' : 'Adicionar'}</button>}
        </footer>
      </form>
    </dialog>
  );
}
