namespace Finny.Application;

/// <summary>
/// O que a ADM pode editar: o que aparece em qualquer mês que pode ser aberto, com a fatura aberta ou fechada. Os cartões
/// seguem o vencimento, e <see cref="PixEOutros"/>, a data do gasto.
/// </summary>
public static class LancamentosEditaveis
{
    public static IEnumerable<Ocorrencia> De(LeituraPersistida leitura) => DosCartoes(leitura).Concat(DePixEOutros(leitura));

    /// <summary>O lançamento tem um mês, e a tela não o abre. Sem mês, ele ainda espera a conciliação, que é outro motivo.</summary>
    public static bool EmMesIndisponivel(LeituraPersistida leitura, Guid lancamento) =>
        leitura.Cobrancas.FirstOrDefault(item => item.Id == lancamento) is { } item &&
        (item.ForaDoCartao ? !PixEOutros.PodeAbrir(leitura, item) : item.Cobranca.Mes is { } mes && !MesesDaFatura.PodeAbrir(leitura, mes));

    /// <summary>
    /// As compras agrupadas que têm um crédito para confirmar. Cada mês é organizado sozinho, como na tela, porque o mesmo
    /// estorno pode existir em dois meses.
    /// </summary>
    public static IEnumerable<EstornosParcelados.Bloco> ComprasComSugestao(LeituraPersistida leitura) =>
        DosCartoes(leitura)
            .GroupBy(item => (item.Cobranca.Mes, item.Cobranca.Conexao, item.Cobranca.Credito, item.Cobranca.Final))
            .SelectMany(cartao => EstornosParcelados.Organizar(ConsultarFaturas.OrdenarLancamentos(cartao))).Where(bloco => bloco.Pendente);

    private static IEnumerable<Ocorrencia> DosCartoes(LeituraPersistida leitura) =>
        leitura.Cobrancas.Select(item => item.Cobranca.Mes).OfType<string>().Distinct()
            .Where(mes => MesesDaFatura.PodeAbrir(leitura, mes)).SelectMany(mes => ConsultarFaturas.LancamentosDoMes(leitura, mes));

    private static IEnumerable<Ocorrencia> DePixEOutros(LeituraPersistida leitura) =>
        leitura.Cobrancas.Where(item => item.ForaDoCartao && PixEOutros.PodeAbrir(leitura, item));
}
