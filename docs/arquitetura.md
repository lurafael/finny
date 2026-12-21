# Arquitetura

[Índice do Finny](../README.md)

A base técnica proposta reaproveita as escolhas do Finny anterior para a primeira entrega local: React e TypeScript na interface, ASP.NET Core no servidor e SQLite para persistência. Cada spec define os componentes e contratos que seu fluxo precisa.

## Responsabilidades

- A integração com a Pluggy funciona no servidor e atualiza a base local. A interface consulta o resultado persistido.
- A aplicação calcula a fatura e os totais por responsável sobre o mesmo recorte de vencimento e cartões. As edições de atribuição e divisão são gravadas de forma atômica.
- A API apresenta os valores e a situação da cobertura. Uma falha de importação mantém os dados da última leitura útil e permite informar a cobertura disponível.

## Organização do frontend

**Geral** e a visão por responsável compartilham a lista de lançamentos, os filtros e as ações de revisão. A seleção de vencimento e de cartões define o recorte da consulta. **Totais** e a lista usam essa mesma consulta. **Configurações** reúne os vínculos de cartão e o gerenciamento de acesso quando a jornada for entregue.

## Operação local e compartilhada

A primeira entrega é local. A etapa compartilhada acrescenta autenticação e autorização por cartão. O servidor valida leitura e edição para cada cartão e limita também os totais ao conjunto permitido. A spec de compartilhamento define o modelo de convite, a implantação e os testes dessa fronteira.

## Legibilidade como requisito de entrega

- Use os nomes do domínio, como fatura, cartão, lançamento e responsável.
- Mantenha a regra no ponto que a executa. A aplicação calcula e valida os valores, e a interface apresenta o resultado.
- Preserve contratos explícitos com a Pluggy e a persistência.
- Na entrega, indique por onde começar a ler o fluxo da interface e onde verificar a regra principal.
