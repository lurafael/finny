using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace Finny.Tests;

/// <summary>Spec 09 · S4a. O login passa de um servidor para outro. Os casos levam o número do critério.</summary>
public sealed partial class LoginGoogleApiTests
{
    [Fact(DisplayName = "33 o login começa em um servidor, volta do Google em outro e a sessão vale nos dois")]
    public async Task EntrarEntreServidores()
    {
        var cookies = new CookieContainer();
        await using var outro = Host();
        using var la = NavegadorCom(outro, cookies);
        (string Id, Uri Desafio) tentativa;
        await using (var um = Host())
        {
            using var aqui = NavegadorCom(um, cookies);
            tentativa = await AbrirNoGoogle(aqui);
        }
        // O primeiro servidor já desligou.
        (await la.GetAsync(google.Autorizar(tentativa.Desafio, Adm))).Dispose();
        Assert.Equal("autorizada", await Estado(la, tentativa.Id));
        using (var conclusao = await Escrever(la, $"/api/auth/tentativas/{tentativa.Id}/concluir"))
            Assert.Equal(HttpStatusCode.NoContent, conclusao.StatusCode);

        await using var novo = Host();
        using var depois = NavegadorCom(novo, cookies);
        using var fatura = await depois.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.OK, fatura.StatusCode);
        // O token antifalsificação de um servidor também vale no outro.
        using var escrita = await Escrever(depois, "/api/pluggy/atualizacoes");
        Assert.Equal(HttpStatusCode.OK, escrita.StatusCode);
        using var saida = await Escrever(la, "/api/auth/sair");
        Assert.Equal("ausente", (await Sessao(depois)).GetProperty("estado").GetString());
    }

    [Fact(DisplayName = "33 a mesma tentativa concluída em dois servidores ao mesmo tempo abre uma sessão só")]
    public async Task ConcluirUmaVezEntreServidores()
    {
        await using var um = Host();
        await using var outro = Host();
        for (var vez = 1; vez <= 5; vez++)
        {
            var cookies = new CookieContainer();
            using var aqui = NavegadorCom(um, cookies);
            var tentativa = await AbrirNoGoogle(aqui);
            (await aqui.GetAsync(google.Autorizar(tentativa.Desafio, Adm))).Dispose();
            // Cada pedido leva os cookies de antes, para o segundo não sair já com a sessão do primeiro.
            var copia = new CookieContainer();
            copia.Add(cookies.GetCookies(new Uri("https://localhost")));
            using var la = NavegadorCom(outro, copia);
            var respostas = await Task.WhenAll(new[] { aqui, la }.Select(cliente => Escrever(cliente, $"/api/auth/tentativas/{tentativa.Id}/concluir")));
            Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.Conflict], respostas.Select(item => item.StatusCode).Order());
            Assert.Equal(vez, await ContarSessoes());
        }
    }

    [Fact(DisplayName = "30 as chaves ficam cifradas no banco, e sem o segredo elas não abrem uma sessão")]
    public async Task ProtegerChaves()
    {
        string cookie;
        await using (var host = Host())
        {
            using var navegador = Navegador(host);
            cookie = await Entrar(navegador);
            using var aberta = await navegador.GetAsync("/api/faturas/aberta");
            Assert.Equal(HttpStatusCode.OK, aberta.StatusCode);
        }
        var chave = (await banco.Escalar("SELECT xml FROM chaves_de_protecao"))!;
        Assert.Contains("chaveCifrada", chave);
        Assert.DoesNotContain("masterKey", chave);

        await using var semSegredo = Host().WithWebHostBuilder(builder =>
            builder.UseSetting("FINNY_SEGREDO_DAS_CHAVES", "outro-segredo-que-nao-abre-as-chaves"));
        using var copia = semSegredo.CreateClient(new() { BaseAddress = new("https://localhost"), HandleCookies = false });
        copia.DefaultRequestHeaders.Add("Cookie", cookie);
        using var recusada = await copia.GetAsync("/api/faturas/aberta");
        Assert.Equal(HttpStatusCode.Unauthorized, recusada.StatusCode);
    }

    [Theory(DisplayName = "30 sem a conexão ou com um segredo curto, o servidor não abre e diz o que falta")]
    [InlineData("FINNY_BANCO", " ")]
    [InlineData("FINNY_SEGREDO_DAS_CHAVES", "curto")]
    public async Task ExigirConfiguracaoDoBanco(string chave, string valor)
    {
        await using var host = Host().WithWebHostBuilder(builder => builder.UseSetting(chave, valor));
        var erro = Assert.Throws<InvalidOperationException>(() => host.CreateClient());
        Assert.Contains(chave, erro.Message);
        if (chave == "FINNY_SEGREDO_DAS_CHAVES") Assert.DoesNotContain(valor, erro.Message);
    }

    /// <summary>Dois navegadores com os mesmos cookies são o mesmo navegador, atendido por servidores diferentes.</summary>
    private static HttpClient NavegadorCom(WebApplicationFactory<Program> host, CookieContainer cookies) =>
        host.CreateDefaultClient(new Uri("https://localhost"), new CookieContainerHandler(cookies));
}
