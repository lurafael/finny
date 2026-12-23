using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Finny.Tests;

/// <summary>Gabi tem Itaú · Final 1234 com R$ 80,00 e Inter · Final 3456 com R$ 30,00. Você tem Nubank · Final 6120 com R$ 72,00.</summary>
public sealed class FiltrarCartoesTests : IDisposable
{
    private const string Itau = "item/itau/1234";
    private const string ItauVazio = "item/itau/5678";
    private const string Inter = "item/inter/3456";
    private const string Nubank = "item/nubank/6120";
    private const string Geral = "/api/faturas/aberta";
    private static readonly Guid Você = Guid.Empty;
    private static readonly Guid Gabi = Guid.Parse("a0000000-38ad-408a-bd09-a936722277d2");
    private static readonly Guid ContaLocal = Guid.Parse("8adfc530-38ad-408a-bd09-a936722277d2");
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-filtrar-{Guid.NewGuid():N}.db");
    private readonly OrigemDeTeste origem = new();
    private readonly RelogioDeTeste relogio = new();
    private readonly WebApplicationFactory<Program> host;
    private readonly HttpClient cliente;

    public FiltrarCartoesTests()
    {
        host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Finny:Banco", banco);
            builder.UseSetting("Finny:Conta", ContaLocal.ToString());
            builder.UseSetting("Finny:Chaves", banco + "-chaves");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IOrigemCobrancas>();
                services.AddSingleton<IOrigemCobrancas>(new OrigemComPrevisao(origem));
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(relogio);
                SessaoDeTeste.EntrarComoAdm(services);
            });
        });
        cliente = host.CreateClient();
    }

    [Fact(DisplayName = "RESP-08 a aba oferece só os cartões dela, todos selecionados")]
    public async Task OferecerCartoesDaAba()
    {
        await Preparar();
        var gabi = await Ler(Rota(Gabi));
        Assert.Equal([("Inter · Final 3456", true), ("Itaú · Final 1234", true)], CartoesDaVisao(gabi));
        Assert.Equal([("Nubank · Final 6120", true)], CartoesDaVisao(await Ler(Rota(Você))));
        Assert.Equal(3, CartoesDaVisao(await Ler(Geral)).Length);
        Assert.Equal(("completa", "110.00"), Resumo(gabi));
        Assert.Equal(("completa", "110.00"), ResumoDaVisao(gabi));
    }

    [Fact(DisplayName = "RESP-09 manter só o Inter mostra R$ 30,00, com R$ 110,00 como referência da aba")]
    public async Task SelecionarUmCartao()
    {
        await Preparar();
        var inter = await Ler(Rota(Gabi, Inter));
        Assert.Equal(("completa", "30.00"), Resumo(inter));
        Assert.Equal(("completa", "110.00"), ResumoDaVisao(inter));
        Assert.Equal([Inter], Ids(inter));
        Assert.Equal([("Inter · Final 3456", true), ("Itaú · Final 1234", false)], CartoesDaVisao(inter));
        Assert.Equal([("Você", "30.00")], Totais(inter));
        Assert.Equal(1, inter.GetProperty("revisao").GetProperty("quantidadeTotal").GetInt32());
        Assert.Equal("1 lançamento em 1 cartão", inter.GetProperty("coberturaExibicao").GetString());

        var naGeral = await Ler(Rota(null, Inter, Nubank));
        Assert.Equal(("completa", "102.00"), Resumo(naGeral));
        Assert.Equal(("completa", "182.00"), ResumoDaVisao(naGeral));
        Assert.Equal([Nubank, Inter], Ids(naGeral));
    }

    [Fact(DisplayName = "RESP-09 marcar todos os cartões equivale à visão sem filtro")]
    public async Task SelecionarTodos()
    {
        await Preparar();
        Assert.Equal((await Ler(Geral)).GetRawText(), (await Ler(Rota(null, Nubank, Inter, Itau))).GetRawText());
        Assert.Equal((await Ler(Rota(Gabi))).GetRawText(), (await Ler(Rota(Gabi, Itau, Inter, Itau))).GetRawText());
    }

    [Fact(DisplayName = "RESP-09 cartão de outra aba, desconhecido ou vazio responde 400 sem dados do cartão")]
    public async Task RecusarSelecaoInvalida()
    {
        await Preparar();
        foreach (var rota in new[] { Rota(Gabi, Nubank), Rota(Gabi, Inter, Nubank), Rota(null, "item/itau/9999"), Rota(Gabi, "") })
        {
            using var resposta = await cliente.GetAsync(rota);
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            Assert.DoesNotContain("6120", await resposta.Content.ReadAsStringAsync());
        }
        using var semAba = await cliente.GetAsync(Rota(Guid.NewGuid(), Inter));
        Assert.Equal(HttpStatusCode.NotFound, semAba.StatusCode);
    }

    [Fact(DisplayName = "RESP-10 a compra dividida em R$ 60,00 e R$ 40,00 soma R$ 100,00 uma vez no recorte")]
    public async Task ContarDivididaUmaVez()
    {
        origem.Itau = 10000;
        await Preparar();
        var compra = (await Ler(Rota(Gabi, Itau))).GetProperty("cartoes")[0].GetProperty("lancamentos")[0].GetProperty("id").GetGuid();
        using (var divisao = await cliente.PostAsJsonAsync($"{Geral}/lancamentos/{compra}/divisao", new
        {
            versao = 0, valorDoLancamentoCentavos = 10000, primeiroResponsavelId = Você, segundoResponsavelId = Gabi, primeiraParteCentavos = 6000,
        }))
        {
            Assert.Equal(HttpStatusCode.OK, divisao.StatusCode);
            // Quem grava continua recebendo a fatura integral.
            var fatura = (await divisao.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fatura");
            Assert.Equal(("completa", "202.00"), Resumo(fatura));
        }

        var recorte = await Ler(Rota(Gabi, Itau));
        Assert.Equal(("completa", "100.00"), Resumo(recorte));
        Assert.Equal([("Você", "60.00"), ("Gabi", "40.00")], Totais(recorte));
        // Na aba de Gabi, o cartão da fatura começa por ela.
        var pessoal = recorte.GetProperty("resumoPessoal");
        Assert.Equal([("Gabi", "40.00"), ("Você", "60.00")], pessoal.GetProperty("distribuicao").EnumerateArray()
            .Select(item => (item.GetProperty("nome").GetString(), Decimal(item.GetProperty("valor")))));
        Assert.Equal(JsonValueKind.Null, pessoal.GetProperty("restante").ValueKind);
        Assert.Equal(["0.00", "40.00"], pessoal.GetProperty("gastos").EnumerateArray().Select(item => Decimal(item.GetProperty("valor"))));
        Assert.Equal([("Você", "30.00")], Totais(await Ler(Rota(Gabi, Inter))));
    }

    [Fact(DisplayName = "RESP-10 o estorno segue a parcela dividida dentro do recorte e fica fora dos outros")]
    public async Task DistribuirEstorno()
    {
        origem.EstornarParcela = true;
        await Preparar();
        var linhas = (await Ler(Rota(Gabi, Inter))).GetProperty("cartoes")[0].GetProperty("lancamentos").EnumerateArray()
            .SelectMany(item => item.GetProperty("itens") is { ValueKind: JsonValueKind.Array } itens ? itens.EnumerateArray().ToArray() : [item]);
        var parcela = linhas.Single(item => Decimal(item.GetProperty("valor")) == "50.00").GetProperty("id").GetGuid();
        using (var divisao = await cliente.PostAsJsonAsync($"{Geral}/lancamentos/{parcela}/divisao", new
        {
            versao = 0, valorDoLancamentoCentavos = 5000, primeiroResponsavelId = Você, segundoResponsavelId = Gabi, primeiraParteCentavos = 2000,
        })) Assert.Equal(HttpStatusCode.OK, divisao.StatusCode);

        // A parcela de R$ 50,00 e o crédito dela se anulam para as duas pessoas. Sobra a compra de R$ 30,00.
        var inter = await Ler(Rota(Gabi, Inter));
        Assert.Equal(("completa", "30.00"), Resumo(inter));
        Assert.Equal([("Você", "30.00"), ("Gabi", "0.00")], Totais(inter));
        Assert.Equal(("completa", "80.00"), Resumo(await Ler(Rota(Gabi, Itau))));
    }

    [Fact(DisplayName = "RESP-11 o cartão omitido conserva o valor e a data dele, mesmo com outro lido hoje")]
    public async Task ConservarCartaoOmitido()
    {
        await Preparar();
        relogio.Agora = relogio.Agora.AddDays(1);
        origem.Omitir = "itau";
        await Importar();

        var itau = await Ler(Rota(Gabi, Itau));
        Assert.Equal(("falhaComDados", "80.00"), Resumo(itau));
        Assert.Equal("21/12/2026 às 14:02", Data(itau));
        var inter = await Ler(Rota(Gabi, Inter));
        Assert.Equal(("completa", "30.00"), Resumo(inter));
        Assert.Equal("22/12/2026 às 14:02", Data(inter));
        Assert.Equal(("parcial", "110.00"), ResumoDaVisao(inter));
        Assert.Equal("21/12/2026 às 14:02", Data(await Ler(Rota(Gabi))));
    }

    [Fact(DisplayName = "RESP-11 o zero confirmado é um total, e o vazio omitido depois não vale como confirmado hoje")]
    public async Task DistinguirZeroConfirmado()
    {
        origem.Itau = null;
        await Preparar();
        Assert.Equal(("completa", "0.00"), Resumo(await Ler(Rota(Gabi, Itau))));

        relogio.Agora = relogio.Agora.AddDays(1);
        origem.Omitir = "itau";
        await Importar();
        var omitido = await Ler(Rota(Gabi, Itau));
        Assert.Equal("falhaComDados", omitido.GetProperty("situacao").GetString());
        Assert.Equal("21/12/2026 às 14:02", Data(omitido));
    }

    [Fact(DisplayName = "RESP-11 selecionar só o cartão indisponível fica sem valor, e juntar os dois mostra subtotal parcial")]
    public async Task NaoMostrarValorIndisponivel()
    {
        origem.Falhar = "itau";
        await Preparar();
        var itau = await Ler(Rota(Gabi, Itau));
        Assert.Equal(("indisponivel", null), Resumo(itau));
        Assert.Equal(("parcial", "30.00"), ResumoDaVisao(itau));
        Assert.Empty(Totais(itau));
        Assert.Equal(("completa", "30.00"), Resumo(await Ler(Rota(Gabi, Inter))));
        Assert.Equal(("parcial", "30.00"), Resumo(await Ler(Rota(Gabi))));
        Assert.Equal(("parcial", "102.00"), Resumo(await Ler(Geral)));
        Assert.Equal(("parcial", "30.00"), Resumo(await Ler(Rota(null, Itau, Inter))));
    }

    [Fact(DisplayName = "RESP-11 a pendência de um cartão identificado só degrada a seleção que o inclui")]
    public async Task IsolarPendencia()
    {
        origem.PendenciaNoItau = true;
        await Preparar();
        Assert.Equal("completa", Resumo(await Ler(Rota(Gabi, Inter))).Item1);
        Assert.Equal("parcial", Resumo(await Ler(Rota(Gabi, Itau))).Item1);
        Assert.Equal("parcial", Resumo(await Ler(Rota(Gabi))).Item1);
    }

    [Theory(DisplayName = "ORG-10 a pendência de um cartão não tira o zero confirmado do cartão vazio da mesma conta")]
    [InlineData(8000L, "parcial", "80.00")]
    [InlineData(null, "indisponivel", null)]
    public async Task IsolarPendenciaNaContaDeCredito(long? itau, string situacao, string? subtotal)
    {
        (origem.Itau, origem.PendenciaNoItau, origem.VazioNoItau) = (itau, true, true);
        await Preparar();
        await Vincular(ItauVazio, Gabi);

        foreach (var visao in new[] { await Ler(Geral), await Ler(Rota(Gabi)) })
        {
            Assert.Equal("parcial", Resumo(visao).Item1);
            Assert.Equal(("completa", "0.00"), Cartao(visao, ItauVazio));
            Assert.Equal((situacao, subtotal), Cartao(visao, Itau));
        }
        Assert.Contains((await Ler(Geral)).GetProperty("cobertura").EnumerateArray(), aviso =>
            aviso.GetProperty("origem").GetString() == "Itaú" && aviso.GetProperty("situacao").GetString() == "parcial");
        Assert.Equal("0.00", await SubtotalEmConfiguracoes(ItauVazio));
    }

    [Fact(DisplayName = "ORG-10 a pendência sem final afeta todos os cartões da conta de crédito")]
    public async Task PendenciaSemFinal()
    {
        (origem.PendenciaNoItau, origem.VazioNoItau, origem.FinalDaPendencia) = (true, true, null);
        await Preparar();
        await Vincular(ItauVazio, Gabi);

        foreach (var visao in new[] { await Ler(Geral), await Ler(Rota(Gabi)) })
        {
            Assert.Equal(("indisponivel", null), Cartao(visao, ItauVazio));
            Assert.Equal(("parcial", "80.00"), Cartao(visao, Itau));
        }
    }

    [Fact(DisplayName = "RESP-12 a busca e a categoria filtram a lista do recorte sem mudar o resumo nem Totais")]
    public async Task BuscarNoRecorte()
    {
        await Preparar();
        var inteira = await Ler(Rota(Gabi, Inter));
        foreach (var filtro in new[] { "&busca=padaria", "&busca=30", "&categoria=compras-do-mes" })
        {
            var encontrada = await Ler(Rota(Gabi, Inter) + filtro);
            Assert.Equal([Inter], Ids(encontrada));
            Assert.Equal("30.00", Decimal(encontrada.GetProperty("revisao").GetProperty("subtotalVisivel")));
        }
        // O plano de celular está no Itaú, fora do recorte.
        foreach (var filtro in new[] { "&busca=celular", "&categoria=estornos-e-encargos" })
        {
            var vazia = await Ler(Rota(Gabi, Inter) + filtro);
            Assert.Empty(Ids(vazia));
            Assert.Equal("0.00", Decimal(vazia.GetProperty("revisao").GetProperty("subtotalVisivel")));
            foreach (var campo in new[] { "total", "situacao", "totaisPorResponsavel", "categorias", "totalDaVisao", "cartoesDaVisao", "resumoPessoal" })
                Assert.Equal(inteira.GetProperty(campo).GetRawText(), vazia.GetProperty(campo).GetRawText());
        }
    }

    private static string Rota(Guid? responsavel, params string[] cartoes) => Geral + "?" + string.Join('&',
        cartoes.Select(id => "cartaoId=" + Uri.EscapeDataString(id)).Prepend(responsavel is null ? "busca=" : "responsavelId=" + responsavel));

    private async Task Preparar()
    {
        await Importar();
        await using (var conexao = new SqliteConnection($"Data Source={banco}"))
        {
            await conexao.OpenAsync();
            await using var comando = conexao.CreateCommand();
            // O provedor do SQLite grava os identificadores em maiúsculas.
            comando.CommandText = $"INSERT INTO responsaveis VALUES ('{ContaLocal.ToString().ToUpperInvariant()}', '{Gabi.ToString().ToUpperInvariant()}', 'Gabi', 'GABI')";
            await comando.ExecuteNonQueryAsync();
        }
        foreach (var (cartao, dono) in new[] { (Itau, Gabi), (Inter, Gabi), (Nubank, Você) })
        {
            await Vincular(cartao, dono);
        }
    }

    private async Task Vincular(string cartao, Guid dono)
    {
        using var resposta = await cliente.PostAsJsonAsync("/api/configuracoes/cartoes/vinculo",
            new { cartaoId = cartao, responsavelId = dono, versaoEsperada = 0 });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private async Task Importar()
    {
        using var resposta = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private Task<JsonElement> Ler(string rota) => cliente.GetFromJsonAsync<JsonElement>(rota);

    private static string[] Ids(JsonElement fatura) => [.. fatura.GetProperty("cartoes").EnumerateArray().Select(cartao => cartao.GetProperty("id").GetString()!)];
    private static (string, bool)[] CartoesDaVisao(JsonElement fatura) => [.. fatura.GetProperty("cartoesDaVisao").EnumerateArray()
        .Select(cartao => (cartao.GetProperty("nome").GetString()!, cartao.GetProperty("selecionado").GetBoolean()))];
    private static (string?, string?) Resumo(JsonElement fatura) => (fatura.GetProperty("situacao").GetString(), Decimal(fatura.GetProperty("total")));
    private static (string?, string?) Cartao(JsonElement fatura, string id) => fatura.GetProperty("cartoes").EnumerateArray()
        .Where(cartao => cartao.GetProperty("id").GetString() == id)
        .Select(cartao => (cartao.GetProperty("situacao").GetString(), Decimal(cartao.GetProperty("subtotal")))).Single();
    private async Task<string?> SubtotalEmConfiguracoes(string id) => Decimal((await Ler("/api/configuracoes/cartoes"))
        .GetProperty("responsaveis").EnumerateArray().SelectMany(item => item.GetProperty("cartoes").EnumerateArray())
        .Single(cartao => cartao.GetProperty("id").GetString() == id).GetProperty("subtotal"));
    private static (string?, string?) ResumoDaVisao(JsonElement fatura) =>
        (fatura.GetProperty("situacaoDaVisao").GetString(), Decimal(fatura.GetProperty("totalDaVisao")));
    private static string? Data(JsonElement fatura) => fatura.GetProperty("ultimaLeituraExibicao").GetString();
    private static (string?, string?)[] Totais(JsonElement fatura) => [.. fatura.GetProperty("totaisPorResponsavel").EnumerateArray()
        .Select(item => (item.GetProperty("responsavel").GetProperty("nome").GetString(), Decimal(item.GetProperty("valor"))))];
    private static string? Decimal(JsonElement valor) =>
        valor.ValueKind == JsonValueKind.Null ? null : valor.GetProperty("decimal").GetString();

    public void Dispose()
    {
        cliente.Dispose();
        host.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var arquivo in new[] { banco, banco + "-wal", banco + "-shm" }) File.Delete(arquivo);
        if (Directory.Exists(banco + "-chaves")) Directory.Delete(banco + "-chaves", recursive: true);
    }

    private sealed class RelogioDeTeste : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = new(2026, 12, 21, 17, 2, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private sealed class OrigemDeTeste : IOrigemCobrancas
    {
        private const string Mes = "2026-12";
        /// <summary>O valor da compra no Itaú. Nulo deixa o cartão sem lançamentos.</summary>
        public long? Itau { get; set; } = 8000;
        /// <summary>A conta de crédito que a tentativa não traz.</summary>
        public string? Omitir { get; set; }
        /// <summary>A conta de crédito que informa o cartão, mas não os lançamentos.</summary>
        public string? Falhar { get; set; }
        /// <summary>Acrescenta ao Inter uma parcela de R$ 50,00 e o crédito dela.</summary>
        public bool EstornarParcela { get; set; }
        /// <summary>Acrescenta ao Itaú uma cobrança sem vencimento conhecido.</summary>
        public bool PendenciaNoItau { get; set; }
        /// <summary>O cartão da cobrança pendente. Nulo quando o banco não informa o final.</summary>
        public string? FinalDaPendencia { get; set; } = "1234";
        /// <summary>Acrescenta à conta de crédito do Itaú um segundo cartão, sem lançamentos.</summary>
        public bool VazioNoItau { get; set; }

        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento)
        {
            CicloBancario[] ciclos = [Ciclo("itau", "Itaú", "1234"), Ciclo("inter", "Inter", "3456"), Ciclo("nubank", "Nubank", "6120")];
            if (VazioNoItau) ciclos = [.. ciclos, Ciclo("itau", "Itaú", "5678")];
            var cobrancas = new List<CobrancaBancaria> { Compra("inter", "3456", "Padaria do Bairro", 3000), Compra("nubank", "6120", "Papelaria Aurora", 7200) };
            if (Itau is { } centavos) cobrancas.Add(Compra("itau", "1234", "Plano de celular", centavos));
            if (EstornarParcela)
            {
                var parcela = Compra("inter", "3456", "Loja Aurora 1/2", 5000) with { Parcela = 1, TotalParcelas = 2, DataCompra = new(2026, 12, 10) };
                cobrancas.Add(parcela);
                cobrancas.Add(parcela with { Referencia = "credito", Centavos = -5000, Natureza = Natureza.Estorno });
            }
            if (PendenciaNoItau) cobrancas.Add(Compra("itau", "1234", "Sem vencimento", 900) with { Mes = null, Final = FinalDaPendencia });
            CoberturaBancaria[] cobertura = [.. ciclos.DistinctBy(ciclo => ciclo.Credito).Select(ciclo => new CoberturaBancaria("item", ciclo.Credito, ciclo.Instituicao,
                ciclo.Credito != Falhar, ciclo.Credito == Falhar ? "Sem resposta." : null))];
            return Task.FromResult(new LeituraBancaria([.. ciclos.Where(item => item.Credito != Omitir)],
                [.. cobrancas.Where(item => item.Credito != Omitir && item.Credito != Falhar)], [.. cobertura.Where(item => item.Credito != Omitir)]));
        }

        private static CicloBancario Ciclo(string credito, string banco, string final) => new("item", credito, banco, final, null, Mes, null);

        private static CobrancaBancaria Compra(string credito, string final, string descricao, long centavos) => new(
            "item", credito, descricao, null, final, null, descricao, new(2026, 12, 10), centavos, Natureza.Compra, Mes, null, null, null, null);
    }
}
