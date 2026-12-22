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

/// <summary>
/// Hoje é 22/12/2026, com a fatura de janeiro aberta e um Mercado de R$ 1.793,97. Os casos levam o número do critério
/// no plano da Spec 07.2.
/// </summary>
public sealed partial class PixEOutrosTests : IDisposable
{
    private const string Geral = "/api/faturas/aberta";
    private const string Pix = "/api/pix-e-outros";
    private static readonly Guid ContaLocal = Guid.Parse("8adfc530-38ad-408a-bd09-a936722277d2");
    private static readonly Guid OutraConta = Guid.Parse("9adfc530-38ad-408a-bd09-a936722277d2");
    private static readonly Guid Você = Guid.Empty;
    private static readonly Guid Gabi = Guid.Parse("a0000000-38ad-408a-bd09-a936722277d2");
    private static readonly Guid Mãe = Guid.Parse("b0000000-38ad-408a-bd09-a936722277d2");
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-pix-{Guid.NewGuid():N}.db");
    private readonly OrigemDeTeste origem = new();
    private readonly RelogioDeTeste relogio = new();

    [Fact(DisplayName = "02 03 05 o gasto aparece no mês da data, com o mês escrito, e o de outro mês espera a vez dele")]
    public async Task MostrarNoMesDaData()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        Assert.Equal(JsonValueKind.Null, (await Ler(cliente)).GetProperty("pixEOutros").ValueKind);
        var fatura = await Cadastrar(cliente, Gasto("  Presente de aniversário ", 9000, "2026-12-22"));
        Assert.Equal("Janeiro de 2027", fatura.GetProperty("vencimentoExibicao").GetString());
        var pix = fatura.GetProperty("pixEOutros");
        Assert.Equal(("2026-12", "dezembro", "90.00"),
            (Texto(pix, "mes"), Texto(pix, "mesExibicao"), Decimal(pix.GetProperty("total"))));
        var linha = Assert.Single(Gastos(fatura));
        Assert.Equal(("Presente de aniversário", "22/12/2026", "Compra do mês", "Você", true), (Texto(linha, "descricao"), Texto(linha, "data"),
            Texto(linha, "tipo"), Texto(linha, "responsavel"), linha.GetProperty("manual").GetBoolean()));

        await Cadastrar(cliente, Gasto("Seguro", 5000, "2027-02-05"));
        Assert.Equal(["Presente de aniversário"], Nomes(await Ler(cliente)));
        relogio.Agora = Local(2027, 2, 1);
        Assert.Equal(["Seguro"], Nomes(await Ler(cliente)));
        Assert.Equal("fevereiro", Texto((await Ler(cliente)).GetProperty("pixEOutros"), "mesExibicao"));
    }

    [Fact(DisplayName = "05 o mês vira à meia-noite de São Paulo e não acompanha o vencimento da fatura")]
    public async Task VirarOMes()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        await Cadastrar(cliente, Gasto("Presente", 9000, "2026-12-22"));
        origem.Vencimento = "2027-02";
        await Importar(cliente);
        Assert.Equal(["Presente"], Nomes(await Ler(cliente)));

        relogio.Agora = Local(2026, 12, 31, 23, 30);
        Assert.Equal(["Presente"], Nomes(await Ler(cliente)));
        relogio.Agora = Local(2027, 1, 1);
        Assert.Equal(JsonValueKind.Null, (await Ler(cliente)).GetProperty("pixEOutros").ValueKind);
        Assert.Equal(1, await Contar("lancamentos WHERE ForaDoCartao = 1 AND Desfecho IS NULL"));
    }

    [Theory(DisplayName = "03 recusa o campo inválido com 400 sem gravar")]
    [InlineData("  ", 100, "2026-12-22", "descricao", "Digite uma descrição.")]
    [InlineData("Pix", 0, "2026-12-22", "valorCentavos", "Informe um valor maior que zero.")]
    [InlineData("Pix", -1, "2026-12-22", "valorCentavos", "Informe um valor maior que zero.")]
    [InlineData("Pix", 100000000, "2026-12-22", "valorCentavos", "Informe um valor de até R$ 999.999,99.")]
    [InlineData("Pix", 100, "2027-12-23", "data", "Informe uma data até um ano antes ou depois de hoje.")]
    [InlineData("Pix", 100, "2025-12-21", "data", "Informe uma data até um ano antes ou depois de hoje.")]
    [InlineData("Pix", 100, "2027-02-30", "$.data", null)]
    public async Task RecusarCampos(string descricao, long centavos, string data, string campo, string? motivo)
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        using var resposta = await cliente.PostAsJsonAsync(Pix, Gasto(descricao, centavos, data));
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var erros = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(erros.TryGetProperty(campo, out var motivos), erros.GetRawText());
        if (motivo is not null) Assert.Equal(motivo, motivos[0].GetString());
        Assert.Equal(0, await Contar("lancamentos WHERE ForaDoCartao = 1"));
    }

    [Theory(DisplayName = "03 aceita os limites de descrição, valor e data")]
    [InlineData(1, 1, "2027-12-22")]
    [InlineData(100, 99999999, "2025-12-22")]
    public async Task AceitarLimites(int tamanho, long centavos, string data)
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        await Cadastrar(cliente, Gasto(new string('a', tamanho), centavos, data));
        using var longa = await cliente.PostAsJsonAsync(Pix, Gasto(new string('a', 101), centavos, data));
        Assert.Equal(HttpStatusCode.BadRequest, longa.StatusCode);
    }

    [Fact(DisplayName = "04 o mesmo pedido confirma sem gravar de novo, mesmo depois de editado, fora do prazo ou ao mesmo tempo")]
    public async Task RepetirPedido()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var gasto = Gasto("Presente", 9000, "2025-12-22");
        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => cliente.PostAsJsonAsync(Pix, gasto)));
        Assert.All(respostas, resposta => Assert.Equal(HttpStatusCode.OK, resposta.StatusCode));
        // No dia seguinte, a data já passou de um ano. O gasto foi salvo, então repetir ainda confirma.
        relogio.Agora = Local(2026, 12, 23);
        await Cadastrar(cliente, gasto);
        Assert.Equal(1, await Contar("lancamentos WHERE ForaDoCartao = 1"));

        foreach (var outro in new[] { gasto with { descricao = "Outro" }, gasto with { valorCentavos = 9001 },
            gasto with { data = "2025-12-23" }, gasto with { responsavelId = Gabi } })
            Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, Pix, outro));

        var atual = Gasto("Atual", 1000, "2026-12-23");
        var fatura = await Cadastrar(cliente, atual);
        await Enviar(cliente, $"{Geral}/lancamentos/{atual.id}/atribuicao", new { versao = Versao(Gastos(fatura)[0]), responsavelId = Gabi });
        Assert.Equal("Gabi", Texto(Gastos(await Cadastrar(cliente, atual))[0], "responsavel"));

        await Enviar(cliente, $"{Pix}/{atual.id}/remover", null);
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, Pix, atual));
    }

    [Fact(DisplayName = "06 o gasto não muda a fatura, os cartões, a distribuição da aba nem Configurações")]
    public async Task ManterFatura()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        await Vincular(cliente, Você);
        var (antes, aba, configuracoes) = (await Ler(cliente), await Ler(cliente, "?responsavelId=" + Você), await cliente.GetStringAsync("/api/configuracoes/cartoes"));
        await Cadastrar(cliente, Gasto("Presente", 9000, "2026-12-22", Gabi));
        var (depois, abaDepois) = (await Ler(cliente), await Ler(cliente, "?responsavelId=" + Você));

        Assert.Equal("1793.97", Decimal(depois.GetProperty("total")));
        Assert.Equal("90.00", Decimal(depois.GetProperty("pixEOutros").GetProperty("total")));
        foreach (var campo in new[] { "total", "categorias", "cartoes", "bancos", "coberturaExibicao", "situacao", "cartoesDaVisao" })
            Assert.Equal(antes.GetProperty(campo).GetRawText(), depois.GetProperty(campo).GetRawText());
        foreach (var campo in new[] { "total", "resumoPessoal", "cartoes", "bancos" })
            Assert.Equal(aba.GetProperty(campo).GetRawText(), abaDepois.GetProperty(campo).GetRawText());
        Assert.Equal(configuracoes, await cliente.GetStringAsync("/api/configuracoes/cartoes"));
    }

    [Fact(DisplayName = "07 Totais traz quem só tem gasto fora do cartão, com zero nas faturas")]
    public async Task MostrarEmTotais()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var fatura = await Cadastrar(cliente, Gasto("Presente", 9000, "2026-12-22", Gabi));
        Assert.Equal([("Você", "1793.97", null), ("Gabi", "0.00", "90.00")], Totais(fatura));
        Assert.Equal(["0.00"], fatura.GetProperty("totaisPorResponsavel")[1].GetProperty("categorias").EnumerateArray().Select(item => Decimal(item.GetProperty("valor"))));
    }

    [Fact(DisplayName = "07 a fatura zerada e a indisponível continuam mostrando os gastos")]
    public async Task MostrarSemFatura()
    {
        origem.Cobrancas = [];
        await using var host = Host();
        using var cliente = await Abrir(host);
        var zerada = await Cadastrar(cliente, Gasto("Presente", 9000, "2026-12-22", Gabi));
        Assert.Equal("0.00", Decimal(zerada.GetProperty("total")));
        Assert.Equal([("Você", "0.00", null), ("Gabi", "0.00", "90.00")], Totais(zerada));
    }

    [Fact(DisplayName = "07 sem nenhuma leitura do banco, só o gasto aparece e a fatura continua indisponível")]
    public async Task MostrarComFaturaIndisponivel()
    {
        origem.Indisponivel = true;
        await using var host = Host();
        using var cliente = await Abrir(host);
        var fatura = await Cadastrar(cliente, Gasto("Presente", 9000, "2026-12-22", Gabi));
        Assert.Equal("indisponivel", Texto(fatura, "situacao"));
        Assert.Equal(JsonValueKind.Null, fatura.GetProperty("total").ValueKind);
        Assert.Equal([("Você", null, null), ("Gabi", null, "90.00")], Totais(fatura));
        Assert.Equal(["Presente"], Nomes(fatura));
    }

    [Fact(DisplayName = "08 atualizar os dados do banco conserva o gasto, o responsável e a divisão")]
    public async Task ConservarNaImportacao()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        // A descrição e o valor iguais aos de uma cobrança do banco não ligam uma à outra.
        var gasto = Gasto("Mercado", 179397, "2026-12-15", Gabi);
        var linha = Gastos(await Cadastrar(cliente, gasto))[0];
        await Enviar(cliente, $"{Geral}/lancamentos/{gasto.id}/divisao", new { versao = Versao(linha), valorDoLancamentoCentavos = 179397,
            primeiroResponsavelId = Você, segundoResponsavelId = Gabi, primeiraParteCentavos = 100000 });
        var antes = Gastos(await Ler(cliente))[0].GetRawText();
        origem.Cobrancas = [.. origem.Cobrancas, Compra("Farmácia", 1000)];
        await Importar(cliente);
        await Importar(cliente);
        var depois = await Ler(cliente);
        Assert.Equal(antes, Gastos(depois)[0].GetRawText());
        Assert.Equal("1803.97", Decimal(depois.GetProperty("total")));
    }

    [Fact(DisplayName = "10 11 remover tira dos valores, e restaurar devolve com o mesmo responsável e divisão")]
    public async Task RemoverERestaurar()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var gasto = Gasto("Presente", 9000, "2026-12-22", Gabi);
        await Cadastrar(cliente, Gasto("Feira", 2000, "2026-12-20"));
        var linha = Gastos(await Cadastrar(cliente, gasto))[0];
        await Enviar(cliente, $"{Geral}/lancamentos/{gasto.id}/divisao", new { versao = Versao(linha), valorDoLancamentoCentavos = 9000,
            primeiroResponsavelId = Você, segundoResponsavelId = Gabi, primeiraParteCentavos = 3000 });
        var antes = await Ler(cliente);
        Assert.Equal([("Você", "1793.97", "50.00"), ("Gabi", "0.00", "60.00")], Totais(antes));

        for (var vez = 0; vez < 2; vez++)
        {
            var removido = await Enviar(cliente, $"{Pix}/{gasto.id}/remover", null);
            Assert.Equal(["Feira"], Nomes(removido));
            Assert.Equal([("Você", "1793.97", "20.00")], Totais(removido));
        }
        // O gasto removido sai das edições, mas o registro continua.
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, $"{Geral}/lancamentos/{gasto.id}/atribuicao", new { versao = 2, responsavelId = Você }));
        for (var vez = 0; vez < 2; vez++)
            Assert.Equal(antes.GetRawText(), (await Enviar(cliente, $"{Pix}/{gasto.id}/restaurar", null)).GetRawText());
    }

    [Fact(DisplayName = "11 o gasto desconhecido ou de outra conta responde 404, e a compra do banco não é removida")]
    public async Task RecusarDesconhecidos()
    {
        var gasto = Gasto("Presente", 9000, "2026-12-22");
        await using (var host = Host())
        {
            using var cliente = await Abrir(host);
            await Cadastrar(cliente, gasto);
            var mercado = (await Ler(cliente)).GetProperty("cartoes")[0].GetProperty("lancamentos")[0].GetProperty("id").GetGuid();
            foreach (var id in new[] { Guid.NewGuid(), mercado })
                foreach (var acao in new[] { "remover", "restaurar" })
                    Assert.Equal(HttpStatusCode.NotFound, await Tentar(cliente, $"{Pix}/{id}/{acao}", null));
            Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, Pix, gasto with { id = mercado }));
            Assert.Equal(HttpStatusCode.NotFound, await Tentar(cliente, Pix, Gasto("Pix", 100, "2026-12-22", Guid.NewGuid())));
        }
        await using var outro = Host(OutraConta);
        using var alheio = outro.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(alheio, Pix, Gasto("Pix", 100, "2026-12-22")));
        await Importar(alheio);
        foreach (var acao in new[] { "remover", "restaurar" })
            Assert.Equal(HttpStatusCode.NotFound, await Tentar(alheio, $"{Pix}/{gasto.id}/{acao}", null));
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(alheio, Pix, gasto));
        Assert.Equal(1, await Contar("lancamentos WHERE ForaDoCartao = 1 AND Desfecho IS NULL"));
    }

    [Fact(DisplayName = "11 cadastrar, remover e restaurar exigem sessão e proteção antifalsificação")]
    public async Task ExigirSessao()
    {
        await using var fechado = Host(sessao: _ => { });
        await using var semToken = Host(sessao: SessaoDeTeste.EntrarComTokenReal);
        using var anonimo = fechado.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var sem = semToken.CreateClient(new() { BaseAddress = new("https://localhost") });
        var gasto = Gasto("Presente", 9000, "2026-12-22");
        foreach (var (rota, corpo) in new (string, object?)[] { (Pix, gasto), ($"{Pix}/{gasto.id}/remover", null), ($"{Pix}/{gasto.id}/restaurar", null),
            ($"{Pix}/{gasto.id}/alcance/desfazer", new { versao = 1 }) })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await Tentar(anonimo, rota, corpo));
            Assert.Equal(HttpStatusCode.BadRequest, await Tentar(sem, rota, corpo));
        }
        Assert.Equal(0, await Contar("lancamentos"));
    }

    [Fact(DisplayName = "12 as rotas de estorno respondem 409 para um gasto, mesmo removido, sem alterá-lo")]
    public async Task RecusarComoEstorno()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var gasto = Gasto("Loja 01/03", 9000, "2026-12-22");
        await Cadastrar(cliente, gasto);
        foreach (var removido in new[] { false, true })
        {
            if (removido) await Enviar(cliente, $"{Pix}/{gasto.id}/remover", null);
            var antes = await Ler(cliente);
            Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, $"{Geral}/estornos-sugeridos/{gasto.id}", null));
            using var desfazer = await cliente.DeleteAsync($"{Geral}/estornos-sugeridos/{gasto.id}");
            Assert.Equal(HttpStatusCode.Conflict, desfazer.StatusCode);
            Assert.Equal(antes.GetRawText(), (await Ler(cliente)).GetRawText());
        }
        Assert.Equal(["Loja 01/03"], Nomes(await Enviar(cliente, $"{Pix}/{gasto.id}/restaurar", null)));
    }

    [Fact(DisplayName = "14 15 dividir mostra a parte de cada pessoa na aba dela e muda só Pix e outros")]
    public async Task ConferirPorPessoa()
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        await Vincular(cliente, Gabi);
        var gasto = Gasto("Presente", 10000, "2026-12-22");
        await Cadastrar(cliente, Gasto("Feira", 2000, "2026-12-20"));
        var antes = await Cadastrar(cliente, gasto);
        var abaAntes = await Ler(cliente, "?responsavelId=" + Gabi);
        Assert.Equal(("0.00", 0), Parte(abaAntes));

        var rota = $"{Geral}/lancamentos/{gasto.id}/divisao";
        object Partes(int versao, long primeira) => new { versao, valorDoLancamentoCentavos = 10000,
            primeiroResponsavelId = Você, segundoResponsavelId = Gabi, primeiraParteCentavos = primeira };
        await Enviar(cliente, rota, Partes(1, 5000));
        var dividido = (await Enviar(cliente, rota, Partes(2, 6000))).GetProperty("fatura");
        Assert.Equal([("Você", "1793.97", "80.00"), ("Gabi", "0.00", "40.00")], Totais(dividido));
        var aba = await Ler(cliente, "?responsavelId=" + Gabi);
        Assert.Equal(("40.00", 1), Parte(aba));
        Assert.Equal(("Presente", "100.00"), (Nomes(aba).Single(), Decimal(Gastos(aba)[0].GetProperty("valor"))));
        foreach (var campo in new[] { "total", "categorias", "cartoes", "bancos" })
            Assert.Equal(antes.GetProperty(campo).GetRawText(), dividido.GetProperty(campo).GetRawText());
        foreach (var campo in new[] { "total", "resumoPessoal", "cartoes" })
            Assert.Equal(abaAntes.GetProperty(campo).GetRawText(), aba.GetProperty(campo).GetRawText());

        var desfeito = (await Enviar(cliente, rota + "/desfazer", new { versao = 3, valorDoLancamentoCentavos = 10000 })).GetProperty("fatura");
        Assert.Equal([("Você", "1793.97", "120.00")], Totais(desfeito));
        var criado = await Enviar(cliente, $"{Geral}/lancamentos/{gasto.id}/atribuicao", new { versao = 4, nome = "Rui" });
        Assert.Equal([("Você", "1793.97", "20.00"), ("Rui", "0.00", "100.00")], Totais(criado));

        static (string?, int) Parte(JsonElement fatura) => (Decimal(fatura.GetProperty("pixEOutros").GetProperty("total")),
            fatura.GetProperty("pixEOutros").GetProperty("quantidadeTotal").GetInt32());
    }

    [Fact(DisplayName = "14 o filtro de cartões não muda Pix e outros")]
    public async Task IgnorarFiltroDeCartoes()
    {
        origem.Cobrancas = [Compra("Mercado", 179397), Compra("Padaria", 1000) with { Final = "5530" }];
        origem.OutroCartao = [new("item", "Itaú", "Itaú", "5530", null, "2027-01", null, Aberto: true)];
        await using var host = Host();
        using var cliente = await Abrir(host);
        var integral = await Cadastrar(cliente, Gasto("Presente", 9000, "2026-12-22", Gabi));
        var filtrada = await Ler(cliente, "?cartaoId=" + Uri.EscapeDataString("item/Itaú/2345"));
        Assert.NotEqual(Decimal(integral.GetProperty("total")), Decimal(filtrada.GetProperty("total")));
        Assert.Equal(integral.GetProperty("pixEOutros").GetRawText(), filtrada.GetProperty("pixEOutros").GetRawText());
    }

    [Theory(DisplayName = "16 editar todas as parcelas responde 409 para um gasto sem gravar")]
    [InlineData("atribuir")]
    [InlineData("dividir")]
    public async Task RecusarParcelas(string acao)
    {
        await using var host = Host();
        using var cliente = await Abrir(host);
        var gasto = Gasto("Presente", 9000, "2026-12-22");
        var antes = await Cadastrar(cliente, gasto);
        object edicao = acao == "atribuir" ? new { acao, responsavelId = Gabi } : new { acao, primeiroResponsavelId = Você, segundoResponsavelId = Gabi };
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, $"{Geral}/lancamentos/{gasto.id}/parcelas",
            new { operacaoId = Guid.NewGuid(), versao = 1, edicao }));
        Assert.Equal(antes.GetRawText(), (await Ler(cliente)).GetRawText());
    }

    [Fact(DisplayName = "o banco da Spec 07.1.1 abre com as compras no cartão e aceita um gasto")]
    public async Task MigrarBancoAnterior()
    {
        string antes;
        await using (var host = Host())
        {
            using var cliente = await Abrir(host);
            antes = (await Ler(cliente)).GetRawText();
        }
        await VoltarMigracoes();
        await using var novo = Host();
        using var reaberto = novo.CreateClient();
        Assert.Equal(antes, (await Ler(reaberto)).GetRawText());
        await Cadastrar(reaberto, Gasto("Presente", 9000, "2026-12-22"));
    }

    private Task VoltarMigracoes() => Executar("""
        DROP TABLE edicoes_recorrencia;
        DROP TABLE recorrencias;
        DROP INDEX IX_lancamentos_ContaId_RecorrenciaId_RecorrenciaMes;
        ALTER TABLE lancamentos DROP COLUMN RecorrenciaId;
        ALTER TABLE lancamentos DROP COLUMN RecorrenciaMes;
        ALTER TABLE lancamentos DROP COLUMN ForaDoCartao;
        DELETE FROM __EFMigrationsHistory WHERE MigrationId >= '202612220015';
        """);

    private sealed record Pedido(Guid id, string tipo, string descricao, long valorCentavos, string data, Guid responsavelId, string? frequencia = null);
    private static Pedido Gasto(string descricao, long centavos, string data, Guid? responsavel = null) =>
        new(Guid.NewGuid(), "compra-do-mes", descricao, centavos, data, responsavel ?? Você);

    private static DateTimeOffset Local(int ano, int mes, int dia, int hora = 0, int minuto = 0) =>
        new(ano, mes, dia, hora, minuto, 0, TimeSpan.FromHours(-3));

    private static Task<JsonElement> Ler(HttpClient cliente, string consulta = "") => cliente.GetFromJsonAsync<JsonElement>(Geral + consulta);
    private static Task<JsonElement> Cadastrar(HttpClient cliente, Pedido gasto) => Enviar(cliente, Pix, gasto);

    private static async Task<JsonElement> Enviar(HttpClient cliente, string rota, object? corpo)
    {
        using var resposta = await cliente.PostAsync(rota, corpo is null ? null : JsonContent.Create(corpo));
        Assert.True(resposta.StatusCode == HttpStatusCode.OK, $"{resposta.StatusCode} {await resposta.Content.ReadAsStringAsync()}");
        return await resposta.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<HttpStatusCode> Tentar(HttpClient cliente, string rota, object? corpo)
    {
        using var resposta = await cliente.PostAsync(rota, corpo is null ? null : JsonContent.Create(corpo));
        return resposta.StatusCode;
    }

    private static async Task Importar(HttpClient cliente) => await Enviar(cliente, "/api/pluggy/atualizacoes", null);
    private static Task Vincular(HttpClient cliente, Guid responsavel) => Enviar(cliente, "/api/configuracoes/cartoes/vinculo",
        new { cartaoId = "item/Itaú/2345", responsavelId = responsavel, versaoEsperada = 0 });

    private static JsonElement[] Gastos(JsonElement fatura) => fatura.GetProperty("pixEOutros") is { ValueKind: JsonValueKind.Object } pix
        ? [.. pix.GetProperty("lancamentos").EnumerateArray()] : [];
    private static string[] Nomes(JsonElement fatura) => [.. Gastos(fatura).Select(item => Texto(item, "descricao")!)];
    private static int Versao(JsonElement linha) => (linha.GetProperty("atribuicao") is { ValueKind: JsonValueKind.Object } inteira
        ? inteira : linha.GetProperty("divisao")).GetProperty("versao").GetInt32();
    private static string? Texto(JsonElement item, string campo) => item.GetProperty(campo).GetString();
    private static string? Decimal(JsonElement valor) => valor.ValueKind == JsonValueKind.Null ? null : valor.GetProperty("decimal").GetString();
    private static (string?, string?, string?)[] Totais(JsonElement fatura) => [.. fatura.GetProperty("totaisPorResponsavel").EnumerateArray()
        .Select(item => (Texto(item.GetProperty("responsavel"), "nome"), Decimal(item.GetProperty("valor")), Decimal(item.GetProperty("pixEOutros"))))];

    /// <summary>Um cliente com a primeira leitura feita e Gabi e Mãe cadastradas.</summary>
    private async Task<HttpClient> Abrir(WebApplicationFactory<Program> host)
    {
        var cliente = host.CreateClient();
        await Importar(cliente);
        // O provedor do SQLite grava os identificadores em maiúsculas.
        var conta = ContaLocal.ToString().ToUpperInvariant();
        await Executar($"""
            INSERT INTO responsaveis VALUES ('{conta}', '{Gabi.ToString().ToUpperInvariant()}', 'Gabi', 'GABI'),
                ('{conta}', '{Mãe.ToString().ToUpperInvariant()}', 'Mãe', 'MÃE')
            """);
        return cliente;
    }

    private async Task Executar(string sql)
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        await comando.ExecuteNonQueryAsync();
    }

    private async Task<long> Contar(string origem)
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = "SELECT COUNT(*) FROM " + origem;
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    private WebApplicationFactory<Program> Host(Guid? conta = null, Action<IServiceCollection>? sessao = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Finny:Banco", banco);
            builder.UseSetting("Finny:Conta", (conta ?? ContaLocal).ToString());
            builder.UseSetting("Finny:Chaves", banco + "-chaves");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IOrigemCobrancas>();
                services.AddSingleton<IOrigemCobrancas>(origem);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(relogio);
                (sessao ?? SessaoDeTeste.EntrarComoAdm)(services);
            });
        });

    private static CobrancaBancaria Compra(string descricao, long centavos) => new(
        "item", "Itaú", descricao, null, "2345", null, descricao, new(2026, 12, 15), centavos, Natureza.Compra, "2027-01", null, null, null, null);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var arquivo in new[] { banco, banco + "-wal", banco + "-shm" }) File.Delete(arquivo);
        if (Directory.Exists(banco + "-chaves")) Directory.Delete(banco + "-chaves", recursive: true);
    }

    private sealed class RelogioDeTeste : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = Local(2026, 12, 22, 12);
        public override DateTimeOffset GetUtcNow() => Agora.ToUniversalTime();
    }

    private sealed class OrigemDeTeste : IOrigemCobrancas
    {
        public string Vencimento { get; set; } = "2027-01";
        public bool Indisponivel { get; set; }
        public CicloBancario[] OutroCartao { get; set; } = [];
        public CobrancaBancaria[] Cobrancas { get; set; } = [Compra("Mercado", 179397)];

        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) => Task.FromResult(Indisponivel
            ? new LeituraBancaria([], [], [new("item", null, "Itaú", false, "O banco não respondeu.")])
            : new LeituraBancaria([
                new("item", "Itaú", "Itaú", "2345", null, "2027-01", null, Aberto: Vencimento == "2027-01"), .. OutroCartao,
                .. Vencimento == "2027-01" ? Array.Empty<CicloBancario>() : [new("item", "Itaú", "Itaú", "2345", null, Vencimento, null)]],
                Cobrancas, [new("item", "Itaú", "Itaú", true, null)]));
    }
}
