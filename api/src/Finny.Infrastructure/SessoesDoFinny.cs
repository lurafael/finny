using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>Tickets de sessão no SQLite. Uma linha removida ou vencida deixa de autorizar chamadas.</summary>
public sealed class SessoesDoFinny(BancoFinny banco)
{
    public async Task GuardarAsync(string chave, byte[] ticket, DateTimeOffset expiraEm, DateTimeOffset agora)
    {
        var limite = agora.ToUnixTimeMilliseconds();
        await banco.Sessoes.Where(item => item.ExpiraEm <= limite || item.Chave == chave).ExecuteDeleteAsync();
        banco.Sessoes.Add(new() { Chave = chave, Ticket = ticket, ExpiraEm = expiraEm.ToUnixTimeMilliseconds() });
        await banco.SaveChangesAsync();
    }

    public Task<byte[]?> ObterAsync(string chave, DateTimeOffset agora)
    {
        var limite = agora.ToUnixTimeMilliseconds();
        return banco.Sessoes.Where(item => item.Chave == chave && item.ExpiraEm > limite)
            .Select(item => item.Ticket).SingleOrDefaultAsync();
    }

    public Task RemoverAsync(string chave) =>
        banco.Sessoes.Where(item => item.Chave == chave).ExecuteDeleteAsync();
}

internal sealed class SessaoPersistida
{
    public string Chave { get; set; } = "";
    public byte[] Ticket { get; set; } = [];
    /// <summary>Milissegundos Unix, que o SQLite compara e indexa.</summary>
    public long ExpiraEm { get; set; }
}
