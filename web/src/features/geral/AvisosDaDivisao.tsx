import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { Lancamento } from '../../shared/api/fatura';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { centavosDe, reais } from './divisao';
import type { DesfazimentoPendente, Envio, GravacaoConfirmada, Lote } from './useAtribuicoes';

const DURACAO_DO_AVISO = 9_000;

/** A gravação confirmada, com a volta ao estado anterior. O tempo para enquanto a pessoa está no aviso. */
export function AvisoDeGravacao({ confirmada, podeDesfazer, bloqueado, desfazer, fechar }: {
  confirmada: GravacaoConfirmada; podeDesfazer: boolean; bloqueado: boolean;
  desfazer: (confirmada: GravacaoConfirmada) => void; fechar: () => void;
}) {
  const [pausado, definirPausado] = useState(false);
  useEffect(() => {
    if (pausado) return;
    const espera = setTimeout(fechar, DURACAO_DO_AVISO);
    return () => clearTimeout(espera);
    // `fechar` muda a cada renderização, e reiniciar a contagem por isso prolongaria o aviso.
  }, [pausado]);

  return (
    <div className="aviso-gravacao" role="status" onPointerEnter={() => definirPausado(true)} onPointerLeave={() => definirPausado(false)}
      onFocus={() => definirPausado(true)} onBlur={() => definirPausado(false)}>
      <span className="gravado" aria-hidden="true">
        <svg className="icone-canvas" viewBox="0 0 24 24"><path d="M5 12l5 5 9-10" /></svg></span>
      <span>{confirmada.mensagem}</span>
      {podeDesfazer && <button type="button" disabled={bloqueado} onClick={() => desfazer(confirmada)}>Desfazer</button>}
    </div>
  );
}

/** O lote continua como estava ou o resultado não chegou. */
export function FalhaDoDesfazimento({ desfazimento: { lote, motivo }, bloqueado, repetir }: {
  desfazimento: DesfazimentoPendente; bloqueado: boolean; repetir: (lote: Lote) => void;
}) {
  const caixa = useRef<HTMLElement>(null);
  useLayoutEffect(() => { void caixa.current?.scrollIntoView({ block: 'nearest' }); }, []);
  return (
    <section className="aviso aviso-erro" role="alert" ref={caixa}>
      <IconeCanvas nome="aviso" />
      <div>{motivo ? <><strong>As parcelas não foram desfeitas.</strong> {motivo} Nenhuma parcela foi alterada.</>
        : <><strong>Não deu para confirmar o desfazimento das parcelas.</strong> Tente de novo para concluir ou conferir.</>}</div>
      {!motivo && <button className="tentar" type="button" disabled={bloqueado} onClick={() => repetir(lote)}>Tentar de novo</button>}
    </section>
  );
}

function descreverEstado({ divisao, responsavel }: Lancamento) {
  if (!divisao) return `continua com ${responsavel}`;
  const [primeira, segunda] = divisao.partes;
  return `continua em ${primeira.valor.formatado} para ${primeira.nome} e ${segunda.valor.formatado} para ${segunda.nome}`;
}

/** O servidor não gravou a divisão. A tela segue com o último estado confirmado e guarda o que foi pedido. */
export function FalhaDaDivisao({ envio, atual, bloqueado, repetir }: {
  envio: Envio; atual: Lancamento; bloqueado: boolean; repetir: (envio: Envio) => void;
}) {
  const { edicao } = envio;
  const caixa = useRef<HTMLElement>(null);
  // A compra costuma estar mais abaixo na página, longe deste aviso. Antes da pintura, para o botão não fugir do clique.
  useLayoutEffect(() => {
    // Sem devolver o resultado: no Chrome ele é uma Promise, e o React a chamaria como limpeza.
    void caixa.current?.scrollIntoView({ block: 'nearest' });
  }, []);
  const primeira = edicao.tipo === 'dividir' ? edicao.partes.primeiraParteCentavos : 0;
  return (
    <section className="aviso aviso-erro" role="alert" ref={caixa}>
      <IconeCanvas nome="aviso" />
      <div><strong>A edição não foi salva.</strong> {atual.descricao} {descreverEstado(atual)}.
        {edicao.tipo === 'dividir' && <> A divisão de {reais(primeira)} e {reais(centavosDe(envio.compra.valor) - primeira)} está
          guardada para tentar de novo.</>}</div>
      <button className="tentar" type="button" disabled={bloqueado} onClick={() => repetir(envio)}>Tentar de novo</button>
    </section>
  );
}
