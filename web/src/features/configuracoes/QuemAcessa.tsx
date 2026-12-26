import { useId, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import type { Acesso } from '../../shared/api/acessos';
import type { Responsavel } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { useCliqueFora } from '../../shared/ui/Menu';

/** Só decide o que sugerir. Quem aceita ou recusa o e-mail é o servidor. */
const pareceCompleto = (email: string) => /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(email);

/** A letra vem do CSS, para o texto da tela continuar sendo só o e-mail. */
const Inicial = ({ email }: { email: string }) => <span className="inicial" data-inicial={email[0]?.toUpperCase()} aria-hidden="true" />;

/** O campo que libera um e-mail do Google e as contas que já acessam os cartões de uma pessoa. */
export function QuemAcessa({ responsavel, acessos, falhou, liberar, remover }: {
  responsavel: Responsavel;
  /** Os acessos desta pessoa. Ausente até a leitura terminar. */
  acessos?: Acesso[];
  falhou: boolean;
  /** As duas gravações devolvem o motivo quando não dão certo. */
  liberar: (responsavel: Responsavel, email: string) => Promise<string | undefined>;
  remover: (acesso: Acesso, responsavel: Responsavel) => Promise<string | undefined>;
}) {
  const [texto, definirTexto] = useState('');
  const [aberto, definirAberto] = useState(false);
  const [gravando, definirGravando] = useState(false);
  const [motivo, definirMotivo] = useState<{ de: 'campo' | 'lista'; texto: string }>();
  const area = useRef<HTMLFormElement>(null);
  const campo = useRef<HTMLInputElement>(null);
  const id = useId();
  const email = texto.trim().toLowerCase();
  const erroNoCampo = motivo?.de === 'campo' ? motivo.texto : undefined;
  useCliqueFora(area, aberto, () => definirAberto(false));

  async function gravar(de: 'campo' | 'lista', operacao: () => Promise<string | undefined>) {
    if (gravando) return;
    definirGravando(true);
    definirMotivo(undefined);
    definirAberto(false);
    const recusa = await operacao();
    definirGravando(false);
    if (recusa) definirMotivo({ de, texto: recusa });
    else if (de === 'campo') definirTexto('');
    campo.current?.focus();
  }

  function enviar(evento: FormEvent) {
    evento.preventDefault();
    if (email) void gravar('campo', () => liberar(responsavel, texto));
  }

  function fecharComEsc(evento: KeyboardEvent) {
    if (evento.key !== 'Escape' || !aberto) return;
    definirAberto(false);
    campo.current?.focus();
  }

  return (
    <div className="quem-acessa">
      <form onSubmit={enviar} ref={area} onKeyDown={fecharComEsc} noValidate>
        <label htmlFor={id}>Quem acessa estes cartões</label>
        <div className="campo-acesso">
          <IconeCanvas nome="pessoa" />
          <input id={id} ref={campo} type="text" inputMode="email" autoCapitalize="off" autoComplete="off" spellCheck={false} maxLength={254}
            placeholder={falhou ? 'Indisponível agora' : 'E-mail da conta Google'} disabled={!acessos} readOnly={gravando} aria-busy={gravando}
            value={texto} aria-invalid={erroNoCampo !== undefined} aria-describedby={erroNoCampo && id + '-erro'}
            onChange={evento => { definirTexto(evento.target.value); definirMotivo(undefined); definirAberto(true); }} />
          {aberto && email && <div className="sugestao-acesso">
            {acessos?.some(acesso => acesso.email === email) ? <p role="status">Já tem acesso a estes cartões.</p>
              : pareceCompleto(email) ? <button className="menu-opcao" type="submit">
                <Inicial email={email} /><span><strong>{email}</strong><small>Liberar antes da primeira entrada</small></span></button>
                : <p role="status">Para liberar alguém novo, digite o e-mail completo.</p>}
          </div>}
        </div>
        {erroNoCampo && <p className="erro-do-campo" id={id + '-erro'} role="alert"><IconeCanvas nome="erro" />{erroNoCampo}</p>}
      </form>
      {acessos && acessos.length > 0 && <ul aria-label={`Quem acessa os cartões de ${responsavel.nome}`}>
        {acessos.map(acesso => (
          <li key={acesso.id}>
            <Inicial email={acesso.email} />
            <span className="acesso-email">{acesso.email}{!acesso.jaEntrou && <small>Ainda não entrou</small>}</span>
            <button type="button" aria-label={`Tirar o acesso de ${acesso.email}`} title="Tirar acesso" disabled={gravando}
              onClick={() => void gravar('lista', () => remover(acesso, responsavel))}>
              <svg className="icone-canvas" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12 M18 6L6 18" /></svg>
            </button>
          </li>
        ))}
      </ul>}
      {motivo?.de === 'lista' && <p className="erro-do-campo" role="alert"><IconeCanvas nome="erro" />{motivo.texto}</p>}
    </div>
  );
}
