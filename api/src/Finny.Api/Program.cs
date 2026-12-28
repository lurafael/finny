using Finny.Api;
using Finny.Api.Auth;
using Finny.Application;
using Finny.Domain;
using Finny.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(kestrel => kestrel.ListenLocalhost(
    builder.Configuration.GetValue("Finny:Porta", 5183), endereco => endereco.UseHttps()));
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<FalhaDaApi>();
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.None);
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(sp => new ContaLocal(new ContaId(Guid.Parse(
    sp.GetRequiredService<IConfiguration>()["Finny:Conta"] ?? "3e8226aa-9060-4d30-9001-8aa28b7c222b"))));
builder.Services.AddDbContext<BancoFinny>((sp, options) =>
{
    var configuracao = sp.GetRequiredService<IConfiguration>();
    var arquivo = configuracao["Finny:Banco"] ??
        Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "../../../dados/finny.db"));
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(arquivo))!);
    options.UseSqlite(new SqliteConnectionStringBuilder { DataSource = arquivo, ForeignKeys = true }.ToString());
});
builder.Services.AddScoped<LeiturasFatura>();
builder.Services.AddScoped<ILeiturasFatura>(sp => sp.GetRequiredService<LeiturasFatura>());
builder.Services.AddScoped<ConsultarFaturas>();
builder.Services.AddScoped<ConsultarCartoes>();
builder.Services.AddScoped<IVinculosDeCartao, VinculosDeCartao>();
builder.Services.AddScoped<ILimitesDosResponsaveis, LimitesDosResponsaveis>();
builder.Services.AddScoped<IAcessosDoResponsavel, AcessosDoResponsavel>();
builder.Services.AddScoped<ICadastroDeResponsaveis, CadastroDeResponsaveis>();
builder.Services.AddScoped<ImportarCobrancas>();
builder.Services.AddScoped<EditarParcelas>();
builder.Services.AddSingleton(sp => new AtualizacoesEmAndamento(async conta =>
{
    await using var escopo = sp.CreateAsyncScope();
    var encerramento = sp.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
    return await escopo.ServiceProvider.GetRequiredService<ImportarCobrancas>().ExecutarAsync(conta, encerramento);
}));
builder.Services.AddSingleton(sp => ConfiguracaoLocal.Ler(sp.GetRequiredService<IConfiguration>(),
    Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "../../../.env"))));
builder.Services.AddSingleton(sp => ConfiguracaoLocal.LerLogin(sp.GetRequiredService<IConfiguration>(),
    Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "../../../.env"))));
builder.Services.AddLoginGoogle(Path.GetFullPath(builder.Configuration["Finny:Chaves"] ??
    Path.Combine(builder.Environment.ContentRootPath, "../../../dados/chaves")));
builder.Services.AddSingleton<ComprovantesDoDesfazer>();
builder.Services.AddSingleton<SessaoPluggy>();
builder.Services.AddHttpClient<IOrigemCobrancas, PluggyOrigem>(http =>
{
    http.BaseAddress = new Uri("https://api.pluggy.ai");
    http.Timeout = TimeSpan.FromSeconds(20);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

var app = builder.Build();
app.UseExceptionHandler();
app.Use(async (http, proximo) =>
{
    var host = http.Request.Host.Host.ToLowerInvariant();
    if (host is not ("localhost" or "127.0.0.1" or "[::1]" or "::1"))
    {
        http.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }
    var alteracao = HttpMethods.IsPost(http.Request.Method) || HttpMethods.IsDelete(http.Request.Method);
    if (alteracao && http.Request.Headers.TryGetValue("Origin", out var origem) &&
        !string.Equals(origem, $"{http.Request.Scheme}://{http.Request.Host}", StringComparison.OrdinalIgnoreCase))
    {
        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    if (http.Request.Path.StartsWithSegments("/api")) http.Response.Headers.CacheControl = "no-store";
    await proximo(http);
});

// Os arquivos da interface são públicos e vêm antes da autorização.
var dist = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "../../../web/dist"));
if (Directory.Exists(dist))
{
    var arquivos = new PhysicalFileProvider(dist);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = arquivos });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = arquivos });
}

// Abrir ou recarregar uma tela da interface pelo endereço também entrega a página pública.
if (Directory.Exists(dist))
    app.MapFallbackToFile("/configuracoes", "index.html", new StaticFileOptions { FileProvider = new PhysicalFileProvider(dist) })
        .AllowAnonymous();

app.UseAuthentication();
app.UseAuthorization();
app.UseProtecaoDasEscritas();
app.MapControllers();
app.MapOpenApi().AllowAnonymous();

await using (var escopo = app.Services.CreateAsyncScope())
{
    await escopo.ServiceProvider.GetRequiredService<BancoFinny>().Database.MigrateAsync();
}

if (!app.Services.GetRequiredService<ConfiguracaoDoLogin>().Completa)
    app.Logger.LogWarning("O login com Google não está configurado. As rotas privadas ficam fechadas.");

await app.RunAsync();

public partial class Program;
