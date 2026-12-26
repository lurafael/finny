using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>Quanto a ADM combinou que uma pessoa pode gastar por mês em cada categoria. Nulo, a categoria não tem limite.</summary>
public sealed record LimitesDoResponsavel(long? ParceladosCentavos, long? ComprasDoMesCentavos, int Versao)
{
    private const long ValorMaximoEmCentavos = 99_999_999;

    public static readonly LimitesDoResponsavel Inicial = new(null, null, 0);

    public long? De(CategoriaDaFatura categoria) =>
        categoria == CategoriaDaFatura.Parcelados ? ParceladosCentavos
            : categoria == CategoriaDaFatura.ComprasDoMes ? ComprasDoMesCentavos : null;

    public LimitesExibidos Exibir() => new(Exibir(ParceladosCentavos), Exibir(ComprasDoMesCentavos), Versao);

    /// <summary>O motivo da recusa ou nulo quando o valor pode ser gravado.</summary>
    public static string? Recusar(long? centavos) => centavos switch
    {
        <= 0 => "Informe um valor maior que zero.",
        > ValorMaximoEmCentavos => "Informe um valor de até R$ 999.999,99.",
        _ => null,
    };

    private static ValorExibido? Exibir(long? centavos) => centavos is { } valor ? Exibicao.Dinheiro(valor) : null;
}

/// <summary>Os limites como a tela mostra. A versão volta na gravação, para uma janela antiga não apagar a mudança de outra.</summary>
public sealed record LimitesExibidos(ValorExibido? Parcelados, ValorExibido? ComprasDoMes, int Versao);

/// <summary>Os dois limites que a ADM quer deixar gravados. O nulo tira o limite da categoria.</summary>
public sealed record PedidoDeLimites(
    [property: JsonRequired] long? ParceladosCentavos, [property: JsonRequired] long? ComprasDoMesCentavos,
    [property: JsonRequired] int VersaoEsperada);
public enum ResultadoDosLimites { Salvo, NaoEncontrado, Conflito }
public sealed record GravacaoDosLimites(ResultadoDosLimites Resultado, LimitesExibidos? Limites = null);

public interface ILimitesDosResponsaveis
{
    /// <summary>Grava os limites de quem tem cartão vinculado. Sem cartão, ou com a versão antiga, o resultado é conflito.</summary>
    Task<GravacaoDosLimites> LimitarAsync(ContaId conta, Guid responsavel, PedidoDeLimites pedido, CancellationToken cancelamento);
}

/// <summary>
/// A comparação do gasto com o limite. <c>Situacao</c> é <c>dentro</c>, <c>quase</c> ou <c>estourou</c>. <c>Diferenca</c> é
/// quanto resta ou quanto passou, sempre sem sinal. <c>Gasto</c> é o que conta no limite: as <c>Compras</c> nos cartões da
/// pessoa, os <c>Estornos</c> delas, que vêm negativos, e a parte em <c>OutrosCartoes</c>, já com os estornos. Os dois últimos ficam
/// nulos quando são zero. A coluna mostra as compras com os estornos descontados.
/// </summary>
public sealed record UsoDoLimite(string Situacao, long Porcentagem, ValorExibido Diferenca, ValorExibido Valor, ValorExibido Gasto,
    ValorExibido Compras, ValorExibido? Estornos, ValorExibido? OutrosCartoes)
{
    private const int PorcentagemDeAlerta = 90;

    internal static UsoDoLimite Comparar(long limite, decimal compras, decimal estornos, decimal emOutrosCartoes)
    {
        var gasto = compras + estornos + emOutrosCartoes;
        var porcentagem = (long)Math.Round(gasto * 100 / limite, MidpointRounding.AwayFromZero);
        return new(gasto > limite ? "estourou" : porcentagem >= PorcentagemDeAlerta ? "quase" : "dentro",
            Math.Max(0, porcentagem), Exibicao.Dinheiro(Math.Abs(limite - gasto)), Exibicao.Dinheiro(limite),
            Exibicao.Dinheiro(gasto), Exibicao.Dinheiro(compras), Parcela(estornos), Parcela(emOutrosCartoes));

        static ValorExibido? Parcela(decimal centavos) => centavos == 0 ? null : Exibicao.Dinheiro(centavos);
    }
}
