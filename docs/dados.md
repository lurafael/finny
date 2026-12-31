# Dados

[Índice do Finny](../README.md) · [Domínio](dominio.md) · [Arquitetura](arquitetura.md)

O Postgres guarda os dados normalizados da Pluggy, a situação da leitura e as edições financeiras. O servidor consulta o banco e devolve à tela os dados prontos para exibição pela API. O modelo distingue a conta do Finny, a conexão bancária, a conta de crédito e o cartão. Isso permite que um cartão principal e um adicional compartilhem a fatura da mesma conta de crédito e mantenham seus próprios lançamentos e subtotais.

## Tipos e convenções

| Dado | Representação |
| --- | --- |
| Identidade interna | UUID, com identificadores tipados no domínio. A referência externa fica ao lado do ID interno. |
| Dinheiro | `bigint` em centavos no Postgres. No domínio, `ValorMonetario` encapsula o valor. As consultas somam centavos e a API formata a saída. |
| Data da compra e vencimento conhecido | Data civil em `AAAA-MM-DD`. |
| Mês de vencimento | `PeriodoMensal` em `AAAA-MM`. Um ciclo previsto pode existir antes de haver uma data civil confirmada. |
| Instantes técnicos | Milissegundos UTC. Data de atualização da origem, instante da tentativa e instante da última leitura útil representam fatos distintos. |
| Concorrência | `versao` inteira, atualizada pela aplicação nas entidades que recebem alterações concorrentes. |

O Postgres mantém o dinheiro exato em centavos. Datas civis e instantes em formatos distintos preservam a diferença entre o dia bancário e o momento da sincronização. As migrações são versionadas com EF Core. Na [troca do SQLite pelo Postgres](entregas.md#s4a--trocar-o-banco), as migrações antigas deram lugar a um esquema inicial único. O texto é comparado byte a byte, para a ordem não depender do idioma do servidor. Antes de uma migração sobre dados reais, faça uma cópia do banco.

## Esquema relacional inicial

```mermaid
erDiagram
    CONTAS_FINNY ||--o{ CONEXOES_BANCARIAS : possui
    CONEXOES_BANCARIAS ||--o{ CONTAS_CREDITO : fornece
    CONTAS_CREDITO ||--o{ CARTOES : inclui
    CONTAS_CREDITO ||--o{ FATURAS : fecha
    CONTAS_CREDITO ||--o{ COBRANCAS_SEM_CICLO : aguarda
    CARTOES ||--o{ LANCAMENTOS : registra
    FATURAS ||--o{ LANCAMENTOS : agrupa
    LANCAMENTOS ||--o{ REFERENCIAS_ALTERNATIVAS : reconhece
    CONTAS_CREDITO ||--o{ SERIES : agrupa
    SERIES o|--o{ LANCAMENTOS : relaciona
```

As tabelas abaixo são a referência lógica para a primeira spec. Cada migração implementa o recorte necessário à entrega. `id` é a chave primária das entidades, salvo quando a chave composta está indicada.

| Tabela | Campos essenciais | Chaves, vínculos e restrições |
| --- | --- | --- |
| `contas_finny` | ID da conta local e situação da última tentativa. | Raiz do escopo dos dados. |
| `conexoes_bancarias` | Conta Finny, referência da conexão, instituição, cobertura, atualização na origem e última leitura útil. | FK para a conta. Referência externa única dentro da conta Finny. |
| `contas_credito` | Conta Finny, conexão e referência da conta de crédito na origem. | FK para a conexão da mesma conta Finny. Referência única dentro da conexão. |
| `cartoes` | Conta Finny, conta de crédito, final mascarado e bandeira quando disponível. | FK para a conta de crédito. O final identifica o cartão dentro da conta de crédito no recorte inicial. |
| `faturas` | Conta Finny, conta de crédito, mês, referência oficial, data de vencimento e total oficial quando disponíveis. | FK para a conta de crédito. Um ciclo por conta de crédito e mês. A referência oficial é única nessa conta quando conhecida. O vínculo oficial prevalece sobre a previsão. |
| `lancamentos` | Conta Finny, conexão, conta de crédito, cartão, fatura, referência bancária, descrição, data, valor em centavos, natureza, status, dados da parcela, série opcional e versão. | Cartão e fatura pertencem à mesma conta Finny e conta de crédito. Referência bancária única dentro da conexão. O par série e número da parcela é único quando há vínculo de série. |
| `referencias_alternativas` | Conexão, referência alternativa e lançamento. | Chave composta de conexão e referência. Uma referência identificada aponta para uma única ocorrência canônica. |
| `cobrancas_sem_ciclo` | Conta Finny, conexão, conta de crédito, referência e dados normalizados suficientes para resolver o ciclo depois. | Uma referência por conexão. Quando o ciclo fica conhecido, mover para `lancamentos` na mesma transação. |

## Identidade, ciclo e totalização

1. A importação localiza a referência bancária no escopo da conexão. Se uma referência mudar e houver uma correspondência inequívoca, a referência alternativa aponta para o mesmo ID interno. A Pluggy documenta que um ID pode mudar na confirmação de cartão e que a disponibilidade do identificador da instituição depende do conector. Uma correspondência ambígua exige tratamento explícito na spec de importação. [Ciclo de transações de cartão na Pluggy](https://docs.pluggy.ai/en/docs/products/credit-card-statement-cycle)
2. Desde a S1 da Spec 07.3, a cobrança usa o mês da fatura informada pelo banco. Sem ela, valem a resposta da pessoa, a previsão confiável da conta, a sequência das parcelas e o fechamento, nessa ordem. A tabela `faturas_fechadas` guarda o vencimento, o fechamento e o total de cada fatura do banco, e `lancamentos` guarda o dia do lançamento e o mês previsto. [Regra](../.specs/features/fatura-certa-sem-pluggy/plan.md#shape) Desde a S3, o total da fatura fechada confirma ou descarta as parcelas que o Finny calculou. A confirmação atualiza a referência, a data e o total oficial quando disponíveis. Se o banco corrigir o ciclo, o Finny atualiza o vínculo da cobrança e mantém a identidade da ocorrência. Uma cobrança sem evidência suficiente de vencimento aguarda em `cobrancas_sem_ciclo` e fica fora do subtotal.
3. O recorte padrão da Geral usa o mês aberto mais antigo identificado e reúne os ciclos abertos daquele mês. A data da compra pode cair em outro mês. Para o histórico, o valor oficial e o detalhamento precisam se referir ao mesmo conjunto de ciclos fechados. A diferença só é calculada com cobertura completa e valores oficiais disponíveis.
4. Estornos reduzem o total, encargos o aumentam, e pagamentos de fatura ficam fora da soma de gastos. Cada lançamento soma uma vez no cartão e na fatura. A mesma cobrança dividida contribui por partes em **Totais**. Uma compra de R$ 100,00 dividida em R$ 60,00 e R$ 40,00 aparece uma vez na fatura e contribui com esses valores para os responsáveis respectivos. O estorno desconta também do gasto da categoria: o parcelado em **Parcelados e recorrentes** e o à vista em **Compras do mês**. Em **Totais**, só os encargos têm coluna própria.
5. Uma leitura parcial mantém os vínculos e valores já persistidos quando a origem omite informações. O recorte distingue total completo, subtotal parcial com dados úteis e total indisponível. Uma fatura de valor conhecido igual a zero exibe R$ 0,00.
6. Desde a S2 da Spec 07.3, `lancamentos` também guarda as parcelas que o banco ainda não enviou, com `Calculada = 1`. O banco de dados aceita uma por compra e número. Quando a parcela do banco chega, ela assume a mesma linha e conserva o ID e as edições. [Regra](../.specs/features/fatura-certa-sem-pluggy/plan.md#s2-completar-as-parcelas-que-o-banco-ainda-não-enviou-p1)

Na importação da Pluggy, um pagamento de fatura exige valor negativo e um indício específico na categoria, na operação `PAGAMENTO_FATURA` ou no começo da descrição normalizada: pagamento, pagto, pgto ou débito automático. A categoria e a operação são verificadas antes do texto. Compras positivas, inclusive parceladas, entram nos gastos mesmo quando a origem usa a operação `PAGAMENTO`. Pagamentos e estornos são persistidos com sinal negativo. Ao reimportar uma referência conhecida, o Finny atualiza a natureza e o valor no mesmo lançamento.

## Parcelas importadas

`series` representa uma compra parcelada reconhecida no escopo da conta de crédito. Registra o cartão, a identificação normalizada da loja, a data original da compra e a quantidade de parcelas. `lancamentos` guarda o número e valor daquela parcela e seu ciclo. Quando a série precisar de versões de dados, `series_versoes` usa a chave composta de série e início de vigência.

A série é vinculada quando cartão, loja normalizada, data da compra, total de parcelas e número da ocorrência identificam a compra de forma inequívoca. Se houver candidatas concorrentes ou o número já estiver ocupado, a parcela pode continuar no seu ciclo com a série indefinida. O vínculo deve ser inequívoco antes de oferecer uma edição de **Todas as parcelas**.

Na Spec 06, a série é resolvida a cada leitura, sem tabela própria. `operacoes_parcelas` registra cada edição em série confirmada, e `operacoes_parcelas_alvos` guarda o estado anterior e a versão gravada de cada parcela alterada. [SerieDeParcelas.cs](../api/src/Finny.Application/SerieDeParcelas.cs)

## Vínculos e edições das próximas entregas

| Entrega | Modelo lógico de referência |
| --- | --- |
| Revisão de lançamentos | `responsaveis` pertence à conta Finny e identifica pessoas ou grupos. Desde a S6 da Spec 08, o lançamento novo começa com o responsável do cartão, gravado na chegada com a versão zero. Em cartão sem responsável, começa com **Você**. A atribuição vincula o ID interno do lançamento ao responsável. Uma divisão registra duas partes ordenadas, com responsáveis distintos e centavos, e guarda a atribuição anterior para permitir desfazer. |
| Configurações | O vínculo liga cartão e responsável da mesma conta Finny. O vínculo pode estar ausente enquanto um cartão novo aguarda configuração. As compras desse cartão começam com **Você**. Desde a S1 da Spec 07, a tabela `vinculos_cartao` guarda o vínculo e sua versão por conexão, crédito e final, e ele continua valendo quando o vencimento muda. `ciclos_cartao` guarda a data da última leitura de cada cartão. Desde a S4 da Spec 08, `limites_do_responsavel` guarda os dois limites de cada pessoa, em centavos, e a versão deles. |
| Compartilhamento | A identidade de usuário e o responsável financeiro são entidades distintas. A concessão de acesso liga usuário e responsável no escopo da conta Finny, com capacidade de leitura ou edição. Um responsável pode existir sem usuário associado. Desde a S1 da Spec 09, `acessos_do_responsavel` guarda o e-mail liberado, a versão e, depois da primeira entrada, o `sub` da conta Google. `contas_que_entraram` guarda o `sub` e o e-mail de quem entrou e não é a ADM, só para ela escolher a quem liberar. |

A validação de uma divisão exige duas partes positivas que somem o valor do lançamento. A alteração e suas duas partes formam uma única gravação. A importação aplica a atualização bancária sobre a cobrança identificada e preserva a edição financeira quando o valor permanece igual.

## Decisões que cabem às specs

- **Importação.** Fechar as evidências que permitem reconciliar referências alteradas e o comportamento quando o vínculo com o ciclo ou com a cobrança anterior continua ambíguo.
- **Revisão.** O [plano da Spec 06](../.specs/features/editar-todas-as-parcelas/plan.md#criteria) define o alcance de **Todas as parcelas**, a divisão ao meio e o desfazimento de todas. O tratamento de valor bancário alterado após divisão aguarda um caso concreto, conforme a [Spec 05](../.specs/features/dividir-lancamento/plan.md#answers).
- **Configurações.** Definir o efeito da troca de vínculo de cartão sobre o recorte de períodos anteriores.
- **Compartilhamento.** Definir convite, revogação, ações delegadas e a exposição do histórico para cada concessão.

O [piloto](../../piloto-pluggy) é a referência de comportamento da integração. Os testes e exemplos usam dados fictícios ou mascarados.
