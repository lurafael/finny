const caminhos = {
  cartao: 'M3 6h18v12H3z M3 10h18 M7 15h4',
  aviso: 'M12 3l10 18H2z M12 10v4 M12 17.5v.5',
  info: 'M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M12 11v5 M12 8v.5',
  filtro: 'M4 6h16 M7 12h10 M10 18h4',
  buscar: 'M11 4a7 7 0 1 0 0 14a7 7 0 1 0 0-14 M16 16l4 4',
  mais: 'M12 5v14 M5 12h14',
  desce: 'M12 5v14 M6 13l6 6 6-6',
  recibo: 'M5 3h14v18l-3-2-2 2-2-2-2 2-2-2-3 2z M9 8h6 M9 12h6',
  carteira: 'M4 7h15v12H4z M4 7l11-3v3 M15 13h4',
  atualizar: 'M20 11a8 8 0 0 0-14.9-3 M4 4v4h4 M4 13a8 8 0 0 0 14.9 3 M20 20v-4h-4',
};

export function IconeCanvas({ nome }: { nome: keyof typeof caminhos }) {
  return (
    <svg className="icone-canvas" aria-hidden="true" viewBox="0 0 24 24">
      <path d={caminhos[nome]} />
    </svg>
  );
}
