import { useState } from 'react';
import { AvisoDeGravacao } from '../../shared/ui/AvisoDeGravacao';
import { IconeCanvas } from '../../shared/ui/IconeCanvas';
import { Abrindo, ColunaDoResponsavel } from './Configuracoes';
import { EditarLimites } from './EditarLimites';
import { FaixaFixa } from './FaixaDoCartao';
import { useCartoes } from './useCartoes';
import './configuracoes.css';

/** Os cartões e os limites de quem a convidada alcança. Mover cartões e liberar acessos continuam só com a ADM. */
export function ConfiguracoesDaConvidada() {
  const { catalogo, falhou, recusa, confirmado, tentarDeNovo, limitar, reler, fecharConfirmado } = useCartoes();
  const [editando, definirEditando] = useState<string>();
  const colunas = catalogo?.responsaveis ?? [];
  const editada = colunas.find(coluna => coluna.responsavel.id === editando);

  return (
    <main className="largura configuracoes">
      <div>
        <h1>Configurações</h1>
        <p>Seus cartões e seus limites do mês.</p>
      </div>
      {recusa && <section className="aviso aviso-erro" role="alert">
        <IconeCanvas nome="aviso" />
        <div><strong>{recusa.titulo}</strong> {recusa.motivo}</div>
        <button className="tentar" type="button" onClick={tentarDeNovo}>Recarregar</button>
      </section>}
      {falhou ? (
        <section className="aviso aviso-erro" role="alert">
          <IconeCanvas nome="aviso" />
          <div><strong>Não deu para abrir as configurações.</strong> Seus limites salvos continuam valendo.</div>
          <button className="tentar" type="button" onClick={tentarDeNovo}>Tentar de novo</button>
        </section>
      ) : !catalogo ? <Abrindo texto="Abrindo seus cartões…" colunas={[2]} /> : (
        <div className="donos">
          {colunas.map(coluna => (
            <ColunaDoResponsavel key={coluna.responsavel.id} coluna={coluna} responsaveis={catalogo.pessoas ?? []} configurar={() => definirEditando(coluna.responsavel.id)}>
              {coluna.cartoes.map(cartao => <FaixaFixa key={cartao.id} cartao={cartao} />)}
              {!coluna.cartoes.length && <p className="sem-cartao">Nenhum cartão por enquanto.</p>}
            </ColunaDoResponsavel>
          ))}
        </div>
      )}
      {confirmado && <AvisoDeGravacao key={confirmado.mensagem} mensagem={confirmado.mensagem} fechar={fecharConfirmado} />}
      {editada?.limites && <EditarLimites key={editando} responsavel={editada.responsavel} limites={editada.limites}
        salvar={async pedido => {
          const atuais = await limitar(editada.responsavel, pedido);
          if (!atuais) definirEditando(undefined);
          return atuais;
        }}
        fechar={() => definirEditando(undefined)} reler={reler} />}
    </main>
  );
}
