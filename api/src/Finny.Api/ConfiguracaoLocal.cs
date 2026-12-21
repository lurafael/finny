using Finny.Infrastructure;

namespace Finny.Api;

internal static class ConfiguracaoLocal
{
    public static ConfiguracaoPluggy Ler(IConfiguration configuracao, string arquivo)
    {
        var local = new Dictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(arquivo))
        {
            foreach (var linha in File.ReadLines(arquivo))
            {
                var separador = linha.IndexOf('=');
                if (separador <= 0 || linha.TrimStart().StartsWith('#')) continue;
                var chave = linha[..separador].Trim();
                if (chave is not ("PLUGGY_CLIENT_ID" or "PLUGGY_CLIENT_SECRET" or "PLUGGY_ITEM_IDS" or "PLUGGY_ITEM_ID")) continue;
                local[chave] = linha[(separador + 1)..].Trim().Trim('"', '\'');
            }
        }
        string? Obter(string chave) => configuracao[chave] ?? local.GetValueOrDefault(chave);
        var itens = Obter("PLUGGY_ITEM_IDS");
        if (string.IsNullOrWhiteSpace(itens)) itens = Obter("PLUGGY_ITEM_ID");
        var conexoes = (itens ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal).ToArray();
        return new(Obter("PLUGGY_CLIENT_ID"), Obter("PLUGGY_CLIENT_SECRET"), conexoes);
    }
}
