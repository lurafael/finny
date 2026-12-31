using System.Net;
using System.Net.Http.Json;
using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Finny.Tests;

/// <summary>Spec 09 · S4a. Dois servidores abertos sobre o mesmo banco. Os casos levam o número do critério.</summary>
public sealed partial class AtribuirCompraApiTests
{
    [Fact(DisplayName = "31 dois servidores gravam uma edição por vez, e a que partiu da versão antiga recebe 409")]
    public async Task DisputarEntreServidores()
    {
        await using var um = Host();
        await using var outro = Host();
        using var aqui = um.CreateClient();
        using var la = outro.CreateClient();
        await Importar(aqui);
        for (var versao = 0; versao < 5; versao++)
        {
            var mercado = Linha(await Consultar(aqui), "Mercado");
            string[] nomes = [$"Ana {versao}", $"Bia {versao}"];
            var respostas = await Task.WhenAll(
                aqui.PostAsJsonAsync(Caminho(mercado), new { versao, nome = nomes[0] }), la.PostAsJsonAsync(Caminho(mercado), new { versao, nome = nomes[1] }));
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respostas.Select(item => item.StatusCode).Order());
            var salva = nomes[Array.FindIndex(respostas, item => item.StatusCode == HttpStatusCode.OK)];
            Assert.Equal(salva, Linha(await Consultar(la), "Mercado").GetProperty("responsavel").GetString());
            // A pessoa da edição recusada não fica cadastrada.
            Assert.Equal(versao + 1, await Contar("responsaveis"));
        }
    }

    [Fact(DisplayName = "31 edições simultâneas de compras diferentes, em servidores diferentes, são todas gravadas")]
    public async Task GravarComprasDiferentes()
    {
        await using var um = Host();
        await using var outro = Host();
        using var aqui = um.CreateClient();
        using var la = outro.CreateClient();
        await Importar(aqui);
        var fatura = await Consultar(aqui);
        var respostas = await Task.WhenAll(
            aqui.PostAsJsonAsync(Caminho(Linha(fatura, "Mercado")), new { versao = 0, nome = "Ana" }),
            la.PostAsJsonAsync(Caminho(Linha(fatura, "Farmácia")), new { versao = 0, nome = "Bia" }));
        Assert.All(respostas, resposta => Assert.Equal(HttpStatusCode.OK, resposta.StatusCode));
        Assert.Equal([("Você", "0.00"), ("Ana", "100.00"), ("Bia", "50.00")], Totais(await Consultar(aqui)));
    }

    [Fact(DisplayName = "32 quem atualiza durante a atualização de outro servidor espera e recebe a mesma leitura, sem duplicar")]
    public async Task AtualizarUmPorVez()
    {
        var lenta = new OrigemQueEspera(origem);
        var parada = new OrigemQueEspera(origem);
        await using var um = Host(ComOrigem(lenta));
        await using var outro = Host(ComOrigem(parada));
        using var aqui = um.CreateClient();
        using var la = outro.CreateClient();

        var primeira = aqui.PostAsync("/api/pluggy/atualizacoes", null);
        await lenta.Comecou.Task.WaitAsync(Prazo);
        Assert.True(await outro.Services.GetRequiredService<IFilaDeAtualizacoes>().OcupadaAsync(new(ContaLocal), default));
        var segunda = la.PostAsync("/api/pluggy/atualizacoes", null);
        await Task.Delay(300);
        Assert.False(segunda.IsCompleted);
        lenta.Liberar.SetResult();

        using var antes = await primeira.WaitAsync(Prazo);
        using var depois = await segunda.WaitAsync(Prazo);
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (antes.StatusCode, depois.StatusCode));
        Assert.Equal(await antes.Content.ReadAsStringAsync(), await depois.Content.ReadAsStringAsync());
        Assert.Equal((1, 0), (lenta.Leituras, parada.Leituras));
        Assert.Equal(2, await Contar("lancamentos"));
        Assert.False(await um.Services.GetRequiredService<IFilaDeAtualizacoes>().OcupadaAsync(new(ContaLocal), default));

        // A próxima atualização não aproveita a leitura que já tinha terminado.
        parada.Liberar.SetResult();
        (await la.PostAsync("/api/pluggy/atualizacoes", null)).Dispose();
        Assert.Equal(1, parada.Leituras);
    }

    [Fact(DisplayName = "32 33 se a atualização falha em um servidor, quem esperava em outro faz a própria leitura")]
    public async Task AssumirAtualizacao()
    {
        var falha = new OrigemQueEspera(origem);
        await using var um = Host(ComOrigem(falha));
        await using var outro = Host();
        using var aqui = um.CreateClient();
        using var la = outro.CreateClient();
        var primeira = aqui.PostAsync("/api/pluggy/atualizacoes", null);
        await falha.Comecou.Task.WaitAsync(Prazo);
        var segunda = la.PostAsync("/api/pluggy/atualizacoes", null);
        falha.Liberar.SetException(new InvalidOperationException("falha simulada"));

        using var perdida = await primeira.WaitAsync(Prazo);
        using var assumida = await segunda.WaitAsync(Prazo);
        Assert.Equal((HttpStatusCode.InternalServerError, HttpStatusCode.OK), (perdida.StatusCode, assumida.StatusCode));
        Assert.Equal(2, await Contar("lancamentos"));
    }

    [Fact(DisplayName = "33 a conexão que cai no meio da atualização libera a vez para o outro servidor")]
    public async Task LiberarVezDoServidorQueCaiu()
    {
        var lenta = new OrigemQueEspera(origem);
        await using var um = Host(ComOrigem(lenta));
        await using var outro = Host();
        using var aqui = um.CreateClient();
        using var la = outro.CreateClient();
        var interrompida = aqui.PostAsync("/api/pluggy/atualizacoes", null);
        await lenta.Comecou.Task.WaitAsync(Prazo);
        await banco.Executar("""
            SELECT pg_terminate_backend(pid) FROM pg_stat_activity
            WHERE datname = current_database() AND pid <> pg_backend_pid() AND state = 'idle in transaction'
            """);
        using var assumida = await la.PostAsync("/api/pluggy/atualizacoes", null).WaitAsync(Prazo);
        Assert.Equal(HttpStatusCode.OK, assumida.StatusCode);
        lenta.Liberar.SetResult();
        (await interrompida.WaitAsync(Prazo)).Dispose();
        Assert.Equal(2, await Contar("lancamentos"));
    }

    [Fact(DisplayName = "30 dois servidores que abrem juntos um banco vazio criam as tabelas e uma chave só")]
    public async Task PrepararBancoVazio()
    {
        await banco.Executar("DROP SCHEMA public CASCADE; CREATE SCHEMA public");
        await using var um = Host();
        await using var outro = Host();
        var clientes = await Task.WhenAll(Task.Run(() => um.CreateClient()), Task.Run(() => outro.CreateClient()));
        Assert.Equal(1, await Contar("chaves_de_protecao"));
        foreach (var cliente in clientes)
        {
            Assert.Equal("primeiraLeitura", (await Consultar(cliente)).GetProperty("situacao").GetString());
            cliente.Dispose();
        }
    }

    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(20);

    private static Action<IServiceCollection> ComOrigem(IOrigemCobrancas origem) => services =>
    {
        SessaoDeTeste.EntrarComoAdm(services);
        services.RemoveAll<IOrigemCobrancas>();
        services.AddSingleton(origem);
    };

    /// <summary>Avisa que a leitura começou e só responde quando o teste libera.</summary>
    private sealed class OrigemQueEspera(IOrigemCobrancas origem) : IOrigemCobrancas
    {
        public TaskCompletionSource Comecou { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Liberar { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Leituras;

        public async Task<LeituraBancaria> LerAsync(CancellationToken cancelamento)
        {
            Interlocked.Increment(ref Leituras);
            Comecou.TrySetResult();
            await Liberar.Task.WaitAsync(cancelamento);
            return await new OrigemComPrevisao(origem).LerAsync(cancelamento);
        }
    }
}
