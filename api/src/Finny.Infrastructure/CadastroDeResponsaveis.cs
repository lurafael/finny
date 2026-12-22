using Finny.Application;
using Finny.Domain;
using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>Cadastra uma pessoa pelo menu Novo. Quem é criado ao atribuir uma compra é gravado junto com a atribuição.</summary>
public sealed class CadastroDeResponsaveis(BancoFinny banco) : ICadastroDeResponsaveis
{
    public async Task<GravacaoDoResponsavel> CadastrarAsync(ContaId conta, string nome, CancellationToken cancelamento)
    {
        // Com a trava de escrita, dois pedidos simultâneos não cadastram o mesmo nome.
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        // A conta só existe depois da primeira leitura.
        if (!await banco.Contas.AnyAsync(item => item.Id == conta.Valor, cancelamento)) return new(ResultadoDaAtribuicao.NaoEncontrada);
        var nomes = await banco.Responsaveis.Where(item => item.ContaId == conta.Valor).Select(item => item.Nome).ToListAsync(cancelamento);
        if (CadastrarResponsavel.JaExiste(nome, nomes)) return new(ResultadoDaAtribuicao.Conflito);

        var responsavel = new Responsavel(Guid.NewGuid(), Responsavel.Aparar(nome));
        banco.Responsaveis.Add(new()
        {
            ContaId = conta.Valor, Id = responsavel.Id, Nome = responsavel.Nome, NomeNormalizado = Responsavel.Chave(responsavel.Nome),
        });
        await banco.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return new(ResultadoDaAtribuicao.Salva, responsavel);
    }
}
