using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>O destino escolhido em Mover para. O responsável nulo indica Sem responsável.</summary>
public sealed record PedidoDeVinculo(
    [property: JsonRequired] string CartaoId, [property: JsonRequired] Guid? ResponsavelId, [property: JsonRequired] int VersaoEsperada);
public sealed record VinculoConfirmado(string CartaoId, Guid? ResponsavelId, int Versao);
public enum ResultadoDoVinculo { Salvo, NaoEncontrado, Conflito }
public sealed record GravacaoDoVinculo(ResultadoDoVinculo Resultado, VinculoConfirmado? Vinculo = null);

public interface IVinculosDeCartao
{
    Task<GravacaoDoVinculo> VincularAsync(ContaId conta, PedidoDeVinculo pedido, CancellationToken cancelamento);
}

/// <summary>Sem quantidade, o cartão não está no mês inicial, com a fatura aberta ou fechada. Sem subtotal, o valor dele ainda não é conhecido.</summary>
public sealed record CartaoConfigurado(string Id, string Nome, string Instituicao, string? Final, string? Bandeira,
    int? Quantidade, ValorExibido? Subtotal, Guid? ResponsavelId, int Versao);
/// <summary>
/// Os cartões de uma pessoa. O total é parcial quando falta o valor de um cartão do mês inicial. <c>Limites</c> fica nulo
/// quando ela não tem cartão vinculado, porque só quem tem pode ter limite.
/// </summary>
public sealed record CartoesDoResponsavel(Responsavel Responsavel, ValorExibido? Total, bool TotalParcial,
    int CartoesNaFatura, IReadOnlyList<CartaoConfigurado> Cartoes, LimitesExibidos? Limites = null);
/// <summary>
/// Uma coluna por pessoa. A convidada recebe só as dela e, em <c>Pessoas</c>, os nomes de todas, que definem a cor de cada uma.
/// Para a ADM, <c>Pessoas</c> fica nulo, porque as colunas já trazem todas.
/// </summary>
public sealed record CartoesConfigurados(
    IReadOnlyList<CartaoConfigurado> SemResponsavel, IReadOnlyList<CartoesDoResponsavel> Responsaveis, IReadOnlyList<Responsavel>? Pessoas = null);

/// <summary>O catálogo de Configurações, montado só com o que já foi importado.</summary>
public sealed class ConsultarCartoes(ILeiturasFatura leituras)
{
    /// <summary>Só as colunas de quem a convidada alcança, com os nomes como ela os lê.</summary>
    public async Task<CartoesConfigurados> ExecutarParaConvidadaAsync(
        ContaId conta, IReadOnlyList<Responsavel> alcancados, CancellationToken cancelamento)
    {
        var alcancadas = alcancados.Select(pessoa => pessoa.Id).ToHashSet();
        var colunas = (await ExecutarAsync(conta, cancelamento)).Responsaveis
            .Select(coluna => coluna with { Responsavel = coluna.Responsavel with { Nome = FaturaDaConvidada.NomeDe(coluna.Responsavel) } }).ToArray();
        return new([], [.. colunas.Where(coluna => alcancadas.Contains(coluna.Responsavel.Id))], [.. colunas.Select(coluna => coluna.Responsavel)]);
    }

    public async Task<CartoesConfigurados> ExecutarAsync(ContaId conta, CancellationToken cancelamento)
    {
        var leitura = await leituras.ConsultarAsync(conta, cancelamento);
        if (leitura is null) return new([], [new(Responsavel.Voce, Exibicao.Dinheiro(0), false, 0, [])]);

        var mes = MesesDaFatura.Inicial(leitura);
        var doMes = CartoesDoMes.De(leitura, mes);
        var naFatura = doMes.ToDictionary(cartao => ChaveDoCartao.De(cartao.Ciclo), cartao => cartao.Ciclo);
        var linhas = ConsultarFaturas.LancamentosDoMes(leitura, mes).ToLookup(item => ChaveDoCartao.De(item.Cobranca));
        var cobertura = CoberturaDaFatura.Integral(leitura, mes, doMes, linhas);
        var cartoes = ConsultarFaturas.OrdenarCiclos(leitura.Ciclos.Concat(naFatura.Values).GroupBy(ChaveDoCartao.De)
            .Select(ciclos => naFatura.GetValueOrDefault(ciclos.Key) ?? ciclos.MaxBy(ciclo => ciclo.Mes, StringComparer.Ordinal)!))
            .Select(ciclo =>
            {
                var chave = ChaveDoCartao.De(ciclo);
                var vinculo = leitura.Vinculos.GetValueOrDefault(chave, VinculoDoCartao.Inicial);
                var conhecido = cobertura.Cartoes.GetValueOrDefault(chave)?.ValorConhecido ?? false;
                var centavos = linhas[chave].Sum(item => (decimal)item.CentavosNoTotal);
                return (Centavos: conhecido ? centavos : 0, Exibido: new CartaoConfigurado(chave.Id, ConsultarFaturas.NomeDoCartao(ciclo),
                    ciclo.Banco, ciclo.Final, ciclo.Bandeira, naFatura.ContainsKey(chave) ? linhas[chave].Count() : null,
                    conhecido ? Exibicao.Dinheiro(centavos) : null, vinculo.ResponsavelId, vinculo.Versao));
            }).ToLookup(cartao => cartao.Exibido.ResponsavelId);

        return new([.. cartoes[null].Select(cartao => cartao.Exibido)],
            [.. ConsultarFaturas.Ordenar(leitura.Responsaveis.Append(Responsavel.Voce)).Select(responsavel =>
            {
                var dele = cartoes[responsavel.Id].ToArray();
                var contados = dele.Where(cartao => cartao.Exibido.Quantidade is not null).ToArray();
                var conhecidos = contados.Count(cartao => cartao.Exibido.Subtotal is not null);
                return new CartoesDoResponsavel(responsavel,
                    contados.Length > 0 && conhecidos == 0 ? null : Exibicao.Dinheiro(contados.Sum(cartao => cartao.Centavos)),
                    conhecidos > 0 && conhecidos < contados.Length, contados.Length, [.. dele.Select(cartao => cartao.Exibido)],
                    dele.Length == 0 ? null : leitura.Limites.GetValueOrDefault(responsavel.Id, LimitesDoResponsavel.Inicial).Exibir());
            })]);
    }
}
