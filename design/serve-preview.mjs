import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
const raiz = new URL('./finny-canvas/project/', import.meta.url);
const tipos = { html: 'text/html; charset=utf-8', css: 'text/css; charset=utf-8', js: 'text/javascript; charset=utf-8' };
createServer(async (req, res) => {
  try {
    const caminho = new URL(req.url, 'http://x').pathname.slice(1) || 'Main.dc.html';
    const ext = /^[\w-]+(?:\.dc\.(html)|\.(css|js))$/.exec(caminho);
    if (!ext) return res.writeHead(404).end();
    const conteudo = await readFile(new URL(caminho, raiz));
    res.writeHead(200, { 'Content-Type': tipos[ext[1] ?? ext[2]] }).end(conteudo);
  } catch { res.writeHead(404).end(); }
}).listen(4192, '127.0.0.1');
