using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>
/// Entrega as leituras fictícias como a Pluggy as entrega, sem o mês decidido. O mês escrito no teste vira a previsão do
/// banco ou, quando a cobrança tem fatura, o vencimento dela.
/// </summary>
internal sealed class OrigemComPrevisao(IOrigemCobrancas origem) : IOrigemCobrancas
{
    public async Task<LeituraBancaria> LerAsync(CancellationToken cancelamento)
    {
        var leitura = await origem.LerAsync(cancelamento);
        return leitura with
        {
            Cobrancas = [.. leitura.Cobrancas.Select(item => item with { Mes = null,
                MesPrevisto = item.MesPrevisto ?? (item.FaturaOficial is null ? item.Mes : null) })],
            Faturas = [.. leitura.Faturas, .. leitura.Cobrancas.Where(item => item is { FaturaOficial: not null, Mes: not null })
                .DistinctBy(item => (item.Conexao, item.FaturaOficial))
                .Select(item => new FaturaFechada(item.Conexao, item.Credito, item.FaturaOficial!, DateOnly.Parse(item.Mes + "-10"), null, null))],
        };
    }
}
