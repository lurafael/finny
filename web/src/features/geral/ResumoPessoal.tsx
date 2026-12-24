import { useEffect, useId, useRef, useState, type PointerEvent } from 'react';
import type { Fatura, ResumoPessoal } from '../../shared/api/fatura';
import { useCliqueFora } from '../../shared/ui/Menu';
import { nomeDoGrupo, temGastos } from './gastos';
import { ValorForaDaFatura } from './PixEOutros';
import { EtiquetaDoLimite, UsoDoLimite } from './UsoDoLimite';

/** Quanto é de cada um, dentro do cartão da fatura. A API já escolhe quem aparece, a ordem e a soma do restante. */
export function TotaisNoCartao({ resumo: { distribuicao, restante } }: { resumo: ResumoPessoal }) {
  if (!distribuicao.length) return null;
  const quatroColunas = distribuicao.length + (restante ? 1 : 0) === 4;
  return (
    <div className="totais-no-cartao" role="group" aria-label="Totais">
      <dl className={quatroColunas ? 'quatro-colunas' : undefined}>
        {distribuicao.map(({ responsavelId, nome, valor }) => (
          <div key={responsavelId}><dt title={nome}>{nome}</dt><dd>{valor.formatado}</dd></div>
        ))}
        {restante && <MaisPessoas restante={restante} />}
      </dl>
    </div>
  );
}

/** A soma de quem não coube nas colunas. O balão abre com o mouse por cima ou fica aberto com clique, toque ou teclado. */
function MaisPessoas({ restante: { quantidade, valor, pessoas } }: { restante: NonNullable<ResumoPessoal['restante']> }) {
  const [sobre, definirSobre] = useState(false);
  const [fixado, definirFixado] = useState(false);
  const area = useRef<HTMLDivElement>(null);
  const balao = useId();
  const aberto = sobre || fixado;

  function fechar() {
    definirSobre(false);
    definirFixado(false);
  }
  useCliqueFora(area, aberto, fechar);

  useEffect(() => {
    if (!aberto) return;
    // O foco nunca entra no balão, então continua no controle quando ele estava ativo.
    const aoTeclar = (evento: KeyboardEvent) => { if (evento.key === 'Escape') fechar(); };
    document.addEventListener('keydown', aoTeclar);
    return () => document.removeEventListener('keydown', aoTeclar);
  }, [aberto]);

  const comMouse = (valor: boolean) => (evento: PointerEvent) => { if (evento.pointerType === 'mouse') definirSobre(valor); };

  return (
    <div className="restante" ref={area} onPointerEnter={comMouse(true)} onPointerLeave={comMouse(false)}>
      <dt>
        <button type="button" aria-expanded={aberto} aria-controls={aberto ? balao : undefined}
          aria-label={`Mais ${quantidade} pessoas: ${valor.formatado}`}
          onClick={() => { if (fixado) fechar(); else definirFixado(true); }} onBlur={() => definirFixado(false)}>
          Mais {quantidade}
          <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 9l6 6 6-6" /></svg>
        </button>
      </dt>
      <dd>{valor.formatado}</dd>
      {aberto && <dd className="balao" id={balao}>
        <ul>{pessoas.map(pessoa => (
          <li key={pessoa.responsavelId}><span>{pessoa.nome}</span><strong>{pessoa.valor.formatado}</strong></li>
        ))}</ul>
      </dd>}
    </div>
  );
}

/**
 * Quanto cabe à pessoa da aba em cada categoria dos cartões marcados e em Outros cartões e Pix, que não depende deles.
 * A busca e a categoria da lista não mudam a faixa. O limite só vem na categoria que tem um.
 */
export function GastosDaPessoa({ fatura, gastos, verPix }: { fatura: Fatura; gastos: ResumoPessoal['gastos']; verPix: () => void }) {
  const outros = fatura.outrosCartoes;
  const pessoa = fatura.abas?.find(aba => aba.id === fatura.abaAtiva)?.nome;
  return (
    <section className={outros ? 'painel gastos com-pix' : 'painel gastos'} aria-label={'Gastos de ' + pessoa}>
      {gastos.map(({ nome, valor, limite }) => (
        <div className="gasto" key={nome}>
          <div className="gasto-topo"><h2>{nome}</h2>{limite && <EtiquetaDoLimite situacao={limite.situacao} />}</div>
          <span className={valor ? 'gasto-valor' : 'gasto-valor sem-valor'}>{valor?.formatado ?? 'Indisponível'}</span>
          {limite && <UsoDoLimite nome={nome} uso={limite} />}
        </div>
      ))}
      {outros && <div className="gasto">
        <ValorForaDaFatura nome={nomeDoGrupo(fatura)} valor={outros.totalComPix} temGrupo={temGastos(fatura)} ver={verPix} />
      </div>}
    </section>
  );
}
