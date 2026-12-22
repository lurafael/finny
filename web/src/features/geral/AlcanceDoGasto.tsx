import { useLayoutEffect, useRef } from 'react';
import type { Lancamento } from '../../shared/api/fatura';
import { FREQUENCIAS, type Alcance } from './gastos';
import { MolduraDoAlcance, OpcaoDeAlcance } from './JanelaDoAlcance';

/** Pergunta se a edição ou a remoção de um gasto que se repete vale só para este mês. A escolha já grava. */
export function AlcanceDoGasto({ gasto, acao, bloqueado, escolher, fechar }: {
  /** O gasto como estava ao abrir a pergunta. */
  gasto: Lancamento;
  acao: string;
  bloqueado: boolean;
  escolher: (alcance: Alcance) => void;
  fechar: () => void;
}) {
  const primeira = useRef<HTMLButtonElement>(null);
  useLayoutEffect(() => { primeira.current!.focus(); }, []);
  return (
    <MolduraDoAlcance acao={acao} compra={gasto} detalhe={`${gasto.tipo} · ${FREQUENCIAS[gasto.repeticao!].toLowerCase()}`} sair={fechar}>
      <OpcaoDeAlcance nome="Só este" detalhe="Os outros ficam como estão" desenho="M4 6h16v14H4z M4 10h16 M8 3v4 M16 3v4"
        botao={primeira} bloqueada={bloqueado} escolher={() => escolher('este')} />
      <OpcaoDeAlcance nome="Este e os próximos" detalhe="Os anteriores não mudam" desenho="M3 10h13v9H3z M3 13.5h13 M6 7h13v9 M9 4h12v9"
        bloqueada={bloqueado} escolher={() => escolher('este-e-proximos')} />
    </MolduraDoAlcance>
  );
}
