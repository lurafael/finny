using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>Grava os limites de cada pessoa. Totais, atribuições e divisões não participam.</summary>
public sealed class LimitesDosResponsaveis(BancoFinny banco) : ILimitesDosResponsaveis
{
    public async Task<GravacaoDosLimites> LimitarAsync(
        ContaId conta, Guid responsavel, PedidoDeLimites pedido, CancellationToken cancelamento)
    {
        // Com a trava de escrita, nada muda entre conferir a versão e gravar.
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        var ehVoce = responsavel == Responsavel.Voce.Id;
        if (!ehVoce && !await banco.Responsaveis.AnyAsync(item => item.ContaId == conta.Valor && item.Id == responsavel, cancelamento))
            return new(ResultadoDosLimites.NaoEncontrado);

        // O último cartão pode ter mudado de dono em outra janela.
        Guid? dono = ehVoce ? null : responsavel;
        if (!await banco.Vinculos.AnyAsync(item => item.ContaId == conta.Valor && item.Vinculado && item.ResponsavelId == dono, cancelamento))
            return new(ResultadoDosLimites.Conflito);

        var salvo = await banco.Limites.SingleOrDefaultAsync(
            item => item.ContaId == conta.Valor && item.ResponsavelId == responsavel, cancelamento);
        var atual = salvo?.ParaDominio() ?? LimitesDoResponsavel.Inicial;
        // Repetir os mesmos limites recupera o resultado, mesmo que a primeira resposta tenha se perdido.
        if (atual.ParceladosCentavos == pedido.ParceladosCentavos && atual.ComprasDoMesCentavos == pedido.ComprasDoMesCentavos)
            return new(ResultadoDosLimites.Salvo, atual.Exibir());
        if (atual.Versao != pedido.VersaoEsperada) return new(ResultadoDosLimites.Conflito);

        if (salvo is null)
        {
            salvo = new() { ContaId = conta.Valor, ResponsavelId = responsavel };
            banco.Limites.Add(salvo);
        }
        salvo.ParceladosCentavos = pedido.ParceladosCentavos;
        salvo.ComprasDoMesCentavos = pedido.ComprasDoMesCentavos;
        salvo.Versao++;
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return new(ResultadoDosLimites.Salvo, salvo.ParaDominio().Exibir());
    }
}
