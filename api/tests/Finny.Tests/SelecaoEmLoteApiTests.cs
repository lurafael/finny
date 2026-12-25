using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Finny.Tests;

public sealed partial class AtribuirCompraApiTests
{
    private const string RotaDoLote = "/api/faturas/aberta/lancamentos/lote";

    [Fact(DisplayName = "07.4 S1 atribui o lote inteiro, repete o comando e desfaz toda a edição")]
    public async Task AtribuirLoteEDesfazer()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var antes = await Consultar(cliente);
        var previa = await Preparar(cliente, antes, new(null, null, null, null, null));
        var comando = new ConfirmacaoDoLote(Guid.NewGuid(), previa.NesteMes.Referencia, false);
        var gravada = await Gravar(cliente, comando);
        Assert.Equal(2, gravada.QuantidadeAlterada);
        Assert.Equal(gravada.Fatura.Total, (await Gravar(cliente, comando)).Fatura.Total);
        Assert.All(gravada.Fatura.Cartoes.SelectMany(item => item.Lancamentos), item =>
        {
            Assert.Equal("Ana", item.Responsavel);
            Assert.Equal(1, item.Atribuicao?.Versao);
        });
        using var resposta = await cliente.PostAsync($"{RotaDoLote}/{comando.OperacaoId}/desfazer", null);
        resposta.EnsureSuccessStatusCode();
        Assert.Equal([("Você", "150.00")], Totais(await Consultar(cliente)));
    }

    [Fact(DisplayName = "07.4 S1 conflito em um lançamento ou seleção fora da busca impede o lote inteiro")]
    public async Task LoteRecusaVersaoOuFiltro()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var antes = await Consultar(cliente);
        using var foraDaBusca = await cliente.PostAsJsonAsync(RotaDoLote + "/previa",
            Pedido(antes, new(null, null, "mercado", null, null)));
        Assert.Equal(HttpStatusCode.Conflict, foraDaBusca.StatusCode);
        var previa = await Preparar(cliente, antes, new(null, null, null, null, null));
        await Atribuir(cliente, Linha(antes, "Mercado"), Ana);
        using var conflito = await cliente.PostAsJsonAsync(RotaDoLote,
            new ConfirmacaoDoLote(Guid.NewGuid(), previa.NesteMes.Referencia, false));
        Assert.Equal(HttpStatusCode.Conflict, conflito.StatusCode);
        Assert.Equal("Você", Linha(await Consultar(cliente), "Farmácia").GetProperty("responsavel").GetString());
    }

    [Fact(DisplayName = "07.4 S2 guarda ocultação assinada e restaura só o que os filtros incluem")]
    public async Task OcultarCreditoERestaurarSomenteBusca()
    {
        origem.Cobrancas =
        [
            Compra("mercado", "Mercado da Vila", 10000), Compra("farmacia", "Farmácia", 5000),
            Compra("credito", "Crédito avulso", -1000) with { Natureza = Finny.Domain.Natureza.Estorno },
        ];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var livre = new FiltrosDoLote(null, null, null, null, null);
        var inicial = await Consultar(cliente);
        await AplicarVisibilidade(cliente, "ocultar", livre, Linha(inicial, "Crédito avulso"));
        var semCredito = await Consultar(cliente);
        Assert.Equal("150.00", Decimal(semCredito.GetProperty("total")));
        Assert.Equal("-10.00", Decimal(semCredito.GetProperty("revisao").GetProperty("ocultos").GetProperty("valor")));

        await AplicarVisibilidade(cliente, "ocultar", livre, Linha(semCredito, "Mercado da Vila"), Linha(semCredito, "Farmácia"));
        await Importar(cliente);
        var ocultada = await Consultar(cliente);
        Assert.Equal("0.00", Decimal(ocultada.GetProperty("total")));
        Assert.Equal("0.00", Decimal(ocultada.GetProperty("bancos")[0].GetProperty("total")));
        Assert.All(Linhas(ocultada), item => Assert.True(item.GetProperty("ocultaDoTotal").GetBoolean()));
        var configuracoes = await cliente.GetFromJsonAsync<JsonElement>("/api/configuracoes/cartoes");
        Assert.Equal("0.00", Decimal(configuracoes.GetProperty("semResponsavel")[0].GetProperty("subtotal")));

        var cartao = ocultada.GetProperty("cartoes")[0].GetProperty("id").GetString()!;
        var filtros = new FiltrosDoLote(null, [cartao], "mercado", "compras-do-mes", "cartoes");
        var pesquisa = await cliente.GetFromJsonAsync<JsonElement>(
            $"/api/faturas/aberta?cartaoId={Uri.EscapeDataString(cartao)}&busca=mercado&categoria=compras-do-mes&origem=cartoes");
        Assert.Equal(1, pesquisa.GetProperty("revisao").GetProperty("ocultos").GetProperty("quantidade").GetInt32());
        Assert.Equal("100.00", Decimal(pesquisa.GetProperty("revisao").GetProperty("ocultos").GetProperty("valor")));
        using var fora = await cliente.PostAsJsonAsync(RotaDoLote + "/previa",
            PedidoDeVisibilidade("mostrar", filtros, Linha(ocultada, "Mercado da Vila"), Linha(ocultada, "Farmácia")));
        Assert.Equal(HttpStatusCode.Conflict, fora.StatusCode);

        await AplicarVisibilidade(cliente, "mostrar", filtros, Linha(pesquisa, "Mercado da Vila"));
        var restaurada = await Consultar(cliente);
        Assert.Equal("100.00", Decimal(restaurada.GetProperty("total")));
        Assert.True(Linha(restaurada, "Farmácia").GetProperty("ocultaDoTotal").GetBoolean());
        Assert.True(Linha(restaurada, "Crédito avulso").GetProperty("ocultaDoTotal").GetBoolean());
    }

    [Fact(DisplayName = "07.4 S3 o filtro Ocultos lista só o que está fora do total e some quando tudo volta")]
    public async Task FiltrarOcultos()
    {
        origem.Cobrancas = [Compra("mercado", "Mercado", 10000), Compra("farmacia", "Farmácia", 5000), Compra("padaria", "Padaria", 2000)];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var inicial = await Consultar(cliente);
        Assert.DoesNotContain("Ocultos", Filtros(inicial));
        await AplicarVisibilidade(cliente, "ocultar", new(null, null, null, null, null), Linha(inicial, "Mercado"), Linha(inicial, "Farmácia"));

        var filtros = new FiltrosDoLote(null, null, null, "ocultos", null);
        var ocultos = await cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta?categoria=ocultos");
        Assert.Equal(["Farmácia", "Mercado"], Linhas(ocultos).Select(item => item.GetProperty("descricao").GetString()!).Order());
        Assert.Equal(2, ocultos.GetProperty("revisao").GetProperty("categorias").EnumerateArray()
            .Single(item => item.GetProperty("chave").GetString() == "ocultos").GetProperty("quantidade").GetInt32());
        // O oculto continua fora da soma, e Totais não ganha uma coluna.
        Assert.Equal("20.00", Decimal(ocultos.GetProperty("total")));
        Assert.DoesNotContain(ocultos.GetProperty("categorias").EnumerateArray(), item => item.GetProperty("nome").GetString() == "Ocultos");
        using var visivel = await cliente.PostAsJsonAsync(RotaDoLote + "/previa",
            PedidoDeVisibilidade("ocultar", filtros, Linha(await Consultar(cliente), "Padaria")));
        Assert.Equal(HttpStatusCode.Conflict, visivel.StatusCode);

        await AplicarVisibilidade(cliente, "mostrar", filtros, Linha(ocultos, "Mercado"));
        ocultos = await cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta?categoria=ocultos");
        Assert.Equal("Farmácia", Assert.Single(Linhas(ocultos)).GetProperty("descricao").GetString());
        await AplicarVisibilidade(cliente, "mostrar", filtros, Linha(ocultos, "Farmácia"));
        var final = await Consultar(cliente);
        Assert.Equal("170.00", Decimal(final.GetProperty("total")));
        Assert.DoesNotContain("Ocultos", Filtros(final));

        static string[] Filtros(JsonElement fatura) => [.. fatura.GetProperty("revisao").GetProperty("categorias").EnumerateArray()
            .Select(item => item.GetProperty("nome").GetString()!)];
    }

    [Fact(DisplayName = "07.4 S2 mantém a divisão e recusa desfazer um lote com edição posterior")]
    public async Task OcultarDivisaoERecusarDesfazimentoDesatualizado()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var antes = await Consultar(cliente);
        var mercado = Linha(antes, "Mercado").GetProperty("id").GetGuid();
        using var divisao = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{mercado}/divisao",
            new EscolhaDeDivisao(0, 10000, Você, Ana, 3000));
        divisao.EnsureSuccessStatusCode();
        var dividida = await Consultar(cliente);
        var livre = new FiltrosDoLote(null, null, null, null, null);
        var operacao = await AplicarVisibilidade(cliente, "ocultar", livre, [.. Linhas(dividida)]);
        Assert.Equal("0.00", operacao.Fatura.Total?.Decimal);
        var oculta = await Consultar(cliente);
        Assert.Equal(2, Linha(oculta, "Mercado").GetProperty("divisao").GetProperty("partes").GetArrayLength());

        await AplicarVisibilidade(cliente, "mostrar", livre, Linha(oculta, "Mercado"));
        using var desfazer = await cliente.PostAsync($"{RotaDoLote}/{operacao.OperacaoId}/desfazer", null);
        Assert.Equal(HttpStatusCode.Conflict, desfazer.StatusCode);
        var atual = await Consultar(cliente);
        Assert.Equal([("Você", "30.00"), ("Ana", "70.00")], Totais(atual));
        Assert.True(Linha(atual, "Farmácia").GetProperty("ocultaDoTotal").GetBoolean());
    }

    [Fact(DisplayName = "07.4 S2 transfere a ocultação do estorno manual ao crédito confirmado no mesmo ciclo")]
    public async Task OcultarAjusteSubstituidoPeloBanco()
    {
        var data = new DateOnly(2026, 10, 10);
        var parcela = Compra("loja02", "Loja 02/02", 1000) with { Parcela = 2, TotalParcelas = 2, DataCompra = data };
        var credito = parcela with { Natureza = Natureza.Estorno, Centavos = -1000, Referencia = "credito02", Descricao = "Estorno Loja 02/02" };
        origem.Cobrancas = [parcela, credito];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var sugestao = Assert.Single(Linhas(await Consultar(cliente)), item => item.GetProperty("sugestao").GetBoolean());
        var id = sugestao.GetProperty("id").GetGuid();
        using var confirmada = await cliente.PostAsync($"/api/faturas/aberta/estornos-sugeridos/{id}", null);
        confirmada.EnsureSuccessStatusCode();
        var livre = new FiltrosDoLote(null, null, null, null, null);
        await AplicarVisibilidade(cliente, "ocultar", livre, Selecionaveis(await Consultar(cliente)));
        origem.Cobrancas = [parcela, credito, credito with { Parcela = 1, Referencia = "credito01", Descricao = "Estorno Loja 01/02" }];
        await Importar(cliente);
        var substituida = await Consultar(cliente);
        var oculta = Linha(substituida, "Estorno Loja 01/02");
        Assert.True(oculta.GetProperty("ocultaDoTotal").GetBoolean());
        Assert.False(oculta.GetProperty("manual").GetBoolean());
        Assert.Equal("0.00", Decimal(substituida.GetProperty("total")));
    }

    [Fact(DisplayName = "07.4 atribui estorno e encargo junto com a compra, mantém após importar e desfaz tudo")]
    public async Task AtribuirCreditoEEncargoNoLote()
    {
        origem.Cobrancas =
        [
            Compra("mercado", "Mercado", 10000),
            Compra("credito", "Crédito avulso", -1000) with { Natureza = Natureza.Estorno },
            Compra("encargo", "Encargo", 500) with { Natureza = Natureza.Encargo },
        ];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var antes = await Consultar(cliente);
        Assert.False(Linha(antes, "Crédito avulso").GetProperty("selecao").GetProperty("ehCompra").GetBoolean());
        var previa = await Preparar(cliente, antes, new(null, null, null, null, null));
        Assert.False(previa.ExigeConfirmacao);
        var gravada = await Gravar(cliente, new(Guid.NewGuid(), previa.NesteMes.Referencia, false));
        Assert.Equal(3, gravada.QuantidadeAlterada);

        await Importar(cliente);
        var depois = await Consultar(cliente);
        Assert.All(Linhas(depois), item => Assert.Equal("Ana", item.GetProperty("responsavel").GetString()));
        Assert.Equal([("Você", "0.00"), ("Ana", "95.00")], Totais(depois));

        using var desfazer = await cliente.PostAsync($"{RotaDoLote}/{gravada.OperacaoId}/desfazer", null);
        desfazer.EnsureSuccessStatusCode();
        Assert.Equal([("Você", "95.00")], Totais(await Consultar(cliente)));
    }

    [Fact(DisplayName = "07.4 a compra com estorno só é atribuída e ocultada inteira, também pela busca, e o ajuste confirmado a acompanha")]
    public async Task CompraComEstornoEInteira()
    {
        var (parcela, credito) = ParcelaEstornada();
        origem.Cobrancas = [parcela, credito, Compra("mercado", "Mercado", 5000)];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var antes = await Consultar(cliente);
        var livre = new FiltrosDoLote(null, null, null, null, null);
        foreach (var acao in new[] { "atribuir", "ocultar" })
        {
            var pedido = PedidoDeVisibilidade(acao, livre, Linha(antes, "Estorno Loja 02/02"));
            using var metade = await cliente.PostAsJsonAsync(RotaDoLote + "/previa",
                acao == "atribuir" ? pedido with { Nome = "Ana" } : pedido);
            Assert.Equal(HttpStatusCode.Conflict, metade.StatusCode);
        }

        // A busca encontra só o estorno, mas a compra continua inteira na seleção e nos ocultos.
        var busca = new FiltrosDoLote(null, null, "estorno loja 02", null, null);
        var encontrada = await cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta?busca=estorno%20loja%2002");
        await Atribuir(cliente, busca, "Ana", Selecionaveis(encontrada));
        await AplicarVisibilidade(cliente, "ocultar", livre, DaCompra(await Consultar(cliente)));
        var oculta = await cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta?busca=estorno%20loja%2002");
        Assert.Equal(1, oculta.GetProperty("revisao").GetProperty("ocultos").GetProperty("quantidade").GetInt32());
        Assert.True(Agrupada(oculta).GetProperty("ocultaDoTotal").GetBoolean());
        var filtrada = Agrupada(await cliente.GetFromJsonAsync<JsonElement>("/api/faturas/aberta?categoria=ocultos"));
        Assert.Equal(Agrupada(oculta).GetProperty("itens").GetArrayLength(), filtrada.GetProperty("itens").GetArrayLength());
        Assert.False(filtrada.GetProperty("abertoPelaBusca").GetBoolean());

        var id = Linhas(oculta).Single(item => item.GetProperty("sugestao").GetBoolean()).GetProperty("id").GetGuid();
        using var confirmada = await cliente.PostAsync($"/api/faturas/aberta/estornos-sugeridos/{id}", null);
        confirmada.EnsureSuccessStatusCode();
        var completa = Agrupada(await Consultar(cliente));
        Assert.Equal("Ana", completa.GetProperty("responsavel").GetString());
        Assert.True(completa.GetProperty("ocultaDoTotal").GetBoolean());
        Assert.Equal("-10.00", Decimal(completa.GetProperty("valor")));

        // O crédito que o banco envia no lugar do ajuste recebe a pessoa e a ocultação juntas.
        origem.Cobrancas = [.. origem.Cobrancas, credito with { Parcela = 1, Referencia = "credito01", Descricao = "Estorno Loja 01/02" }];
        await Importar(cliente);
        completa = Agrupada(await Consultar(cliente));
        Assert.Equal("Ana", completa.GetProperty("responsavel").GetString());
        Assert.True(completa.GetProperty("ocultaDoTotal").GetBoolean());

        await AplicarVisibilidade(cliente, "mostrar", livre, DaCompra(await Consultar(cliente)));
        Assert.Equal([("Você", "50.00"), ("Ana", "-10.00")], Totais(await Consultar(cliente)));

        static JsonElement Agrupada(JsonElement fatura) => fatura.GetProperty("cartoes")[0].GetProperty("lancamentos").EnumerateArray()
            .Single(item => item.GetProperty("itens").ValueKind == JsonValueKind.Array);
        static JsonElement[] DaCompra(JsonElement fatura) => [.. Agrupada(fatura).GetProperty("itens").EnumerateArray()
            .Where(item => item.GetProperty("selecao").ValueKind == JsonValueKind.Object)];
    }

    [Fact(DisplayName = "07.4 a pessoa escolhida para o estorno prevalece sobre a da compra, e desfazer volta a acompanhá-la")]
    public async Task EstornoAtribuidoDeixaDeSeguirACompra()
    {
        var (parcela, credito) = ParcelaEstornada();
        origem.Cobrancas = [parcela, credito];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var livre = new FiltrosDoLote(null, null, null, null, null);
        await AtribuirSoAParcela(0, "Ana");
        // Ocultar e mostrar mudam a versão do estorno, mas não de quem ele é.
        await AplicarVisibilidade(cliente, "ocultar", livre, Selecionaveis(await Consultar(cliente)));
        await AplicarVisibilidade(cliente, "mostrar", livre, Selecionaveis(await Consultar(cliente)));
        var herdado = await Consultar(cliente);
        Assert.Equal("Ana", Responsavel(herdado));

        var operacao = await Atribuir(cliente, livre, "Você", Selecionaveis(herdado));
        Assert.Equal("Você", Responsavel(await Consultar(cliente)));
        using var desfazer = await cliente.PostAsync($"{RotaDoLote}/{operacao.OperacaoId}/desfazer", null);
        desfazer.EnsureSuccessStatusCode();
        Assert.Equal("Ana", Responsavel(await Consultar(cliente)));

        await Atribuir(cliente, livre, "Você", Selecionaveis(await Consultar(cliente)));
        await AtribuirSoAParcela(Linha(await Consultar(cliente), "Loja 02/02").GetProperty("selecao").GetProperty("versao").GetInt32(), "Ana");
        var proprio = await Consultar(cliente);
        Assert.Equal("Você", Responsavel(proprio));
        Assert.Equal([("Você", "-10.00"), ("Ana", "10.00")], Totais(proprio));

        async Task AtribuirSoAParcela(int versao, string nome)
        {
            var id = Linha(await Consultar(cliente), "Loja 02/02").GetProperty("id").GetGuid();
            using var resposta = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{id}/atribuicao",
                new EscolhaDeResponsavel(versao, Nome: nome));
            resposta.EnsureSuccessStatusCode();
        }

        static string? Responsavel(JsonElement fatura) =>
            Linha(fatura, "Estorno Loja 02/02").GetProperty("responsavel").GetString();
    }

    [Fact(DisplayName = "07.4 o crédito do banco recebe a pessoa escolhida para o estorno manual que ele substitui")]
    public async Task CreditoDoBancoHerdaAPessoaDoAjuste()
    {
        var (parcela, credito) = ParcelaEstornada();
        origem.Cobrancas = [parcela, credito];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var sugestao = Assert.Single(Linhas(await Consultar(cliente)), item => item.GetProperty("sugestao").GetBoolean());
        using var confirmada = await cliente.PostAsync(
            $"/api/faturas/aberta/estornos-sugeridos/{sugestao.GetProperty("id").GetGuid()}", null);
        confirmada.EnsureSuccessStatusCode();
        await Atribuir(cliente, new(null, null, null, null, null), "Ana", Selecionaveis(await Consultar(cliente)));

        origem.Cobrancas = [parcela, credito, credito with { Parcela = 1, Referencia = "credito01", Descricao = "Estorno Loja 01/02" }];
        await Importar(cliente);
        var substituido = Linha(await Consultar(cliente), "Estorno Loja 01/02");
        Assert.False(substituido.GetProperty("manual").GetBoolean());
        Assert.Equal("Ana", substituido.GetProperty("responsavel").GetString());
    }

    [Fact(DisplayName = "08 S5 na aba, o filtro da pessoa envia a parte com o valor inteiro, o lote alcança a compra toda, e a Geral o recusa")]
    public async Task FiltrarPelaPessoa()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var antes = await Consultar(cliente);
        using (var vinculo = await cliente.PostAsJsonAsync("/api/configuracoes/cartoes/vinculo",
            new { cartaoId = antes.GetProperty("cartoes")[0].GetProperty("id").GetString(), responsavelId = Você, versaoEsperada = 0 }))
            vinculo.EnsureSuccessStatusCode();
        using (var divisao = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{Linha(antes, "Mercado").GetProperty("id").GetGuid()}/divisao",
            new EscolhaDeDivisao(0, 10000, Você, Ana, 3000))) divisao.EnsureSuccessStatusCode();
        await Atribuir(cliente, Linha(antes, "Farmácia"), Ana);

        var filtrada = await cliente.GetFromJsonAsync<JsonElement>($"/api/faturas/aberta?responsavelId={Você}&origem=da-pessoa");
        var mercado = Assert.Single(Linhas(filtrada));
        Assert.Equal(("100.00", "30.00"), (Decimal(mercado.GetProperty("valor")), Decimal(mercado.GetProperty("parteDaPessoa"))));

        var filtros = new FiltrosDoLote(Você, null, null, null, OrigemDaLista.DaPessoa);
        var operacao = await AplicarVisibilidade(cliente, "ocultar", filtros, mercado);
        Assert.Equal("50.00", operacao.Fatura.Total?.Decimal);

        using var naGeral = await cliente.GetAsync("/api/faturas/aberta?origem=da-pessoa");
        Assert.Equal(HttpStatusCode.BadRequest, naGeral.StatusCode);
        using var loteNaGeral = await cliente.PostAsJsonAsync(RotaDoLote + "/previa",
            PedidoDeVisibilidade("mostrar", filtros with { ResponsavelId = null }, mercado));
        Assert.Equal(HttpStatusCode.BadRequest, loteNaGeral.StatusCode);
    }

    private static (CobrancaBancaria Parcela, CobrancaBancaria Credito) ParcelaEstornada()
    {
        var parcela = Compra("loja02", "Loja 02/02", 1000) with
            { Parcela = 2, TotalParcelas = 2, DataCompra = new DateOnly(2026, 10, 10) };
        return (parcela, parcela with
            { Natureza = Natureza.Estorno, Centavos = -1000, Referencia = "credito02", Descricao = "Estorno Loja 02/02" });
    }

    private static JsonElement[] Selecionaveis(JsonElement fatura) =>
        [.. Linhas(fatura).Where(item => item.GetProperty("selecao").ValueKind == JsonValueKind.Object)];

    private static async Task<OperacaoDeParcelas> Atribuir(
        HttpClient cliente, FiltrosDoLote filtros, string nome, params JsonElement[] itens)
    {
        var pedido = PedidoDeVisibilidade("atribuir", filtros, itens);
        pedido = nome == "Você" ? pedido with { ResponsavelId = Você } : pedido with { Nome = nome };
        using var resposta = await cliente.PostAsJsonAsync(RotaDoLote + "/previa", pedido);
        resposta.EnsureSuccessStatusCode();
        var previa = (await resposta.Content.ReadFromJsonAsync<PreviaDoLote>())!;
        return await Gravar(cliente, new(Guid.NewGuid(), previa.NesteMes.Referencia, previa.ExigeConfirmacao));
    }

    [Fact(DisplayName = "07.4 S2 ocultar Pix retira o gasto do seu total e da pessoa sem alterar a fatura")]
    public async Task OcultarPixSemMudarTotalDaFatura()
    {
        await using var host = Host(servicos =>
        {
            SessaoDeTeste.EntrarComoAdm(servicos);
            servicos.AddSingleton<TimeProvider>(new RelogioEmDezembro());
        });
        using var cliente = host.CreateClient();
        await Importar(cliente);
        // A fatura do teste vence em dezembro, e a tela é a das compras e dos gastos de novembro.
        using var gravado = await cliente.PostAsJsonAsync("/api/pix-e-outros",
            new { id = Guid.NewGuid(), descricao = "Conserto", data = "2026-11-20", valorCentavos = 2500, tipo = "compra-do-mes", responsavelId = Você });
        gravado.EnsureSuccessStatusCode();
        var fatura = await Consultar(cliente);
        var pix = fatura.GetProperty("pixEOutros");
        Assert.Equal("25.00", Decimal(pix.GetProperty("total")));
        var resultado = await AplicarVisibilidade(cliente, "ocultar", new(null, null, null, null, "pix-e-outros"),
            pix.GetProperty("lancamentos")[0]);
        Assert.Equal("150.00", resultado.Fatura.Total?.Decimal);
        Assert.Equal("0.00", resultado.Fatura.PixEOutros?.Total.Decimal);
        Assert.Null(Assert.Single(resultado.Fatura.TotaisPorResponsavel!).PixEOutros);
    }

    private sealed class RelogioEmDezembro : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private static PedidoDePrevia PedidoDeVisibilidade(string acao, FiltrosDoLote filtros, params JsonElement[] itens) => new(
        [.. itens.Select(item => new ItemSelecionado(item.GetProperty("id").GetGuid(),
            item.GetProperty("selecao").Deserialize<EstadoNaSelecao>(JsonSerializerOptions.Web)!))], acao, filtros);

    private static async Task<OperacaoDeParcelas> AplicarVisibilidade(
        HttpClient cliente, string acao, FiltrosDoLote filtros, params JsonElement[] itens)
    {
        using var resposta = await cliente.PostAsJsonAsync(RotaDoLote + "/previa", PedidoDeVisibilidade(acao, filtros, itens));
        resposta.EnsureSuccessStatusCode();
        var previa = (await resposta.Content.ReadFromJsonAsync<PreviaDoLote>())!;
        return await Gravar(cliente, new(Guid.NewGuid(), previa.NesteMes.Referencia, false));
    }

    private static PedidoDePrevia Pedido(JsonElement fatura, FiltrosDoLote filtros) => new(
        [.. Linhas(fatura).Select(item => new ItemSelecionado(item.GetProperty("id").GetGuid(),
            item.GetProperty("selecao").Deserialize<EstadoNaSelecao>(JsonSerializerOptions.Web)!))],
        "atribuir", filtros, Nome: "Ana");

    private static async Task<PreviaDoLote> Preparar(HttpClient cliente, JsonElement fatura, FiltrosDoLote filtros)
    {
        using var resposta = await cliente.PostAsJsonAsync(RotaDoLote + "/previa", Pedido(fatura, filtros));
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<PreviaDoLote>())!;
    }

    private static async Task<OperacaoDeParcelas> Gravar(HttpClient cliente, ConfirmacaoDoLote comando)
    {
        using var resposta = await cliente.PostAsJsonAsync(RotaDoLote, comando);
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<OperacaoDeParcelas>())!;
    }
}
