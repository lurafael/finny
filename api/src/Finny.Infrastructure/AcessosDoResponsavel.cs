using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>Guarda quem a ADM liberou. Uma linha removida deixa de valer na chamada seguinte.</summary>
public sealed class AcessosDoResponsavel(BancoFinny banco) : IAcessosDoResponsavel
{
    public async Task<IReadOnlyList<AcessoLiberado>> ListarAsync(ContaId conta, CancellationToken cancelamento) =>
        [.. (await banco.Acessos.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .OrderBy(item => item.Email).ToListAsync(cancelamento)).Select(item => item.Exibir())];

    public async Task<GravacaoDoAcesso> LiberarAsync(
        ContaId conta, Guid responsavel, string email, CancellationToken cancelamento)
    {
        // Com a trava de escrita, dois pedidos simultâneos não liberam o mesmo e-mail.
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        // Você não tem linha em responsaveis. A conta só existe depois da primeira leitura.
        var existe = responsavel == Responsavel.Voce.Id
            ? await banco.Contas.AnyAsync(item => item.Id == conta.Valor, cancelamento)
            : await banco.Responsaveis.AnyAsync(item => item.ContaId == conta.Valor && item.Id == responsavel, cancelamento);
        if (!existe) return new(ResultadoDoAcesso.NaoEncontrado);
        if (await banco.Acessos.AnyAsync(item => item.ContaId == conta.Valor && item.ResponsavelId == responsavel && item.Email == email, cancelamento))
            return new(ResultadoDoAcesso.Conflito);

        var acesso = new AcessoPersistido
        {
            Id = Guid.NewGuid(), ContaId = conta.Valor, ResponsavelId = responsavel, Email = email, Versao = 1,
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

    public async Task<IReadOnlyList<Responsavel>> AlcancadosAsync(
        ContaId conta, ContaDoGoogle google, CancellationToken cancelamento)
    {
        var daConta = banco.Acessos.Where(item => item.ContaId == conta.Valor);
        if (google.EmailVerificado is { } email)
        {
            // Se outra conta já entrou com este e-mail, ele mudou de dono, e nenhuma liberação dele passa para esta.
            var semDono = daConta.Where(item => item.Sub == null && item.Email == email &&
                !daConta.Any(outro => outro.Email == email && outro.Sub != null && outro.Sub != google.Sub));
            // A consulta antes evita a trava de escrita em cada chamada. A gravação repete a condição.
            if (await semDono.AnyAsync(cancelamento))
                await semDono.ExecuteUpdateAsync(item => item
                    .SetProperty(acesso => acesso.Sub, google.Sub)
                    .SetProperty(acesso => acesso.Versao, acesso => acesso.Versao + 1), cancelamento);
        }

        var alcancados = await daConta.Where(item => item.Sub == google.Sub).Select(item => item.ResponsavelId).ToListAsync(cancelamento);
        if (alcancados.Count == 0) return [];
        var cadastrados = await banco.Responsaveis.Where(item => item.ContaId == conta.Valor && alcancados.Contains(item.Id))
            .OrderBy(item => item.NomeNormalizado).Select(item => new Responsavel(item.Id, item.Nome)).ToListAsync(cancelamento);
        return alcancados.Contains(Responsavel.Voce.Id) ? [Responsavel.Voce, .. cadastrados] : cadastrados;
    }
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
