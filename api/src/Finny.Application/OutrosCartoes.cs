using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// O que a pessoa da aba tem em uma compra, estorno ou encargo de outro cartão. <c>Valor</c> é só a parte dela.
/// <c>ValorDaCompra</c> fica nulo quando a parte é o valor inteiro. A linha é só para consulta.
/// </summary>
public sealed record ParteEmOutroCartao(
    Guid Id, string Descricao, string Data, DateOnly? Dia, string Tipo, ValorExibido Valor, ValorExibido? ValorDaCompra,
    string? Responsavel, string Cartao);

/// <summary>
/// As partes da pessoa em cartões que não estão vinculados a ela. <c>Total</c> fica nulo quando nada é conhecido e a leitura está
/// incompleta. <c>TotalComPix</c> soma também a parte dela em <see cref="PixEOutros"/> e segue a mesma regra. O mês é o da fatura.
/// </summary>
public sealed record OutrosCartoesExibido(
    string? MesExibicao, ValorExibido? Total, ValorExibido TotalVisivel, ValorExibido? TotalComPix, ValorExibido TotalVisivelComPix,
    int QuantidadeTotal, int QuantidadeVisivel, IReadOnlyList<ParteEmOutroCartao> Lancamentos,
    IReadOnlyList<ParteDoCartao> Partes);

/// <summary>
/// Reúne o que cabe a uma pessoa em cartões de outras pessoas ou sem responsável, dentro da fatura em aberto. O total da
/// aba soma isso à fatura dos cartões dela, e o que está oculto do total não aparece.
/// </summary>
internal static class OutrosCartoes
{
    public static OutrosCartoesExibido Projetar(LeituraPersistida leitura, Guid pessoa, ILookup<ChaveDoCartao, Ocorrencia> itens,
        IReadOnlyList<LinhaDaRevisao> linhas, IReadOnlyList<LinhaDaRevisao> gastos, CriteriosDaRevisao criterios, DistribuicaoPorResponsavel distribuicao)
    {
        var ciclos = Cartoes(leitura, pessoa);
        var visiveis = linhas.Where(linha => linha.Correspondentes(criterios).Length > 0).ToArray();
        var mes = ConsultarFaturas.MesAberto(leitura);
        var leituraCompleta = CoberturaDaFatura.DosCartoes(leitura, mes, ciclos, itens)
            .Cartoes.Values.All(cartao => cartao.Completo);
        var nomes = ciclos.ToDictionary(ChaveDoCartao.De, ConsultarFaturas.NomeDoCartao);

        // O gasto oculto não soma nada, então não basta para afirmar um valor.
        var temPixNoTotal = gastos.Any(gasto => gasto.Itens.Any(item => !item.OcultaDoTotal));
        var total = linhas.Sum(linha => linha.Centavos);
        var visivel = visiveis.Sum(linha => linha.Centavos);
        var visiveisDoPix = PixEOutros.Somar(gastos.Where(gasto => gasto.Correspondentes(criterios).Length > 0), pessoa, distribuicao);
        return new(
            mes is null ? null : DateOnly.ParseExact(mes + "-01", "yyyy-MM-dd").ToString("MMMM", Exibicao.Portugues),
            linhas.Count > 0 || leituraCompleta ? Exibicao.Dinheiro(total) : null, Exibicao.Dinheiro(visivel),
            linhas.Count > 0 || temPixNoTotal || leituraCompleta ? Exibicao.Dinheiro(SomarComPix(linhas, gastos, pessoa, distribuicao)) : null,
            Exibicao.Dinheiro(visivel + visiveisDoPix),
            linhas.Count, visiveis.Length, [.. visiveis.Select(linha => Exibir(linha, nomes))],
            ListaPorBanco.Separar(visiveis.Select(linha => (linha, linha.Centavos)), Exibicao.Dinheiro));
    }

    /// <summary>Os centavos conhecidos da pessoa em outros cartões e em Pix e outros.</summary>
    public static decimal SomarComPix(IReadOnlyList<LinhaDaRevisao> linhas, IReadOnlyList<LinhaDaRevisao> gastos, Guid pessoa,
        DistribuicaoPorResponsavel distribuicao) => linhas.Sum(linha => linha.Centavos) + PixEOutros.Somar(gastos, pessoa, distribuicao);

    /// <summary>Os cartões da fatura em aberto que não são da pessoa, inclusive os sem responsável.</summary>
    private static CicloBancario[] Cartoes(LeituraPersistida leitura, Guid pessoa) =>
        [.. ConsultarFaturas.CiclosAbertos(leitura).Where(ciclo => ConsultarFaturas.DonoDoCartao(leitura, ciclo) != pessoa)];

    /// <summary>Uma linha por compra, estorno ou encargo em que a pessoa tem parte. A compra com estornos é uma linha só.</summary>
    public static LinhaDaRevisao[] Linhas(LeituraPersistida leitura, Guid pessoa,
        ILookup<ChaveDoCartao, Ocorrencia> itens, DistribuicaoPorResponsavel distribuicao)
    {
        return ListaPorBanco.OrdenarLinhas(Cartoes(leitura, pessoa)
            .SelectMany(ciclo => EstornosParcelados.Organizar(ConsultarFaturas.OrdenarLancamentos(itens[ChaveDoCartao.De(ciclo)])))
            .Select(bloco => (Bloco: bloco, NoTotal: bloco.Contabilizados.Where(item => !item.OcultaDoTotal).ToArray()))
            .Where(compra => compra.NoTotal.Any(item => Partes(item).Any()))
            .Select(compra => ConsultarFaturas.PrepararLinha(compra.Bloco, distribuicao) with
            {
                Itens = compra.NoTotal,
                ParteDaPessoa = item => Partes(item).Sum(parte => (decimal)parte.Centavos),
            }));

        IEnumerable<ParteDoResponsavel> Partes(Ocorrencia item) =>
            distribuicao.PartesNoTotal(item).Where(parte => parte.Responsavel.Id == pessoa);
    }

    private static ParteEmOutroCartao Exibir(LinhaDaRevisao linha, Dictionary<ChaveDoCartao, string> cartoes)
    {
        var exibida = linha.Exibida;
        var inteiro = LinhaDaRevisao.Somar(linha.Itens);
        return new(exibida.Id, exibida.Descricao, exibida.Data, exibida.Dia, exibida.Tipo, Exibicao.Dinheiro(linha.Centavos),
            inteiro == linha.Centavos ? null : Exibicao.Dinheiro(inteiro), exibida.Responsavel,
            cartoes[ChaveDoCartao.De(linha.Itens[0].Cobranca)]);
    }
}
