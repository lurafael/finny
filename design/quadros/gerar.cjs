/* Gera os quadros e o canvas.json a partir do finny.js.

   node design/quadros/gerar.cjs

   Onde mexer:
   - dados.cjs          dados fictícios e estados das telas
   - quadros.cjs        lista de quadros, títulos e ordem
   - design-system.cjs  folha de estilo: Main e os quadros DS
   - alturas.json       altura do conteúdo a 1280 px, medida no navegador

   O HTML dos quadros e as posições e notas do canvas.json são refeitos do zero.
   Mudança feita à mão nesses arquivos se perde ao rodar de novo. */
const fs = require('fs');
const path = require('path');
const Finny = require('../finny-canvas/project/finny.js');
const GRUPOS = require('./quadros.cjs');
const designSystem = require('./design-system.cjs');
const ALTURAS = require('./alturas.json');

const PROJETO = path.join(__dirname, '../finny-canvas/project');
const FONTES = 'https://fonts.googleapis.com/css2?family=Inter:ital,opsz,wght@0,14..32,400;0,14..32,500;0,14..32,600;0,14..32,700;1,14..32,800&amp;family=Inter+Tight:wght@500;600;700&amp;display=swap';

function alturaDe(arquivo, fixa) {
  const altura = fixa || ALTURAS[arquivo];
  if (!altura) throw new Error(`Falta a altura de ${arquivo} em alturas.json`);
  if (altura > ALTURA_MAXIMA) throw new Error(`${arquivo} tem ${altura} px. O canvas corta acima de ${ALTURA_MAXIMA}.`);
  return altura;
}

const pagina = (titulo, corpo, altura, css = '') => `<!doctype html>
<html lang="pt-BR">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Finny · ${titulo}</title>
<script src="./support.js"></script>
<script src="./finny.js"></script>
<link rel="stylesheet" href="./finny.css">
</head>
<body>
<x-dc>
<helmet>
<link href="${FONTES}" rel="stylesheet">
<style>
body{margin:0;background:#F2F2F7}${css}
</style>
</helmet>
${corpo}
</x-dc>
<script type="text/x-dc" data-dc-script data-props='{"$preview":{"width":1280,"height":${altura}}}'>
class Component extends DCLogic {
  renderVals() { return {}; }
}
</script>
</body>
</html>
`;

const noAtributo = estado => JSON.stringify(estado).replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
/* Uma linha por bloco, para o diff ficar legível. */
const emLinhas = html => html.replace(/(<\/(?:header|section|tr|thead|article|dl|li)>)(?=<)/g, '$1\n');
const gravar = (arquivo, texto) => fs.writeFileSync(path.join(PROJETO, arquivo), texto);

function gravarQuadro([arquivo, titulo, estado, altura]) {
  const nome = titulo.replace(/^\S+ · /, '');
  const tela = emLinhas(Finny.tela(Finny.completar(estado)));
  const corpo = `<div class="f col" data-estado="${noAtributo(estado)}" style="min-height: 100vh; position: relative">\n${tela}\n</div>`;
  gravar(arquivo + '.dc.html', pagina(nome, corpo, alturaDe(arquivo, altura)));
}

/* ---------- canvas.json ---------- */
const LARGURA = 1280, COLUNA = 1360, ALTURA_MAXIMA = 8000;
const ENTRE_FILEIRAS = 120;

/* Decisões de produto em aberto, ao fim da fileira indicada. */
const NOTAS = [
  { id: 'nL', grupo: 'g', fileira: 1, texto: 'Decidir: os limites contam só os cartões da visão ou tudo o que foi atribuído à pessoa?' },
  { id: 'nC', grupo: 'r', fileira: 1, texto: 'Decidir: o que acontece quando o banco muda o valor de uma compra já dividida.' },
  { id: 'nP', grupo: 'r', fileira: 2, texto: 'Decidir em Todas as parcelas: parcela que ainda não chegou, fatura já fechada, valor diferente e alcance do Desfazer.' },
  { id: 'nE', grupo: 'c', fileira: 1, texto: 'Decidir na exclusão: o que fazer com as compras da fatura em aberto.' },
  { id: 'nV', grupo: 'c', fileira: 1, texto: 'Decidir no compartilhamento: quais edições delegar, se Gabi vê o nome de quem divide a compra e quanto do histórico aparece.' },
  { id: 'nG', grupo: 'l', fileira: 0, texto: 'Decidir: onde fica o Sair nas outras telas.' }
];

/* Quadros redimensionados à mão no canvas. A altura é a do conteúdo nessa largura. */
const AJUSTADOS = { 'Finny-3j-Ajuste-Manual': { x: 2206, w: 434, h: ALTURAS['Finny-3j-Ajuste-Manual@434'] } };

/* Uma página do canvas por grupo. A folha de estilo é a primeira. */
function montarCanvas(canvas) {
  const boards = {}, notes = {}, pages = [];
  const pagina = (id, nome) => { pages.push({ id, name: nome }); notes['t-' + id] = { page: id, x: 0, y: -300, text: nome, kind: 'title1', maxW: 2640 }; };
  const quadro = (page, arquivo, x, y, h, title) => { boards[arquivo + '.dc.html'] = { page, x, y, w: LARGURA, h, title, expand: 'fill', is_interactive: true, ...AJUSTADOS[arquivo] }; };
  pagina('folha', 'Folha de estilo');
  designSystem.quadros.forEach((q, n) => quadro('folha', q.arquivo, n * COLUNA, 0, alturaDe(q.arquivo), q.titulo));
  for (const grupo of GRUPOS) {
    pagina(grupo.id, grupo.titulo);
    let y = 0;
    grupo.fileiras.forEach((fileira, i) => {
      const alturas = fileira.map(([arquivo, , , altura]) => alturaDe(arquivo, altura));
      fileira.forEach(([arquivo, titulo], n) => quadro(grupo.id, arquivo, n * COLUNA, y, alturas[n], titulo));
      NOTAS.filter(n => n.grupo === grupo.id && n.fileira === i)
        .forEach((nota, n) => { notes[nota.id] = { page: grupo.id, x: fileira.length * COLUNA + n * 380, y, w: 320, text: nota.texto }; });
      y += Math.max(...alturas) + ENTRE_FILEIRAS;
    });
  }
  /* A ordem de empilhamento do canvas fica como está. Quadro novo entra no fim. */
  const order = [...new Set([...canvas.order.filter(arquivo => boards[arquivo]), ...Object.keys(boards)])];
  return { ...canvas, title: 'Finny: Geral e Configurações', launch: { view: 'canvas', page: 'folha' }, pages, boards, order, notes: Object.fromEntries(Object.entries(notes).map(([id, nota]) => [id, { ...(canvas.notes || {})[id], ...nota }])) };
}

GRUPOS.forEach(grupo => grupo.fileiras.flat().forEach(gravarQuadro));
designSystem.quadros.forEach(q => gravar(q.arquivo + '.dc.html', pagina(q.titulo, emLinhas(q.corpo), alturaDe(q.arquivo), designSystem.css)));
const canvas = montarCanvas(JSON.parse(fs.readFileSync(path.join(PROJETO, 'canvas.json'), 'utf8')));
gravar('canvas.json', JSON.stringify(canvas, null, 1) + '\n');

const soltos = fs.readdirSync(PROJETO).filter(arquivo => arquivo.endsWith('.dc.html') && !canvas.boards[arquivo]);
if (soltos.length) console.warn('Fora do canvas:', soltos.join(', '));
console.log(`${canvas.order.length} quadros gerados`);
