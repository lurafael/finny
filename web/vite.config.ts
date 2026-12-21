import { defineConfig } from 'vite';

export default defineConfig({
  server: {
    host: '127.0.0.1',
    // No desenvolvimento, a API vê o endereço registrado no Google. Abra pelo host localhost para compartilhar os cookies.
    proxy: {
      '/api': {
        target: 'https://localhost:5183', changeOrigin: true, secure: false,
        headers: { origin: 'https://localhost:5183' },
      },
    },
  },
});
