import { useEffect, useId, useLayoutEffect, useRef, useState, type FormEvent } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { preverParcelas, type ConfirmacaoDeParcelas, type Lancamento, type PreviaDeParcelas } from '../../shared/api/fatura';
import { contarParcelas, type EdicaoComAlcance } from './parcelas';

type Etapa =
  | { tipo: 'buscando' }
  /** O servidor não oferece a edição em série e explica por quê. */
  | { tipo: 'recusada'; motivo: string }
  | { tipo: 'semResposta' }
  | { tipo: 'conferindo' | 'salvando'; previa: PreviaDeParcelas }
  /** Os dados mudaram depois da prévia. Nada foi gravado. */
  | { tipo: 'conflito'; motivo: string }
  /** O servidor pode ter gravado. Repetir o mesmo pedido recupera a confirmação. */
  | { tipo: 'indeterminada'; pedido: ConfirmacaoDeParcelas; previa: PreviaDeParcelas };

/** Mostra as parcelas alcançadas e só grava depois que a ADM confirma que são da mesma compra. */
export function JanelaDasParcelas({ compra, edicao: { serie, titulo, explicacao, verbo, resultado }, bloqueado, gravar, soEsta, recusarNome, reler, fechar }: {
  compra: Lancamento;
  edicao: EdicaoComAlcance;
  bloqueado: boolean;
  gravar: (id: string, pedido: ConfirmacaoDeParcelas, resultado: EdicaoComAlcance['resultado']) => Promise<void>;
  soEsta: () => void;
  recusarNome: (motivo: string) => void;
  reler: () => void;
  fechar: () => void;
}) {
  const [etapa, definirEtapa] = useState<Etapa>({ tipo: 'buscando' });
  const [mesmaCompra, definirMesmaCompra] = useState(false);
  const [tentativa, definirTentativa] = useState(0);
  const janela = useRef<HTMLDialogElement>(null);
  const caixa = useRef<HTMLInputElement>(null);
  const id = useId();
  const salvando = etapa.tipo === 'salvando';

  useLayoutEffect(() => { janela.current!.showModal(); }, []);

  useEffect(() => {
    const consulta = new AbortController();
    preverParcelas(compra.id, serie, consulta.signal).then(
      previa => { if (!consulta.signal.aborted) definirEtapa({ tipo: 'conferindo', previa }); },
      (erro: unknown) => {
        if (consulta.signal.aborted) return;
        const recusado = erro instanceof PedidoRecusado ? erro : undefined;
        if (recusado?.campos.nome) recusarNome(recusado.campos.nome[0]);
        else if (recusado && recusado.status < 500) definirEtapa({ tipo: 'recusada', motivo: motivoDe(recusado) });
        else definirEtapa({ tipo: 'semResposta' });
      });
    return () => consulta.abort();
    // A edição não muda com a janela aberta. Só uma nova tentativa repete a prévia.
  }, [tentativa]);

  useEffect(() => { if (etapa.tipo === 'conferindo') caixa.current?.focus(); }, [etapa.tipo]);

  function conferirDeNovo() {
    definirMesmaCompra(false);
    definirEtapa({ tipo: 'buscando' });
    definirTentativa(tentativa + 1);
  }

  async function enviar(pedido: ConfirmacaoDeParcelas, previa: PreviaDeParcelas) {
    definirEtapa({ tipo: 'salvando', previa });
    try {
      await gravar(compra.id, pedido, resultado);
      fechar();
    } catch (erro) {
      const recusado = erro instanceof PedidoRecusado && erro.status < 500 ? erro : undefined;
      definirEtapa(recusado ? { tipo: 'conflito', motivo: motivoDe(recusado) } : { tipo: 'indeterminada', pedido, previa });
    }
  }

  function confirmar(evento: FormEvent) {
    evento.preventDefault();
    if (bloqueado || etapa.tipo !== 'conferindo' || !mesmaCompra) return;
    const { previa } = etapa;
    void enviar({ operacaoId: crypto.randomUUID(), edicao: serie, mesmaCompra, retrato: previa.retrato }, previa);
  }

  function sair() {
    if (salvando) return;
    fechar();
    if (etapa.tipo === 'indeterminada' || etapa.tipo === 'conflito') reler();
  }

  const previa = 'previa' in etapa ? etapa.previa : undefined;
  const quantidade = Number(previa?.quantidadeAAlterar ?? 0);
  return (
    <dialog className="janela-divisao" ref={janela} aria-labelledby={id + '-titulo'}
      onCancel={evento => { evento.preventDefault(); sair(); }}
      // O Chrome fecha a janela no segundo Escape, mesmo com o cancelamento impedido.
      onClose={() => { if (salvando) janela.current?.showModal(); else sair(); }}>
      <form onSubmit={confirmar}>
        <header>
          <div>
            <h2 id={id + '-titulo'}>{titulo}</h2>
            <p>{explicacao}</p>
          </div>
          <button className="fechar-janela" type="button" aria-label="Fechar" disabled={salvando} onClick={sair}>
            <svg className="icone-canvas" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12 M18 6L6 18" /></svg>
          </button>
        </header>
        <div className="janela-corpo">
          {etapa.tipo === 'buscando' && <p role="status">Buscando as parcelas…</p>}
          {etapa.tipo === 'recusada' && <p role="alert">{etapa.motivo}</p>}
          {etapa.tipo === 'semResposta' && <p role="alert">Não deu para buscar as parcelas. Nada foi alterado.</p>}
          {etapa.tipo === 'conflito' && <p role="alert">{etapa.motivo} Nada foi alterado.</p>}
          {etapa.tipo === 'indeterminada' && <p role="alert">
            Não deu para confirmar a alteração. Tente de novo para concluir ou recuperar a confirmação.</p>}
          {previa && <Parcelas previa={previa} />}
          {previa && quantidade === 0 && <p role="status">As parcelas já têm o resultado escolhido. Não há o que alterar.</p>}
          {previa && quantidade > 0 && etapa.tipo !== 'indeterminada' && <label className="confirmar-parcelas">
            <input type="checkbox" ref={caixa} checked={mesmaCompra} disabled={salvando}
              onChange={evento => definirMesmaCompra(evento.target.checked)} />
            <span>Conferi que as parcelas listadas são da mesma compra. Na dúvida, cancele e edite uma por vez.</span>
          </label>}
        </div>
        <footer>
          {etapa.tipo === 'recusada' && <button className="tentar" type="button" disabled={bloqueado} onClick={soEsta}>Só esta parcela</button>}
          <button className="tentar" type="button" disabled={salvando} onClick={sair}>
            {previa && quantidade === 0 ? 'Fechar' : 'Cancelar'}</button>
          {(etapa.tipo === 'semResposta' || etapa.tipo === 'conflito') &&
            <button className="aplicar-divisao" type="button" onClick={conferirDeNovo}>Conferir de novo</button>}
          {etapa.tipo === 'indeterminada' && <button className="aplicar-divisao" type="button" disabled={bloqueado}
            onClick={() => void enviar(etapa.pedido, etapa.previa)}>Tentar de novo</button>}
          {(etapa.tipo === 'conferindo' || salvando) && quantidade > 0 &&
            <button className="aplicar-divisao" type="submit" disabled={bloqueado || salvando || !mesmaCompra}>
              {salvando ? 'Salvando…' : `${verbo} ${contarParcelas(quantidade)}`}</button>}
        </footer>
      </form>
    </dialog>
  );
}

function Parcelas({ previa: { cartao, loja, dataCompra, totalParcelas, parcelas, excluidas } }: { previa: PreviaDeParcelas }) {
  const motivos = [...new Set(excluidas.map(item => item.motivo))];
  return <>
    <div className="janela-compra">
      <div><strong>{loja}</strong><span>{cartao} · Compra em {dataCompra}</span></div>
    </div>
    <table className="parcelas-previa">
      <thead><tr><th scope="col">Parcela</th><th scope="col">Como fica</th><th scope="col" className="numero">Valor</th></tr></thead>
      <tbody>{parcelas.map(item => (
        <tr key={item.id}>
          <th scope="row">{item.numero}/{totalParcelas}<small>{item.vencimento}</small></th>
          <td>{item.altera ? <><Partes partes={item.proposto} /><small>Antes: {descrever(item.atual)}</small></>
            : <><Partes partes={item.atual} /><small>Sem alteração</small></>}</td>
          <td className="numero">{item.valor.formatado}</td>
        </tr>
      ))}</tbody>
    </table>
    {motivos.length > 0 && <ul className="parcelas-fora" aria-label="Parcelas fora da edição">
      {motivos.map(motivo => <li key={motivo}>{motivo}: {excluidas.filter(item => item.motivo === motivo)
        .map(item => `${item.numero}/${totalParcelas}${item.vencimento ? ` (${item.vencimento})` : ''}`).join(', ')}</li>)}
    </ul>}
  </>;
}

type Parte = PreviaDeParcelas['parcelas'][number]['atual'][number];

/** Uma pessoa com a parcela inteira ou as duas partes, uma por linha. */
function Partes({ partes }: { partes: Parte[] }) {
  return partes.length === 1 ? <span>{partes[0].nome}</span>
    : partes.map(({ responsavelId, nome, valor }) => <span key={responsavelId}>{nome} <span className="valor-da-parte">{valor.formatado}</span></span>);
}

const descrever = (partes: Parte[]) => partes.length === 1 ? partes[0].nome
  // O espaço fixo mantém o símbolo da moeda junto do valor.
  : partes.map(({ nome, valor }) => `${nome} ${valor.formatado.replace(' ', '\u00a0')}`).join(' e ');

const motivoDe = ({ detalhe }: PedidoRecusado) => detalhe ?? 'A compra não está mais disponível para edição.';
