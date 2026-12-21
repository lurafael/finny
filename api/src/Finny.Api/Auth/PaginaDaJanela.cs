namespace Finny.Api.Auth;

/// <summary>Página final da janela do Google. Não informa o resultado: a aba o consulta na API.</summary>
internal static class PaginaDaJanela
{
    private const string Html = """
        <!doctype html>
        <html lang="pt-BR">
        <head><meta charset="utf-8"><title>Finny</title></head>
        <body><p>Volte para o Finny. Você já pode fechar esta janela.</p><script>window.close()</script></body>
        </html>
        """;

    public static Task EscreverAsync(HttpContext http)
    {
        http.Response.Headers.CacheControl = "no-store";
        return Results.Content(Html, "text/html; charset=utf-8").ExecuteAsync(http);
    }
}
