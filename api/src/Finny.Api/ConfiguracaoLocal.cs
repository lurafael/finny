using Finny.Api.Auth;
using Finny.Infrastructure;

namespace Finny.Api;

/// <summary>Onde ficam os dados e o segredo que cifra as chaves da sessão. O segredo nunca vai para o banco.</summary>
internal sealed record ConfiguracaoDoBanco(string Conexao, string SegredoDasChaves);

internal static class ConfiguracaoLocal
{
    public static ConfiguracaoPluggy Ler(IConfiguration configuracao, string arquivo)
    {
        var obter = Leitor(configuracao, arquivo,
            "PLUGGY_CLIENT_ID", "PLUGGY_CLIENT_SECRET", "PLUGGY_ITEM_IDS", "PLUGGY_ITEM_ID");
        var itens = obter("PLUGGY_ITEM_IDS");
        if (string.IsNullOrWhiteSpace(itens)) itens = obter("PLUGGY_ITEM_ID");
        var conexoes = (itens ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();
        return new(obter("PLUGGY_CLIENT_ID"), obter("PLUGGY_CLIENT_SECRET"), conexoes);
    }

    public static ConfiguracaoDoLogin LerLogin(IConfiguration configuracao, string arquivo)
    {
        var obter = Leitor(configuracao, arquivo, "GOOGLE_CLIENT_ID", "GOOGLE_CLIENT_SECRET", "GOOGLE_ADM_SUB");
        return new(obter("GOOGLE_CLIENT_ID"), obter("GOOGLE_CLIENT_SECRET"), obter("GOOGLE_ADM_SUB"),
            configuracao.GetValue("Finny:PrazoDaTentativa", TimeSpan.FromMinutes(5)),
            configuracao.GetValue("Finny:PrazoDaSessao", TimeSpan.FromHours(8)));
    }

    public static ConfiguracaoDoBanco LerBanco(IConfiguration configuracao, string arquivo)
    {
        var conexao = LerConexao(configuracao, arquivo);
        if (Leitor(configuracao, arquivo, "FINNY_SEGREDO_DAS_CHAVES")("FINNY_SEGREDO_DAS_CHAVES") is not { Length: >= 32 } segredo)
            throw new InvalidOperationException("Informe em FINNY_SEGREDO_DAS_CHAVES um segredo com 32 caracteres ou mais.");
        return new(conexao, segredo);
    }

    public static string LerConexao(IConfiguration configuracao, string arquivo) =>
        Leitor(configuracao, arquivo, "FINNY_BANCO")("FINNY_BANCO") is { } conexao && !string.IsNullOrWhiteSpace(conexao)
            ? ConexaoDoBanco.Ler(conexao)
            : throw new InvalidOperationException(
                $"Informe em FINNY_BANCO, no arquivo {Path.GetFileName(arquivo)}, a conexão com o Postgres. O .env.example mostra como.");

    private static Func<string, string?> Leitor(IConfiguration configuracao, string arquivo, params string[] chaves)
    {
        var local = new Dictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(arquivo))
        {
            foreach (var linha in File.ReadLines(arquivo))
            {
                var separador = linha.IndexOf('=');
                if (separador <= 0 || linha.TrimStart().StartsWith('#')) continue;
                var chave = linha[..separador].Trim();
                if (!chaves.Contains(chave, StringComparer.Ordinal)) continue;
                local[chave] = linha[(separador + 1)..].Trim().Trim('"', '\'');
            }
        }
        return chave => configuracao[chave] ?? local.GetValueOrDefault(chave);
    }
}
