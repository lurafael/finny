using Finny.Api.Auth;
using Finny.Infrastructure;

namespace Finny.Api;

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
