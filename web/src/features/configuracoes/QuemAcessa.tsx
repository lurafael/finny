import { useId, useRef, useState, type FocusEvent, type FormEvent, type KeyboardEvent } from 'react';
import type { Acesso, ContaQueEntrou } from '../../shared/api/acessos';
import type { Responsavel } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { useCliqueFora } from '../../shared/ui/Menu';

/** Só decide o que sugerir. Quem aceita ou recusa o e-mail é o servidor. */
const pareceCompleto = (email: string) => /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(email);

/** A letra vem do CSS, para o texto da tela continuar sendo só o e-mail. */
const Inicial = ({ email }: { email: string }) => <span className="inicial" data-inicial={email[0]?.toUpperCase()} aria-hidden="true" />;

const BotaoTirar = ({ nome, dica, bloqueado, tirar }: { nome: string; dica: string; bloqueado: boolean; tirar: () => void }) => (
  <button className="tirar-acesso" type="button" aria-label={nome} title={dica} disabled={bloqueado} onClick={tirar}>
    <svg className="icone-canvas" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 6l12 12 M18 6L6 18" /></svg>
  </button>
);

/** O campo que libera um e-mail do Google e as contas que já acessam os cartões de uma pessoa. */
export function QuemAcessa({ responsavel, acessos, entraram, falhou, liberar, remover, esquecer, atualizar }: {
  responsavel: Responsavel;
  /** Os acessos desta pessoa. Ausente até a leitura terminar. */
  acessos?: Acesso[];
  /** As contas que já entraram no Finny e ainda não acessam os cartões desta pessoa. */
  entraram: ContaQueEntrou[];
  falhou: boolean;
  /** As gravações devolvem o motivo quando não dão certo. */
  liberar: (responsavel: Responsavel, email: string, escolhida?: ContaQueEntrou) => Promise<string | undefined>;
  remover: (acesso: Acesso, responsavel: Responsavel) => Promise<string | undefined>;
  esquecer: (conta: ContaQueEntrou) => Promise<string | undefined>;
  /** Procura quem entrou depois que a tela abriu. */
  atualizar: () => Promise<void>;
}) {
  const [texto, definirTexto] = useState('');
  const [aberto, definirAberto] = useState(false);
  const [gravando, definirGravando] = useState(false);
  const [motivo, definirMotivo] = useState<{ de: 'campo' | 'lista'; texto: string }>();
  const area = useRef<HTMLFormElement>(null);
  const campo = useRef<HTMLInputElement>(null);
  const devolvendoFoco = useRef(false);
  const id = useId();
  const email = texto.trim().toLowerCase();
  const sugeridas = entraram.filter(conta => conta.email.includes(email));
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
    focarCampo();
  }

  /** Devolve o foco ao campo sem abrir a lista outra vez. */
  function focarCampo() {
    devolvendoFoco.current = true;
    campo.current?.focus();
    devolvendoFoco.current = false;
  }

  function abrir() {
    if (devolvendoFoco.current || aberto || gravando) return;
    definirAberto(true);
    void atualizar();
  }

  /** O Tab que sai do campo e da lista a fecha. Um clique sem foco, como no Safari, fica com `useCliqueFora`. */
  function aoSairDoFoco({ relatedTarget }: FocusEvent) {
    if (relatedTarget && !area.current?.contains(relatedTarget)) definirAberto(false);
  }

  function enviar(evento: FormEvent) {
    evento.preventDefault();
    if (email) void gravar('campo', () => liberar(responsavel, texto, entraram.find(conta => conta.email === email)));
  }

  function fecharComEsc(evento: KeyboardEvent) {
    if (evento.key !== 'Escape' || !aberto) return;
    definirAberto(false);
    focarCampo();
  }

  return (
    <div className="quem-acessa">
      <form onSubmit={enviar} ref={area} onKeyDown={fecharComEsc} onBlur={aoSairDoFoco} noValidate>
        <label htmlFor={id}>Quem acessa estes cartões</label>
        <div className="campo-acesso">
          <IconeCanvas nome="pessoa" />
          <input id={id} ref={campo} type="text" inputMode="email" autoCapitalize="off" autoComplete="off" spellCheck={false} maxLength={254}
            placeholder={falhou ? 'Indisponível agora' : 'E-mail da conta Google'} disabled={!acessos} readOnly={gravando} aria-busy={gravando}
            value={texto} aria-invalid={erroNoCampo !== undefined} aria-describedby={erroNoCampo && id + '-erro'}
            onFocus={abrir} onClick={abrir}
            onChange={evento => { definirTexto(evento.target.value); definirMotivo(undefined); definirAberto(true); }} />
          {aberto && (email || sugeridas.length > 0) && <div className="sugestao-acesso">
            {sugeridas.length > 0 && <ul aria-label="Quem já entrou no Finny">
              {sugeridas.map(conta => <li key={conta.id}>
                <button className="menu-opcao" type="button" onClick={() => void gravar('campo', () => liberar(responsavel, conta.email, conta))}>
                  <Inicial email={conta.email} /><span><strong>{conta.email}</strong><small>Já entrou no Finny</small></span></button>
                {conta.alcanca.length === 0 && <BotaoTirar nome={`Tirar ${conta.email} da lista`} dica="Tirar da lista" bloqueado={gravando}
                  tirar={() => void gravar('lista', () => esquecer(conta))} />}
              </li>)}
            </ul>}
            {!email || sugeridas.some(conta => conta.email === email) ? null : acessos?.some(acesso => acesso.email === email) ? <p role="status">Já tem acesso a estes cartões.</p>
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
            <BotaoTirar nome={`Tirar o acesso de ${acesso.email}`} dica="Tirar acesso" bloqueado={gravando}
              tirar={() => void gravar('lista', () => remover(acesso, responsavel))} />
          </li>
        ))}
      </ul>}
      {motivo?.de === 'lista' && <p className="erro-do-campo" role="alert"><IconeCanvas nome="erro" />{motivo.texto}</p>}
    </div>
  );
}
