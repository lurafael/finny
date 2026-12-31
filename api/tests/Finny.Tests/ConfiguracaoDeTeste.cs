using System.Runtime.CompilerServices;

namespace Finny.Tests;

/// <summary>Sem conexão configurada e com a ADM de <see cref="SessaoDeTeste"/>, para o resultado não depender do <c>.env</c> de cada máquina.</summary>
internal static class ConfiguracaoDeTeste
{
    [ModuleInitializer]
    internal static void IgnorarConexoesLocais()
    {
        Environment.SetEnvironmentVariable("PLUGGY_ITEM_IDS", " ");
        Environment.SetEnvironmentVariable("PLUGGY_ITEM_ID", " ");
        Environment.SetEnvironmentVariable("GOOGLE_ADM_SUB", "adm");
        // Cada teste informa o próprio banco. Sem isso, a API recusa abrir em vez de usar o do .env.
        Environment.SetEnvironmentVariable("FINNY_BANCO", " ");
        Environment.SetEnvironmentVariable("FINNY_SEGREDO_DAS_CHAVES", "segredo-ficticio-usado-so-nos-testes");
    }
}
