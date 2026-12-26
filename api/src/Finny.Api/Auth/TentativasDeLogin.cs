using System.Security.Cryptography;
using Finny.Application;

namespace Finny.Api.Auth;

internal enum EstadoDaTentativa { Aberta, NoGoogle, Autorizada, Recusada, Falhou, Cancelada, Concluida }

internal sealed record TentativaAberta(string Id, string Vinculo, DateTimeOffset ExpiraEm);

/// <summary>
/// Tentativas em andamento neste processo. Cada transição ocorre sob a trava e exige o vínculo do navegador
/// que abriu a tentativa. Só <see cref="Concluir"/> autoriza a emissão de uma sessão, uma única vez.
/// </summary>
internal sealed class TentativasDeLogin(ConfiguracaoDoLogin configuracao, TimeProvider relogio)
{
    private readonly Lock trava = new();
    private readonly Dictionary<string, Tentativa> tentativas = new(StringComparer.Ordinal);

    public TentativaAberta Abrir(string? vinculoAtual)
    {
        lock (trava)
        {
            var agora = relogio.GetUtcNow();
            foreach (var vencida in tentativas.Where(item => item.Value.ExpiraEm <= agora).Select(item => item.Key).ToArray())
                tentativas.Remove(vencida);

            // Duas abas do mesmo navegador compartilham o cookie, então a segunda reaproveita o vínculo da primeira.
            var vinculo = vinculoAtual is not null && tentativas.Values.Any(item => item.Vinculo == vinculoAtual)
                ? vinculoAtual : Sortear();
            var tentativa = new Tentativa(vinculo, agora + configuracao.PrazoDaTentativa);
            var id = Sortear();
            tentativas[id] = tentativa;
            return new(id, vinculo, tentativa.ExpiraEm);
        }
    }

    public bool IniciarGoogle(string id, string? vinculo) =>
        Mudar(id, vinculo, EstadoDaTentativa.NoGoogle, EstadoDaTentativa.Aberta);

    /// <summary>Entram a ADM e qualquer conta com e-mail verificado. O que cada uma vê é decidido depois, em cada chamada.</summary>
    public bool ReceberIdentidade(string id, string? vinculo, ContaDoGoogle? conta) => Mudar(id, vinculo,
        conta is not null && (configuracao.EhAdm(conta.Sub) || conta.EmailVerificado is not null)
            ? EstadoDaTentativa.Autorizada : EstadoDaTentativa.Recusada, conta, EstadoDaTentativa.NoGoogle);

    public bool Falhar(string id, string? vinculo) =>
        Mudar(id, vinculo, EstadoDaTentativa.Falhou, EstadoDaTentativa.NoGoogle);

    /// <summary>Repetir o cancelamento ou cancelar uma tentativa encerrada não altera o resultado.</summary>
    public bool Cancelar(string id, string? vinculo) => Mudar(id, vinculo, EstadoDaTentativa.Cancelada,
        EstadoDaTentativa.Aberta, EstadoDaTentativa.NoGoogle, EstadoDaTentativa.Autorizada);

    /// <summary>Devolve a conta que entrou, uma única vez.</summary>
    public ContaDoGoogle? Concluir(string id, string? vinculo)
    {
        lock (trava)
            return Mudar(id, vinculo, EstadoDaTentativa.Concluida, EstadoDaTentativa.Autorizada) ? tentativas[id].Conta : null;
    }

    public EstadoDaTentativa? Consultar(string id, string? vinculo)
    {
        lock (trava) return Obter(id, vinculo)?.Estado;
    }

    private bool Mudar(string id, string? vinculo, EstadoDaTentativa novo, params EstadoDaTentativa[] anteriores) =>
        Mudar(id, vinculo, novo, null, anteriores);

    private bool Mudar(string id, string? vinculo, EstadoDaTentativa novo, ContaDoGoogle? conta, params EstadoDaTentativa[] anteriores)
    {
        lock (trava)
        {
            if (Obter(id, vinculo) is not { } tentativa || !anteriores.Contains(tentativa.Estado)) return false;
            tentativa.Estado = novo;
            tentativa.Conta ??= conta;
            return true;
        }
    }

    private Tentativa? Obter(string id, string? vinculo)
    {
        if (vinculo is null || !tentativas.TryGetValue(id, out var tentativa) || tentativa.Vinculo != vinculo) return null;
        if (tentativa.ExpiraEm <= relogio.GetUtcNow() && tentativa.Estado is
            EstadoDaTentativa.Aberta or EstadoDaTentativa.NoGoogle or EstadoDaTentativa.Autorizada)
            tentativa.Estado = EstadoDaTentativa.Falhou;
        return tentativa;
    }

    private static string Sortear() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    private sealed class Tentativa(string vinculo, DateTimeOffset expiraEm)
    {
        public string Vinculo { get; } = vinculo;
        public DateTimeOffset ExpiraEm { get; } = expiraEm;
        public EstadoDaTentativa Estado { get; set; }
        public ContaDoGoogle? Conta { get; set; }
    }
}
