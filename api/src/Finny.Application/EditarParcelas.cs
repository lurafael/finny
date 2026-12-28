using System.Text.Json;
using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// A ação da ADM sobre todas as parcelas. <c>atribuir</c> usa um responsável já disponível ou o nome de um novo.
/// <c>dividir</c> usa as duas pessoas, metade para cada.
/// </summary>
public sealed record EdicaoDeParcelas(
    [property: JsonRequired] string Acao, Guid? ResponsavelId = null, string? Nome = null,
    Guid? PrimeiroResponsavelId = null, Guid? SegundoResponsavelId = null)
{
    public const string Atribuir = "atribuir";
    public const string Dividir = "dividir";

    /// <summary>O campo e o motivo da recusa ou nulo quando a edição pode ser planejada.</summary>
    public (string Campo, string Motivo)? Recusar() => Acao switch
    {
        Atribuir => AtribuirCompra.Recusar(Escolha),
        Dividir when PrimeiroResponsavelId is null || SegundoResponsavelId is null =>
            ("segundoResponsavelId", "Informe as duas pessoas."),
        Dividir when PrimeiroResponsavelId == SegundoResponsavelId =>
            ("segundoResponsavelId", "Escolha duas pessoas diferentes."),
        Dividir => null,
        _ => ("acao", "Escolha uma ação da lista."),
    };

    /// <summary>A escolha nas regras da edição individual. A versão vai no pedido.</summary>
    internal EscolhaDeResponsavel Escolha => new(0, ResponsavelId, Nome);
}

/// <summary>
/// <c>Versao</c> é a da parcela em que a ADM abriu o menu. Repetir o mesmo pedido não grava de novo.
/// </summary>
public sealed record PedidoDeParcelas(
    [property: JsonRequired] Guid OperacaoId, [property: JsonRequired] int Versao,
    [property: JsonRequired] EdicaoDeParcelas Edicao)
{
    public (string Campo, string Motivo)? Recusar() => OperacaoId == Guid.Empty
        ? ("operacaoId", "Informe o identificador da operação.") : Edicao.Recusar();

    /// <summary>O conteúdo que identifica o pedido quando o mesmo identificador chega de novo.</summary>
    public string Conteudo(Guid ancora) => JsonSerializer.Serialize(new { ancora, Versao, Edicao });
}

/// <summary><c>Estado</c> é <c>confirmada</c> ou <c>desfeita</c>.</summary>
public sealed record OperacaoDeParcelas(Guid OperacaoId, string Estado, int QuantidadeAlterada, FaturaAberta Fatura);

/// <summary>O desfecho da edição de todas as parcelas. O motivo explica um conflito para a ADM.</summary>
public sealed record RespostaDeParcelas<T>(ResultadoDaAtribuicao Resultado, T? Valor = null, string? Motivo = null) where T : class
{
    public static readonly RespostaDeParcelas<T> NaoEncontrada = new(ResultadoDaAtribuicao.NaoEncontrada);
    public static RespostaDeParcelas<T> Conflito(string motivo) => new(ResultadoDaAtribuicao.Conflito, Motivo: motivo);
}

/// <summary><c>Marcas</c> só vem no lote da convidada. As parcelas são sempre do cartão dela e não saem do alcance.</summary>
public sealed record GravacaoDeParcelas(string Estado, int QuantidadeAlterada, MarcasDaEdicao? Marcas = null);

/// <summary>Grava e desfaz a edição de todas as parcelas de uma compra. A resposta traz a fatura do mês pedido.</summary>
public sealed class EditarParcelas(ILeiturasFatura leituras, IFilaDeAtualizacoes atualizacoes, ConsultarFaturas consultar)
{
    public async Task<RespostaDeParcelas<OperacaoDeParcelas>> ExecutarAsync(
        QuemEdita quem, Guid ancora, PedidoDeParcelas pedido, string? mes, CancellationToken cancelamento) =>
        await ResponderAsync(quem, pedido.OperacaoId, mes, await leituras.EditarParcelasAsync(
            quem, ancora, pedido, await atualizacoes.OcupadaAsync(quem.Conta, cancelamento), cancelamento), cancelamento);

    public async Task<RespostaDeParcelas<OperacaoDeParcelas>> DesfazerAsync(
        QuemEdita quem, Guid operacao, string? mes, CancellationToken cancelamento) =>
        await ResponderAsync(quem, operacao, mes, await leituras.DesfazerParcelasAsync(
            quem, operacao, await atualizacoes.OcupadaAsync(quem.Conta, cancelamento), cancelamento), cancelamento);

    private async Task<RespostaDeParcelas<OperacaoDeParcelas>> ResponderAsync(QuemEdita quem, Guid operacao, string? mes,
        RespostaDeParcelas<GravacaoDeParcelas> gravacao, CancellationToken cancelamento) =>
        gravacao.Valor is not { } salva ? new(gravacao.Resultado, Motivo: gravacao.Motivo)
            : new(gravacao.Resultado, new(operacao, salva.Estado, salva.QuantidadeAlterada,
                await consultar.ExecutarAsync(quem, mes, cancelamento)));
}
