# LESSONS - auto-maintained by scripts/lessons.py

> Machine-owned. Do NOT hand-edit. Changes are overwritten on the next `lessons.py` write.
> Canonical state lives in `.specs/lessons.json`. Edit lessons only via the script.
> promote_threshold=2 distinct features · window_days=45 · quarantine_threshold=2

## Confirmed (load these at Plan/Checks)

Corroborated across multiple features. Safe to apply as guidance.

_none_

## Candidates (under observation - do NOT load as guidance yet)

Seen once or not yet corroborated. Tracked, not trusted.

### L-001 - Teste a conciliação quando uma referência nova chega antes da referência já persistida.
- signal: `weak_test` · recurrence: 1 feature(s) · scope: `importacao` · harmful: 0
- features: importar-fatura-aberta
- evidence: .specs/features/importar-fatura-aberta/verification.md:12 (importacao)
- last seen: 2026-12-21T05:25:55Z

### L-002 - Teste a chegada de um vínculo oficial cujo vencimento ainda não pode ser determinado.
- signal: `weak_test` · recurrence: 1 feature(s) · scope: `importacao` · harmful: 0
- features: importar-fatura-aberta
- evidence: .specs/features/importar-fatura-aberta/verification.md:13 (importacao)
- last seen: 2026-12-21T05:25:55Z

### L-003 - Teste uma página da origem que mistura itens inválidos com cobranças válidas.
- signal: `weak_test` · recurrence: 1 feature(s) · scope: `importacao` · harmful: 0
- features: importar-fatura-aberta
- evidence: .specs/features/importar-fatura-aberta/verification.md:14 (importacao)
- last seen: 2026-12-21T05:25:55Z

### L-004 - Teste a falha da leitura do ciclo aberto com retorno exclusivo de faturas históricas.
- signal: `weak_test` · recurrence: 1 feature(s) · scope: `importacao` · harmful: 0
- features: importar-fatura-aberta
- evidence: .specs/features/importar-fatura-aberta/verification.md:15 (importacao)
- last seen: 2026-12-21T05:25:55Z

### L-005 - Teste o cancelamento enquanto cada chamada da conclusão está pendente, além do cancelamento durante a espera.
- signal: `ac_gap` · recurrence: 1 feature(s) · scope: `login` · harmful: 0
- features: login-google
- evidence: .specs/features/login-google/verification.md:13 (login)
- last seen: 2026-12-21T13:18:20Z

### L-006 - Teste eventos de visibilidade, outra aba e 401 enquanto a saída aguarda o servidor.
- signal: `ac_gap` · recurrence: 1 feature(s) · scope: `sessao` · harmful: 0
- features: login-google
- evidence: .specs/features/login-google/verification.md:14 (sessao)
- last seen: 2026-12-21T13:18:20Z

## Quarantined (failed when applied - ignore)

A confirmed lesson that recurred alongside failure. Kept for the maintainer to review.

_none_
