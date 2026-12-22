import { useEffect, useId, useLayoutEffect, useRef, useState, type FormEvent, type RefObject } from 'react';
import { PedidoRecusado } from '../../shared/api/cliente';
import { cadastrarResponsavel, type Responsavel } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { semAcento } from '../../shared/ui/Pessoa';

const NOME_REPETIDO = 'Já existe um responsável com esse nome.';

/** Na etapa `incerta`, o servidor pode ter gravado. Só dá para repetir o mesmo nome ou fechar e conferir. */
type Etapa = 'editando' | 'salvando' | 'incerta';

/** Cadastra uma pessoa sem atribuir nada a ela. O servidor confere o nome de novo. */
export function AdicionarResponsavel({ responsaveis, contexto, aoAdicionar, fechar, reler }: {
  responsaveis: Responsavel[];
  contexto: RefObject<AbortController | undefined>;
  /** Mostra a pessoa nos menus e fecha a janela. */
  aoAdicionar: (nome: string) => Promise<void>;
  fechar: () => void;
  /** Mostra o que está salvo quando a ADM desiste sem saber se gravou. */
  reler: () => void;
}) {
  const [nome, definirNome] = useState('');
  const [recusa, definirRecusa] = useState<string>();
  const [etapa, definirEtapa] = useState<Etapa>('editando');
  const janela = useRef<HTMLDialogElement>(null);
  const campo = useRef<HTMLInputElement>(null);
  const salvar = useRef<HTMLButtonElement>(null);
  const prefixo = useId();
  const salvando = etapa === 'salvando';
  const repetido = etapa === 'editando' && responsaveis.some(pessoa => semAcento(pessoa.nome) === semAcento(nome));
  const erro = recusa ?? (repetido ? NOME_REPETIDO : undefined);

  useLayoutEffect(() => {
    janela.current!.showModal();
    campo.current!.focus();
  }, []);

  useEffect(() => {
    if (etapa === 'incerta') salvar.current!.focus();
    else if (recusa) campo.current!.focus();
  }, [etapa]);

  async function enviar(evento: FormEvent) {
    evento.preventDefault();
    const signal = contexto.current?.signal;
    const repetindo = etapa === 'incerta';
    if (salvando || !nome.trim() || erro || !signal) return;
    definirEtapa('salvando');
    try {
      await cadastrarResponsavel(nome.trim(), signal);
    } catch (falha) {
      if (signal.aborted) return;
      if (!(falha instanceof PedidoRecusado) || falha.status >= 500) return definirEtapa('incerta');
      // Ao repetir sem ter recebido a resposta, o nome que já existe é o do primeiro pedido.
      if (!(repetindo && falha.status === 409)) {
        definirRecusa(falha.status === 409 ? NOME_REPETIDO : falha.campos.nome?.[0] ?? 'Não deu para salvar. Tente de novo.');
        return definirEtapa('editando');
      }
    }
    if (!signal.aborted) await aoAdicionar(nome.trim());
  }

  function sair() {
    if (salvando) return;
    fechar();
    if (etapa === 'incerta') reler();
  }

  return (
    <dialog className="janela-divisao gaveta" ref={janela} aria-labelledby={prefixo + '-titulo'}
      onCancel={evento => { evento.preventDefault(); sair(); }}>
      <form onSubmit={evento => void enviar(evento)} noValidate>
        <header>
          <h2 id={prefixo + '-titulo'}>Novo responsável</h2>
          <button className="fechar-janela" type="button" aria-label="Fechar" disabled={salvando} onClick={sair}>
            <svg className="icone-canvas" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12 M18 6L6 18" /></svg>
          </button>
        </header>
        <div className="janela-corpo">
          <div className="partes"><div><label htmlFor={prefixo + '-nome'}>Nome</label>
            <input id={prefixo + '-nome'} ref={campo} autoComplete="off" value={nome} disabled={etapa !== 'editando'}
              aria-invalid={erro !== undefined} aria-describedby={erro && prefixo + '-erro'}
              onChange={evento => { definirNome(evento.target.value); definirRecusa(undefined); }} />
            {erro && <p className="erro-do-campo" id={prefixo + '-erro'} role="alert"><IconeCanvas nome="aviso" />{erro}</p>}
          </div></div>
          {etapa === 'incerta' && <p className="motivo-alcance" role="alert">
            <strong>Não deu para confirmar se foi salvo.</strong> Tentar de novo não duplica o responsável.</p>}
        </div>
        <footer>
          <button className="tentar" type="button" disabled={salvando} onClick={sair}>Cancelar</button>
          <button className="aplicar-divisao" type="submit" ref={salvar} aria-busy={salvando} disabled={salvando || !nome.trim() || erro !== undefined}>
            {salvando ? <><span className="giro" aria-hidden="true" />Salvando…</> : etapa === 'incerta' ? 'Tentar de novo' : 'Salvar'}</button>
        </footer>
      </form>
    </dialog>
  );
}
