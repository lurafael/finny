using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>Grava quem costuma pagar cada cartão. As atribuições e divisões das compras não participam.</summary>
public sealed class VinculosDeCartao(BancoFinny banco) : IVinculosDeCartao
{
    public async Task<GravacaoDoVinculo> VincularAsync(ContaId conta, PedidoDeVinculo pedido, CancellationToken cancelamento)
    {
        // Com a trava de escrita, nada muda entre conferir a versão e gravar.
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        if (await EncontrarCartaoAsync(conta, pedido.CartaoId, cancelamento) is not { } cartao ||
            !await ExisteDestinoAsync(conta, pedido.ResponsavelId, cancelamento))
            return new(ResultadoDoVinculo.NaoEncontrado);

        var salvo = await banco.Vinculos.SingleOrDefaultAsync(item => item.ContaId == conta.Valor &&
            item.Conexao == cartao.Conexao && item.Credito == cartao.Credito && item.FinalNormalizado == cartao.Final, cancelamento);
        var atual = salvo?.ParaDominio() ?? VinculoDoCartao.Inicial;
        // Repetir uma escolha já confirmada recupera o resultado, mesmo que a primeira resposta tenha se perdido.
        if (atual.ResponsavelId == pedido.ResponsavelId) return Salvo(atual);
        if (atual.Versao != pedido.VersaoEsperada) return new(ResultadoDoVinculo.Conflito);

        if (salvo is null)
        {
            salvo = new()
            {
                ContaId = conta.Valor, Conexao = cartao.Conexao, Credito = cartao.Credito, FinalNormalizado = cartao.Final,
            };
            banco.Vinculos.Add(salvo);
        }
        salvo.Vinculado = pedido.ResponsavelId is not null;
        salvo.ResponsavelId = pedido.ResponsavelId == Responsavel.Voce.Id ? null : pedido.ResponsavelId;
        salvo.Versao++;
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return Salvo(salvo.ParaDominio());

        GravacaoDoVinculo Salvo(VinculoDoCartao vinculo) =>
            new(ResultadoDoVinculo.Salvo, new(cartao.Id, vinculo.ResponsavelId, vinculo.Versao));
    }

    /// <summary>O identificador só vale para um cartão já importado nesta conta, com ciclo, com uma cobrança em fatura fechada ou com uma compra confirmada sem vencimento.</summary>
    private async Task<ChaveDoCartao?> EncontrarCartaoAsync(ContaId conta, string id, CancellationToken cancelamento)
    {
        var cartoes = await banco.Ciclos.AsNoTracking().Where(item => item.ContaId == conta.Valor)
            .Select(item => new { item.Conexao, item.Credito, item.Final }).Distinct().ToListAsync(cancelamento);
        cartoes.AddRange(await banco.Cobrancas.AsNoTracking().Where(item => item.ContaId == conta.Valor &&
                (item.FaturaOficial != null || item.RespostaDaFatura))
            .Select(item => new { item.Conexao, item.Credito, item.Final }).Distinct().ToListAsync(cancelamento));
        return cartoes.Select(item => new ChaveDoCartao(item.Conexao, item.Credito, item.Final)).FirstOrDefault(item => item.Id == id);
    }

    private async Task<bool> ExisteDestinoAsync(ContaId conta, Guid? responsavel, CancellationToken cancelamento) =>
        responsavel is null || responsavel == Responsavel.Voce.Id ||
        await banco.Responsaveis.AnyAsync(item => item.ContaId == conta.Valor && item.Id == responsavel, cancelamento);
}
