using System.Collections.Concurrent;
using Finny.Domain;

namespace Finny.Application;

/// <summary>Quem pede durante uma atualização deste servidor espera a mesma. Entre servidores, vale a <see cref="IFilaDeAtualizacoes"/>.</summary>
public sealed class AtualizacoesEmAndamento(Func<ContaId, Task<FaturaAberta>> importar)
{
    private readonly ConcurrentDictionary<ContaId, Lazy<Task<FaturaAberta>>> atualizacoes = new();

    public Task<FaturaAberta> AtualizarAsync(ContaId conta, CancellationToken cancelamentoDaEspera)
    {
        var operacao = atualizacoes.GetOrAdd(conta, chave => new Lazy<Task<FaturaAberta>>(() => ExecutarAsync(chave)));
        return operacao.Value.WaitAsync(cancelamentoDaEspera);
    }

    private async Task<FaturaAberta> ExecutarAsync(ContaId conta)
    {
        try
        {
            return await importar(conta);
        }
        finally
        {
            atualizacoes.TryRemove(conta, out _);
        }
    }
}
