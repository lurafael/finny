using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>
/// Os meses de um gasto recorrente que já têm lançamento depois do mês editado. A ADM pode arrumar dezembro em janeiro, e
/// <b>Este e os próximos</b> muda os dois. O estado anterior fica em <see cref="OperacaoDeLancamentos"/>, como no lote.
/// </summary>
public sealed partial class LeiturasFatura
{
    /// <summary>Muda os meses já criados e guarda como eles eram para a edição do gasto, nesta versão, poder ser desfeita.</summary>
    private async Task EditarJaCriadosAsync(ContaId conta, LeituraPersistida leitura, Guid gasto, int versao,
        IEnumerable<CobrancaPersistida> criados, Func<EstadoDaParcela, EstadoDaParcela> editar, CancellationToken cancelamento)
    {
        var antes = criados.Select(item => SelecionarLancamentos.Retratar(leitura, item.ParaDominio())).ToArray();
        if (antes.Length == 0) return;
        var depois = new List<AlvoDoLote>();
        foreach (var alvo in antes)
        {
            var estado = editar(alvo.Estado);
            depois.Add(alvo with { Estado = estado, Versao = await GravarEstadoAsync(conta, alvo.Id, estado, cancelamento) });
        }
        banco.OperacoesDeLancamentos.Add(new()
        {
            ContaId = conta.Valor, Id = Guid.NewGuid(), Referencia = ReferenciaDosProximos(gasto, versao),
            Antes = Guardar(antes), Depois = Guardar([.. depois]),
        });

        static string Guardar(AlvoDoLote[] alvos) => JsonSerializer.Serialize(new PlanoDoLote(alvos, [], false));
    }

    /// <summary>
    /// Devolve os meses já criados ao que eram antes da edição do gasto nesta versão. O que nasceu depois dela recebe
    /// <paramref name="anterior"/>, que é como teria nascido sem a edição. Um mês editado sozinho depois não muda.
    /// </summary>
    private async Task DevolverJaCriadosAsync(ContaId conta, LeituraPersistida leitura, Guid gasto, int versao, Recorrencia repeticao,
        EstadoDaParcela anterior, CancellationToken cancelamento)
    {
        var guardados = (await JaEditadosAsync(conta, gasto, versao, cancelamento)).ToDictionary(item => item.Depois.Id);
        var gravado = await banco.Cobrancas.SingleAsync(item => item.ContaId == conta.Valor && item.Id == gasto, cancelamento);
        foreach (var criado in await PosterioresAsync(gravado, cancelamento))
        {
            var atual = SelecionarLancamentos.Retratar(leitura, criado.ParaDominio());
            var destino = guardados.TryGetValue(criado.Id, out var edicao) ? (edicao.Depois.Versao == atual.Versao ? edicao.Antes.Estado : null)
                : atual.Versao == PixEOutros.VersaoDoCadastro && atual.Estado == repeticao.Proximos ? anterior : null;
            if (destino is not null) await GravarEstadoAsync(conta, criado.Id, destino, cancelamento);
        }
    }

    /// <summary>Algum mês que a edição mudou recebeu outra edição depois dela.</summary>
    private async Task<bool> JaCriadoMudouAsync(ContaId conta, LeituraPersistida leitura, Guid gasto, int versao, CancellationToken cancelamento) =>
        (await JaEditadosAsync(conta, gasto, versao, cancelamento)).Any(item =>
            leitura.Atribuicoes.GetValueOrDefault(item.Depois.Id, Atribuicao.Inicial).Versao != item.Depois.Versao);

    private async Task<IEnumerable<(AlvoDoLote Antes, AlvoDoLote Depois)>> JaEditadosAsync(
        ContaId conta, Guid gasto, int versao, CancellationToken cancelamento)
    {
        var referencia = ReferenciaDosProximos(gasto, versao);
        var registro = await banco.OperacoesDeLancamentos.AsNoTracking().SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.Referencia == referencia, cancelamento);
        return registro is null ? [] : Ler(registro.Antes).Zip(Ler(registro.Depois));

        static AlvoDoLote[] Ler(string plano) => JsonSerializer.Deserialize<PlanoDoLote>(plano)!.Alvos;
    }

    /// <summary>A versão do gasto só avança, por isso cada edição tem a própria referência.</summary>
    private static string ReferenciaDosProximos(Guid gasto, int versao) => $"proximos:{gasto}:{versao}";

    /// <summary>Os meses já gravados depois deste, menos os que a ADM removeu. Os encerrados voltam junto com a repetição.</summary>
    private Task<List<CobrancaPersistida>> PosterioresAsync(CobrancaPersistida gasto, CancellationToken cancelamento) =>
        banco.Cobrancas.Where(item => item.ContaId == gasto.ContaId && item.RecorrenciaId == gasto.RecorrenciaId && item.Data > gasto.Data &&
            (item.Desfecho == null || item.Desfecho == DesfechoDoAjuste.Encerrado)).ToListAsync(cancelamento);

    /// <summary>Tira da lista os meses já criados depois deste, sem apagar os registros.</summary>
    private async Task EncerrarProximosAsync(CobrancaPersistida gasto, CancellationToken cancelamento)
    {
        foreach (var posterior in await PosterioresAsync(gasto, cancelamento)) posterior.Desfecho = DesfechoDoAjuste.Encerrado;
    }

    /// <summary>Traz de volta os meses que saíram com a repetição.</summary>
    private async Task RetomarProximosAsync(CobrancaPersistida gasto, CancellationToken cancelamento)
    {
        foreach (var posterior in await PosterioresAsync(gasto, cancelamento)) posterior.Desfecho = null;
    }
}
