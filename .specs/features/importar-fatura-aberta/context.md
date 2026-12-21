# Importar a fatura em aberto · Context

**Gathered** — 2026-12-21
**Spec** — [Importar a fatura em aberto](spec.md)

## Feature Boundary

Importar cobranças das conexões Pluggy configuradas e conferir a fatura em aberto na Geral em localhost. O [canvas de Geral e vencimentos](../../../design/README.md#páginas) orienta a composição dos estados da jornada.

## Implementation Decisions

- Q1 define o recorte da primeira entrega e os controles presentes na Geral.
- Q2 define a pendência de conciliação e o subtotal parcial.
- Q3 define a exibição dos dados persistidos quando uma atualização inteira falha.
- Q4 confirma os resultados críticos a impedir.
