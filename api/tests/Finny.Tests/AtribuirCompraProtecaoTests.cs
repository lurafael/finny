using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Finny.Tests;

public sealed partial class AtribuirCompraApiTests
{
    [Fact(DisplayName = "ATR-03 mantém a atribuição quando o banco troca a referência e atualiza a compra")]
    public async Task PreservarNaReimportacao()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        var antes = Linha(await Consultar(cliente), "Mercado");
        await Atribuir(cliente, antes, Ana);

        // A referência nova é a mesma ocorrência, e a mudança seguinte altera dados bancários dela.
        var trocada = origem.Cobrancas[0] with { Referencia = "mercado-confirmado" };
        origem.Cobrancas = [trocada, origem.Cobrancas[1]];
        await Importar(cliente);
        origem.Cobrancas = [trocada with { Descricao = "Mercado Central", Centavos = 11000 }, origem.Cobrancas[1]];
        await Importar(cliente);

        var fatura = await Consultar(cliente);
        var depois = Linha(fatura, "Mercado Central");
        Assert.Equal(antes.GetProperty("id").GetGuid(), depois.GetProperty("id").GetGuid());
        Assert.Equal("Ana", depois.GetProperty("responsavel").GetString());
        Assert.Equal([("Você", "50.00"), ("Ana", "110.00")], Totais(fatura));
    }

    [Fact(DisplayName = "ATR-03 mantém a atribuição quando a leitura do banco vem sem a compra")]
    public async Task PreservarNaLeituraParcial()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        await Atribuir(cliente, Linha(await Consultar(cliente), "Mercado"), Ana);
        origem.Cobrancas = [origem.Cobrancas[1]];
        origem.Completa = false;
        await Importar(cliente);
        Assert.Equal([("Você", "50.00"), ("Ana", "100.00")], Totais(await Consultar(cliente)));
    }

    [Fact(DisplayName = "ATR-04 sem sessão ADM responde 401 e mantém a atribuição")]
    public async Task ExigirSessao()
    {
        var mercado = await PrepararAtribuida();
        await using var fechado = Host(_ => { });
        using var visitante = Seguro(fechado);
        using var resposta = await Enviar(visitante, mercado, await Token(visitante));
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
        Assert.Empty(await resposta.Content.ReadAsByteArrayAsync());
        await ConferirQueContinuaComAna();
    }

    [Fact(DisplayName = "ATR-20 outra origem recebe 403 antes da sessão e do token, sem mudar dados")]
    public async Task RecusarOutraOrigem()
    {
        var mercado = await PrepararAtribuida();
        await using var fechado = Host(_ => { });
        using var visitante = Seguro(fechado);
        using var semSessao = await Enviar(visitante, mercado, token: null, "https://outro.exemplo");
        Assert.Equal(HttpStatusCode.Forbidden, semSessao.StatusCode);

        await using var aberto = Host(SessaoDeTeste.EntrarComTokenReal);
        using var adm = Seguro(aberto);
        using var comSessao = await Enviar(adm, mercado, await Token(adm), "https://outro.exemplo");
        Assert.Equal(HttpStatusCode.Forbidden, comSessao.StatusCode);
        await ConferirQueContinuaComAna();
    }

    [Fact(DisplayName = "ATR-21 token antifalsificação ausente ou inválido responde 400 sem mudar dados")]
    public async Task ExigirToken()
    {
        var mercado = await PrepararAtribuida();
        await using var host = Host(SessaoDeTeste.EntrarComTokenReal);
        using var adm = Seguro(host);
        var token = await Token(adm);
        using var ausente = await Enviar(adm, mercado, token: null);
        using var invalido = await Enviar(adm, mercado, "token-inventado");
        Assert.Equal(HttpStatusCode.BadRequest, ausente.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        await ConferirQueContinuaComAna();

        using var valido = await Enviar(adm, mercado, token, "https://localhost");
        Assert.Equal(HttpStatusCode.OK, valido.StatusCode);
    }

    [Fact(DisplayName = "ATR-05 IDs de outra conta ou inexistentes respondem 404 sem mudar dados")]
    public async Task IsolarConta()
    {
        var outraConta = Guid.Parse("9adfc530-38ad-408a-bd09-a936722277d2");
        var responsavelAlheio = Guid.Parse("b0000000-38ad-408a-bd09-a936722277d2");
        JsonElement alheia;
        await using (var outro = Host(conta: outraConta))
        {
            using var clienteAlheio = outro.CreateClient();
            await Importar(clienteAlheio);
            await Cadastrar(responsavelAlheio, "Bia", outraConta);
            alheia = Linha(await Consultar(clienteAlheio), "Mercado");
        }

        var mercado = await PrepararAtribuida();
        await using var host = Host();
        using var cliente = host.CreateClient();
        (string Caminho, Guid Responsavel)[] pedidos =
        [
            (Caminho(alheia), Ana), (Caminho(Guid.NewGuid()), Ana),
            (Caminho(mercado), responsavelAlheio), (Caminho(mercado), Guid.NewGuid()),
        ];
        foreach (var (caminho, responsavel) in pedidos)
        {
            using var resposta = await cliente.PostAsJsonAsync(caminho, new { versao = 1, responsavelId = responsavel });
            Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        }
        await ConferirQueContinuaComAna();
        Assert.Equal(1, await Contar("atribuicoes_lancamento"));
        Assert.DoesNotContain("Bia", (await Consultar(cliente)).GetRawText());
    }

    /// <summary>Deixa Mercado com Ana, na versão 1, e devolve a linha.</summary>
    private async Task<JsonElement> PrepararAtribuida()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Ana, "Ana");
        return Linha(await Atribuir(cliente, Linha(await Consultar(cliente), "Mercado"), Ana), "Mercado");
    }

    private async Task ConferirQueContinuaComAna()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        var linha = Linha(await Consultar(cliente), "Mercado");
        Assert.Equal("Ana", linha.GetProperty("responsavel").GetString());
        Assert.Equal(1, Versao(linha));
    }

    private static HttpClient Seguro(WebApplicationFactory<Program> host) =>
        host.CreateClient(new() { BaseAddress = new("https://localhost") });

    private static async Task<string?> Token(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<JsonElement>("/api/auth/sessao")).GetProperty("antifalsificacao").GetString();

    /// <summary>Pede para devolver a compra a Você.</summary>
    private static async Task<HttpResponseMessage> Enviar(HttpClient cliente, JsonElement linha, string? token, string? origem = null)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, Caminho(linha))
        {
            Content = JsonContent.Create(new { versao = Versao(linha), responsavelId = Você }),
        };
        if (token is not null) pedido.Headers.Add("X-Finny-Antifalsificacao", token);
        if (origem is not null) pedido.Headers.Add("Origin", origem);
        return await cliente.SendAsync(pedido);
    }
}
