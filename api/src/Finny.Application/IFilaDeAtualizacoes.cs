using Finny.Domain;

namespace Finny.Application;

/// <summary>Uma atualização da Pluggy por vez em cada conta, também entre servidores diferentes.</summary>
public interface IFilaDeAtualizacoes
{
    /// <summary>Espera a vez. A próxima atualização só começa quando ela for descartada.</summary>
    Task<IVezDeAtualizar> EntrarAsync(ContaId conta, CancellationToken cancelamento);
    Task<bool> OcupadaAsync(ContaId conta, CancellationToken cancelamento);
}

public interface IVezDeAtualizar : IAsyncDisposable
{
    /// <summary>Outra atualização terminou durante a espera, e os dados dela servem para quem esperou.</summary>
    bool JaAtualizada { get; }
}
