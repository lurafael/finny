# Instruções do Finny

Ao iniciar ou retomar qualquer tarefa no Finny, leia o [README.md](README.md) da raiz e o [estado do projeto](.specs/STATE.md#handoff). Use o índice e o repasse para identificar a etapa atual, o recorte combinado e os documentos aplicáveis.

Registre as decisões no documento da etapa ou da feature correspondente. Atualize o índice do README ao acrescentar uma etapa, publicar uma spec ou mudar a referência de um documento.

Legibilidade é requisito de entrega. Antes de implementar ou revisar uma feature, consulte os [critérios de legibilidade](docs/arquitetura.md#legibilidade-como-requisito-de-entrega). Use os nomes do domínio e preserve as responsabilidades das camadas. Na entrega, indique por onde começar a ler o fluxo e onde verificar a regra principal.

Use a [organização do frontend](docs/arquitetura.md#organização-do-frontend) como referência para páginas, componentes, consultas e estado. Delimite a jornada pedida e suas dependências antes de implementar. Consulte o usuário sobre as decisões que precisam de aprovação.

## Fluxo de trabalho

1. **Selecionar a funcionalidade.** O usuário indica o que quer ver funcionando.
2. **Combinar e registrar o recorte.** Defina a jornada e os critérios de aceite. Aprove com o usuário as decisões que precisarem de alinhamento. Antes de começar a implementar uma spec ou fatia, registre no [estado do projeto](.specs/STATE.md#handoff) qual é a entrega ativa e aponte para o plano e o roteiro. A sequência completa fica no roteiro e os critérios ficam no plano.
3. **Desenvolver e verificar.** Concentre as alterações na jornada combinada, rode as verificações pertinentes conforme o [padrão de testes](docs/arquitetura.md#padrão-de-testes) e registre a entrega em [entregas](docs/entregas.md). Atualize o repasse com o resultado, as verificações, o que ainda falta e o próximo passo. Ao chegar a uma pausa combinada, mantenha a próxima fatia registrada para retomar quando o usuário liberar.

O canvas pertence ao fluxo de design. Dentro do recorte combinado, o quadro aprovado mais recente define a interface e suas interações. Confira os quadros aplicáveis antes de implementar. Se as capturas ou a documentação estiverem desatualizadas, alinhe as referências ao canvas e registre a diferença antes de codar o trecho afetado. Se o ajuste alterar o escopo ou uma regra de produto combinada, confirme a decisão com o usuário e registre-a no plano. Proponha mudanças ao usuário antes de editar o canvas.

O [piloto](../piloto-pluggy) é a referência de comportamento da integração e do resumo. Consulte o código dele sem alterá-lo.

## Dados sensíveis

As credenciais da Pluggy ficam em `.env`, com as mesmas chaves do piloto. Só o servidor lê esse arquivo. Nunca mostre, registre em log ou versione seus valores. Use dados fictícios ou mascarados nos documentos e testes. Commit local faz parte do fluxo. Publicação, push e deploy seguem a autorização do usuário.
