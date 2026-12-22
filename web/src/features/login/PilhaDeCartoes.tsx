import type { CSSProperties } from 'react';

/* Ilustração fixa do canvas. Nenhum dado da pessoa aparece antes de entrar. */
const pilha = [
  { banco: 'santander', nome: 'Santander', quem: 'Sonia', final: '4021' },
  { banco: 'inter', nome: 'Inter', quem: 'Gabrieli', final: '3456' },
  { banco: 'nubank', nome: 'Nubank', quem: 'Rivaldo', final: '5530' },
  { banco: 'itau', nome: 'Itaú', quem: 'Lucas', final: '2345' },
];

export function PilhaDeCartoes() {
  return (
    <div className="pilha" aria-hidden="true">
      <div className="pilha-fundo">
        <svg viewBox="-700 -700 1400 1400">
          {[0, 1, 2, 3, 4].map(n => (
            <rect key={n} x={-290 - n * 80} y={-310 - n * 80} width={580 + n * 160} height={620 + n * 160} rx={40 + n * 22} />
          ))}
        </svg>
      </div>
      <i className="pilha-ouro" /><i className="pilha-preto" />
      {pilha.map((cartao, i) => (
        <div className={'pilha-cartao banco-' + cartao.banco} key={cartao.banco} style={{ '--i': i } as CSSProperties}>
          <div><strong>{cartao.nome}</strong><span>{cartao.quem}</span></div>
          <div>
            <span className="pilha-final">Final {cartao.final}</span>
            <svg className="pilha-bandeira" viewBox="0 0 24 15">
              <circle cx="8.5" cy="7.5" r="6.5" fill="#eb001b" /><circle cx="15.5" cy="7.5" r="6.5" fill="#f79e1b" fillOpacity=".88" />
            </svg>
          </div>
        </div>
      ))}
    </div>
  );
}
