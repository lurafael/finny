import type { Page } from '@playwright/test';

/** Conta os componentes que trabalharam em cada commit do React, no modo de desenvolvimento. Chame antes de abrir a página. */
export async function contarRenderizacoes(page: Page) {
  await page.addInitScript(() => {
    const contagem: Record<string, number> = {};
    const visitar = (fibra: any) => {
      for (let atual = fibra; atual; atual = atual.sibling) {
        const tipo = atual.type?.type ?? atual.type;
        if (typeof tipo === 'function' && atual.flags & 1) {
          // O Vite numera os componentes com memo.
          const nome = tipo.name.replace(/\d+$/, '');
          contagem[nome] = (contagem[nome] ?? 0) + 1;
        }
        if (!atual.alternate || atual.child !== atual.alternate.child) visitar(atual.child);
      }
    };
    Object.assign(window, { contagem, __REACT_DEVTOOLS_GLOBAL_HOOK__: {
      supportsFiber: true, renderers: new Map(), inject: () => 1, onCommitFiberUnmount() {}, onPostCommitFiberRoot() {},
      onCommitFiberRoot: (_: number, raiz: any) => visitar(raiz.current),
    } });
  });
  const zerar = () => page.evaluate(() => { const { contagem } = window as any; for (const item in contagem) delete contagem[item]; });
  const contagem = () => page.evaluate(() => (window as any).contagem as Record<string, number>);
  return { zerar, contagem };
}
