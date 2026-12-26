import { useEffect, useId, useLayoutEffect, useRef, useState, type FormEvent } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import type { Limites, PedidoDeLimites } from '../../shared/api/configuracoes';
import type { Responsavel } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { centavosDe, lerReais, paraCampo } from '../../shared/ui/dinheiro';

const VALOR_MAXIMO_EM_CENTAVOS = 99_999_999;

type Etapa =
  /** `aviso` diz por que a última tentativa não gravou. */
  | { tipo: 'editando'; aviso?: string }
  | { tipo: 'salvando' }
  /** O servidor pode ter gravado. Só dá para repetir o mesmo pedido ou fechar e conferir. */
  | { tipo: 'incerta'; pedido: PedidoDeLimites };

/** Em branco, a categoria fica sem limite. */
function lerLimite(texto: string): { centavos: number | null; erro?: string } {
  if (!texto.trim()) return { centavos: null };
  const centavos = lerReais(texto);
  if (!centavos) return { centavos: null, erro: 'Use o formato 1.600,00.' };
  return centavos > VALOR_MAXIMO_EM_CENTAVOS ? { centavos, erro: 'Informe um valor de até R$ 999.999,99.' } : { centavos };
}

const noCampo = (valor: Limites['parcelados']) => valor ? paraCampo(centavosDe(valor)) : '';

/** Os limites do mês de uma pessoa. Eles valem para todos os meses, e o nome não muda aqui. */
export function EditarLimites({ responsavel, limites, salvar, fechar, reler }: {
  responsavel: Responsavel;
  /** Os limites salvos, com a versão que acompanha a gravação. */
  limites: Limites;
  /** Devolve os limites atuais quando eles mudaram em outra janela, sem gravar. Rejeita quando o servidor recusa ou não responde. */
  salvar: (pedido: PedidoDeLimites) => Promise<Limites | undefined>;
  fechar: () => void;
  /** Mostra o que está salvo quando a ADM desiste sem saber se gravou. */
  reler: () => void;
}) {
  const [parcelados, definirParcelados] = useState(() => noCampo(limites.parcelados));
  const [compras, definirCompras] = useState(() => noCampo(limites.comprasDoMes));
  const [etapa, definirEtapa] = useState<Etapa>({ tipo: 'editando' });
  const janela = useRef<HTMLDialogElement>(null);
  const primeiro = useRef<HTMLInputElement>(null);
  const enviarDeNovo = useRef<HTMLButtonElement>(null);
  const prefixo = useId();
  const dosParcelados = lerLimite(parcelados);
  const dasCompras = lerLimite(compras);
  const salvando = etapa.tipo === 'salvando';
  const invalido = dosParcelados.erro !== undefined || dasCompras.erro !== undefined;

  useLayoutEffect(() => {
    const dialogo = janela.current!;
    dialogo.showModal();
    primeiro.current!.focus();
    // Fechar antes de sair da tela devolve o foco à engrenagem.
    return () => dialogo.close();
  }, []);

  useEffect(() => {
    if (etapa.tipo === 'incerta') enviarDeNovo.current!.focus();
    else if (etapa.tipo === 'editando' && etapa.aviso) primeiro.current!.focus();
  }, [etapa]);

  async function gravar(pedido: PedidoDeLimites) {
    definirEtapa({ tipo: 'salvando' });
    try {
      const atuais = await salvar(pedido);
      if (!atuais) return;
      definirParcelados(noCampo(atuais.parcelados));
      definirCompras(noCampo(atuais.comprasDoMes));
      definirEtapa({ tipo: 'editando', aviso: 'Os limites mudaram em outra janela. Confira os valores atuais antes de salvar.' });
    } catch (falha) {
      definirEtapa(falha instanceof PedidoRecusado && falha.status < 500
        ? { tipo: 'editando', aviso: 'Não deu para salvar. Confira os valores e tente de novo.' } : { tipo: 'incerta', pedido });
    }
  }

  function enviar(evento: FormEvent) {
    evento.preventDefault();
    if (etapa.tipo === 'incerta') void gravar(etapa.pedido);
    else if (etapa.tipo === 'editando' && !invalido)
      void gravar({ parceladosCentavos: dosParcelados.centavos, comprasDoMesCentavos: dasCompras.centavos, versaoEsperada: limites.versao });
  }

  function sair() {
    if (salvando) return;
    fechar();
    if (etapa.tipo === 'incerta') reler();
  }

  const campo = (id: string, nome: string, valor: string, definir: (texto: string) => void, erro?: string) => (
    <div><label htmlFor={prefixo + id}>{nome}</label>
      <span className="campo-dinheiro"><span aria-hidden="true">R$</span>
        <input id={prefixo + id} ref={id === '-parcelados' ? primeiro : undefined} inputMode="decimal" autoComplete="off" maxLength={15}
          placeholder="Sem limite" value={valor} aria-invalid={erro !== undefined} aria-describedby={erro && prefixo + id + '-erro'}
          onChange={evento => definir(evento.target.value)} /></span>
      {erro && <p className="erro-do-campo" id={prefixo + id + '-erro'} role="alert"><IconeCanvas nome="erro" />{erro}</p>}
    </div>
  );

  return (
    <dialog className="janela-divisao gaveta gaveta-limites" ref={janela} aria-labelledby={prefixo + '-titulo'}
      onCancel={evento => { evento.preventDefault(); sair(); }}>
      <form onSubmit={enviar} noValidate>
        <header>
          <h2 id={prefixo + '-titulo'}>Editar responsável</h2>
          <button className="fechar-janela" type="button" aria-label="Fechar" disabled={salvando} onClick={sair}>
            <svg className="icone-canvas" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12 M18 6L6 18" /></svg>
          </button>
        </header>
        <div className="janela-corpo">
          <div className="partes"><div><label htmlFor={prefixo + '-nome'}>Nome</label>
            <input id={prefixo + '-nome'} readOnly value={responsavel.nome} /></div></div>
          <fieldset className="limites-do-mes" disabled={etapa.tipo !== 'editando'} aria-describedby={prefixo + '-dica'}>
            <legend>Limites do mês</legend>
            <p id={prefixo + '-dica'}>Deixe em branco a categoria que não tem limite.</p>
            <div className="partes">
              {campo('-parcelados', 'Parcelados e recorrentes', parcelados, definirParcelados, dosParcelados.erro)}
              {campo('-compras', 'Compras do mês', compras, definirCompras, dasCompras.erro)}
            </div>
          </fieldset>
          {etapa.tipo === 'incerta' && <p className="motivo-alcance" role="alert">
            <strong>Não deu para confirmar se foi salvo.</strong> Tente de novo com os mesmos valores.</p>}
          {etapa.tipo === 'editando' && etapa.aviso && <p className="motivo-alcance" role="alert">{etapa.aviso}</p>}
        </div>
        <footer>
          <button className="tentar" type="button" disabled={salvando} onClick={sair}>Cancelar</button>
          <button className="aplicar-divisao" type="submit" ref={enviarDeNovo} aria-busy={salvando}
            disabled={salvando || (etapa.tipo === 'editando' && invalido)}>
            {salvando ? <><span className="giro" aria-hidden="true" />Salvando…</> : etapa.tipo === 'incerta' ? 'Tentar de novo' : 'Salvar'}</button>
        </footer>
      </form>
    </dialog>
  );
}
