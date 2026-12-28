using System.Security.Claims;
using Finny.Application;
using Finny.Domain;

namespace Finny.Api.Auth;

/// <summary>O que a sessão pode ver. A ADM vê tudo. As outras contas veem só os <c>Responsaveis</c> liberados.</summary>
internal sealed record Alcance(bool EhAdm, IReadOnlyList<Responsavel> Responsaveis)
{
    /// <summary>Como a ADM aparece para as outras contas, que a leriam como elas mesmas em Você (AD-104).</summary>
    private const string NomeDaAdm = "Lucas";

    public string Papel => EhAdm ? "adm" : Responsaveis.Count > 0 ? "convidada" : "semAcesso";

    /// <summary>De quem são os cartões liberados. Nulo para a ADM e para quem não tem acesso.</summary>
    public string? Nome => Papel == "convidada"
        ? string.Join(" e ", Responsaveis.Select(item => item.Id == Responsavel.Voce.Id ? NomeDaAdm : item.Nome)) : null;
}

/// <summary>Lê a liberação do banco em cada chamada. Assim, tirar um acesso vale também para uma sessão aberta.</summary>
internal sealed class AlcanceDaSessao(ConfiguracaoDoLogin login, ContaLocal conta, IAcessosDoResponsavel acessos)
{
    public const string Email = "email";

    public async Task<Alcance> LerAsync(ClaimsPrincipal sessao, CancellationToken cancelamento)
    {
        var sub = sessao.FindFirst("sub")?.Value;
        if (login.EhAdm(sub)) return new(true, []);
        return new(false, sub is null ? [] : await acessos.AlcancadosAsync(
            conta.Id, new(sub, sessao.FindFirst(Email)?.Value), cancelamento));
    }
}
