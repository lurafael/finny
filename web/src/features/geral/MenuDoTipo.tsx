import { useLayoutEffect, useRef, useState } from 'react';
import type { Lancamento } from '../../shared/api/fatura';
import { Marca, Menu, Seta, useCliqueFora } from '../../shared/ui/Menu';
import { corDoTipo, idDoTipo, NOMES_DOS_TIPOS, tipoDe, type Tipo } from './tipos';

/** O controle que fica na tela quando a linha sai do filtro. */
const focarCategoriaAtiva = () => document.querySelector<HTMLElement>('.categorias [aria-pressed="true"]')?.focus();

/** O aviso some com o botão usado, então o foco vai para a compra ou, se ela não está na lista, para a categoria. */
export function focarTipo(id: string) {
  const controle = document.getElementById(idDoTipo(id));
  if (controle) controle.focus();
  else focarCategoriaAtiva();
}

/** O tipo de uma compra avulsa ou de um gasto de Pix e outros e o menu para trocá-lo. Só aparece quando o servidor aceita a troca. */
export function MenuDoTipo({ item, bloqueado, trocar }: {
  item: Lancamento; bloqueado: boolean; trocar: (compra: Lancamento, tipo: Tipo) => void;
}) {
  const [aberto, definirAberto] = useState(false);
  const area = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const atual = tipoDe(item);

  useCliqueFora(area, aberto, () => definirAberto(false));
  // Com uma categoria ativa, a compra pode sair da lista depois de salva, levando o foco com ela.
  useLayoutEffect(() => {
    const controle = botao.current;
    return () => { if (document.activeElement === controle) focarCategoriaAtiva(); };
  }, []);

  function fechar() {
    definirAberto(false);
    botao.current?.focus();
  }

  function escolher(tipo: Tipo) {
    fechar();
    if (tipo !== atual) trocar(item, tipo);
  }

  return (
    <div className="tipo-da-compra" ref={area}>
      <button className={'tipo-botao ' + corDoTipo(item.tipo)} type="button" ref={botao} id={idDoTipo(item.id)} aria-haspopup="menu" aria-expanded={aberto}
        aria-disabled={bloqueado} aria-label={`Tipo de ${item.descricao}: ${item.tipo}`}
        onClick={() => { if (!bloqueado) definirAberto(!aberto); }}><span>{item.tipo}</span><Seta /></button>
      {aberto && <Menu rotulo={`Tipo de ${item.descricao}`} fechar={fechar} sair={() => definirAberto(false)}>
        {(Object.keys(NOMES_DOS_TIPOS) as Tipo[]).map(tipo => (
          <button key={tipo} className="menu-opcao" type="button" role="menuitemradio" tabIndex={-1} aria-checked={tipo === atual}
            onClick={() => escolher(tipo)}><span>{NOMES_DOS_TIPOS[tipo]}</span>{tipo === atual && <Marca />}</button>
        ))}
        <p className="alcance-do-tipo">{item.manual ? `Recorrente repete todo ${item.repeticao === 'ano' ? 'ano' : 'mês'} na mesma data.`
          : 'Vale só para esta compra.'}</p>
      </Menu>}
    </div>
  );
}
