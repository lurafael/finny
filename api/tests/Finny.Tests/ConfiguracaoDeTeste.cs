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
    }
}
