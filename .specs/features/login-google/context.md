# Login com Google Context

**Gathered** — 2026-12-21  
**Spec** — [Login com Google](spec.md)

## Feature Boundary

Entrada com Google, sessão do Finny e proteção de rotas privadas para a conta ADM. O compartilhamento é uma entrega separada.

## Implementation Decisions

- As decisões de entrada e autorização estão em Q1 e Q2 na spec.
- Q3 define a unidade de autorização na entrega de compartilhamento. O efeito de mover cartões entre responsáveis será definido nessa entrega.
- Q4 define o canvas vigente como referência visual. A implementação acompanha o canvas sem congelar o layout na spec.

## Operation

- Expectativa de operação, nas palavras do usuário. "eu pretendo fazer deploy da aplicação e deixar ela la, qual e a melhor opcao"
- AD-005 registra a decisão de persistência da sessão. A entrega atual valida o funcionamento local.
