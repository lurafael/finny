import { defineConfig } from '@playwright/test';

// A suíte abre um pacote montado uma vez, em vez dos arquivos soltos do modo de desenvolvimento. NODE_ENV mantém o React
// de desenvolvimento, que alguns testes usam para contar renderizações.
const PACOTE = 'node_modules/.testes';
const vite = 'node node_modules/vite/bin/vite.js';

export default defineConfig({
  testDir: './tests',
  fullyParallel: true,
  // Mais navegadores disputam memória e processador: com 8, cada teste demorava o dobro e a suíte inteira também piorava.
  workers: 5,
  // Um controle que não existe falha logo, e uma quebra geral interrompe a suíte.
  timeout: 20_000,
  maxFailures: 10,
  use: {
    channel: 'chrome',
    baseURL: 'http://127.0.0.1:4193',
    viewport: { width: 1280, height: 900 },
    actionTimeout: 5_000,
  },
  webServer: {
    command: `${vite} build --mode development --minify false --outDir ${PACOTE} --emptyOutDir --logLevel error && ${vite} preview --outDir ${PACOTE} --port 4193 --host 127.0.0.1 --strictPort`,
    env: { NODE_ENV: 'development' },
    url: 'http://127.0.0.1:4193',
    reuseExistingServer: false,
  },
  outputDir: './TestResults',
});
