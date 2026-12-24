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

/// <summary>Uma Academia de R$ 100,00 e outra igual em outro cartão. Os casos levam o número do critério no plano da Spec 07.1.</summary>
public sealed class ClassificarCompraTests : IDisposable
{
    private const string Geral = "/api/faturas/aberta";
    private const string Parcelados = "parcelados-e-recorrentes";
    private const string DoMes = "compras-do-mes";
    private static readonly Guid ContaLocal = Guid.Parse("8adfc530-38ad-408a-bd09-a936722277d2");
    private static readonly Guid Você = Guid.Empty;
    private static readonly Guid Gabi = Guid.Parse("a0000000-38ad-408a-bd09-a936722277d2");
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-classificar-{Guid.NewGuid():N}.db");
    private readonly OrigemDeTeste origem = new();

    [Fact(DisplayName = "TIPO-02 TIPO-04 grava só a ocorrência escolhida e conserva a escolha ao reiniciar e atualizar")]
    public async Task GravarUmaOcorrencia()
    {
        Guid academia;
        await using (var host = Host())
        {
            using var cliente = host.CreateClient();
            await Importar(cliente);
            academia = Id(await Ler(cliente), "Academia", "2345");
            Assert.Equal(("recorrente", 1), await Classificar(cliente, academia, "recorrente", 0));
        }

        await using var outro = Host();
        using var reaberto = outro.CreateClient();
        // Uma cobrança nova da mesma loja começa como Compra do mês, no mesmo cartão e em outro.
        origem.Cobrancas = [.. origem.Cobrancas, Compra("Academia", 9000) with { Referencia = "nova", Data = new(2026, 12, 18) }];
        await Importar(reaberto);
        var fatura = await Ler(reaberto);
        Assert.Equal([("Academia", "Compra do mês", 0), ("Academia", "Recorrente", 1), ("Academia", "Compra do mês", 0)],
            Linhas(fatura).Where(linha => linha.Descricao == "Academia"));
        Assert.Equal(academia, Id(fatura, "Academia", "2345", "Recorrente"));
        Assert.Equal(1, await Contar());
    }

    [Fact(DisplayName = "TIPO-02 TIPO-08 desfazer volta a Compra do mês e continua avançando a versão")]
    public async Task Desfazer()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var antes = await Ler(cliente);
        var academia = Id(antes, "Academia", "2345");
        await Classificar(cliente, academia, "recorrente", 0);
        Assert.Equal(("compra-do-mes", 2), await Classificar(cliente, academia, "compra-do-mes", 1));
        Assert.Equal(Totais(antes), Totais(await Ler(cliente)));

        // Escolher o tipo atual confirma sem gravar. A versão antiga não volta a valer.
        Assert.Equal(("compra-do-mes", 2), await Classificar(cliente, academia, "compra-do-mes", 2));
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, academia, "recorrente", 0));
        Assert.Equal(1, await Contar());
    }

    [Fact(DisplayName = "TIPO-03 TIPO-07 a compra dividida muda de categoria com as duas partes, sem mudar valor nem total das pessoas")]
    public async Task MoverCompraDividida()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await CadastrarGabi();
        foreach (var cartao in new[] { "item/Itaú/2345", "item/Nubank/6120" })
        {
            using var vinculo = await cliente.PostAsJsonAsync("/api/configuracoes/cartoes/vinculo",
                new { cartaoId = cartao, responsavelId = cartao.Contains("Itaú") ? Você : Gabi, versaoEsperada = 0 });
            Assert.Equal(HttpStatusCode.OK, vinculo.StatusCode);
        }
        var academia = Id(await Ler(cliente), "Academia", "2345");
        using (var divisao = await cliente.PostAsJsonAsync($"{Geral}/lancamentos/{academia}/divisao", new
            { versao = 0, valorDoLancamentoCentavos = 10000, primeiroResponsavelId = Você, segundoResponsavelId = Gabi, primeiraParteCentavos = 6000 }))
            Assert.Equal(HttpStatusCode.OK, divisao.StatusCode);
        var antes = await Ler(cliente);
        Assert.Equal((1, 3), (Contagem(antes, Parcelados), Contagem(antes, DoMes)));

        await Classificar(cliente, academia, "recorrente", 0);
        var depois = await Ler(cliente);
        Assert.Equal((2, 2), (Contagem(depois, Parcelados), Contagem(depois, DoMes)));
        Assert.Equal(Valor(antes, "Você", "Parcelados e recorrentes") + 60, Valor(depois, "Você", "Parcelados e recorrentes"));
        Assert.Equal(Valor(antes, "Você", "Compras do mês") - 60, Valor(depois, "Você", "Compras do mês"));
        Assert.Equal(40, Valor(depois, "Gabi", "Parcelados e recorrentes"));
        Assert.Equal(Valor(antes, "Gabi", "Compras do mês") - 40, Valor(depois, "Gabi", "Compras do mês"));

        // A faixa da aba usa só a parte da pessoa nos cartões selecionados.
        var aba = await Ler(cliente, "?responsavelId=" + Você);
        Assert.Equal(["80.00", "50.00"], aba.GetProperty("resumoPessoal").GetProperty("gastos").EnumerateArray().Select(gasto => Decimal(gasto.GetProperty("valor"))));

        Assert.Contains("Academia", Linhas(await Ler(cliente, "?categoria=" + Parcelados)).Select(linha => linha.Descricao));
        Assert.Equal([("Academia", "Compra do mês", 0), ("Mercado", "Compra do mês", 0)],
            Linhas(await Ler(cliente, "?categoria=" + DoMes)).OrderBy(linha => linha.Descricao));

        // Só o tipo e a categoria mudam. Valor, partes, versão da divisão e totais líquidos são os mesmos.
        Assert.Equal(Totais(antes), Totais(depois));
        var (linhaAntes, linhaDepois) = (Linha(antes, academia), Linha(depois, academia));
        Assert.Equal(linhaAntes.GetProperty("valor").GetRawText(), linhaDepois.GetProperty("valor").GetRawText());
        Assert.Equal(linhaAntes.GetProperty("divisao").GetProperty("partes").GetRawText(), linhaDepois.GetProperty("divisao").GetProperty("partes").GetRawText());
        Assert.Equal(1, linhaDepois.GetProperty("divisao").GetProperty("versao").GetInt32());
        Assert.Equal("Parcelados e recorrentes", linhaDepois.GetProperty("divisao").GetProperty("categoria").GetString());
    }

    [Fact(DisplayName = "TIPO-04 o banco da Spec 07 abre com as compras em Compra do mês e as edições anteriores")]
    public async Task MigrarBancoAnterior()
    {
        await using (var host = Host())
        {
            using var cliente = host.CreateClient();
            await Importar(cliente);
            await CadastrarGabi();
            using var atribuida = await cliente.PostAsJsonAsync($"{Geral}/lancamentos/{Id(await Ler(cliente), "Academia", "2345")}/atribuicao",
                new { responsavelId = Gabi, versao = 0 });
            Assert.Equal(HttpStatusCode.OK, atribuida.StatusCode);
        }
        await Executar("DROP TABLE tipos_lancamento; DELETE FROM __EFMigrationsHistory WHERE MigrationId = '202612220013_TiposDeLancamento'");

        await using var novo = Host();
        using var reaberto = novo.CreateClient();
        var fatura = await Ler(reaberto);
        Assert.Contains(("Gabi", "100.00"), Totais(fatura));
        Assert.All(Linhas(fatura).Where(linha => linha.Versao is not null), linha => Assert.Equal(("Compra do mês", 0), (linha.Tipo, linha.Versao)));
        await Classificar(reaberto, Id(fatura, "Academia", "2345"), "recorrente", 0);
    }

    [Fact(DisplayName = "TIPO-05 só a compra avulsa de um mês que abre aceita a troca, inclusive a informada como 1/1")]
    public async Task RecusarInelegiveis()
    {
        origem.Cobrancas = [
            Compra("À vista", 1000) with { Parcela = 1, TotalParcelas = 1 }, Compra("Parcela", 1000) with { Parcela = 2, TotalParcelas = 3 },
            Compra("Sem total", 1000) with { Parcela = 2 }, Compra("Estorno", -1000) with { Natureza = Natureza.Estorno },
            Compra("Encargo", 1000) with { Natureza = Natureza.Encargo }, Compra("Pagamento", -1000) with { Natureza = Natureza.Pagamento },
            Compra("Fechada", 1000) with { Mes = "2026-11" },
        ];
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        Assert.Equal(["À vista"], Linhas(await Ler(cliente)).Where(linha => linha.Versao is not null).Select(linha => linha.Descricao));
        await Classificar(cliente, await IdNoBanco("À vista"), "recorrente", 0);
        foreach (var descricao in new[] { "Parcela", "Sem total", "Estorno", "Encargo", "Pagamento" })
            Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, await IdNoBanco(descricao), "recorrente", 0));
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(cliente, await IdNoBanco("Fechada"), "recorrente", 0));
        Assert.Equal(1, await Contar());
    }

    [Fact(DisplayName = "TIPO-05 a correção do banco prevalece e guarda a escolha até a compra voltar a ser avulsa")]
    public async Task PriorizarCorrecaoDoBanco()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var mercado = Id(await Ler(cliente), "Mercado", "2345");
        await Classificar(cliente, mercado, "recorrente", 0);
        var original = origem.Cobrancas;

        origem.Cobrancas = [.. original.Select(item => item.Descricao == "Mercado" ? item with { Natureza = Natureza.Encargo } : item)];
        await Importar(cliente);
        var corrigida = await Ler(cliente);
        Assert.Contains(("Mercado", "Encargo", null), Linhas(corrigida));
        Assert.Equal(1, Contagem(corrigida, "estornos-e-encargos"));
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, mercado, "compra-do-mes", 1));

        origem.Cobrancas = original;
        await Importar(cliente);
        Assert.Contains(("Mercado", "Recorrente", 1), Linhas(await Ler(cliente)));
    }

    [Fact(DisplayName = "TIPO-06 origem externa, sessão ausente, token ausente, entrada inválida e ID desconhecido não gravam")]
    public async Task ProtegerEscrita()
    {
        Guid academia;
        await using (var host = Host())
        {
            using var cliente = host.CreateClient();
            await Importar(cliente);
            academia = Id(await Ler(cliente), "Academia", "2345");
            foreach (var corpo in new object[] { new { tipo = "encargo", versaoEsperada = 0 }, new { tipo = "recorrente", versaoEsperada = -1 },
                new { tipo = "recorrente" }, new { versaoEsperada = 0 } })
            {
                using var invalida = await cliente.PostAsJsonAsync(Rota(academia), corpo);
                Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
            }
            Assert.Equal(HttpStatusCode.NotFound, await Tentar(cliente, Guid.NewGuid(), "recorrente", 0));
        }
        // O lançamento existe, mas pertence a outra conta.
        await using (var alheio = Host(conta: Guid.Parse("9adfc530-38ad-408a-bd09-a936722277d2")))
        {
            using var outro = alheio.CreateClient();
            await Importar(outro);
            Assert.Equal(HttpStatusCode.NotFound, await Tentar(outro, academia, "recorrente", 0));
        }
        await using (var fechado = Host(_ => { }))
        {
            using var visitante = Seguro(fechado);
            Assert.Equal(HttpStatusCode.Forbidden, await Enviar(visitante, academia, null, "https://outro.exemplo"));
            Assert.Equal(HttpStatusCode.Unauthorized, await Enviar(visitante, academia, await Token(visitante)));
        }
        await using var aberto = Host(SessaoDeTeste.EntrarComTokenReal);
        using var adm = Seguro(aberto);
        Assert.Equal(HttpStatusCode.BadRequest, await Enviar(adm, academia, token: null));
        Assert.Equal(HttpStatusCode.Forbidden, await Enviar(adm, academia, await Token(adm), "https://outro.exemplo"));
        Assert.Equal(0, await Contar());
        Assert.Equal(HttpStatusCode.OK, await Enviar(adm, academia, await Token(adm), "https://localhost"));
    }

    [Fact(DisplayName = "TIPO-08 duas edições da mesma versão gravam só uma, e a falha conserva o tipo anterior")]
    public async Task DisputarVersao()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        var academia = Id(await Ler(cliente), "Academia", "2345");
        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Tentar(cliente, academia, "recorrente", 0)));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.Conflict, HttpStatusCode.Conflict], respostas.Order());

        await Executar("CREATE TRIGGER falhar BEFORE UPDATE ON tipos_lancamento BEGIN SELECT RAISE(ABORT, 'falha de teste'); END");
        Assert.Equal(HttpStatusCode.InternalServerError, await Tentar(cliente, academia, "compra-do-mes", 1));
        Assert.Contains(("Academia", "Recorrente", 1), Linhas(await Ler(cliente)));
    }

    [Fact(DisplayName = "TIPO-07 trocar o tipo não invalida a versão do responsável")]
    public async Task ManterVersaoDaAtribuicao()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await CadastrarGabi();
        var academia = Id(await Ler(cliente), "Academia", "2345");
        await Classificar(cliente, academia, "recorrente", 0);
        using var atribuida = await cliente.PostAsJsonAsync($"{Geral}/lancamentos/{academia}/atribuicao", new { responsavelId = Gabi, versao = 0 });
        Assert.Equal(HttpStatusCode.OK, atribuida.StatusCode);
        Assert.Equal(("compra-do-mes", 2), await Classificar(cliente, academia, "compra-do-mes", 1));
        Assert.Equal("Gabi", Linha(await Ler(cliente), academia).GetProperty("responsavel").GetString());
    }

    private static string Rota(Guid id) => $"{Geral}/lancamentos/{id}/tipo";

    private static async Task<(string?, int)> Classificar(HttpClient cliente, Guid id, string tipo, int versao)
    {
        using var resposta = await cliente.PostAsJsonAsync(Rota(id), new { tipo, versaoEsperada = versao });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var confirmado = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        return (confirmado.GetProperty("tipo").GetString(), confirmado.GetProperty("versao").GetInt32());
    }

    private static async Task<HttpStatusCode> Tentar(HttpClient cliente, Guid id, string tipo, int versao)
    {
        using var resposta = await cliente.PostAsJsonAsync(Rota(id), new { tipo, versaoEsperada = versao });
        return resposta.StatusCode;
    }

    private static async Task<HttpStatusCode> Enviar(HttpClient cliente, Guid id, string? token, string? origemDoPedido = null)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, Rota(id)) { Content = JsonContent.Create(new { tipo = "recorrente", versaoEsperada = 0 }) };
        if (token is not null) pedido.Headers.Add("X-Finny-Antifalsificacao", token);
        if (origemDoPedido is not null) pedido.Headers.Add("Origin", origemDoPedido);
        using var resposta = await cliente.SendAsync(pedido);
        Assert.DoesNotContain("Academia", await resposta.Content.ReadAsStringAsync());
        return resposta.StatusCode;
    }

    private static HttpClient Seguro(WebApplicationFactory<Program> host) => host.CreateClient(new() { BaseAddress = new("https://localhost") });
    private static async Task<string?> Token(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<JsonElement>("/api/auth/sessao")).GetProperty("antifalsificacao").GetString();
    private static Task<JsonElement> Ler(HttpClient cliente, string consulta = "") => cliente.GetFromJsonAsync<JsonElement>(Geral + consulta);

    private static async Task Importar(HttpClient cliente)
    {
        using var resposta = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static IEnumerable<(JsonElement Item, string? Final)> Itens(JsonElement fatura) => fatura.GetProperty("cartoes").EnumerateArray()
        .SelectMany(cartao => cartao.GetProperty("lancamentos").EnumerateArray().Select(item => (item, cartao.GetProperty("final").GetString())));
    private static (string? Descricao, string? Tipo, int? Versao)[] Linhas(JsonElement fatura) => [.. Itens(fatura).Select(linha =>
        (linha.Item.GetProperty("descricao").GetString(), linha.Item.GetProperty("tipo").GetString(),
            linha.Item.GetProperty("versaoTipo") is { ValueKind: JsonValueKind.Number } versao ? versao.GetInt32() : (int?)null))];
    private static JsonElement Linha(JsonElement fatura, Guid id) => Itens(fatura).Single(linha => linha.Item.GetProperty("id").GetGuid() == id).Item;
    private static Guid Id(JsonElement fatura, string descricao, string final, string tipo = "Compra do mês") => Itens(fatura).Single(linha =>
        linha.Final == final && linha.Item.GetProperty("descricao").GetString() == descricao && linha.Item.GetProperty("tipo").GetString() == tipo)
        .Item.GetProperty("id").GetGuid();
    private static string? Decimal(JsonElement valor) => valor.GetProperty("decimal").GetString();
    private static int Contagem(JsonElement fatura, string chave) => fatura.GetProperty("revisao").GetProperty("categorias").EnumerateArray()
        .Single(categoria => categoria.GetProperty("chave").GetString() == chave).GetProperty("quantidade").GetInt32();
    private static (string?, string?)[] Totais(JsonElement fatura) => [.. fatura.GetProperty("totaisPorResponsavel").EnumerateArray()
        .Select(item => (item.GetProperty("responsavel").GetProperty("nome").GetString(), Decimal(item.GetProperty("valor"))))];
    private static decimal Valor(JsonElement fatura, string pessoa, string categoria) => decimal.Parse(Decimal(fatura.GetProperty("totaisPorResponsavel").EnumerateArray()
        .Single(item => item.GetProperty("responsavel").GetProperty("nome").GetString() == pessoa).GetProperty("categorias").EnumerateArray()
        .Single(item => item.GetProperty("nome").GetString() == categoria).GetProperty("valor"))!, System.Globalization.CultureInfo.InvariantCulture);

    // O provedor do SQLite grava os identificadores em maiúsculas.
    private Task CadastrarGabi() => Executar(
        $"INSERT INTO responsaveis VALUES ('{ContaLocal.ToString().ToUpperInvariant()}', '{Gabi.ToString().ToUpperInvariant()}', 'Gabi', 'GABI')");
    private Task Executar(string sql) => NoBanco(async comando => { await comando.ExecuteNonQueryAsync(); return 0; }, sql);
    private Task<long> Contar() => NoBanco(async comando => (long)(await comando.ExecuteScalarAsync())!, "SELECT COUNT(*) FROM tipos_lancamento");
    private Task<Guid> IdNoBanco(string descricao) => NoBanco(
        async comando => Guid.Parse((string)(await comando.ExecuteScalarAsync())!), $"SELECT Id FROM lancamentos WHERE Descricao = '{descricao}'");

    private async Task<T> NoBanco<T>(Func<SqliteCommand, Task<T>> usar, string sql)
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        return await usar(comando);
    }

    private WebApplicationFactory<Program> Host(Action<IServiceCollection>? configurar = null, Guid? conta = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Finny:Banco", banco);
            builder.UseSetting("Finny:Conta", (conta ?? ContaLocal).ToString());
            builder.UseSetting("Finny:Chaves", banco + "-chaves");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IOrigemCobrancas>();
                services.AddSingleton<IOrigemCobrancas>(new OrigemComPrevisao(origem));
                (configurar ?? SessaoDeTeste.EntrarComoAdm)(services);
            });
        });

    private static CobrancaBancaria Compra(string descricao, long centavos) => new(
        "item", "Itaú", descricao, null, "2345", null, descricao, new(2026, 12, 15), centavos, Natureza.Compra, "2026-12", null, null, null, null);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var arquivo in new[] { banco, banco + "-wal", banco + "-shm" }) File.Delete(arquivo);
        if (Directory.Exists(banco + "-chaves")) Directory.Delete(banco + "-chaves", recursive: true);
    }

    private sealed class OrigemDeTeste : IOrigemCobrancas
    {
        public CobrancaBancaria[] Cobrancas { get; set; } = [
            Compra("Academia", 10000), Compra("Mercado", 5000), Compra("Notebook", 2000) with { Parcela = 4, TotalParcelas = 10, DataCompra = new(2026, 9, 5) },
            Compra("Academia", 9000) with { Credito = "Nubank", Final = "6120", Referencia = "outra" },
        ];

        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) => Task.FromResult(new LeituraBancaria(
            [Ciclo("Itaú", "2345"), Ciclo("Nubank", "6120"), Ciclo("Itaú", "2345") with { Mes = "2026-11", Aberto = false }], Cobrancas,
            [new("item", "Itaú", "Itaú", true, null), new("item", "Nubank", "Nubank", true, null)]));

        private static CicloBancario Ciclo(string instituicao, string final) => new("item", instituicao, instituicao, final, null, "2026-12", null);
    }
}
