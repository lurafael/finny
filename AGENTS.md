# Instruções do Finny

Ao iniciar ou retomar qualquer tarefa no Finny, leia o [README.md](README.md) da raiz. Use o índice para identificar a etapa atual e abra os documentos aplicáveis à tarefa antes de propor mudanças.

Registre as decisões no documento da etapa ou da feature correspondente. Atualize o índice do README ao acrescentar uma etapa, publicar uma spec ou mudar a referência de um documento.

Legibilidade é requisito de entrega. Antes de implementar ou revisar uma feature, consulte os [critérios de legibilidade](docs/arquitetura.md#legibilidade-como-requisito-de-entrega). Use os nomes do domínio e preserve as responsabilidades das camadas. Na entrega, indique por onde começar a ler o fluxo e onde verificar a regra principal.

Use a [organização do frontend](docs/arquitetura.md#organização-do-frontend) como referência para páginas, componentes, consultas e estado. Delimite a jornada pedida e suas dependências antes de implementar. Consulte o usuário sobre as decisões que precisam de aprovação.

## Fluxo de trabalho

1. **Selecionar a funcionalidade.** O usuário indica o que quer ver funcionando.
2. **Combinar o recorte.** Defina a jornada e os critérios de aceite. Aprove com o usuário as decisões que precisarem de alinhamento e registre o combinado na documentação aplicável.
3. **Desenvolver e verificar.** Concentre as alterações na jornada combinada, rode as verificações pertinentes e registre a entrega em [entregas](docs/entregas.md).

O canvas pertence ao fluxo de design. Use os quadros aprovados como referência e proponha mudanças ao usuário antes de editá-los.

O [piloto](../piloto-pluggy) é a referência de comportamento da integração e do resumo. Consulte o código dele sem alterá-lo.

## Dados sensíveis

As credenciais da Pluggy ficam em `.env`, com as mesmas chaves do piloto. Só o servidor lê esse arquivo. Nunca mostre, registre em log ou versione seus valores. Use dados fictícios ou mascarados nos documentos e testes. Commit local faz parte do fluxo. Publicação, push e deploy seguem a autorização do usuário.
