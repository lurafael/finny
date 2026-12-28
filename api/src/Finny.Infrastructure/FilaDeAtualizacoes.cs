using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Finny.Infrastructure;

/// <summary>
/// A vez é uma transação própria, aberta enquanto a Pluggy responde. As gravações usam outra fila, então editar continua
/// possível durante a atualização.
/// </summary>
public sealed class FilaDeAtualizacoes(IServiceScopeFactory escopos) : IFilaDeAtualizacoes
{
    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromMinutes(5);

    private static string Fila(ContaId conta) => $"atualizacao:{conta.Valor}";

    public async Task<IVezDeAtualizar> EntrarAsync(ContaId conta, CancellationToken cancelamento)
    {
        var escopo = escopos.CreateAsyncScope();
        try
        {
            var banco = escopo.ServiceProvider.GetRequiredService<BancoFinny>();
            banco.Database.SetCommandTimeout(EsperaMaxima);
            var antes = await UltimaTentativaAsync(banco, conta, cancelamento);
            var transacao = await banco.EntrarNaFilaAsync(Fila(conta), cancelamento);
            var agora = await UltimaTentativaAsync(banco, conta, cancelamento);
            return new Vez(escopo, transacao, agora != antes);
        }
        catch
        {
            await escopo.DisposeAsync();
            throw;
        }
    }

    public async Task<bool> OcupadaAsync(ContaId conta, CancellationToken cancelamento)
    {
        await using var escopo = escopos.CreateAsyncScope();
        // A trava compartilhada só é negada a quem chega durante uma atualização, e termina junto com esta consulta.
        return !await escopo.ServiceProvider.GetRequiredService<BancoFinny>().Database.SqlQuery<bool>(
            $"SELECT pg_try_advisory_xact_lock_shared(hashtextextended({Fila(conta)}, 0)) AS \"Value\"").SingleAsync(cancelamento);
    }

    private static Task<DateTimeOffset?> UltimaTentativaAsync(BancoFinny banco, ContaId conta, CancellationToken cancelamento) =>
        banco.Contas.Where(item => item.Id == conta.Valor).Select(item => item.UltimaTentativa).SingleOrDefaultAsync(cancelamento);

    private sealed class Vez(AsyncServiceScope escopo, IDbContextTransaction transacao, bool jaAtualizada) : IVezDeAtualizar
    {
        public bool JaAtualizada => jaAtualizada;

        public async ValueTask DisposeAsync()
        {
            await transacao.DisposeAsync();
            await escopo.DisposeAsync();
        }
    }
}
