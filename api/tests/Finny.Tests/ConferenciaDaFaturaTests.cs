using Finny.Application;
using Finny.Domain;

namespace Finny.Tests;

/// <summary>
/// O que o total de cada fatura decide. Janeiro venceu em 07/01, e dezembro, em 07/12. Cada compra tem uma parcela do banco em
/// dezembro, de número 5, e calculadas a partir da 6.
/// </summary>
public sealed class ConferenciaDaFaturaTests
{
    private const long Mercado = 10000;

    [Fact(DisplayName = "FC-16 a fatura que só bate com a calculada a confirma, e a que bate sem ela a descarta com as seguintes")]
    public void ConfirmarOuDescartar()
    {
        var aurora = Compra("Aurora", 1390, ate: 8);
        Assert.Equal("+Aurora 6", Conferir([Janeiro(Mercado + 1390)], [Vista(Mercado), .. aurora]));
        Assert.Equal("-Aurora 6 -Aurora 7 -Aurora 8", Conferir([Janeiro(Mercado)], [Vista(Mercado), .. aurora]));
        Assert.Equal("?2027-01-07 1389", Conferir([Janeiro(Mercado + 1389)], [Vista(Mercado), .. aurora]));
    }

    [Theory(DisplayName = "FC-16 com três calculadas, a soma decide quando bate com todas, com todas menos uma ou com uma só")]
    [InlineData(600, "+Aurora 6 +Boreal 6 +Cometa 6")]
    [InlineData(300, "+Aurora 6 +Boreal 6 -Cometa 6 -Cometa 7")]
    [InlineData(200, "-Aurora 6 -Aurora 7 +Boreal 6 -Cometa 6 -Cometa 7")]
    [InlineData(0, "-Aurora 6 -Aurora 7 -Boreal 6 -Boreal 7 -Cometa 6 -Cometa 7")]
    [InlineData(250, "?2027-01-07 250")]
    public void EscolherCalculadas(long falta, string esperado) => Assert.Equal(esperado, Conferir([Janeiro(Mercado + falta)],
        [Vista(Mercado), .. Compra("Aurora", 100), .. Compra("Boreal", 200), .. Compra("Cometa", 300)]));

    [Fact(DisplayName = "FC-16 dois jeitos de chegar ao total não decidem nada, mesmo com outra calculada que não é cobrada")]
    public void NaoEscolherEntreIguais()
    {
        Assert.Equal("?2027-01-07 100", Conferir([Janeiro(Mercado + 100)], [Vista(Mercado), .. Compra("Aurora", 100), .. Compra("Boreal", 100)]));
        Assert.Equal("?2027-01-07 100", Conferir([Janeiro(Mercado + 100)],
            [Vista(Mercado), .. Compra("Aurora", 100), .. Compra("Boreal", 100), .. Compra("Cometa", 700)]));
    }

    [Fact(DisplayName = "FC-16 a soma inclui encargos, créditos e ajustes manuais, sem pagamentos, outros meses nem outras contas")]
    public void SomarFatura()
    {
        var vista = Vista(Mercado);
        Assert.Equal("+Aurora 6", Conferir([Janeiro(Mercado + 500 - 200 - 50 + 1390)],
        [
            vista, De(vista, 500, Natureza.Encargo), De(vista, -200, Natureza.Estorno), De(vista, -9000, Natureza.Pagamento),
            De(vista, -50, Natureza.Estorno, manual: true), De(vista, 77, mes: "2027-02"), De(vista, 88, credito: "outra"),
            .. Compra("Aurora", 1390, ate: 6),
        ]));
    }

    [Fact(DisplayName = "FC-16 a cobrança sem fatura que o banco deixou de enviar não entra na soma, e a que ele informou entra")]
    public void IgnorarCobrancaAusente()
    {
        var semFatura = Vista(700, fatura: null);
        var aurora = Compra("Aurora", 1390, ate: 6);
        Assert.Equal("+Aurora 6", Conferir([Janeiro(Mercado + 1390)], [Vista(Mercado) with { Recebida = false }, semFatura with { Recebida = false }, .. aurora]));
        Assert.Equal("+Aurora 6", Conferir([Janeiro(Mercado + 700 + 1390)], [Vista(Mercado), semFatura, .. aurora]));
    }

    [Fact(DisplayName = "FC-16 uma cobrança que pode ser cópia de outra impede a decisão")]
    public void NaoDecidirComCopia()
    {
        var copia = Vista(500);
        copia = copia with { Ocorrencia = copia.Ocorrencia with { MotivoPendente = "identidade" } };
        Assert.StartsWith("?2027-01-07", Conferir([Janeiro(Mercado)], [Vista(Mercado), copia, .. Compra("Aurora", 1390)]));
    }

    [Fact(DisplayName = "FC-16 a parcela do banco faz o cálculo recomeçar depois dela, e a descartada continua fora")]
    public void RecomecarDepoisDoBanco()
    {
        var aurora = Compra("Aurora", 100, ate: 9);
        aurora[1] = aurora[1] with { Descartada = true };
        Assert.Equal("-Aurora 6 -Aurora 7 -Aurora 8 -Aurora 9", Conferir([Janeiro(0)], aurora));
        aurora[2] = Parcela("Aurora", 7, "2027-02", 100, calculada: false);
        Assert.Equal("-Aurora 6", Conferir([Janeiro(0)], aurora));
    }

    [Fact(DisplayName = "FC-17 duas faturas seguidas sem confirmação descartam só as parcelas seguintes")]
    public void EncerrarSerie()
    {
        var aurora = Compra("Aurora", 100, ate: 9);
        Assert.Equal("?2027-01-07 30", Conferir([Janeiro(30)], aurora));
        Assert.Equal("-Aurora 8 -Aurora 9 ?2027-01-07 30 ?2027-02-07 40", Conferir([Janeiro(30), Fevereiro(40)], aurora));
        // A confirmação em uma das duas mantém a compra.
        Assert.Equal("+Aurora 7 ?2027-01-07 30", Conferir([Janeiro(30), Fevereiro(100)], aurora));
        // Duas compras sem confirmação, uma em cada fatura, não encerram nenhuma.
        Assert.Equal("?2027-01-07 30 ?2027-02-07 40", Conferir([Janeiro(90), Fevereiro(40)],
            [.. Compra("Aurora", 100, ate: 6), .. Compra("Boreal", 60, de: 7, ate: 8, mes: 2)]));
        // Uma parcela do banco entre as duas prova que a compra continua.
        Assert.Equal("?2027-01-07 30 ?2027-02-07 40", Conferir([Janeiro(130), Fevereiro(40)],
            [aurora[0], aurora[1], Parcela("Aurora", 7, "2027-01", 100, calculada: false), Parcela("Aurora", 8, "2027-02", 100, calculada: true),
                Parcela("Aurora", 9, "2027-03", 100, calculada: true)]));
    }

    [Fact(DisplayName = "FC-17 a fatura sem total em reais não confirma nem descarta, e conta como fatura sem confirmação")]
    public void ConferirSemTotal()
    {
        var aurora = Compra("Aurora", 100, ate: 8);
        Assert.Equal("?2027-01-07 sem total", Conferir([Janeiro(null)], aurora));
        Assert.Equal("-Aurora 8 ?2027-01-07 sem total ?2027-02-07 40", Conferir([Janeiro(null), Fevereiro(40)], aurora));
        // Dois totais para o mesmo mês não servem de prova.
        Assert.Equal("?2027-01-07 sem total", Conferir([Janeiro(0), Janeiro(100) with { Referencia = "copia" }], aurora));
    }

    [Theory(DisplayName = "FC-18 a soma sem os créditos lançados até o vencimento anterior também serve, inclusive no dia dele")]
    [InlineData("2026-12-07", "+Aurora 6")]
    [InlineData("2026-12-08", "?2027-01-07 1690")]
    [InlineData(null, "?2027-01-07 1690")]
    public void DesconsiderarCreditoAnterior(string? lancamento, string esperado)
    {
        var vista = Vista(Mercado);
        var credito = De(vista, -300, Natureza.Estorno);
        credito = credito with { Ocorrencia = credito.Ocorrencia with { Cobranca = credito.Ocorrencia.Cobranca with
            { Lancamento = lancamento is null ? null : DateOnly.Parse(lancamento) } } };
        CobrancaAConferir[] cobrancas = [vista, credito, .. Compra("Aurora", 1390, ate: 6)];
        Assert.Equal(esperado, Conferir([Janeiro(Mercado + 1390)], cobrancas));
        // Com os créditos na soma, a conferência continua valendo.
        Assert.Equal("+Aurora 6", Conferir([Janeiro(Mercado - 300 + 1390)], cobrancas));
    }

    /// <summary>As confirmadas com <c>+</c>, as descartadas com <c>-</c> e as faturas sem confirmação com <c>?</c>.</summary>
    private static string Conferir(FaturaFechada[] faturas, CobrancaAConferir[] cobrancas)
    {
        var resultado = ConferenciaDaFatura.Conferir(new([Fatura(2026, 12, 0), .. faturas]), cobrancas);
        Assert.All(resultado.Confirmadas, item => Assert.Contains(faturas, fatura => fatura.Referencia == item.Value &&
            fatura.Mes == cobrancas.Single(cobranca => cobranca.Ocorrencia.Id == item.Key).Ocorrencia.Cobranca.Mes));
        var parcelas = cobrancas.Select(item => item.Ocorrencia).Where(item => item.Calculada)
            .OrderBy(item => item.Cobranca.Descricao).ThenBy(item => item.Cobranca.Parcela)
            .Select(item => (Sinal: resultado.Confirmadas.ContainsKey(item.Id) ? "+" : resultado.Descartadas.Contains(item.Id) ? "-" : "", item.Cobranca))
            .Where(item => item.Sinal != "").Select(item => $"{item.Sinal}{item.Cobranca.Descricao} {item.Cobranca.Parcela}");
        return string.Join(' ', parcelas.Concat(resultado.SemConfirmacao.Select(item =>
            $"?{item.Vencimento:yyyy-MM-dd} {item.DiferencaCentavos?.ToString() ?? "sem total"}")));
    }

    private static FaturaFechada Janeiro(long? total) => Fatura(2027, 1, total);
    private static FaturaFechada Fevereiro(long? total) => Fatura(2027, 2, total);
    private static FaturaFechada Fatura(int ano, int mes, long? total) => new("item", "c1", $"{ano}-{mes}", new(ano, mes, 7), null, total);

    /// <summary>A parcela anterior veio do banco. As outras são calculadas, uma por mês.</summary>
    private static CobrancaAConferir[] Compra(string loja, long centavos, int de = 6, int ate = 7, int mes = 1) =>
        [Parcela(loja, de - 1, mes == 1 ? "2026-12" : $"2027-{mes - 1:D2}", centavos, calculada: false),
            .. Enumerable.Range(de, ate - de + 1).Select(numero => Parcela(loja, numero, $"2027-{mes + numero - de:D2}", centavos, calculada: true))];

    private static CobrancaAConferir Parcela(string loja, int numero, string mes, long centavos, bool calculada) =>
        new(new(Guid.NewGuid(), new("item", "c1", "tx", null, "2345", "VISA", loja, new(2026, 4, 2), centavos, Natureza.Compra, mes,
            null, numero, 12, null, new(2026, 4, 1))) { Calculada = calculada }, Recebida: !calculada);

    private static CobrancaAConferir Vista(long centavos, string? fatura = "2027-1") => new(new(Guid.NewGuid(), new("item", "c1", "tx", null,
        "2345", "VISA", "Mercado", new(2026, 12, 5), centavos, Natureza.Compra, "2027-01", fatura, null, null, null)), Recebida: true);

    private static CobrancaAConferir De(CobrancaAConferir modelo, long centavos, Natureza natureza = Natureza.Compra, string mes = "2027-01",
        string credito = "c1", bool manual = false) => new(new(Guid.NewGuid(), modelo.Ocorrencia.Cobranca with
        { Centavos = centavos, Natureza = natureza, Mes = mes, Credito = credito }, Manual: manual), Recebida: !manual);
}
