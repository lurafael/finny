using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Finny.Infrastructure;

public static class PreparoDoBanco
{
    /// <summary>Um servidor por vez cria as tabelas e a primeira chave. O segundo encontra as duas prontas.</summary>
    public static async Task PrepararBancoAsync(this IServiceProvider servicos, Action criarPrimeiraChave)
    {
        await using var daFila = servicos.CreateAsyncScope();
        await using var vez = await daFila.ServiceProvider.GetRequiredService<BancoFinny>()
            .EntrarNaFilaAsync("preparo", CancellationToken.None);
        await using (var escopo = servicos.CreateAsyncScope())
            await escopo.ServiceProvider.GetRequiredService<BancoFinny>().Database.MigrateAsync();
        criarPrimeiraChave();
    }
}
