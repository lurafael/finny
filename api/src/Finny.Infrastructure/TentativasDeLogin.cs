using Finny.Application;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

public enum EstadoDaTentativa { Aberta, NoGoogle, Autorizada, Recusada, Falhou, Cancelada, Concluida }

/// <summary>
/// As tentativas de entrar em andamento. Cada transição é uma única gravação condicionada ao estado anterior e ao vínculo do
/// navegador, então dois servidores não concluem a mesma tentativa.
/// </summary>
public sealed class TentativasDeLogin(BancoFinny banco, TimeProvider relogio)
{
    private static readonly EstadoDaTentativa[] EmAndamento =
        [EstadoDaTentativa.Aberta, EstadoDaTentativa.NoGoogle, EstadoDaTentativa.Autorizada];

    private long Agora => relogio.GetUtcNow().ToUnixTimeMilliseconds();

    /// <summary>Diz se o navegador já tem uma tentativa em andamento. As vencidas saem antes.</summary>
    public async Task<bool> TemVinculoAsync(string vinculo, CancellationToken cancelamento)
    {
        var agora = Agora;
        await banco.Tentativas.Where(item => item.ExpiraEm <= agora).ExecuteDeleteAsync(cancelamento);
        return await banco.Tentativas.AnyAsync(item => item.Vinculo == vinculo, cancelamento);
    }

    public async Task GuardarAsync(string id, string vinculo, DateTimeOffset expiraEm, CancellationToken cancelamento)
    {
        banco.Tentativas.Add(new() { Id = id, Vinculo = vinculo, ExpiraEm = expiraEm.ToUnixTimeMilliseconds() });
        await banco.SaveChangesAsync(cancelamento);
    }

    public async Task<bool> MudarAsync(string id, string? vinculo, EstadoDaTentativa novo, ContaDoGoogle? conta,
        EstadoDaTentativa[] anteriores, CancellationToken cancelamento)
    {
        var agora = Agora;
        return await banco.Tentativas
            .Where(item => item.Id == id && item.Vinculo == vinculo && item.ExpiraEm > agora && anteriores.Contains(item.Estado))
            .ExecuteUpdateAsync(item => item.SetProperty(tentativa => tentativa.Estado, novo)
                .SetProperty(tentativa => tentativa.Sub, tentativa => tentativa.Sub ?? (conta == null ? null : conta.Sub))
                .SetProperty(tentativa => tentativa.Email, tentativa => tentativa.Email ?? (conta == null ? null : conta.EmailVerificado)),
                cancelamento) > 0;
    }

    /// <summary>Uma tentativa que venceu no meio do caminho vale como falha.</summary>
    public async Task<(EstadoDaTentativa Estado, ContaDoGoogle? Conta)?> ObterAsync(
        string id, string? vinculo, CancellationToken cancelamento)
    {
        var tentativa = await banco.Tentativas.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id && item.Vinculo == vinculo, cancelamento);
        if (tentativa is null) return null;
        var venceu = tentativa.ExpiraEm <= Agora && EmAndamento.Contains(tentativa.Estado);
        return (venceu ? EstadoDaTentativa.Falhou : tentativa.Estado,
            tentativa.Sub is null ? null : new(tentativa.Sub, tentativa.Email));
    }
}

internal sealed class TentativaPersistida
{
    public string Id { get; set; } = "";
    /// <summary>O cookie do navegador que abriu a tentativa. Só ele a consulta ou conclui.</summary>
    public string Vinculo { get; set; } = "";
    public EstadoDaTentativa Estado { get; set; }
    /// <summary>Milissegundos Unix.</summary>
    public long ExpiraEm { get; set; }
    /// <summary>A conta que o Google confirmou.</summary>
    public string? Sub { get; set; }
    public string? Email { get; set; }
}
