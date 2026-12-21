using System.Security.Cryptography;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Finny.Api.Auth;

/// <summary>Adapta as sessões do SQLite ao contrato de tickets do ASP.NET Core.</summary>
internal sealed class TicketsNoBanco(IServiceScopeFactory escopos, TimeProvider relogio) : ITicketStore
{
    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var chave = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await RenewAsync(chave, ticket);
        return chave;
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket) => Usar(sessoes => sessoes.GuardarAsync(
        key, TicketSerializer.Default.Serialize(ticket), ticket.Properties.ExpiresUtc!.Value, relogio.GetUtcNow()));

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        byte[]? ticket = null;
        await Usar(async sessoes => ticket = await sessoes.ObterAsync(key, relogio.GetUtcNow()));
        return ticket is null ? null : TicketSerializer.Default.Deserialize(ticket);
    }

    public Task RemoveAsync(string key) => Usar(sessoes => sessoes.RemoverAsync(key));

    private async Task Usar(Func<SessoesDoFinny, Task> operacao)
    {
        await using var escopo = escopos.CreateAsyncScope();
        await operacao(escopo.ServiceProvider.GetRequiredService<SessoesDoFinny>());
    }
}
