using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Finny.Tests;

/// <summary>
/// A virada de dezembro, com vencimento em janeiro. O Nubank tem o Mercado de R$ 100,00, dividido com Mãe, e o Presente de
/// R$ 50,00. O Itaú tem a Farmácia de R$ 80,00. O Nubank fecha primeiro, em 30/12.
/// </summary>
public sealed partial class FaturaApiTests
{
    private const string FimDoAno = "2027-01", AnoNovo = "2027-02";
    private static readonly FaturaFechada DezembroFechado = new("item", "nubank", "bill-dez", new(2027, 1, 7), new(2026, 12, 30), 15000);

    [Theory(DisplayName = "08 a fatura e o billId chegam juntos ou em qualquer ordem, e o valor, a aba e as edições não mudam")]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task VirarSemPerderValores(bool comFatura, bool comReferencia)
    {
        var origem = new OrigemVariavel(Virada());
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        Assert.Equal("230.00", Total(antes));
        var mae = await EditarAntesDaVirada(cliente, antes);
        using var abaAntes = await Consultar(cliente, $"?responsavelId={mae}");

        origem.Leitura = Virada(comFatura, comReferencia);
        for (var leitura = 0; leitura < 2; leitura++)
        {
            using var virando = await AtualizarEConsultar(cliente);
            ConferirMes(virando, fechado: comFatura);
        }
        // As duas informações batem, e nada muda de lugar.
        origem.Leitura = Virada(comFatura: true, comReferencia: true);
        using var fechada = await AtualizarEConsultar(cliente);
        ConferirMes(fechada, fechado: true);
        using var abaDepois = await Consultar(cliente, $"?responsavelId={mae}");
        Assert.Equal(abaAntes.RootElement.GetProperty("total").GetRawText(), abaDepois.RootElement.GetProperty("total").GetRawText());
        Assert.Equal(abaAntes.RootElement.GetProperty("resumoPessoal").GetRawText(), abaDepois.RootElement.GetProperty("resumoPessoal").GetRawText());

        void ConferirMes(JsonDocument fatura, bool fechado)
        {
            Assert.Equal((FimDoAno, "230.00", "completa"), (Vencimento(fatura), Total(fatura), Situacao(fatura)));
            Assert.Equal(antes.RootElement.GetProperty("abas").GetArrayLength() + 1, fatura.RootElement.GetProperty("abas").GetArrayLength());
            Assert.Equal(fechado ? "30/12" : null, Fechamento(fatura, "Nubank"));
            Assert.Null(Fechamento(fatura, "Itaú"));
            Assert.False(fatura.RootElement.GetProperty("mes").GetProperty("todasFechadas").GetBoolean());
            var linhas = Linhas(fatura);
            Assert.Equal(2, linhas["Mercado"].GetProperty("divisao").GetProperty("partes").GetArrayLength());
            Assert.Equal("Recorrente", linhas["Presente"].GetProperty("tipo").GetString());
            Assert.Equal(Linhas(antes)["Mercado"].GetProperty("id").GetString(), linhas["Mercado"].GetProperty("id").GetString());
        }
    }

    [Fact(DisplayName = "08 com a primeira referência da fatura conhecida, a compra que vem sem ela vai para janeiro")]
    public async Task ReavaliarDepoisDaPrimeiraReferencia()
    {
        var origem = new OrigemVariavel(Virada());
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var leitura = Virada(comFatura: true, comReferencia: true);
        origem.Leitura = leitura with { Cobrancas = [.. leitura.Cobrancas.Select(item =>
            item.Descricao == "Presente" ? item with { FaturaOficial = null, Lancamento = new(2026, 12, 30) } : item)] };
        using var dezembro = await AtualizarEConsultar(cliente);
        Assert.Equal("180.00", Total(dezembro));
        using var janeiro = await Consultar(cliente, $"?mes={AnoNovo}");
        Assert.Equal(("50.00", "Janeiro", "fevereiro"), (Total(janeiro), Nome(janeiro), janeiro.RootElement.GetProperty("mes").GetProperty("vencimento").GetString()));
    }

    [Fact(DisplayName = "08 a compra que o banco para de enviar continua na soma, e o pagamento da fatura não entra")]
    public async Task ManterCompraAusente()
    {
        var origem = new OrigemVariavel(Virada());
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var leitura = Virada(comFatura: true, comReferencia: true);
        origem.Leitura = leitura with { Cobrancas = [.. leitura.Cobrancas.Where(item => item.Descricao != "Presente"),
            Gasta("nubank", "6120", "Pagamento recebido", -15000) with { Natureza = Natureza.Pagamento, FaturaOficial = "bill-dez" }] };
        using var fechada = await AtualizarEConsultar(cliente);
        Assert.Equal("230.00", Total(fechada));
        Assert.DoesNotContain("Pagamento", fechada.RootElement.GetProperty("cartoes").GetRawText());
    }

    [Fact(DisplayName = "08 a falha do banco que já fechou não avisa nem deixa o mês incompleto, e a do aberto avisa")]
    public async Task IgnorarFalhaDepoisDeFechar()
    {
        var origem = new OrigemVariavel(Virada());
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var mae = await EditarAntesDaVirada(cliente, antes);
        origem.Leitura = Virada(comFatura: true, comReferencia: true);
        using var fechada = await AtualizarEConsultar(cliente);

        origem.Leitura = SemResposta(Virada(comFatura: true, comReferencia: true), "nubank");
        using var semNubank = await AtualizarEConsultar(cliente);
        Assert.Equal(("completa", "230.00", "30/12"), (Situacao(semNubank), Total(semNubank), Fechamento(semNubank, "Nubank")));
        Assert.All(semNubank.RootElement.GetProperty("cobertura").EnumerateArray(), item => Assert.Equal("completa", item.GetProperty("situacao").GetString()));
        using var aba = await Consultar(cliente, $"?responsavelId={mae}");
        Assert.Equal(("completa", "150.00"), (Situacao(aba), Total(aba)));

        origem.Leitura = SemResposta(Virada(comFatura: true, comReferencia: true), "itau");
        using var semItau = await AtualizarEConsultar(cliente);
        // Só o Itaú ainda dependia da leitura, e ela não trouxe nada dele.
        Assert.Equal(("falhaComDados", "230.00"), (Situacao(semItau), Total(semItau)));
    }

    [Fact(DisplayName = "08 com todos fechados, abre em janeiro se ele tem fatura e, se não, continua em dezembro com o título de fechadas")]
    public async Task EscolherMesInicial()
    {
        var origem = new OrigemVariavel(Virada());
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        Assert.Equal(("Dezembro", null, "janeiro"), (Nome(antes), Vizinho(antes, "anterior"), Vizinho(antes, "proximo")));

        var leitura = Virada(comFatura: true, comReferencia: true);
        leitura = leitura with
        {
            Faturas = [.. leitura.Faturas, DezembroFechado with { Credito = "itau", Referencia = "itau-dez", Fechamento = null }],
            Cobrancas = [.. leitura.Cobrancas.Select(item => item.Credito == "itau" ? item with { FaturaOficial = "itau-dez" } : item)],
        };
        origem.Leitura = leitura;
        using var dezembro = await AtualizarEConsultar(cliente);
        Assert.Equal((FimDoAno, "230.00", true), (Vencimento(dezembro), Total(dezembro), dezembro.RootElement.GetProperty("mes").GetProperty("todasFechadas").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, Banco(dezembro, "Itaú").GetProperty("fechada").GetProperty("data").ValueKind);

        origem.Leitura = leitura with { Cobrancas = [.. leitura.Cobrancas, Gasta("itau", "2345", "Padaria", 1200) with { Lancamento = new(2027, 1, 3) }] };
        using var janeiro = await AtualizarEConsultar(cliente);
        Assert.Equal((AnoNovo, "12.00", "dezembro"), (Vencimento(janeiro), Total(janeiro), Vizinho(janeiro, "anterior")));
        using var paraPagar = await Consultar(cliente, $"?mes={FimDoAno}");
        Assert.Equal(("230.00", "Dezembro de 2026", false), (Total(paraPagar), paraPagar.RootElement.GetProperty("mes").GetProperty("nomeComAno").GetString(),
            paraPagar.RootElement.GetProperty("mes").GetProperty("inicial").GetBoolean()));
    }

    [Fact(DisplayName = "08 Configurações conta os cartões da Geral, com o que só tem cobrança na fatura fechada")]
    public async Task ContarCartaoFechado()
    {
        // O banco já estava fechado na primeira leitura, por isso nenhum ciclo dele foi salvo.
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(Virada(comFatura: true, comReferencia: true)));
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        Assert.Equal(("230.00", "30/12"), (Total(fatura), Fechamento(fatura, "Nubank")));
        var catalogo = await cliente.GetFromJsonAsync<JsonElement>("/api/configuracoes/cartoes");
        Assert.Equal([("2345", 1), ("6120", 2)], catalogo.GetProperty("semResponsavel").EnumerateArray()
            .Select(item => (item.GetProperty("final").GetString()!, item.GetProperty("quantidade").GetInt32())).Order());
        var mae = await EditarAntesDaVirada(cliente, fatura);
        using var aba = await Consultar(cliente, $"?responsavelId={mae}");
        Assert.Equal("150.00", Total(aba));
    }

    [Fact(DisplayName = "08 o cartão aberto por É desta fatura continua em dezembro depois da virada")]
    public async Task ManterCartaoRespondido()
    {
        var inter = Gasta("inter", "9876", "Curso", 3000) with { MesPrevisto = null, Lancamento = null };
        LeituraBancaria ComInter(LeituraBancaria leitura) => leitura with
        {
            Cobrancas = [.. leitura.Cobrancas, inter], Cobertura = [.. leitura.Cobertura, new("item", "inter", "Inter", true, null)],
        };
        var origem = new OrigemVariavel(ComInter(Virada()));
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        var pergunta = Assert.Single(Perguntas(antes)).GetProperty("id").GetGuid();
        using var resposta = await cliente.PostAsJsonAsync($"/api/faturas/aberta/sem-vencimento/{pergunta}", new { vencimento = FimDoAno, daFatura = true });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var virada = Virada(comFatura: true, comReferencia: true);
        origem.Leitura = ComInter(virada with
        {
            Faturas = [.. virada.Faturas, DezembroFechado with { Credito = "itau", Referencia = "itau-dez" }],
            Cobrancas = [.. virada.Cobrancas.Select(item => item.Credito == "itau" ? item with { FaturaOficial = "itau-dez" } : item),
                Gasta("itau", "2345", "Padaria", 1200) with { Lancamento = new(2027, 1, 3) }],
        });
        using var janeiro = await AtualizarEConsultar(cliente);
        Assert.Equal((AnoNovo, "12.00"), (Vencimento(janeiro), Total(janeiro)));
        using var dezembro = await Consultar(cliente, $"?mes={FimDoAno}");
        Assert.Equal("260.00", Total(dezembro));
        Assert.Contains("Curso", Linhas(dezembro).Keys);
        Assert.Empty(Perguntas(dezembro));
    }

    [Fact(DisplayName = "08 a conexão que saiu da configuração não entra no mês nem decide o inicial")]
    public async Task NaoContarConexaoRemovida()
    {
        var antiga = Virada();
        antiga = antiga with
        {
            Ciclos = [.. antiga.Ciclos.Select(item => item with { Conexao = "antiga", Mes = "2026-12" })],
            Cobrancas = [.. antiga.Cobrancas.Select(item => item with { Conexao = "antiga", MesPrevisto = "2026-12" })],
            Cobertura = [.. antiga.Cobertura.Select(item => item with { Conexao = "antiga" })],
            Contas = [.. antiga.Contas.Select(item => item with { Conexao = "antiga" })], Faturas = [],
        };
        var origem = new OrigemVariavel(antiga);
        await using var host = Host(ContaLocal, origem: origem).WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton(new ConfiguracaoPluggy("ficticio", "ficticio", ["item"]))));
        using var cliente = host.CreateClient();
        using var semMes = await AtualizarEConsultar(cliente);
        Assert.Equal(JsonValueKind.Null, semMes.RootElement.GetProperty("mes").ValueKind);
        origem.Leitura = Virada();
        using var recriada = await AtualizarEConsultar(cliente);
        Assert.Equal((FimDoAno, "230.00", null), (Vencimento(recriada), Total(recriada), Vizinho(recriada, "anterior")));
    }

    [Theory(DisplayName = "08 recusa o mês malformado e não encontra o que não pode ser aberto")]
    [InlineData("janeiro", HttpStatusCode.BadRequest)]
    [InlineData("2027-13", HttpStatusCode.BadRequest)]
    [InlineData("2026-12", HttpStatusCode.NotFound)]
    [InlineData("2099-01", HttpStatusCode.NotFound)]
    [InlineData("0001-01", HttpStatusCode.NotFound)]
    public async Task RecusarMes(string mes, HttpStatusCode esperado)
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(Virada()));
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);
        using var resposta = await cliente.GetAsync($"/api/faturas/aberta?mes={mes}");
        Assert.Equal(esperado, resposta.StatusCode);
        // A tela separa pelo motivo o mês indisponível da aba indisponível.
        if (esperado == HttpStatusCode.NotFound) Assert.Contains("detail", await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "08 dezembro do ano atual abre mesmo sem nenhum cartão no mês")]
    public async Task AbrirMesSemCartoes()
    {
        await using var host = Host(ContaLocal, origem: new OrigemVariavel(Virada()));
        using var cliente = host.CreateClient();
        using var inicial = await AtualizarEConsultar(cliente);
        var dezembro = $"{PixEOutros.Hoje(TimeProvider.System).Year + 1}-01";
        if (dezembro == FimDoAno) return;
        using var fatura = await Consultar(cliente, $"?mes={dezembro}");
        Assert.Equal((dezembro, "Dezembro", null), (Vencimento(fatura), Nome(fatura), Vizinho(fatura, "proximo")));
        Assert.Equal("novembro", Vizinho(fatura, "anterior"));
        Assert.Empty(fatura.RootElement.GetProperty("cartoes").EnumerateArray());
        // Sem nada do banco no mês, a tela não afirma que o total é zero.
        Assert.Equal(("indisponivel", JsonValueKind.Null), (Situacao(fatura), fatura.RootElement.GetProperty("total").ValueKind));
    }

    [Theory(DisplayName = "08 a conta mais adiante estende os meses até o primeiro aberto dela")]
    [InlineData("nubank=2027-01 itau=2027-01 itau=2027-05", "2027-01 2027-02")]
    [InlineData("nubank=2027-01 itau=2027-03 itau=2027-04", "2027-01 2027-02 2027-03")]
    [InlineData("-nubank=2026-12 nubank=2027-01", "2026-12 2027-01 2027-02")]
    [InlineData("-nubank=2026-12 -itau=2027-01", "2026-12 2027-01 2027-02")]
    public void LimitarMeses(string ciclos, string esperado)
    {
        var leitura = new LeituraPersistida(null, [.. ciclos.Split(' ').Select(item => item.TrimStart('-').Split('=') is [var credito, var mes]
                ? new CicloBancario("item", credito, credito, "1", null, mes, null, Aberto: item[0] != '-') : null!)],
            [], [], true, null, [], new Dictionary<Guid, Atribuicao>(), new Dictionary<Guid, Divisao>(), new Dictionary<ChaveDoCartao, VinculoDoCartao>());
        Assert.Equal(esperado, string.Join(' ', Enumerable.Range(0, 12).Select(meses => new DateOnly(2026, 10, 1).AddMonths(meses).ToString("yyyy-MM"))
            .Where(mes => MesesDaFatura.PodeAbrir(leitura, mes))));
    }

    [Theory(DisplayName = "08 os meses do ano atual abrem até dezembro, e o ano seguinte só perto da virada")]
    [InlineData("2027-01-02", "2027-01", "2028-01")]
    [InlineData("2027-01-02", "2027-02", "2028-01")]
    [InlineData("2027-12-31", "2028-01", "2028-02")]
    [InlineData("2026-12-23", "2027-01", "2027-02")]
    public void AbrirOAnoAtual(string hoje, string aberto, string ultimo)
    {
        var leitura = new LeituraPersistida(null, [new("item", "nubank", "Nubank", "1", null, aberto, null)], [], [], true, null, [],
            new Dictionary<Guid, Atribuicao>(), new Dictionary<Guid, Divisao>(), new Dictionary<ChaveDoCartao, VinculoDoCartao>()) { Hoje = DateOnly.Parse(hoje, System.Globalization.CultureInfo.InvariantCulture) };
        var meses = Enumerable.Range(0, 30).Select(distancia => new DateOnly(2026, 10, 1).AddMonths(distancia).ToString("yyyy-MM")).ToArray();
        var abertos = meses.Where(mes => MesesDaFatura.PodeAbrir(leitura, mes)).ToArray();
        Assert.Equal((aberto, ultimo), (abertos[0], abertos[^1]));
        Assert.Equal(meses.SkipWhile(mes => mes != aberto).TakeWhile(mes => mes != ultimo).Append(ultimo), abertos);
    }

    /// <summary>Sem a fatura e sem a referência, os dois bancos estão abertos.</summary>
    private static LeituraBancaria Virada(bool comFatura = false, bool comReferencia = false)
    {
        CobrancaBancaria[] nubank = [Gasta("nubank", "6120", "Mercado", 10000), Gasta("nubank", "6120", "Presente", 5000)];
        (string Credito, string Nome, string Final)[] contas = [("nubank", "Nubank", "6120"), ("itau", "Itaú", "2345")];
        FaturaFechada[] novembro = [.. contas.Select(conta => new FaturaFechada("item", conta.Credito, conta.Credito + "-nov", new(2026, 12, 7), new(2026, 11, 30), null))];
        return new([.. contas.Where(conta => conta.Credito == "itau" || !comFatura && !comReferencia).Select(conta => new CicloBancario("item", conta.Credito, conta.Nome, conta.Final, null, FimDoAno, null))],
            [.. nubank.Select(item => comReferencia ? item with { FaturaOficial = "bill-dez" } : item), Gasta("itau", "2345", "Farmácia", 8000)],
            [.. contas.Select(conta => new CoberturaBancaria("item", conta.Credito, conta.Nome, true, null))])
        {
            Faturas = comFatura ? [.. novembro, DezembroFechado] : novembro,
            Contas = [.. contas.Select(conta => new ContaDeCredito("item", conta.Credito, conta.Nome, null, [new(conta.Final, null)]))],
        };
    }

    private static CobrancaBancaria Gasta(string credito, string final, string descricao, long centavos) => new("item", credito, descricao, null,
        final, null, descricao, new(2026, 12, 10), centavos, Natureza.Compra, null, null, null, null, null, Lancamento: new(2026, 12, 10));

    private static LeituraBancaria SemResposta(LeituraBancaria leitura, string credito) => leitura with
    {
        Ciclos = [.. leitura.Ciclos.Where(item => item.Credito != credito)], Cobrancas = [.. leitura.Cobrancas.Where(item => item.Credito != credito)],
        Faturas = [.. leitura.Faturas.Where(item => item.Credito != credito)],
        Cobertura = [.. leitura.Cobertura.Select(item => item.Credito == credito ? item with { Completa = false, Motivo = "Sem resposta." } : item)],
    };

    /// <summary>Divide o Mercado com Mãe, marca o Presente como recorrente e vincula o Nubank a ela. Devolve quem é Mãe.</summary>
    private static async Task<Guid> EditarAntesDaVirada(HttpClient cliente, JsonDocument fatura)
    {
        var cadastro = await Enviar("/api/responsaveis", new { nome = "Mãe" });
        var mae = cadastro.GetProperty("id").GetGuid();
        var linhas = Linhas(fatura);
        await Enviar($"/api/faturas/aberta/lancamentos/{linhas["Mercado"].GetProperty("id").GetString()}/divisao", new
        {
            versao = 0, valorDoLancamentoCentavos = 10000,
            primeiroResponsavelId = Responsavel.Voce.Id, segundoResponsavelId = mae, primeiraParteCentavos = 6000,
        });
        await Enviar($"/api/faturas/aberta/lancamentos/{linhas["Presente"].GetProperty("id").GetString()}/tipo", new { tipo = "recorrente", versaoEsperada = 0 });
        var cartao = fatura.RootElement.GetProperty("cartoes").EnumerateArray().Single(item => item.GetProperty("final").GetString() == "6120");
        await Enviar("/api/configuracoes/cartoes/vinculo", new { cartaoId = cartao.GetProperty("id").GetString(), responsavelId = mae, versaoEsperada = 0 });
        return mae;

        async Task<JsonElement> Enviar(string rota, object corpo)
        {
            using var resposta = await cliente.PostAsJsonAsync(rota, corpo);
            Assert.True(resposta.IsSuccessStatusCode, rota + " " + resposta.StatusCode + await resposta.Content.ReadAsStringAsync());
            return await resposta.Content.ReadFromJsonAsync<JsonElement>();
        }
    }

    private static Dictionary<string, JsonElement> Linhas(JsonDocument fatura) => fatura.RootElement.GetProperty("cartoes").EnumerateArray()
        .SelectMany(cartao => cartao.GetProperty("lancamentos").EnumerateArray()).ToDictionary(item => item.GetProperty("descricao").GetString()!);
    private static JsonElement Banco(JsonDocument fatura, string nome) =>
        fatura.RootElement.GetProperty("bancos").EnumerateArray().Single(item => item.GetProperty("nome").GetString() == nome);
    private static string? Fechamento(JsonDocument fatura, string banco) =>
        Banco(fatura, banco).GetProperty("fechada") is { ValueKind: JsonValueKind.Object } fechada ? fechada.GetProperty("data").GetString() : null;
    private static string? Vencimento(JsonDocument fatura) => fatura.RootElement.GetProperty("vencimento").GetString();
    private static string? Nome(JsonDocument fatura) => fatura.RootElement.GetProperty("mes").GetProperty("nome").GetString();
    private static string? Vizinho(JsonDocument fatura, string lado) =>
        fatura.RootElement.GetProperty("mes").GetProperty(lado) is { ValueKind: JsonValueKind.Object } vizinho ? vizinho.GetProperty("nome").GetString() : null;
}
