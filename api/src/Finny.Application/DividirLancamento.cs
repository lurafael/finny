using System.Globalization;
using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>As partes escolhidas, com a versão e o valor da compra que a ADM estava vendo. A segunda parte é o restante. O alcance é obrigatório no gasto que se repete.</summary>
public sealed record EscolhaDeDivisao(
    [property: JsonRequired] int Versao, [property: JsonRequired] long ValorDoLancamentoCentavos,
    [property: JsonRequired] Guid PrimeiroResponsavelId, [property: JsonRequired] Guid SegundoResponsavelId,
    [property: JsonRequired] long PrimeiraParteCentavos, string? Alcance = null, string? Comprovante = null);

public sealed record DesfazimentoDaDivisao(
    [property: JsonRequired] int Versao, [property: JsonRequired] long ValorDoLancamentoCentavos, string? Comprovante = null);

/// <summary>O desfecho da escrita, a versão que ela confirmou e quantos lançamentos mudaram.</summary>
public sealed record GravacaoDaDivisao(ResultadoDaAtribuicao Resultado, int Versao = 0, int Quantidade = 1, bool ComProximos = false,
    MarcasDaEdicao? Marcas = null);

/// <summary>
/// A versão é a da própria escrita. A fatura é lida depois e pode trazer uma edição mais nova. <c>Quantidade</c> passa
/// de um quando o desfazimento alcança as parcelas divididas na mesma operação. <c>ComProximos</c> indica que os
/// próximos meses de um gasto que se repete também mudaram.
/// </summary>
public sealed record DivisaoConfirmada(int VersaoConfirmada, int Quantidade, FaturaAberta Fatura, bool ComProximos = false);

public static class DividirLancamento
{
    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>O campo e o motivo da recusa ou nulo quando as partes são válidas para o valor informado.</summary>
    public static (string Campo, string Motivo)? Recusar(EscolhaDeDivisao escolha)
    {
        if (escolha.ValorDoLancamentoCentavos < 2)
            return ("valorDoLancamentoCentavos", "Só uma compra a partir de R$ 0,02 pode ser dividida.");
        if (escolha.PrimeiraParteCentavos <= 0 || escolha.PrimeiraParteCentavos >= escolha.ValorDoLancamentoCentavos)
            return ("primeiraParteCentavos", string.Create(Portugues,
                $"Informe um valor entre R$ 0,01 e R$ {(escolha.ValorDoLancamentoCentavos - 1) / 100m:N2}."));
        return escolha.PrimeiroResponsavelId == escolha.SegundoResponsavelId
            ? ("segundoResponsavelId", "Escolha duas pessoas diferentes.") : AlcanceDoGasto.Recusar(escolha.Alcance);
    }

    public static Divisao Partes(EscolhaDeDivisao escolha) => new(
        escolha.PrimeiroResponsavelId, escolha.SegundoResponsavelId, escolha.PrimeiraParteCentavos,
        escolha.ValorDoLancamentoCentavos - escolha.PrimeiraParteCentavos);

    /// <summary>A compra continua elegível, com a versão e o valor que a ADM estava vendo.</summary>
    public static bool PodeGravar(LeituraPersistida leitura, Guid lancamento, int versao, long valorCentavos) =>
        AtribuirCompra.PodeEditar(leitura, lancamento) &&
        leitura.Atribuicoes.GetValueOrDefault(lancamento, Atribuicao.Inicial).Versao == versao &&
        leitura.Cobrancas.Any(item => item.Id == lancamento && item.Cobranca.Centavos == valorCentavos);
}
