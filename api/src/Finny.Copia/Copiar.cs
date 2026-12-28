using Finny.Api;
using Finny.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Finny.Copia;

/// <summary>Uso: <c>dotnet run --project api/src/Finny.Copia -- dados/finny.db</c>. O destino é o <c>FINNY_BANCO</c> do <c>.env</c>.</summary>
internal static class Copiar
{
    private static async Task<int> Main(string[] argumentos)
    {
        if (argumentos is not [var arquivo])
        {
            Console.Error.WriteLine("Informe o arquivo do banco antigo.");
            return 2;
        }
        try
        {
            var destino = ConfiguracaoLocal.LerBanco(new ConfigurationBuilder().AddEnvironmentVariables().Build(), Path.GetFullPath(".env"));
            await using var novo = new BancoFinny(new DbContextOptionsBuilder<BancoFinny>().UseNpgsql(destino.Conexao).Options);
            var resultado = await CopiaDosDados.ExecutarAsync(arquivo, novo, CancellationToken.None);
            foreach (var (tabela, linhas) in resultado.LinhasPorTabela) Console.WriteLine($"{tabela}: {linhas}");
            Console.WriteLine($"Cópia conferida. Os totais de {resultado.MesesConferidos} meses são iguais nos dois bancos.");
            return 0;
        }
        catch (Exception erro)
        {
            Console.Error.WriteLine($"Nada foi copiado. {erro.GetBaseException().Message}");
            return 1;
        }
    }
}
