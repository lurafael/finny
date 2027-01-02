import type { Fatura, ResumoPessoal } from '../../shared/api/fatura';
import { useBalao } from '../../shared/ui/useBalao';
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

/** A soma de quem não coube nas colunas, com cada pessoa no balão. */
function MaisPessoas({ restante: { quantidade, valor, pessoas } }: { restante: NonNullable<ResumoPessoal['restante']> }) {
  const { aberto, id, area, botao } = useBalao<HTMLDivElement>();

  return (
    <div className="restante" {...area}>
      <dt>
        <button {...botao} aria-label={`Mais ${quantidade} pessoas: ${valor.formatado}`}>
          Mais {quantidade}
          <svg className="icone-menu" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 9l6 6 6-6" /></svg>
        </button>
      </dt>
      <dd>{valor.formatado}</dd>
      {aberto && <dd className="balao" id={id}>
        <ul>{pessoas.map(pessoa => (
          <li key={pessoa.responsavelId}><span>{pessoa.nome}</span><strong>{pessoa.valor.formatado}</strong></li>
        ))}</ul>
      </dd>}
    </div>
  );
}

/**
 * Quanto cabe à pessoa da aba em cada categoria dos cartões marcados e em Outros cartões e Pix, que não depende deles.
 * A busca e a categoria da lista não mudam a faixa. O limite só vem na categoria que tem um, e nela o valor é o que conta no
 * limite, com a parte em outros cartões, para fechar com a barra e com o que resta.
 */
export function GastosDaPessoa({ fatura, gastos, verPix }: { fatura: Fatura; gastos: ResumoPessoal['gastos']; verPix: () => void }) {
  const outros = fatura.outrosCartoes;
  const pessoa = fatura.abas?.find(aba => aba.id === fatura.abaAtiva)?.nome;
  return (
    <section className={outros ? 'painel gastos com-pix' : 'painel gastos'} aria-label={'Gastos de ' + pessoa}>
      {gastos.map(({ nome, valor, limite }) => {
        const exibido = limite?.gasto ?? valor;
        return (
          <div className="gasto" key={nome}>
            <div className="gasto-topo"><h2>{nome}</h2>{limite && <EtiquetaDoLimite situacao={limite.situacao} />}</div>
            <span className={exibido ? 'gasto-valor' : 'gasto-valor sem-valor'}>{exibido?.formatado ?? 'Indisponível'}</span>
            {limite && <UsoDoLimite nome={nome} uso={limite} />}
          </div>
        );
      })}
      {outros && <div className="gasto">
        <ValorForaDaFatura nome={nomeDoGrupo(fatura)} valor={outros.totalComPix} temGrupo={temGastos(fatura)} ver={verPix} />
      </div>}
    </section>
  );
}
