using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Finny.Api;

public sealed record ContaLocal(ContaId Id);

[ApiController]
public sealed partial class FaturaController(ContaLocal conta, ConsultarFaturas consultar, AtualizacoesEmAndamento atualizacoes,
    ILeiturasFatura leituras, EditarParcelas editarParcelas, Finny.Infrastructure.LeiturasFatura lotes,
    Microsoft.AspNetCore.DataProtection.IDataProtectionProvider protecao) : ControllerBase
{
    [HttpGet("/api/faturas/aberta")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FaturaAberta>> Consultar([FromQuery] string? busca, [FromQuery] string? categoria,
        [FromQuery] Guid? responsavelId, [FromQuery] string[]? cartaoId, [FromQuery] string? origem, [FromQuery] string? mes,
        CancellationToken cancelamento)
    {
        if (MesesDaFatura.Recusar(mes) is { } mesInvalido) return Recusar(mesInvalido);
        if (CriteriosDaRevisao.Recusar(categoria, origem) is { } recusa) return Recusar(recusa);
        var criterios = CriteriosDaRevisao.Ler(busca, categoria, origem);
        var recorte = new RecorteDaFatura(responsavelId, cartaoId is { Length: > 0 } ? cartaoId : null,
            string.IsNullOrEmpty(mes) ? null : mes);
        var consulta = await consultar.ExecutarAsync(conta.Id, recorte, criterios, cancelamento);
        switch (consulta.Resultado)
        {
            // O motivo separa os dois casos: sem o mês, a tela volta ao inicial. Sem a aba, ela abre a Geral do mesmo mês.
            case ResultadoDoRecorte.MesIndisponivel:
                return Problem("Este mês não pode ser aberto.", statusCode: 404, title: "Mês indisponível");
            case ResultadoDoRecorte.AbaIndisponivel:
                return NotFound();
            case ResultadoDoRecorte.SelecaoInvalida:
                ModelState.AddModelError("cartaoId", "Escolha cartões da visão ativa.");
                return ValidationProblem();
            default:
                return consulta.Fatura!;
        }
    }

    [HttpPost("/api/faturas/aberta/estornos-sugeridos/{id:guid}")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FaturaAberta>> ConfirmarEstorno(Guid id, CancellationToken cancelamento)
    {
        if (!await leituras.ConfirmarEstornoAsync(conta.Id, id, cancelamento)) return Conflict();
        return await consultar.ExecutarAsync(conta.Id, cancelamento);
    }

    [HttpDelete("/api/faturas/aberta/estornos-sugeridos/{id:guid}")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FaturaAberta>> DesfazerEstorno(Guid id, CancellationToken cancelamento)
    {
        if (!await leituras.DesfazerEstornoAsync(conta.Id, id, cancelamento)) return Conflict();
        return await consultar.ExecutarAsync(conta.Id, cancelamento);
    }

    /// <summary>Diz se uma compra que o banco enviou sem vencimento é da fatura em aberto, ou desfaz a resposta.</summary>
    [HttpPost("/api/faturas/aberta/sem-vencimento/{id:guid}")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FaturaAberta>> ResponderVencimento(
        Guid id, EscolhaDoVencimento escolha, CancellationToken cancelamento) =>
        await leituras.ResponderVencimentoAsync(conta.Id, id, escolha, cancelamento) switch
        {
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            ResultadoDaAtribuicao.Conflito => Conflict(),
            _ => await consultar.ExecutarAsync(conta.Id, cancelamento),
        };

    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/atribuicao")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FaturaAberta>> Atribuir(
        Guid id, EscolhaDeResponsavel escolha, CancellationToken cancelamento)
    {
        if (AtribuirCompra.Recusar(escolha) is { } recusa)
        {
            ModelState.AddModelError(recusa.Campo, recusa.Motivo);
            return ValidationProblem();
        }
        return await leituras.AtribuirAsync(conta.Id, id, escolha, cancelamento) switch
        {
            ResultadoDaAtribuicao.FaltaAlcance => Recusar(AlcanceDoGasto.Recusa),
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            ResultadoDaAtribuicao.Conflito => Conflict(),
            _ => await consultar.ExecutarAsync(conta.Id, cancelamento),
        };
    }

    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/divisao")]
    [ProducesResponseType<DivisaoConfirmada>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DivisaoConfirmada>> Dividir(
        Guid id, EscolhaDeDivisao escolha, CancellationToken cancelamento)
    {
        if (DividirLancamento.Recusar(escolha) is { } recusa)
        {
            ModelState.AddModelError(recusa.Campo, recusa.Motivo);
            return ValidationProblem();
        }
        return await Responder(await leituras.DividirAsync(conta.Id, id, escolha, cancelamento), cancelamento);
    }

    /// <summary>Desfaz a divisão como ela foi feita: só neste lançamento ou nas parcelas divididas junto com ele.</summary>
    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/divisao/desfazer")]
    [ProducesResponseType<DivisaoConfirmada>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DivisaoConfirmada>> DesfazerDivisao(
        Guid id, DesfazimentoDaDivisao pedido, CancellationToken cancelamento) =>
        await Responder(await leituras.DesfazerDivisaoAsync(conta.Id, id, pedido, cancelamento), cancelamento);

    private async Task<ActionResult<DivisaoConfirmada>> Responder(
        GravacaoDaDivisao gravacao, CancellationToken cancelamento) => gravacao.Resultado switch
        {
            ResultadoDaAtribuicao.FaltaAlcance => Recusar(AlcanceDoGasto.Recusa),
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            ResultadoDaAtribuicao.Conflito => Conflict(),
            _ => new DivisaoConfirmada(gravacao.Versao, gravacao.Quantidade, await consultar.ExecutarAsync(conta.Id, cancelamento),
                gravacao.ComProximos),
        };

    /// <summary>Troca o tipo de uma compra avulsa ou de um gasto fora do cartão. A resposta só confirma a gravação, e a tela consulta de novo a própria seleção.</summary>
    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/tipo")]
    [ProducesResponseType<TipoConfirmado>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TipoConfirmado>> Classificar(Guid id, EscolhaDeTipo escolha, CancellationToken cancelamento)
    {
        if (ClassificarCompra.Recusar(escolha) is { } recusa) return Recusar(recusa);
        var gravacao = await leituras.ClassificarAsync(conta.Id, id, escolha, cancelamento);
        return gravacao.Resultado switch
        {
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            ResultadoDaAtribuicao.Conflito => Conflict(),
            _ => gravacao.Confirmado!,
        };
    }

    /// <summary>Cadastra um gasto fora do cartão. Repetir o mesmo pedido confirma sem gravar de novo.</summary>
    [HttpPost("/api/pix-e-outros")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FaturaAberta>> CadastrarGasto(CadastroDeGasto gasto, CancellationToken cancelamento)
    {
        var gravacao = await leituras.CadastrarGastoAsync(conta.Id, gasto, cancelamento);
        if (gravacao.Recusa is { } recusa) return Recusar(recusa);
        return gravacao.Resultado switch
        {
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            ResultadoDaAtribuicao.Conflito => Conflict(),
            _ => await consultar.ExecutarAsync(conta.Id, cancelamento),
        };
    }

    /// <summary>Volta um gasto que se repete e os próximos ao que eram antes de uma edição de Este e os próximos.</summary>
    [HttpPost("/api/pix-e-outros/{id:guid}/alcance/desfazer")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FaturaAberta>> DesfazerAlcance(Guid id, DesfazimentoDoAlcance pedido, CancellationToken cancelamento) =>
        await leituras.DesfazerAlcanceAsync(conta.Id, id, pedido.Versao, cancelamento) switch
        {
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            ResultadoDaAtribuicao.Conflito => Conflict(),
            _ => await consultar.ExecutarAsync(conta.Id, cancelamento),
        };

    [HttpPost("/api/pix-e-outros/{id:guid}/remover")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FaturaAberta>> RemoverGasto(Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RemocaoDoGasto? pedido, CancellationToken cancelamento)
    {
        if (AlcanceDoGasto.Recusar(pedido?.Alcance) is { } recusa) return Recusar(recusa);
        return await leituras.RemoverGastoAsync(conta.Id, id, pedido?.Alcance, cancelamento) switch
        {
            ResultadoDaAtribuicao.FaltaAlcance => Recusar(AlcanceDoGasto.Recusa),
            ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
            _ => await consultar.ExecutarAsync(conta.Id, cancelamento),
        };
    }

    [HttpPost("/api/pix-e-outros/{id:guid}/restaurar")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FaturaAberta>> RestaurarGasto(Guid id, CancellationToken cancelamento) =>
        await leituras.RestaurarGastoAsync(conta.Id, id, cancelamento) ? await consultar.ExecutarAsync(conta.Id, cancelamento) : NotFound();

    /// <summary>Edita todas as parcelas abertas da compra ou nenhuma.</summary>
    [HttpPost("/api/faturas/aberta/lancamentos/{id:guid}/parcelas")]
    [ProducesResponseType<OperacaoDeParcelas>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OperacaoDeParcelas>> EditarTodasAsParcelas(
        Guid id, PedidoDeParcelas pedido, CancellationToken cancelamento) => pedido.Recusar() is { } recusa
            ? Recusar(recusa) : Responder(await editarParcelas.ExecutarAsync(conta.Id, id, pedido, cancelamento));

    /// <summary>Restaura todas as parcelas da operação ou nenhuma.</summary>
    [HttpPost("/api/faturas/aberta/operacoes-de-parcelas/{id:guid}/desfazer")]
    [ProducesResponseType<OperacaoDeParcelas>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OperacaoDeParcelas>> DesfazerParcelas(Guid id, CancellationToken cancelamento) =>
        Responder(await editarParcelas.DesfazerAsync(conta.Id, id, cancelamento));

    private ActionResult Recusar((string Campo, string Motivo) recusa)
    {
        ModelState.AddModelError(recusa.Campo, recusa.Motivo);
        return ValidationProblem();
    }

    private ActionResult<T> Responder<T>(RespostaDeParcelas<T> resposta) where T : class => resposta.Resultado switch
    {
        ResultadoDaAtribuicao.NaoEncontrada => NotFound(),
        ResultadoDaAtribuicao.Conflito => Problem(resposta.Motivo, statusCode: StatusCodes.Status409Conflict,
            title: "Não deu para editar todas as parcelas."),
        _ => resposta.Valor!,
    };

    [HttpPost("/api/pluggy/atualizacoes")]
    [ProducesResponseType<FaturaAberta>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<FaturaAberta> Atualizar(CancellationToken cancelamento) =>
        atualizacoes.AtualizarAsync(conta.Id, cancelamento);
}
