# Atribuir uma compra verification

verified_sha: 5a163d348ef5c9665ba9d4a187c44eec34245ca4
**Verdict**: PASS
**Proofs**: `proofs.md` at 5a163d3
**Verifier**: independent sub-agent (author != verifier)

## Findings

None - uma sonda HTTP fora do repositório, com SQLite temporário e origem fictícia: estorno sugerido, confirmado, desfeito e em conferência com dois créditos iguais; troca de referência e de valor numa parcela e numa compra; volta a **Você**; oito gravações da mesma versão em paralelo com quatro importações (uma salva, sete 409, um só cadastro novo); nomes no limite.

## Notes

- A interface foi conferida por leitura do código. A sonda exercitou só o servidor.
- C1 aparece sem julgamento em `proofs.md` e depende da conferência de telas. Este relatório não avalia as capturas.
- Um nome formado só por caracteres invisíveis que não são espaço nem controle, como U+200B, passa pela validação e apareceria vazio no menu. A regra vem de `Responsavel.RecusarNome`. ATR-12 não cita esse caso.
- Depois de um HTTP 5xx em que nada foi gravado, a linha fica em **Não deu para confirmar a alteração.** e o menu dela continua bloqueado. As saídas são repetir a mesma escolha ou recarregar a página. O design prevê a indeterminação, mas não uma forma de desistir da escolha.
- Se a ADM recolher o grupo parcelado, o aviso da parcela, inclusive o de resultado indeterminado, some até o grupo ser aberto de novo.
