using Finny.Api;
using Finny.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Finny.Copia;

/// <summary>
/// Uso, na raiz do projeto: <c>dotnet run --project api/src/Finny.Copia -- trazer dados/finny.db</c>, <c>-- guardar</c> ou
/// <c>-- voltar arquivo.zip</c>. O banco é o <c>FINNY_BANCO</c> do <c>.env.producao</c>, separado do <c>.env</c> para o Finny
/// deste computador nunca abrir o banco publicado.
/// </summary>
internal static class Copiar
{
    private static async Task<int> Main(string[] argumentos)
    {
        try
        {
            if (argumentos is not (["trazer" or "voltar", _] or ["guardar"]))
                throw new CopiaRecusada("Use trazer dados/finny.db, guardar ou voltar arquivo.zip.");
            var conexao = ConfiguracaoLocal.LerConexao(
                new ConfigurationBuilder().AddEnvironmentVariables().Build(), Path.GetFullPath(".env.producao"));
            await using var banco = new BancoFinny(new DbContextOptionsBuilder<BancoFinny>().UseNpgsql(conexao).Options);
            Console.WriteLine($"Banco: {banco.Database.GetDbConnection().DataSource}");
            switch (argumentos)
            {
                case ["trazer", var antigo]:
                    var resultado = await CopiaDosDados.ExecutarAsync(antigo, banco, CancellationToken.None);
                    Mostrar(resultado.LinhasPorTabela);
                    Console.WriteLine($"Cópia conferida. Os totais de {resultado.MesesConferidos} meses são iguais nos dois bancos.");
                    break;
                case ["guardar"]:
                    var arquivo = Path.Combine("dados", "copias", $"finny-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
                    Directory.CreateDirectory(Path.GetDirectoryName(arquivo)!);
                    Mostrar(await CopiaDeSeguranca.GuardarAsync(banco, arquivo, CancellationToken.None));
                    Console.WriteLine($"Cópia guardada em {arquivo}. Ela tem os dados da fatura sem cifra.");
                    break;
                case ["voltar", var guardado]:
                    Mostrar(await CopiaDeSeguranca.VoltarAsync(guardado, banco, CancellationToken.None));
                    Console.WriteLine("Os dados da cópia voltaram e foram conferidos.");
                    break;
            }
            return 0;
        }
        catch (Exception erro)
        {
            Console.Error.WriteLine($"Nada foi copiado. {erro.GetBaseException().Message}");
            return 1;
        }
    }

    private static void Mostrar(IReadOnlyDictionary<string, int> linhas)
    {
        foreach (var (tabela, quantidade) in linhas) Console.WriteLine($"{tabela}: {quantidade}");
    }
}
