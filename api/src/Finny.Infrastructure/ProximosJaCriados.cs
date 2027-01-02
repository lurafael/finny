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
    /// O que cada mês já criado volta a ser quando a edição do gasto nesta versão é desfeita. O que nasceu depois dela recebe
    /// <paramref name="anterior"/>, que é como teria nascido sem a edição, e os de <paramref name="juntos"/> também. Um mês editado sozinho depois não muda e fica de fora.
    /// </summary>
    private async Task<Dictionary<Guid, EstadoDaParcela>> DestinosDosJaCriadosAsync(ContaId conta, LeituraPersistida leitura, Guid gasto,
        int versao, Recorrencia repeticao, EstadoDaParcela anterior, IReadOnlySet<Guid> juntos, CancellationToken cancelamento)
    {
        var destinos = new Dictionary<Guid, EstadoDaParcela>();
        var guardados = (await JaEditadosAsync(conta, gasto, versao, cancelamento)).ToDictionary(item => item.Depois.Id);
        var gravado = await banco.Cobrancas.SingleAsync(item => item.ContaId == conta.Valor && item.Id == gasto, cancelamento);
        foreach (var criado in await PosterioresAsync(gravado, cancelamento))
        {
            var atual = SelecionarLancamentos.Retratar(leitura, criado.ParaDominio());
            var destino = guardados.TryGetValue(criado.Id, out var edicao) ? (edicao.Depois.Versao == atual.Versao ? edicao.Antes.Estado : null)
                : juntos.Contains(criado.Id) || (atual.Versao == PixEOutros.VersaoDoCadastro && atual.Estado == repeticao.Proximos) ? anterior : null;
            if (destino is not null) destinos.Add(criado.Id, destino);
        }
        return destinos;
    }

    /// <summary>
    /// Os meses que receberam o estado dos próximos em uma edição de <b>Este e os próximos</b> e não foram editados depois.
    /// Eles valem como os que nascem com esse estado.
    /// </summary>
    private async Task<IReadOnlySet<Guid>> EditadosComOsProximosAsync(
        ContaId conta, LeituraPersistida leitura, Recorrencia repeticao, CancellationToken cancelamento)
    {
        var planos = await banco.OperacoesDeLancamentos.AsNoTracking()
            .Where(item => item.ContaId == conta.Valor && item.Referencia.StartsWith("proximos:")).Select(item => item.Depois).ToListAsync(cancelamento);
        var editados = planos.SelectMany(LerAlvos).Select(alvo => (alvo.Id, alvo.Versao)).ToHashSet();
        // Com a repetição parada, os meses encerrados não estão na leitura.
        var meses = await banco.Cobrancas.AsNoTracking()
            .Where(item => item.ContaId == conta.Valor && item.RecorrenciaId == repeticao.Id).ToListAsync(cancelamento);
        return meses.Select(item => SelecionarLancamentos.Retratar(leitura, item.ParaDominio()))
            .Where(atual => atual.Estado == repeticao.Proximos && editados.Contains((atual.Id, atual.Versao))).Select(atual => atual.Id).ToHashSet();
    }

    private async Task DevolverJaCriadosAsync(ContaId conta, Dictionary<Guid, EstadoDaParcela> destinos, CancellationToken cancelamento)
    {
        foreach (var (criado, destino) in destinos) await GravarEstadoAsync(conta, criado, destino, cancelamento);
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
        return registro is null ? [] : LerAlvos(registro.Antes).Zip(LerAlvos(registro.Depois));
    }

    private static AlvoDoLote[] LerAlvos(string plano) => JsonSerializer.Deserialize<PlanoDoLote>(plano)!.Alvos;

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
