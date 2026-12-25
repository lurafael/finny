using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>
/// O lançamento novo do banco começa com o responsável do cartão. A escolha é feita uma vez, na chegada: trocar o dono do
/// cartão depois não muda os lançamentos que já chegaram.
/// </summary>
internal sealed class ResponsavelNaChegada
{
    private readonly BancoFinny banco;
    private readonly ContaId conta;
    private readonly Dictionary<ChaveDoCartao, Guid> donos;
    private readonly HashSet<Guid> comAtribuicao;

    private ResponsavelNaChegada(BancoFinny banco, ContaId conta, Dictionary<ChaveDoCartao, Guid> donos, HashSet<Guid> comAtribuicao) =>
        (this.banco, this.conta, this.donos, this.comAtribuicao) = (banco, conta, donos, comAtribuicao);

    public static async Task<ResponsavelNaChegada> LerAsync(BancoFinny banco, ContaId conta, CancellationToken cancelamento)
    {
        // Em um cartão de Você, ou sem responsável, o lançamento já começa com Você e não precisa de atribuição.
        var donos = await banco.Vinculos.AsNoTracking()
            .Where(item => item.ContaId == conta.Valor && item.Vinculado && item.ResponsavelId != null)
            .ToDictionaryAsync(item => new ChaveDoCartao(item.Conexao, item.Credito, item.FinalNormalizado), item => item.ResponsavelId!.Value, cancelamento);
        var comAtribuicao = await banco.Atribuicoes.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .Select(item => item.LancamentoId).ToHashSetAsync(cancelamento);
        return new(banco, conta, donos, comAtribuicao);
    }

    /// <summary>A versão zero diz que a ADM ainda não editou o lançamento.</summary>
    public void Atribuir(CobrancaPersistida novo)
    {
        if (novo.Natureza == Natureza.Pagamento ||
            !donos.TryGetValue(new(novo.Conexao, novo.Credito, novo.Final), out var dono) || !comAtribuicao.Add(novo.Id)) return;
        banco.Atribuicoes.Add(new() { ContaId = conta.Valor, LancamentoId = novo.Id, ResponsavelId = dono, Versao = 0 });
    }
}
