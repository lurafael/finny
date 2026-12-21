using Microsoft.AspNetCore.Diagnostics;

namespace Finny.Api;

internal sealed class FalhaDaApi(ILogger<FalhaDaApi> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext http, Exception exception, CancellationToken cancelamento)
    {
        var correlacao = http.TraceIdentifier;
        logger.LogError("Falha interna na operação do Finny. Correlacao={Correlacao}", correlacao);
        await Results.Problem(statusCode: StatusCodes.Status500InternalServerError,
            title: "Não deu para concluir a operação.",
            extensions: new Dictionary<string, object?> { ["traceId"] = correlacao }).ExecuteAsync(http);
        return true;
    }
}
