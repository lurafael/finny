using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>Guarda quem a ADM liberou. Uma linha removida deixa de valer na chamada seguinte.</summary>
public sealed class AcessosDoResponsavel(BancoFinny banco) : IAcessosDoResponsavel
{
    public async Task<QuemAcessa> ListarAsync(ContaId conta, CancellationToken cancelamento)
    {
        var acessos = await banco.Acessos.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .OrderBy(item => item.Email).ToListAsync(cancelamento);
        var entradas = await banco.Entradas.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .OrderBy(item => item.Email).ToListAsync(cancelamento);
        return new([.. acessos.Select(item => item.Exibir())], [.. entradas.Where(entrada => !EmailDeOutra(entrada, acessos))
            .Select(entrada => new ContaQueEntrou(entrada.Id, entrada.Email, Alcanca(entrada, acessos)))]);
    }

    /// <summary>Outra conta já usa este e-mail em um acesso. Mostrar esta faria a ADM liberar a pessoa errada.</summary>
    private static bool EmailDeOutra(EntradaPersistida entrada, IEnumerable<AcessoPersistido> acessos) =>
        acessos.Any(acesso => acesso.Email == entrada.Email && acesso.Sub is not null && acesso.Sub != entrada.Sub);

    /// <summary>Conta também a liberação sem dono do mesmo e-mail, que passa para ela na próxima chamada.</summary>
    private static Guid[] Alcanca(EntradaPersistida entrada, IEnumerable<AcessoPersistido> acessos) =>
        [.. acessos.Where(acesso => acesso.Sub == entrada.Sub || acesso.Sub is null && acesso.Email == entrada.Email)
            .Select(acesso => acesso.ResponsavelId).Distinct()];

    public async Task<GravacaoDoAcesso> LiberarAsync(
        ContaId conta, Guid responsavel, string email, Guid? escolhida, CancellationToken cancelamento)
    {
        // Com a fila das gravações, dois pedidos simultâneos não liberam o mesmo e-mail.
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        // Você não tem linha em responsaveis. A conta só existe depois da primeira leitura.
        var existe = responsavel == Responsavel.Voce.Id
            ? await banco.Contas.AnyAsync(item => item.Id == conta.Valor, cancelamento)
            : await banco.Responsaveis.AnyAsync(item => item.ContaId == conta.Valor && item.Id == responsavel, cancelamento);
        if (!existe) return new(ResultadoDoAcesso.NaoEncontrado);
        if (await banco.Acessos.AnyAsync(item => item.ContaId == conta.Valor && item.ResponsavelId == responsavel && item.Email == email, cancelamento))
            return new(ResultadoDoAcesso.Conflito);
        string? sub = null;
        if (escolhida is not null)
        {
            var acessos = await banco.Acessos.AsNoTracking().Where(item => item.ContaId == conta.Valor).ToListAsync(cancelamento);
            var entrada = await banco.Entradas.AsNoTracking()
                .SingleOrDefaultAsync(item => item.ContaId == conta.Valor && item.Id == escolhida && item.Email == email, cancelamento);
            if (entrada is null || EmailDeOutra(entrada, acessos)) return new(ResultadoDoAcesso.ContaMudou);
            if (Alcanca(entrada, acessos).Contains(responsavel)) return new(ResultadoDoAcesso.Conflito);
            sub = entrada.Sub;
        }

        var acesso = new AcessoPersistido
        {
            Id = Guid.NewGuid(), ContaId = conta.Valor, ResponsavelId = responsavel, Email = email, Sub = sub, Versao = 1,
        };
        banco.Acessos.Add(acesso);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return new(ResultadoDoAcesso.Salvo, acesso.Exibir());
    }

    public async Task<ResultadoDoAcesso> RemoverAsync(
        ContaId conta, Guid acesso, int versaoEsperada, CancellationToken cancelamento)
    {
        var dele = banco.Acessos.Where(item => item.ContaId == conta.Valor && item.Id == acesso);
        if (await dele.Where(item => item.Versao == versaoEsperada).ExecuteDeleteAsync(cancelamento) > 0) return ResultadoDoAcesso.Salvo;
        return await dele.AnyAsync(cancelamento) ? ResultadoDoAcesso.Conflito : ResultadoDoAcesso.NaoEncontrado;
    }

    public async Task RegistrarEntradaAsync(ContaId conta, ContaDoGoogle google, CancellationToken cancelamento)
    {
        if (google.EmailVerificado is not { } email) return;
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        // A conta do Finny só existe depois da primeira leitura. Antes dela, não há cartões para liberar.
        if (!await banco.Contas.AnyAsync(item => item.Id == conta.Valor, cancelamento)) return;
        var daConta = banco.Entradas.Where(item => item.ContaId == conta.Valor);
        await daConta.Where(item => item.Email == email && item.Sub != google.Sub).ExecuteDeleteAsync(cancelamento);
        if (await daConta.Where(item => item.Sub == google.Sub)
            .ExecuteUpdateAsync(item => item.SetProperty(entrada => entrada.Email, email), cancelamento) == 0)
        {
            banco.Entradas.Add(new() { Id = Guid.NewGuid(), ContaId = conta.Valor, Sub = google.Sub, Email = email });
            await banco.SaveChangesAsync(cancelamento);
        }
        await transacao.CommitAsync(cancelamento);
    }

    public async Task<ResultadoDoAcesso> EsquecerAsync(ContaId conta, Guid entrada, CancellationToken cancelamento)
    {
        await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
        var guardada = await banco.Entradas.SingleOrDefaultAsync(item => item.ContaId == conta.Valor && item.Id == entrada, cancelamento);
        if (guardada is null) return ResultadoDoAcesso.NaoEncontrado;
        var acessos = await banco.Acessos.AsNoTracking().Where(item => item.ContaId == conta.Valor).ToListAsync(cancelamento);
        if (Alcanca(guardada, acessos).Length > 0) return ResultadoDoAcesso.Conflito;
        banco.Entradas.Remove(guardada);
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return ResultadoDoAcesso.Salvo;
    }

    public async Task<IReadOnlyList<Responsavel>> AlcancadosAsync(
        ContaId conta, ContaDoGoogle google, CancellationToken cancelamento)
    {
        var daConta = banco.Acessos.Where(item => item.ContaId == conta.Valor);
        if (google.EmailVerificado is { } email)
        {
            // Se outra conta já entrou com este e-mail, ele mudou de dono, e nenhuma liberação dele passa para esta.
            var semDono = daConta.Where(item => item.Sub == null && item.Email == email &&
                !daConta.Any(outro => outro.Email == email && outro.Sub != null && outro.Sub != google.Sub));
            // A consulta antes evita a fila das gravações em cada chamada. A gravação repete a condição.
            if (await semDono.AnyAsync(cancelamento))
            {
                await using var transacao = await banco.ComecarGravacaoAsync(conta, cancelamento);
                await semDono.ExecuteUpdateAsync(item => item
                    .SetProperty(acesso => acesso.Sub, google.Sub)
                    .SetProperty(acesso => acesso.Versao, acesso => acesso.Versao + 1), cancelamento);
                await transacao.CommitAsync(cancelamento);
            }
        }

        var alcancados = await daConta.Where(item => item.Sub == google.Sub).Select(item => item.ResponsavelId).ToListAsync(cancelamento);
        if (alcancados.Count == 0) return [];
        var cadastrados = await banco.Responsaveis.Where(item => item.ContaId == conta.Valor && alcancados.Contains(item.Id))
            .OrderBy(item => item.NomeNormalizado).Select(item => new Responsavel(item.Id, item.Nome)).ToListAsync(cancelamento);
        return alcancados.Contains(Responsavel.Voce.Id) ? [Responsavel.Voce, .. cadastrados] : cadastrados;
    }
}

/// <summary>Uma conta do Google que entrou e não é a ADM. Só sugere a quem liberar.</summary>
internal sealed class EntradaPersistida
{
    public Guid Id { get; set; }
    public Guid ContaId { get; set; }
    public string Sub { get; set; } = "";
    /// <summary>Em minúsculas e sem espaços nas pontas.</summary>
    public string Email { get; set; } = "";
}

internal sealed class AcessoPersistido
{
    public Guid Id { get; set; }
    public Guid ContaId { get; set; }
    /// <summary>Você também pode ser liberado, com o identificador fixo.</summary>
    public Guid ResponsavelId { get; set; }
    /// <summary>Em minúsculas e sem espaços nas pontas.</summary>
    public string Email { get; set; } = "";
    /// <summary>Nulo até a primeira entrada. Depois, só esta conta do Google usa a liberação.</summary>
    public string? Sub { get; set; }
    public int Versao { get; set; }

    public AcessoLiberado Exibir() => new(Id, ResponsavelId, Email, Sub is not null, Versao);
}
