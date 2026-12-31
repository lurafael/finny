using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Finny.Infrastructure;

public static class ConexaoDoBanco
{
    /// <summary>
    /// Aceita o endereço <c>postgresql://</c>, como o Neon mostra, ou o formato do .NET. Fora deste computador, a conexão é
    /// sempre cifrada e confere o certificado do servidor.
    /// </summary>
    public static string Ler(string texto)
    {
        NpgsqlConnectionStringBuilder conexao;
        try
        {
            conexao = Uri.TryCreate(texto, UriKind.Absolute, out var endereco) && endereco.Scheme is "postgres" or "postgresql"
                ? DoEndereco(new Uri(texto)) : new(texto);
        }
        catch (Exception erro) when (erro is ArgumentException or FormatException)
        {
            // A mensagem original pode repetir a senha.
            throw new InvalidOperationException("A conexão em FINNY_BANCO não está em um formato conhecido. Copie de novo o texto inteiro.");
        }
        if (string.IsNullOrWhiteSpace(conexao.Host)) throw new InvalidOperationException("A conexão em FINNY_BANCO não diz o servidor.");
        if (conexao.Host is not ("localhost" or "127.0.0.1" or "::1")) conexao.SslMode = SslMode.VerifyFull;
        return conexao.ToString();
    }

    private static NpgsqlConnectionStringBuilder DoEndereco(Uri endereco)
    {
        var acesso = endereco.UserInfo.Split(':', 2);
        return new()
        {
            Host = endereco.Host,
            Port = endereco.Port > 0 ? endereco.Port : 5432,
            Database = Uri.UnescapeDataString(endereco.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(acesso[0]),
            Password = acesso.Length > 1 ? Uri.UnescapeDataString(acesso[1]) : null,
        };
    }
}

/// <summary>
/// O banco publicado dorme depois de alguns minutos sem uso e fecha as conexões que estavam guardadas. Depois de uma pausa, o
/// Finny abre conexões novas em vez de falhar no primeiro pedido.
/// </summary>
public sealed class ConexoesDepoisDaPausa(TimeProvider relogio) : DbConnectionInterceptor
{
    private static readonly TimeSpan Pausa = TimeSpan.FromMinutes(1);
    private readonly Lock trava = new();
    private DateTimeOffset ultimoUso = relogio.GetUtcNow();

    public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
    {
        DescartarAntigas(connection);
        return result;
    }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        DescartarAntigas(connection);
        return ValueTask.FromResult(result);
    }

    private void DescartarAntigas(DbConnection conexao)
    {
        lock (trava)
        {
            var agora = relogio.GetUtcNow();
            if (agora - ultimoUso > Pausa) NpgsqlConnection.ClearPool((NpgsqlConnection)conexao);
            ultimoUso = agora;
        }
    }
}
