namespace Finny.Api.Auth;

internal sealed record ConfiguracaoDoLogin(
    string? ClientId, string? ClientSecret, string? SubDaAdm, TimeSpan PrazoDaTentativa, TimeSpan PrazoDaSessao)
{
    public bool Completa => !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret) && !string.IsNullOrWhiteSpace(SubDaAdm);

    /// <summary>A ADM é só o <c>sub</c> configurado antes do primeiro login. Nome e e-mail não contam.</summary>
    public bool EhAdm(string? sub) =>
        !string.IsNullOrWhiteSpace(SubDaAdm) && string.Equals(sub, SubDaAdm, StringComparison.Ordinal);
}
