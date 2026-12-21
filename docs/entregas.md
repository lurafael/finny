# Entregas

[Índice do Finny](../README.md)

## Sequência de specs

Cada spec entrega uma ação completa que a pessoa consegue verificar na interface. O recorte inclui o contrato da API, a regra no servidor, a persistência quando necessária e o resultado na tela. A API devolve os dados prontos para exibição. O frontend envia as escolhas da pessoa, controla o estado da interação e apresenta o resultado conforme o [contrato entre servidor e interface](arquitetura.md#contrato-entre-servidor-e-interface).

Em cada entrega, valide a ação pela interface e cubra a regra principal com um teste no backend. Nas interações frequentes da lista, verifique com o React Profiler se os componentes com dados inalterados evitam renderizações desnecessárias.

| Spec | Resultado verificável |
| --- | --- |
| 01 · [Importar a fatura em aberto](../.specs/features/importar-fatura-aberta/spec.md) | Importar cobranças pela Pluggy e conferir vencimento, cobertura, **Totais** e lançamentos agrupados por cartão na Geral. As compras entram como **Você**. |
| 01.1 · [Ajustar um estorno parcelado](../.specs/features/ajuste-estorno-parcelado/spec.md) | Confirmar um crédito que o banco mostra e a Pluggy omitiu, conferir o total, desfazer e trocar o ajuste pelo crédito importado. |
| 02 · [Entrar com o Google](../.specs/features/login-google/spec.md) | Entrar com a conta ADM, encerrar a sessão e verificar que outra conta fica bloqueada, inclusive em chamadas diretas à API. |
| 03 · Atribuir uma compra | Atribuir uma cobrança a outra pessoa e conferir a distribuição atualizada em **Totais** após salvar. |
| 04 · Encontrar uma compra | Buscar na lista e usar os recortes **Compras do mês** e **Parcelados e recorrentes**. |
| 05 · Dividir um lançamento | Dividir o valor de um lançamento entre duas pessoas, conferir **Totais** e desfazer a divisão. |
| 06 · Editar todas as parcelas | Ao atribuir ou dividir uma compra parcelada, escolher **Só esta parcela** ou **Todas as parcelas** e conferir o resultado. |
| 07 · Ver a fatura por pessoa | Vincular um cartão a um responsável em **Configurações** e abrir o recorte dessa pessoa na fatura em aberto. |
| 08 · Conferir uma fatura fechada | Selecionar um vencimento e comparar o valor oficial com os lançamentos persistidos do mesmo ciclo. |
| 09 · Compartilhar por responsável para leitura | A conta ADM concede e revoga a leitura dos cartões de um responsável. Com uma segunda conta, verifique o recorte recebido e o bloqueio após a revogação. |
| 10 · Delegar a revisão por responsável | A conta ADM concede a edição dos cartões de um responsável e verifica que a pessoa pode atribuir ou dividir lançamentos no recorte concedido. |

## Primeira spec

Validar o caminho da Pluggy até a Geral. A pessoa importa a fatura em aberto, vê o vencimento e a cobertura dos dados, confere o total e consulta os lançamentos por cartão a partir da leitura persistida. Use uma origem fictícia compatível com o piloto nos testes e valide uma leitura real em ambiente local. O login é a segunda entrega e precisa estar ativo antes de disponibilizar o Finny com dados reais fora do ambiente local.

O [guia de telas](guia-de-telas.md) registra a mudança de canvas que dá base a essa primeira spec. As specs serão publicadas no índice do projeto.

## Execução local da Spec 01

Na raiz do Finny, instale as dependências da interface, gere o build e inicie o servidor.

```powershell
npm.cmd --prefix web ci
npm.cmd --prefix web run build
dotnet run --project api/src/Finny.Api
```

Abra [a Geral em localhost](http://localhost:5183). A primeira abertura importa as conexões Pluggy configuradas no `.env` e guarda a leitura em `dados/finny.db`. Use **Atualizar dados do banco** para consultar a origem novamente.

Após atualizar o servidor com a correção da FAT-06, acione **Atualizar dados do banco** na Geral. A nova leitura recupera as compras antes classificadas como pagamentos quando a origem retorna as cobranças. Confira os lançamentos por cartão e o total da fatura.

Parcelas e estornos da mesma compra aparecem em um grupo com o resultado das linhas. O grupo abre sozinho quando falta um crédito. **Confirmar** inclui o crédito no total como **Manual** e **Desfazer** o retira. O crédito do banco substitui o ajuste quando chega. As regras e os casos ambíguos estão na [spec do ajuste](../.specs/features/ajuste-estorno-parcelado/spec.md). Comece a leitura por [EstornosParcelados.cs](../api/src/Finny.Application/EstornosParcelados.cs) e confira a regra em [AjusteEstornoTests.cs](../api/tests/Finny.Tests/AjusteEstornoTests.cs).

O fluxo começa em [Geral.tsx](../web/src/features/geral/Geral.tsx). A [classificação das cobranças da Pluggy](../api/src/Finny.Infrastructure/PluggyOrigem.cs) acontece antes da [conciliação](../api/src/Finny.Application/ConciliarCobrancas.cs) e da [consulta da fatura](../api/src/Finny.Application/FaturaAberta.cs).
