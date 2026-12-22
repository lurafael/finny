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

/// <summary>Sem quantidade, o cartão não está na fatura em aberto. Sem subtotal, o valor dele ainda não é conhecido.</summary>
public sealed record CartaoConfigurado(string Id, string Nome, string Instituicao, string? Final, string? Bandeira,
    int? Quantidade, ValorExibido? Subtotal, Guid? ResponsavelId, int Versao);
/// <summary>Os cartões de uma pessoa. O total é parcial quando falta o valor de um cartão da fatura em aberto.</summary>
public sealed record CartoesDoResponsavel(Responsavel Responsavel, ValorExibido? Total, bool TotalParcial,
    int CartoesNaFatura, IReadOnlyList<CartaoConfigurado> Cartoes);
public sealed record CartoesConfigurados(
    IReadOnlyList<CartaoConfigurado> SemResponsavel, IReadOnlyList<CartoesDoResponsavel> Responsaveis);

/// <summary>O catálogo de Configurações, montado só com o que já foi importado.</summary>
public sealed class ConsultarCartoes(ILeiturasFatura leituras)
{
    public async Task<CartoesConfigurados> ExecutarAsync(ContaId conta, CancellationToken cancelamento)
    {
        var leitura = await leituras.ConsultarAsync(conta, cancelamento);
        if (leitura is null) return new([], [new(Responsavel.Voce, Exibicao.Dinheiro(0), false, 0, [])]);

        var abertos = ConsultarFaturas.CiclosAbertos(leitura).ToDictionary(ChaveDoCartao.De);
        var linhas = ConsultarFaturas.LancamentosDoRecorte(leitura).ToLookup(item => ChaveDoCartao.De(item.Cobranca));
        var cobertura = CoberturaDaFatura.Integral(leitura, ConsultarFaturas.MesAberto(leitura), [.. abertos.Values], linhas);
        var cartoes = ConsultarFaturas.OrdenarCiclos(leitura.Ciclos.GroupBy(ChaveDoCartao.De)
            .Select(ciclos => abertos.GetValueOrDefault(ciclos.Key) ?? ciclos.MaxBy(ciclo => ciclo.Mes, StringComparer.Ordinal)!))
            .Select(ciclo =>
            {
                var chave = ChaveDoCartao.De(ciclo);
                var vinculo = leitura.Vinculos.GetValueOrDefault(chave, VinculoDoCartao.Inicial);
                var conhecido = cobertura.Cartoes.GetValueOrDefault(chave)?.ValorConhecido ?? false;
                var centavos = linhas[chave].Sum(item => (decimal)item.Cobranca.Centavos);
                return (Centavos: conhecido ? centavos : 0, Exibido: new CartaoConfigurado(chave.Id, ConsultarFaturas.NomeDoCartao(ciclo),
                    ciclo.Instituicao, ciclo.Final, ciclo.Bandeira, abertos.ContainsKey(chave) ? linhas[chave].Count() : null,
                    conhecido ? Exibicao.Dinheiro(centavos) : null, vinculo.ResponsavelId, vinculo.Versao));
            }).ToLookup(cartao => cartao.Exibido.ResponsavelId);

        return new([.. cartoes[null].Select(cartao => cartao.Exibido)],
            [.. ConsultarFaturas.Ordenar(leitura.Responsaveis.Append(Responsavel.Voce)).Select(responsavel =>
            {
                var dele = cartoes[responsavel.Id].ToArray();
                var naFatura = dele.Where(cartao => cartao.Exibido.Quantidade is not null).ToArray();
                var conhecidos = naFatura.Count(cartao => cartao.Exibido.Subtotal is not null);
                return new CartoesDoResponsavel(responsavel,
                    naFatura.Length > 0 && conhecidos == 0 ? null : Exibicao.Dinheiro(naFatura.Sum(cartao => cartao.Centavos)),
                    conhecidos > 0 && conhecidos < naFatura.Length, naFatura.Length, [.. dele.Select(cartao => cartao.Exibido)]);
            })]);
    }
}
