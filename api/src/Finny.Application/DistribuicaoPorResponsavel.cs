using Finny.Domain;

namespace Finny.Application;

/// <summary>Define um único responsável para cada ocorrência, sem mudar o valor nem o cartão dela.</summary>
public sealed class DistribuicaoPorResponsavel(LeituraPersistida leitura, IReadOnlyList<Ocorrencia> recorte)
{
    private readonly Dictionary<Guid, Responsavel> responsaveis = leitura.Responsaveis.ToDictionary(item => item.Id);
    private readonly Dictionary<Guid, Ocorrencia> comprasEstornadas = LigarEstornos(recorte);

    public Atribuicao Atribuicao(Ocorrencia compra) =>
        leitura.Atribuicoes.GetValueOrDefault(compra.Id, Application.Atribuicao.Inicial);

    /// <summary>A compra segue a escolha da ADM, e o estorno segue a parcela que ele devolve. O restante fica com Você.</summary>
    public Responsavel De(Ocorrencia item)
    {
        var compra = item.Cobranca.Natureza == Natureza.Compra ? item : comprasEstornadas.GetValueOrDefault(item.Id);
        return compra is null ? Responsavel.Voce
            : responsaveis.GetValueOrDefault(Atribuicao(compra).ResponsavelId, Responsavel.Voce);
    }

    /// <summary>Liga o estorno à parcela só quando há exatamente um de cada. Com outro igual, o vínculo seria um palpite.</summary>
    private static Dictionary<Guid, Ocorrencia> LigarEstornos(IEnumerable<Ocorrencia> recorte) => recorte
        .Select(item => (Item: item, Chave: EstornosParcelados.Identificar(item.Cobranca)))
        .Where(linha => linha.Chave is not null)
        .GroupBy(linha => (linha.Chave, linha.Item.Cobranca.Parcela), linha => linha.Item)
        .Select(parcela => parcela.ToLookup(item => item.Cobranca.Natureza))
        .Where(parcela => parcela[Natureza.Compra].Count() == 1 && parcela[Natureza.Estorno].Count() == 1)
        .ToDictionary(parcela => parcela[Natureza.Estorno].Single().Id, parcela => parcela[Natureza.Compra].Single());
}
