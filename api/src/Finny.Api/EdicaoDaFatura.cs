using Finny.Api.Auth;
using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Finny.Api;

/// <summary>O que todas as edições da fatura têm em comum: quem edita, o que fazer com uma recusa e o que devolver.</summary>
public sealed partial class FaturaController
{
    /// <summary>
    /// Quem está editando, com a aba da tela. Nulo quando a aba não é de quem pede, e nesse caso nada pode ser gravado. A ADM
    /// não informa a aba, porque sempre recebe a Geral.
    /// </summary>
    private QuemEdita? LerQuem(Guid? responsavelId, string? comprovante = null)
    {
        var alcance = HttpContext.Features.Get<Alcance>()!;
        if (alcance.EhAdm) return new(conta.Id);
        var aba = FaturaDaConvidada.Aba(alcance.Responsaveis, responsavelId);
        var quem = new QuemEdita(conta.Id, alcance.Responsaveis, aba, comprovantes.Ler(conta.Id, Sub, comprovante));
        return quem.Alcanca(aba) ? quem : null;
    }

    private string Sub => User.FindFirst("sub")!.Value;

    /// <summary>A resposta para uma edição que não foi gravada ou nulo quando ela foi.</summary>
    private ActionResult? RecusarEdicao(ResultadoDaAtribuicao resultado) => resultado switch
    {
        ResultadoDaAtribuicao.Salva => null,
        ResultadoDaAtribuicao.FaltaAlcance => Recusar(AlcanceDoGasto.Recusa),
        ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
        ResultadoDaAtribuicao.ProximosDeOutraPessoa => Problem(AlcanceDaEdicao.ProximosDeOutraPessoa,
            statusCode: StatusCodes.Status409Conflict, title: "Não deu para salvar."),
        _ => Conflict(),
    };

    /// <summary>A fatura depois da gravação. A convidada também recebe o comprovante, quando a edição pode tirar algo da aba dela.</summary>
    private async Task<FaturaAberta> LerDepoisAsync(QuemEdita quem, string? mes, CancellationToken cancelamento,
        EdicaoComDesfazer edicao = default, Guid id = default, MarcasDaEdicao? marcas = null)
    {
        var fatura = await consultar.ExecutarAsync(quem, mes, cancelamento);
        return marcas is null ? fatura : fatura with { Comprovante = comprovantes.Assinar(conta.Id, Sub, new(edicao, id, marcas)) };
    }

    /// <summary>A convidada que digita o nome da ADM escolhe a ADM, e não uma pessoa nova.</summary>
    private static (Guid? ResponsavelId, string? Nome) LerDestino(QuemEdita quem, Guid? responsavelId, string? nome) =>
        !quem.EhAdm && responsavelId is null && FaturaDaConvidada.EhNomeDaAdm(nome) ? (Responsavel.Voce.Id, null) : (responsavelId, nome);
}
