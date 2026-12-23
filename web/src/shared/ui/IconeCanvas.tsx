const caminhos = {
  cartao: 'M3 6h18v12H3z M3 10h18 M7 15h4',
  aviso: 'M12 3l10 18H2z M12 10v4 M12 17.5v.5',
  erro: 'M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M15 9l-6 6 M9 9l6 6',
  info: 'M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M12 11v5 M12 8v.5',
  filtro: 'M4 6h16 M7 12h10 M10 18h4',
  buscar: 'M11 4a7 7 0 1 0 0 14a7 7 0 1 0 0-14 M16 16l4 4',
  mais: 'M12 5v14 M5 12h14',
  desce: 'M12 5v14 M6 13l6 6 6-6',
  recibo: 'M5 3h14v18l-3-2-2 2-2-2-2 2-2-2-3 2z M9 8h6 M9 12h6',
  carteira: 'M4 7h15v12H4z M4 7l11-3v3 M15 13h4',
  pessoa: 'M10 4a4 4 0 1 0 0 8a4 4 0 1 0 0-8 M3 20c0-4 3-6 7-6 1.5 0 2.8.3 4 .9 M18 14v6 M15 17h6',
  ocultar: 'M3 3l18 18 M10.5 5.2A10 10 0 0 1 12 5c6 0 9.5 7 9.5 7a16 16 0 0 1-3 3.8 M6.5 6.7A15.5 15.5 0 0 0 2.5 12s3.5 7 9.5 7a16 16 0 0 0 4.5-1.2 M10 10a3 3 0 0 0 4 4',
  mostrar: 'M2.5 12S6 5 12 5s9.5 7 9.5 7-3.5 7-9.5 7-9.5-7-9.5-7z M12 9a3 3 0 1 0 0 6a3 3 0 1 0 0-6',
  atualizar: 'M20 11a8 8 0 0 0-14.9-3 M4 4v4h4 M4 13a8 8 0 0 0 14.9 3 M20 20v-4h-4',
};

export function IconeCanvas({ nome }: { nome: keyof typeof caminhos }) {
  return (
    <svg className="icone-canvas" aria-hidden="true" viewBox="0 0 24 24">
      <path d={caminhos[nome]} />
    </svg>
  );
}
