using System.Security.Cryptography;
using Finny.Application;
using Finny.Infrastructure;

namespace Finny.Api.Auth;

internal sealed record TentativaAberta(string Id, string Vinculo, DateTimeOffset ExpiraEm);

/// <summary>
/// Os passos de uma entrada com o Google. Cada transição exige o vínculo do navegador que abriu a tentativa. Só
/// <see cref="ConcluirAsync"/> autoriza a emissão de uma sessão, uma única vez.
/// </summary>
internal sealed class EntradaComGoogle(TentativasDeLogin tentativas, ConfiguracaoDoLogin configuracao, TimeProvider relogio)
{
    public async Task<TentativaAberta> AbrirAsync(string? vinculoAtual, CancellationToken cancelamento)
    {
        // Duas abas do mesmo navegador compartilham o cookie, então a segunda reaproveita o vínculo da primeira.
        var vinculo = await tentativas.TemVinculoAsync(vinculoAtual ?? "", cancelamento) ? vinculoAtual! : Sortear();
        var aberta = new TentativaAberta(Sortear(), vinculo, relogio.GetUtcNow() + configuracao.PrazoDaTentativa);
        await tentativas.GuardarAsync(aberta.Id, vinculo, aberta.ExpiraEm, cancelamento);
        return aberta;
    }

    public Task<bool> IniciarGoogleAsync(string id, string? vinculo, CancellationToken cancelamento) =>
        MudarAsync(id, vinculo, EstadoDaTentativa.NoGoogle, cancelamento, EstadoDaTentativa.Aberta);

    /// <summary>Entram a ADM e qualquer conta com e-mail verificado. O que cada uma vê é decidido depois, em cada chamada.</summary>
    public Task<bool> ReceberIdentidadeAsync(string id, string? vinculo, ContaDoGoogle? conta, CancellationToken cancelamento) =>
        tentativas.MudarAsync(id, vinculo, conta is not null && (configuracao.EhAdm(conta.Sub) || conta.EmailVerificado is not null)
            ? EstadoDaTentativa.Autorizada : EstadoDaTentativa.Recusada, conta, [EstadoDaTentativa.NoGoogle], cancelamento);

    public Task<bool> FalharAsync(string id, string? vinculo, CancellationToken cancelamento) =>
        MudarAsync(id, vinculo, EstadoDaTentativa.Falhou, cancelamento, EstadoDaTentativa.NoGoogle);

    /// <summary>Repetir o cancelamento ou cancelar uma tentativa encerrada não altera o resultado.</summary>
    public Task<bool> CancelarAsync(string id, string? vinculo, CancellationToken cancelamento) => MudarAsync(id, vinculo,
        EstadoDaTentativa.Cancelada, cancelamento, EstadoDaTentativa.Aberta, EstadoDaTentativa.NoGoogle, EstadoDaTentativa.Autorizada);

    /// <summary>Devolve a conta que entrou, uma única vez.</summary>
    public async Task<ContaDoGoogle?> ConcluirAsync(string id, string? vinculo, CancellationToken cancelamento) =>
        await MudarAsync(id, vinculo, EstadoDaTentativa.Concluida, cancelamento, EstadoDaTentativa.Autorizada)
            ? (await tentativas.ObterAsync(id, vinculo, cancelamento))?.Conta : null;

    public async Task<EstadoDaTentativa?> ConsultarAsync(string id, string? vinculo, CancellationToken cancelamento) =>
        (await tentativas.ObterAsync(id, vinculo, cancelamento))?.Estado;

    private Task<bool> MudarAsync(string id, string? vinculo, EstadoDaTentativa novo, CancellationToken cancelamento,
        params EstadoDaTentativa[] anteriores) => tentativas.MudarAsync(id, vinculo, novo, null, anteriores, cancelamento);

    private static string Sortear() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
}
