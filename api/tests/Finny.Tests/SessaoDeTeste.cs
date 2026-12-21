using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Finny.Tests;

/// <summary>Abre as rotas privadas para as suítes que testam outras regras. O login tem a própria suíte.</summary>
internal static class SessaoDeTeste
{
    public static void EntrarComoAdm(this IServiceCollection services)
    {
        services.EntrarComTokenReal();
        services.RemoveAll<IAntiforgery>();
        services.AddSingleton<IAntiforgery, SemAntifalsificacao>();
    }

    /// <summary>Entra como ADM e mantém a proteção antifalsificação do servidor.</summary>
    public static void EntrarComTokenReal(this IServiceCollection services)
    {
        services.PostConfigure<AuthenticationOptions>(opcoes => opcoes.SchemeMap["Finny"].HandlerType = typeof(Adm));
        services.AddTransient<Adm>();
    }

    private sealed class Adm(IOptionsMonitor<AuthenticationSchemeOptions> opcoes, ILoggerFactory logger, UrlEncoder codificador)
        : AuthenticationHandler<AuthenticationSchemeOptions>(opcoes, logger, codificador)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(AuthenticateResult.Success(
            new(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "adm")], Scheme.Name)), Scheme.Name)));
    }

    private sealed class SemAntifalsificacao : IAntiforgery
    {
        private static readonly AntiforgeryTokenSet Token = new("teste", "teste", "teste", "teste");
        public AntiforgeryTokenSet GetAndStoreTokens(HttpContext http) => Token;
        public AntiforgeryTokenSet GetTokens(HttpContext http) => Token;
        public Task<bool> IsRequestValidAsync(HttpContext http) => Task.FromResult(true);
        public Task ValidateRequestAsync(HttpContext http) => Task.CompletedTask;
        public void SetCookieTokenAndHeader(HttpContext http) { }
    }
}
