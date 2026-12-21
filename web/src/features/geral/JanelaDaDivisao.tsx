import { useId, useLayoutEffect, useRef, useState, type FormEvent } from 'react';
import type { Lancamento, Responsavel } from '../../shared/api/fatura';
import { centavosDe, lerReais, metade, mesmasPartes, paraCampo, partesDe, reais, type Partes } from './divisao';

/** Edita as partes de uma compra dividida. O rascunho fica só aqui até **Aplicar**. */
export function JanelaDaDivisao({ compra, cartao, responsaveis, bloqueado, aplicar, desfazer, fechar }: {
  /** A compra como estava ao abrir. A versão dela impede gravar sobre uma edição mais nova. */
  compra: Lancamento;
  cartao: string;
  responsaveis: Responsavel[];
  bloqueado: boolean;
  /** `todas` indica que a ADM escolheu **Todas as parcelas**. */
  aplicar: (partes: Partes, todas: boolean) => void;
  desfazer: (todas: boolean) => void;
  fechar: () => void;
}) {
  const salvas = partesDe(compra)!;
  const total = centavosDe(compra.valor);
  const [primeiro, definirPrimeiro] = useState(salvas.primeiroResponsavelId);
  const [segundo, definirSegundo] = useState(salvas.segundoResponsavelId);
  const [valor, definirValor] = useState(paraCampo(salvas.primeiraParteCentavos));
  const [todas, definirTodas] = useState(false);
  const janela = useRef<HTMLDialogElement>(null);
  const campoDoValor = useRef<HTMLInputElement>(null);
  const campoDoSegundo = useRef<HTMLSelectElement>(null);
  const id = useId();

  useLayoutEffect(() => {
    janela.current!.showModal();
    campoDoValor.current!.focus();
  }, []);

  const lido = lerReais(valor);
  const primeiraParte = lido !== undefined && lido > 0 && lido < total ? lido : undefined;
  const mesmaPessoa = primeiro === segundo;

  function enviar(evento: FormEvent) {
    evento.preventDefault();
    if (bloqueado) return;
    if (primeiraParte === undefined) return campoDoValor.current!.focus();
    if (mesmaPessoa) return campoDoSegundo.current!.focus();
    const partes = { primeiroResponsavelId: primeiro, segundoResponsavelId: segundo, primeiraParteCentavos: primeiraParte };
    if (mesmasPartes(partes, salvas) && !todas) fechar();
    else aplicar(partes, todas);
  }

  const opcoes = responsaveis.map(({ id: responsavel, nome }) => <option key={responsavel} value={responsavel}>{nome}</option>);
  return (
    <dialog className="janela-divisao" ref={janela} aria-labelledby={id + '-titulo'}
      onCancel={evento => { evento.preventDefault(); fechar(); }}>
      <form onSubmit={enviar} noValidate>
        <header>
          <div>
            <h2 id={id + '-titulo'}>Editar divisão</h2>
            <p>A compra continua no cartão em que foi cobrada.</p>
          </div>
          <button className="fechar-janela" type="button" aria-label="Fechar" onClick={fechar}>
            <svg className="icone-canvas" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12 M18 6L6 18" /></svg>
          </button>
        </header>
        <div className="janela-corpo">
          <div className="janela-compra">
            <div><strong>{compra.descricao}</strong><span>{cartao} · {compra.tipo}</span></div>
            <strong>{compra.valor.formatado}</strong>
          </div>
          <div className="partes">
            <div><label htmlFor={id + '-primeiro'}>Uma parte com</label>
              <select id={id + '-primeiro'} value={primeiro} onChange={evento => definirPrimeiro(evento.target.value)}>{opcoes}</select>
            </div>
            <div><label htmlFor={id + '-valor'}>Valor</label>
              <span className="campo-dinheiro"><span aria-hidden="true">R$</span>
                <input id={id + '-valor'} ref={campoDoValor} inputMode="decimal" autoComplete="off" value={valor}
                  aria-invalid={primeiraParte === undefined} aria-describedby={primeiraParte === undefined ? id + '-erro-valor' : undefined}
                  onChange={evento => definirValor(evento.target.value)} /></span>
            </div>
            <div><label htmlFor={id + '-segundo'}>Outra parte com</label>
              <select id={id + '-segundo'} ref={campoDoSegundo} value={segundo}
                aria-invalid={mesmaPessoa} aria-describedby={mesmaPessoa ? id + '-erro-pessoa' : undefined}
                onChange={evento => definirSegundo(evento.target.value)}>{opcoes}</select>
            </div>
            <div><label htmlFor={id + '-restante'}>Valor restante</label>
              <span className="campo-dinheiro"><span aria-hidden="true">R$</span>
                <input id={id + '-restante'} readOnly value={primeiraParte === undefined ? '' : paraCampo(total - primeiraParte)} /></span>
            </div>
          </div>
          {primeiraParte === undefined &&
            <p className="erro-divisao" id={id + '-erro-valor'} role="alert">Informe um valor entre R$ 0,01 e {reais(total - 1)}.</p>}
          {mesmaPessoa && <p className="erro-divisao" id={id + '-erro-pessoa'} role="alert">Escolha duas pessoas diferentes.</p>}
          {compra.parcelamento && <fieldset className="segmento">
            <legend>Aplicar em</legend>
            <div>
              <label><input className="visualmente-oculto" type="radio" name={id + '-alcance'} checked={!todas}
                onChange={() => definirTodas(false)} />Só esta parcela</label>
              <label><input className="visualmente-oculto" type="radio" name={id + '-alcance'} checked={todas}
                onChange={() => definirTodas(true)} />Todas as parcelas</label>
            </div>
          </fieldset>}
          <div className="dica-divisao">
            <span>As duas partes entram em {compra.divisao!.categoria}.</span>
            <button className="tentar" type="button" onClick={() => definirValor(paraCampo(metade(total)))}>Metade para cada</button>
          </div>
        </div>
        <footer>
          <button className="desfazer-divisao" type="button" disabled={bloqueado} onClick={() => desfazer(todas)}>Desfazer divisão</button>
          <button className="tentar" type="button" onClick={fechar}>Cancelar</button>
          <button className="aplicar-divisao" type="submit" disabled={bloqueado}>Aplicar</button>
        </footer>
      </form>
    </dialog>
  );
}
