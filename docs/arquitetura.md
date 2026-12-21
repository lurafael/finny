# Arquitetura

[Índice do Finny](../README.md)

O Finny é um monólito modular. C# com ASP.NET Core sobre .NET 10 LTS executa a aplicação e a API. EF Core 10 mapeia o SQLite em `dados/finny.db`. React, TypeScript em modo `strict` e React Router compõem a interface. O servidor pode servir o build da interface na mesma origem da API. A primeira entrega roda localmente, com uma conta identificada pelo servidor. [Política de suporte do .NET](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

## Camadas e dependências

| Projeto | Responsabilidade | Referências |
| --- | --- | --- |
| `Finny.Domain` | Entidades e invariantes de lançamento, fatura, vínculo, parcela e dinheiro. Identificadores tipados distinguem conta, cartão, fatura, lançamento e série. | Biblioteca padrão. |
| `Finny.Application` | Casos de uso, contratos de entrada e saída e interfaces necessárias para ler a Pluggy, gravar e consultar dados. | `Domain`. |
| `Finny.Infrastructure` | Cliente e normalização da Pluggy, consultas em SQLite, mapeamentos e migrações do EF Core. Implementa as interfaces da aplicação. | `Application` e `Domain`. |
| `Finny.Api` | Controllers, configuração, identidade da conta em uso, tratamento HTTP e registro das dependências em `Program.cs`. | `Application`. A referência a `Infrastructure` serve à composição. |
| `Finny.Tests` | Testes de domínio, casos de uso e integração com HTTP e SQLite separados por cenário. | Projetos exercitados pelo teste. |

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
| Configurar um cartão | A aplicação grava o vínculo entre cartão e responsável. Na etapa compartilhada, o servidor usa o usuário autenticado e as permissões por cartão para delimitar leituras e edições. |

Os contratos da primeira entrega partem de `GET /api/faturas/aberta` para a consulta e `POST /api/pluggy/atualizacoes` para importar. O histórico acrescenta a consulta do mesmo vencimento com o estado do ciclo explícito. Cada spec detalha os campos e códigos HTTP do seu fluxo. A API publica OpenAPI e o frontend usa os tipos gerados do contrato.

O contrato da consulta identifica o recorte, informa a situação da cobertura e devolve os cartões, lançamentos e valores do mesmo conjunto. Valores monetários trafegam como texto decimal com duas casas e texto de exibição em português do Brasil. O servidor mantém a aritmética em centavos. [Modelo de dados](dados.md#tipos-e-convenções)

## Organização do frontend

- `app/` reúne rotas, navegação e layout comum.
- `features/` reúne Geral, revisão de lançamentos e Configurações. Geral e a visão por responsável compartilham uma lista agrupada por cartão, os filtros e as ações de revisão.
- `shared/` reúne o cliente HTTP, os tipos gerados e os componentes reutilizados.

O mês, o estado da fatura e a visão selecionada são parte do recorte navegável. A consulta carrega apenas o recorte ativo e cancela ou descarta respostas de seleções anteriores. O ID interno do lançamento identifica a linha na interface. **Totais** e a lista vêm do mesmo recorte. A tela guarda o estado da interação, enquanto a aplicação calcula valores e valida alterações.

## Persistência, erros e concorrência

| Situação | Tratamento |
| --- | --- |
| A Pluggy falha ou entrega parte dos dados | A aplicação preserva os dados persistidos, registra a situação de cobertura da tentativa e conserva o instante da última leitura bem-sucedida. A consulta distingue total completo, subtotal parcial e total indisponível. |
| A importação é repetida | A identidade interna e as restrições do banco mantêm uma ocorrência por cobrança identificada. A transação de gravação começa depois da chamada externa. |
| Duas alterações atingem o mesmo lançamento | A coluna `versao`, gerida pela aplicação, faz o EF Core detectar a gravação sobre uma versão desatualizada. A API informa o conflito, e a interface pode recarregar o lançamento para revisão. [Concorrência no EF Core](https://learn.microsoft.com/en-us/ef/core/saving/concurrency) |
| Uma gravação falha | A fronteira transacional mantém a última edição inteira. O tratamento HTTP devolve Problem Details e associa falhas inesperadas a um identificador de correlação. Os registros técnicos usam esse identificador e metadados operacionais. |

## Operação local e compartilhada

Na primeira entrega, a API atende em localhost e obtém a conta em uso por um contrato da aplicação. Desde a primeira migração, cada conexão, consulta e alteração financeira tem escopo de conta. As credenciais da Pluggy são lidas no servidor a partir do `.env` local. O navegador recebe o contrato da API com os dados necessários à tela.

A etapa compartilhada acrescenta autenticação e autorização. A API verifica, no servidor, se o usuário pode ler ou editar o cartão. A aplicação restringe também os totais e as listas ao conjunto de cartões permitido. A forma de convite, o alcance das ações delegadas e a implantação são decisões da spec de compartilhamento.

## Verificação para as specs

- Exercitar invariantes com testes C# de domínio e casos de uso.
- Usar uma origem Pluggy simulada e SQLite temporário nos testes de integração de importação, deduplicação, isolamento por conta, concorrência e gravação atômica.
- Cobrir na primeira entrega uma reimportação, uma falha parcial com dados persistidos, o recorte de vencimento e a igualdade entre o total consultado e a soma dos lançamentos desse recorte.
- Na entrega de revisão, provar que a edição aparece em **Totais** e que a soma da fatura contabiliza a cobrança uma vez.
- Verificar o build TypeScript e a jornada na interface com dados fictícios e os quadros pertinentes do canvas.

## Legibilidade como requisito de entrega

- Use os nomes do domínio, como fatura, cartão, lançamento e responsável.
- Mantenha a regra no ponto que a executa. A aplicação calcula e valida os valores, e a interface apresenta o resultado.
- Preserve contratos explícitos com a Pluggy e a persistência.
- Na entrega, indique por onde começar a ler o fluxo da interface e onde verificar a regra principal.
