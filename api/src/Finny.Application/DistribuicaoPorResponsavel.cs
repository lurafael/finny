using Finny.Domain;

namespace Finny.Application;

/// <summary>Quanto de uma ocorrência cabe a uma pessoa.</summary>
public sealed record ParteDoResponsavel(Responsavel Responsavel, long Centavos);

/// <summary>Distribui cada ocorrência entre os responsáveis, sem mudar o valor nem o cartão dela.</summary>
public sealed class DistribuicaoPorResponsavel(LeituraPersistida leitura, IReadOnlyList<Ocorrencia> recorte)
{
    private readonly Dictionary<Guid, Responsavel> responsaveis = leitura.Responsaveis.ToDictionary(item => item.Id);
    private readonly Dictionary<Guid, Ocorrencia> comprasEstornadas = LigarEstornos(recorte);
    private readonly Dictionary<Guid, Ocorrencia> comprasNoMes = LigarAsCompras(recorte);

    public Atribuicao Atribuicao(Ocorrencia compra) =>
        leitura.Atribuicoes.GetValueOrDefault(compra.Id, Application.Atribuicao.Inicial);

    public bool EstaDividida(Ocorrencia compra) => leitura.Divisoes.ContainsKey(compra.Id);

    /// <summary>A compra que o estorno devolve ou nulo quando o Finny não sabe qual é.</summary>
    public Ocorrencia? CompraEstornada(Ocorrencia estorno) => comprasEstornadas.GetValueOrDefault(estorno.Id);

    /// <summary>
    /// A compra parcelada de que o estorno faz parte, mesmo quando a parcela dele foi cobrada em outra fatura. Nulo quando nenhuma
    /// parcela dela está no mês ou há outra compra igual.
    /// </summary>
    public Ocorrencia? CompraDoEstorno(Ocorrencia estorno) => CompraEstornada(estorno) ?? comprasNoMes.GetValueOrDefault(estorno.Id);

    /// <summary>
    /// A compra segue a escolha da ADM, inteira ou em duas partes. O estorno ou encargo que ela atribuiu fica com a pessoa
    /// escolhida. Sem essa escolha, o estorno segue a parcela que ele devolve, na mesma proporção, e o restante fica com quem tinha o cartão na chegada.
    /// </summary>
    public IReadOnlyList<ParteDoResponsavel> Partes(Ocorrencia item)
    {
        var centavos = item.Cobranca.Centavos;
        var ehCompra = item.Cobranca.Natureza == Natureza.Compra;
        if (!ehCompra && Atribuicao(item) is { Propria: true } escolhida)
            return [new(Encontrar(escolhida.ResponsavelId), centavos)];
        var compra = ehCompra ? item : CompraEstornada(item);
        if (compra is null) return [new(Encontrar(Atribuicao(item).ResponsavelId), centavos)];
        if (!leitura.Divisoes.TryGetValue(compra.Id, out var divisao))
            return [new(Encontrar(Atribuicao(compra).ResponsavelId), centavos)];

        var (primeira, segunda) = ehCompra
            ? (divisao.PrimeiraParteCentavos, divisao.SegundaParteCentavos) : divisao.Ratear(centavos);
        return [new(Encontrar(divisao.PrimeiroResponsavelId), primeira), new(Encontrar(divisao.SegundoResponsavelId), segunda)];
    }

    public IReadOnlyList<ParteDoResponsavel> PartesNoTotal(Ocorrencia item) =>
        item.OcultaDoTotal ? [] : Partes(item);

    /// <summary>Quanto de cada ocorrência cabe à pessoa, mesmo oculta do total. Nulo quando ela não tem parte ou não há pessoa.</summary>
    public Func<Ocorrencia, decimal?> ParteDe(Guid? pessoa) => item =>
        Partes(item).FirstOrDefault(parte => parte.Responsavel.Id == pessoa)?.Centavos;

    /// <summary>Os nomes de quem responde pela ocorrência, como <c>Você e Gabi</c>.</summary>
    public string Nomes(Ocorrencia item) => string.Join(" e ", Partes(item).Select(parte => parte.Responsavel.Nome));

    private Responsavel Encontrar(Guid id) => responsaveis.GetValueOrDefault(id, Responsavel.Voce);

    /// <summary>Liga o estorno à parcela só quando há exatamente um de cada. Com outro igual, o vínculo seria um palpite.</summary>
    private static Dictionary<Guid, Ocorrencia> LigarEstornos(IEnumerable<Ocorrencia> recorte) => recorte
        .Select(item => (Item: item, Chave: EstornosParcelados.Identificar(item.Cobranca)))
        .Where(linha => linha.Chave is not null)
        .GroupBy(linha => (linha.Chave, linha.Item.Cobranca.Parcela), linha => linha.Item)
        .Select(parcela => parcela.ToLookup(item => item.Cobranca.Natureza))
        .Where(parcela => parcela[Natureza.Compra].Count() == 1 && parcela[Natureza.Estorno].Count() == 1)
        .ToDictionary(parcela => parcela[Natureza.Estorno].Single().Id, parcela => parcela[Natureza.Compra].Single());

    /// <summary>Liga cada estorno a uma parcela da mesma compra. Uma parcela repetida indica duas compras iguais, e nada é ligado.</summary>
    private static Dictionary<Guid, Ocorrencia> LigarAsCompras(IEnumerable<Ocorrencia> recorte) => recorte
        .Select(item => (Item: item, Chave: EstornosParcelados.Identificar(item.Cobranca)))
        .Where(linha => linha.Chave is not null)
        .GroupBy(linha => linha.Chave, linha => linha.Item)
        .Where(compra => compra.GroupBy(item => (item.Cobranca.Natureza, item.Cobranca.Parcela)).All(parcela => parcela.Count() == 1))
        .Select(compra => compra.ToLookup(item => item.Cobranca.Natureza))
        .Where(compra => compra[Natureza.Compra].Any())
        .SelectMany(compra => compra[Natureza.Estorno], (compra, estorno) => (estorno.Id, Parcela: compra[Natureza.Compra].MinBy(item => item.OcultaDoTotal)!))
        .ToDictionary(par => par.Id, par => par.Parcela);
}
