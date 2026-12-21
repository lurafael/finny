import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './tests',
  use: {
    channel: 'chrome',
    baseURL: 'http://127.0.0.1:4193',
    viewport: { width: 1280, height: 900 },
  },
  webServer: {
    command: 'node node_modules/vite/bin/vite.js --port 4193 --host 127.0.0.1 --strictPort',
    url: 'http://127.0.0.1:4193',
    reuseExistingServer: false,
  },
  outputDir: './TestResults',
});
