using Finny.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Finny.Infrastructure;

/// <summary>
/// Como cada gravação aplica <see cref="AlcanceDaEdicao"/>. A conferência acontece dentro da transação, com a trava de
/// escrita, e antes da primeira mudança.
/// </summary>
public sealed partial class LeiturasFatura
{
    /// <summary>O motivo para não editar ou nulo quando a permissão basta.</summary>
    private static ResultadoDaAtribuicao? Recusar(Permissao permissao) => permissao switch
    {
        Permissao.Alcanca or Permissao.PorComprovante => null,
        Permissao.Mudou => ResultadoDaAtribuicao.Conflito,
        _ => ResultadoDaAtribuicao.NaoEncontrada,
    };

    /// <summary>
    /// A edição mudaria a repetição ou meses já criados em que a convidada não tem parte. Com o comprovante, eles são os que
    /// ela mesma acabou de mudar.
    /// </summary>
    private static bool ProximosDeOutraPessoa(QuemEdita quem, Permissao permissao, LeituraPersistida leitura,
        Recorrencia repeticao, IEnumerable<Guid> criados) =>
        permissao == Permissao.Alcanca && !AlcanceDaEdicao.AlcancaProximos(quem, leitura, repeticao, criados);

    /// <summary>Salva e conclui a gravação. Para a convidada, devolve o que mudou, que vai no comprovante do desfazer.</summary>
    private async Task<MarcasDaEdicao?> ConcluirAsync(QuemEdita quem, IDbContextTransaction transacao, CancellationToken cancelamento)
    {
        var gastos = Mudados<AtribuicaoPersistida>();
        var repeticoes = Mudados<RecorrenciaPersistida>();
        await banco.SaveChangesAsync(cancelamento);
        MarcasDaEdicao? marcas = null;
        if (!quem.EhAdm)
        {
            var ids = gastos.Select(item => item.LancamentoId).ToArray();
            var tipos = await banco.Tipos.AsNoTracking().Where(item => item.ContaId == quem.Conta.Valor && ids.Contains(item.LancamentoId))
                .ToDictionaryAsync(item => item.LancamentoId, item => item.Versao, cancelamento);
            marcas = new([.. gastos.Select(item => new MarcaDoGasto(item.LancamentoId, item.Versao, tipos.GetValueOrDefault(item.LancamentoId)))],
                [.. repeticoes.Select(item => new MarcaDaRepeticao(item.Id, item.VersaoDosProximos))]);
        }
        await transacao.CommitAsync(cancelamento);
        return marcas;

        T[] Mudados<T>() where T : class => [.. banco.ChangeTracker.Entries<T>()
            .Where(item => item.State is EntityState.Added or EntityState.Modified).Select(item => item.Entity)];
    }
}
