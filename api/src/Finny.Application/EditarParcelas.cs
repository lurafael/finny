using System.Text.Json;
using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// A ação da ADM sobre a série. <c>atribuir</c> usa um responsável já disponível ou o nome de um novo. <c>dividir</c>
/// usa as duas pessoas, metade para cada. <c>editarDivisao</c> usa também a primeira parte e o valor da parcela em
/// que a ADM abriu a janela. <c>desfazerDivisao</c> não leva outros campos.
/// </summary>
public sealed record EdicaoDeParcelas(
    [property: JsonRequired] string Acao, Guid? ResponsavelId = null, string? Nome = null,
    Guid? PrimeiroResponsavelId = null, Guid? SegundoResponsavelId = null,
    long? PrimeiraParteCentavos = null, long? ValorDoLancamentoCentavos = null)
{
    public const string Atribuir = "atribuir";
    public const string Dividir = "dividir";
    public const string EditarDivisao = "editarDivisao";
    public const string DesfazerDivisao = "desfazerDivisao";

    /// <summary>O campo e o motivo da recusa ou nulo quando a edição pode ser planejada.</summary>
    public (string Campo, string Motivo)? Recusar() => Acao switch
    {
        Atribuir => AtribuirCompra.Recusar(Escolha),
        DesfazerDivisao => null,
        Dividir or EditarDivisao when PrimeiroResponsavelId is null || SegundoResponsavelId is null =>
            ("segundoResponsavelId", "Informe as duas pessoas."),
        Dividir => PrimeiroResponsavelId == SegundoResponsavelId
            ? ("segundoResponsavelId", "Escolha duas pessoas diferentes.") : null,
        EditarDivisao => DividirLancamento.Recusar(new(0, ValorDoLancamentoCentavos ?? 0,
            PrimeiroResponsavelId!.Value, SegundoResponsavelId!.Value, PrimeiraParteCentavos ?? 0)),
        _ => ("acao", "Escolha uma ação da lista."),
    };

    /// <summary>A escolha nas regras da edição individual. A versão de cada parcela vai no retrato.</summary>
    internal EscolhaDeResponsavel Escolha => new(0, ResponsavelId, Nome);
}

/// <summary>O pedido da ADM depois de conferir a prévia. Repetir o mesmo pedido não grava de novo.</summary>
public sealed record ConfirmacaoDeParcelas(
    [property: JsonRequired] Guid OperacaoId, [property: JsonRequired] EdicaoDeParcelas Edicao,
    [property: JsonRequired] bool MesmaCompra, [property: JsonRequired] string Retrato)
{
    public (string Campo, string Motivo)? Recusar() =>
        OperacaoId == Guid.Empty ? ("operacaoId", "Informe o identificador da operação.")
        : !MesmaCompra ? ("mesmaCompra", "Confirme que as parcelas são da mesma compra.")
        : Edicao.Recusar();

    /// <summary>O conteúdo que identifica o pedido quando o mesmo identificador chega de novo.</summary>
    public string Conteudo(Guid ancora) => JsonSerializer.Serialize(new { ancora, Edicao, Retrato });
}

/// <summary><c>Atual</c> e <c>Proposto</c> trazem uma parte quando a parcela fica inteira e duas quando fica dividida.</summary>
public sealed record ParcelaDaPrevia(Guid Id, int Numero, string Ciclo, string Vencimento, ValorExibido Valor,
    int Versao, IReadOnlyList<ParteExibida> Atual, IReadOnlyList<ParteExibida> Proposto, bool Altera);
/// <summary><c>Situacao</c> é <c>fechada</c>, <c>pendente</c> ou <c>ausente</c>.</summary>
public sealed record ParcelaForaDaEdicao(int Numero, string Situacao, string? Vencimento, string Motivo);
/// <summary>As parcelas que a ADM confere. O retrato muda quando qualquer dado conferido muda.</summary>
public sealed record PreviaDeParcelas(string Cartao, string Loja, string DataCompra, int TotalParcelas,
    IReadOnlyList<ParcelaDaPrevia> Parcelas, IReadOnlyList<ParcelaForaDaEdicao> Excluidas,
    int QuantidadeAAlterar, string Retrato);
/// <summary><c>Estado</c> é <c>confirmada</c> ou <c>desfeita</c>.</summary>
public sealed record OperacaoDeParcelas(Guid OperacaoId, string Estado, int QuantidadeAlterada, FaturaAberta Fatura);

/// <summary>O desfecho da edição em série. O motivo explica um conflito para a ADM.</summary>
public sealed record RespostaDeParcelas<T>(ResultadoDaAtribuicao Resultado, T? Valor = null, string? Motivo = null) where T : class
{
    public static readonly RespostaDeParcelas<T> NaoEncontrada = new(ResultadoDaAtribuicao.NaoEncontrada);
    public static RespostaDeParcelas<T> Conflito(string motivo) => new(ResultadoDaAtribuicao.Conflito, Motivo: motivo);
}

public sealed record GravacaoDeParcelas(string Estado, int QuantidadeAlterada);

/// <summary>Mostra, confirma e desfaz a edição de todas as parcelas de uma compra.</summary>
public sealed class EditarParcelas(ILeiturasFatura leituras, AtualizacoesEmAndamento atualizacoes, ConsultarFaturas consultar)
{
    public async Task<RespostaDeParcelas<PreviaDeParcelas>> PreverAsync(
        ContaId conta, Guid ancora, EdicaoDeParcelas edicao, CancellationToken cancelamento)
    {
        var leitura = await leituras.ConsultarAsync(conta, cancelamento);
        if (leitura is null) return RespostaDeParcelas<PreviaDeParcelas>.NaoEncontrada;
        var plano = PlanoDeParcelas.Criar(leitura, ancora, edicao, atualizacoes.EmAndamento(conta));
        return new(plano.Resultado, plano.Valor?.Exibir(), plano.Motivo);
    }

    public async Task<RespostaDeParcelas<OperacaoDeParcelas>> ConfirmarAsync(
        ContaId conta, Guid ancora, ConfirmacaoDeParcelas pedido, CancellationToken cancelamento) =>
        await ResponderAsync(conta, pedido.OperacaoId, await leituras.EditarParcelasAsync(
            conta, ancora, pedido, atualizacoes.EmAndamento(conta), cancelamento), cancelamento);

    public async Task<RespostaDeParcelas<OperacaoDeParcelas>> DesfazerAsync(
        ContaId conta, Guid operacao, CancellationToken cancelamento) =>
        await ResponderAsync(conta, operacao, await leituras.DesfazerParcelasAsync(
            conta, operacao, atualizacoes.EmAndamento(conta), cancelamento), cancelamento);

    private async Task<RespostaDeParcelas<OperacaoDeParcelas>> ResponderAsync(ContaId conta, Guid operacao,
        RespostaDeParcelas<GravacaoDeParcelas> gravacao, CancellationToken cancelamento) =>
        gravacao.Valor is not { } salva ? new(gravacao.Resultado, Motivo: gravacao.Motivo)
            : new(gravacao.Resultado, new(operacao, salva.Estado, salva.QuantidadeAlterada,
                await consultar.ExecutarAsync(conta, cancelamento)));
}
