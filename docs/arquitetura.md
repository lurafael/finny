# Arquitetura

[Índice do Finny](../README.md)

O Finny é um monólito modular. C# com ASP.NET Core sobre .NET 10 LTS executa a aplicação e a API. EF Core 10 mapeia o Postgres indicado em `FINNY_BANCO`. React, TypeScript em modo `strict` e React Router compõem a interface. O servidor pode servir o build da interface na mesma origem da API. A primeira entrega roda localmente, com uma conta identificada pelo servidor. [Política de suporte do .NET](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

## Camadas e dependências

| Projeto | Responsabilidade | Referências |
| --- | --- | --- |
| `Finny.Domain` | Entidades e invariantes de lançamento, fatura, vínculo, parcela e dinheiro. Identificadores tipados distinguem conta, cartão, fatura, lançamento e série. | Biblioteca padrão. |
| `Finny.Application` | Casos de uso, contratos de entrada e saída e interfaces necessárias para ler a Pluggy, gravar e consultar dados. | `Domain`. |
| `Finny.Infrastructure` | Cliente e normalização da Pluggy, consultas em Postgres, mapeamentos e migrações do EF Core. Implementa as interfaces da aplicação. | `Application` e `Domain`. |
| `Finny.Api` | Controllers, configuração, identidade da conta em uso, tratamento HTTP e registro das dependências em `Program.cs`. | `Application`. A referência a `Infrastructure` serve à composição. |
| `Finny.Copia` | Comandos que levam os dados do SQLite antigo para o Postgres, guardam uma cópia de segurança e a devolvem, sempre conferindo o resultado. É o único projeto que ainda conhece o SQLite. | `Infrastructure`. |
| `Finny.Tests` | Testes de domínio, casos de uso e integração com HTTP e Postgres separados por cenário. | Projetos exercitados pelo teste. |

```mermaid
flowchart LR
    React --> API["Finny.Api"]
    API --> App["Finny.Application"]
    App --> Domain["Finny.Domain"]
    Infra["Finny.Infrastructure"] --> App
    Infra --> Domain
    API -. composição .-> Infra
```

As setas entre projetos indicam dependências de compilação. Na execução, a aplicação chama as interfaces que ela própria define. A infraestrutura implementa essas interfaces. Controllers traduzem HTTP e chamam diretamente o caso de uso correspondente.

## Fluxos e contratos

| Operação | Fluxo |
| --- | --- |
| `ImportarCobrancas` | Identifica a conta em uso, carrega as conexões configuradas, lê as cobranças pela interface de integração, resolve a identidade e o ciclo, e grava o resultado. |
| `ConsultarFaturas` | Lê os dados persistidos do vencimento e dos cartões do recorte. Calcula a cobertura, os subtotais por cartão, o total da fatura e **Totais** por responsável. |
| Revisar um lançamento | A API recebe o ID interno e a alteração. A aplicação valida o lançamento, o responsável, a versão e a soma das partes. A infraestrutura grava a edição numa transação. Depois, a interface atualiza o recorte em exibição. |
| Configurar um cartão | A aplicação grava o vínculo entre cartão e responsável. Na etapa compartilhada, o servidor usa o usuário autenticado e as permissões por responsável para delimitar leituras e edições. |

Os contratos da primeira entrega partem de `GET /api/faturas/aberta` para a consulta e `POST /api/pluggy/atualizacoes` para importar. Desde a S1 da Spec 08, a consulta aceita `mes` e diz quais bancos fecharam. Cada spec detalha os campos e códigos HTTP do seu fluxo. A API publica OpenAPI e o frontend usa os tipos gerados do contrato.

O contrato da consulta identifica o recorte, informa a situação da cobertura e devolve os cartões, lançamentos e valores do mesmo conjunto. Valores monetários trafegam como texto decimal com duas casas e texto de exibição em português do Brasil. O servidor mantém a aritmética em centavos. [Modelo de dados](dados.md#tipos-e-convenções)

## Contrato entre servidor e interface

- O servidor importa e normaliza os dados da Pluggy, resolve o ciclo e o recorte da fatura, aplica busca, filtros e permissões, valida edições, calcula os valores e persiste as alterações.
- A API devolve os dados prontos para exibição. A resposta inclui os lançamentos agrupados e ordenados por cartão, os totais e subtotais calculados, a situação da cobertura, os valores formatados e, quando o fluxo precisar, as ações permitidas. Depois de salvar, a API fornece o resultado atualizado na resposta da operação ou na consulta do recorte afetado.
- O frontend consome o contrato tipado da API, envia os parâmetros da consulta e as ações da pessoa, e cuida de navegação, campos, seleção, menus e estados de carregamento, salvamento, erro e lista vazia. A tela exibe os dados e valores devolvidos pela API diretamente.

## Organização do frontend

- `app/` reúne rotas, navegação e layout comum.
- `features/` reúne Geral, revisão de lançamentos e Configurações. Geral e a visão por responsável compartilham uma lista agrupada por cartão, os filtros e as ações de revisão.
- `shared/` reúne o cliente HTTP, os tipos gerados e os componentes reutilizados.

O mês, o estado da fatura e a visão selecionada são parte do recorte navegável. A consulta carrega esse recorte e cancela ou descarta respostas de seleções anteriores. **Totais** e a lista partem do mesmo recorte. Na Geral, busca e categoria filtram apenas a lista de revisão. A API devolve o subtotal visível em campo próprio e preserva os valores integrais da fatura. [Contrato da Spec 04](../.specs/features/encontrar-compra/plan.md#surface)

### Renderizações

- Mantenha estados de interação perto de quem os usa. Ao abrir o menu de uma linha ou preencher o formulário de divisão, evite novas renderizações de **Totais** e das demais linhas cujos dados continuam iguais.
- Use os IDs internos como chaves estáveis de cartões e lançamentos. Consuma o resultado da consulta como fonte dos dados exibidos e evite espelhá-lo em outro estado React. Preserve referências de dados e props que permanecem iguais nas atualizações.
- Após uma edição, atualize somente as consultas afetadas e mantenha a lista montada durante o recarregamento do mesmo recorte. Use memoização onde o perfil de renderização mostrar trabalho evitável.

## Persistência, erros e concorrência

| Situação | Tratamento |
| --- | --- |
| A Pluggy falha ou entrega parte dos dados | A aplicação preserva os dados persistidos, registra a situação de cobertura da tentativa e conserva o instante da última leitura bem-sucedida. A consulta distingue total completo, subtotal parcial e total indisponível. |
| A importação é repetida | A identidade interna e as restrições do banco mantêm uma ocorrência por cobrança identificada. A transação de gravação começa depois da chamada externa. |
| Duas alterações atingem o mesmo lançamento | A coluna `versao`, gerida pela aplicação, faz o EF Core detectar a gravação sobre uma versão desatualizada. A API informa o conflito, e a interface pode recarregar o lançamento para revisão. [Concorrência no EF Core](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) |
| Duas gravações da mesma conta chegam juntas, até em servidores diferentes | `ComecarGravacaoAsync` põe as gravações da conta em fila com uma trava do Postgres, que dura a transação. A segunda lê o que a primeira gravou antes de conferir a versão. [Banco do Finny](../api/src/Finny.Infrastructure/BancoFinny.cs) |
| Duas atualizações da Pluggy chegam juntas | Uma fila separada, em uma transação própria, deixa uma atualização por vez sem prender as edições. Quem esperou aproveita a leitura que acabou de terminar. Se a conexão cai, o Postgres libera a vez. [Fila de atualizações](../api/src/Finny.Infrastructure/FilaDeAtualizacoes.cs) |
| Uma gravação falha | A fronteira transacional mantém a última edição inteira. O tratamento HTTP devolve Problem Details e associa falhas inesperadas a um identificador de correlação. Os registros técnicos usam esse identificador e metadados operacionais. |
| A fatura é consultada durante uma gravação | A leitura usa uma transação `REPEATABLE READ`, que mantém um retrato consistente dos dados confirmados sem esperar quem grava. [Consulta da fatura](../api/src/Finny.Infrastructure/LeiturasFatura.cs) |

## Operação local e compartilhada

Na primeira entrega, a API atende em localhost e obtém a conta em uso por um contrato da aplicação. Desde a primeira migração, cada conexão, consulta e alteração financeira tem escopo de conta. As credenciais da Pluggy são lidas no servidor a partir do `.env` local. O navegador recebe o contrato da API com os dados necessários à tela.

A segunda entrega acrescenta autenticação com Google e sessão do Finny para a conta ADM. O servidor protege as rotas privadas antes que o Finny seja disponibilizado com dados reais fora do ambiente local. Na etapa compartilhada, só a conta ADM concede ou revoga permissões por responsável. A API verifica a concessão para cada leitura e edição. A aplicação restringe totais e listas ao recorte permitido. Para a conferência de valores atribuídos em cartões de outra pessoa, o servidor projeta somente a parte autorizada e os dados de origem previstos no [produto](produto.md#fatura-por-responsável). A spec de leitura define o convite e a implantação. A spec de edição define o alcance das ações delegadas.

## Verificação para as specs

- Exercitar invariantes com testes C# de domínio e casos de uso.
- Usar uma origem Pluggy simulada e um Postgres só de teste nos testes de integração de importação, deduplicação, isolamento por conta, concorrência e gravação atômica.
- Cobrir na primeira entrega uma reimportação, uma falha parcial com dados persistidos, o recorte de vencimento e a igualdade entre o total consultado e a soma dos lançamentos desse recorte.
- Nas specs de atribuição e divisão, provar que a edição aparece em **Totais** e que a soma da fatura contabiliza a cobrança uma vez.
- Verificar o build TypeScript e a jornada na interface com dados fictícios e os quadros pertinentes do canvas.
- Nas specs que adicionam interações à lista, usar o React Profiler com uma fatura representativa para verificar quais componentes renderizam ao abrir um menu, editar um campo e salvar. A interação local deve atualizar a área que a controla. Ao salvar, confira as linhas e os totais afetados.

### Padrão de testes

Cada regra é provada uma vez, na camada que a executa. O servidor prova cálculo, ordem, elegibilidade, concorrência e autorização. A interface prova o que só existe na tela: jornada, foco, avisos, falhas de rede e largura estreita.

- **Durante o trabalho**, rode só os arquivos da parte alterada.
- **No fechamento da fatia**, rode uma vez a suíte completa do servidor e a da interface. A da interface deve ficar perto de um minuto. Se passar disso, meça antes de continuar.
- Acrescente um teste quando ele cobre uma falha que nenhum outro pegaria. Se o caso só troca os dados de uma regra do servidor, escreva o teste no servidor.
- Repita uma jornada em 375 px só quando a composição ou o gesto mudar nessa largura.
- Espere por algo visível na tela. Uma pausa fixa só serve para provar que nada aconteceu.

| Parte alterada | Interface, `npm.cmd --prefix web run teste --` | Servidor, `dotnet test api/Finny.slnx --filter` |
| --- | --- | --- |
| Lista e tipo | `organizar classificar encontrar` | `"OrganizarLista\|ClassificarCompra\|EncontrarCompra"` |
| Responsável, divisão e parcelas | `atribuir dividir editar` | `"AtribuirCompra\|Dividir\|EditarParcelas"` |
| Abas, cartões e vínculos | `filtrar resumo vincular` | `"FiltrarCartoes\|ResumoPessoal\|VincularCartao"` |
| Importação e estorno | `geral` | `"FaturaApi"` |
| Entrada, sessão e acessos | `login acessos ver-so-o-que-e-dela ajustar-o-que-e-dela` | `"Login\|Acessos\|FaturaDaConvidada"` |
| Banco, dois servidores, cópia e publicação | - | `"DoisServidores\|CopiaDosDados\|LoginGoogle"` |

Os testes do servidor precisam de um Postgres 18. Eles usam `FINNY_POSTGRES_DE_TESTE` ou, sem essa variável, `Host=127.0.0.1;Port=54329;Username=finny`, e nunca leem o banco do `.env`. O usuário precisa poder criar bancos. Cada execução cria os próprios bancos, com nome iniciado por `finny_teste_`, e os apaga no fim. Uma execução interrompida pode deixar alguns, que podem ser apagados.

Sem argumentos, os dois comandos rodam a suíte completa. A da interface monta o Finny uma vez e usa 5 navegadores. Ela para na 10ª falha.

## Legibilidade como requisito de entrega

- Use os nomes do domínio, como fatura, cartão, lançamento e responsável.
- Mantenha a regra no ponto que a executa. A aplicação calcula e valida os valores, e a interface apresenta o resultado.
- Preserve contratos explícitos com a Pluggy e a persistência.
- Na entrega, indique por onde começar a ler o fluxo da interface e onde verificar a regra principal.
