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

/// <summary>Os casos levam o número do critério no plano da Spec 07.1.</summary>
public sealed class OrganizarListaTests : IDisposable
{
    private const string Mes = "2026-12";
    private const string Geral = "/api/faturas/aberta";
    private static readonly Guid Você = Guid.Empty;
    private static readonly Guid ContaLocal = Guid.Parse("8adfc530-38ad-408a-bd09-a936722277d2");
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-organizar-{Guid.NewGuid():N}.db");
    private readonly OrigemDeTeste origem = new();
    private readonly WebApplicationFactory<Program> host;
    private readonly HttpClient cliente;

    public OrganizarListaTests()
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
                SessaoDeTeste.EntrarComoAdm(services);
            });
        });
        cliente = host.CreateClient();
    }

    [Fact(DisplayName = "ORG-01 ordena pelo maior total do banco, com os vazios no fim do banco")]
    public async Task OrdenarCartoes()
    {
        origem.Ciclos = [Ciclo("Águia", "9999"), Ciclo("Itaú", "0001"), Ciclo("Itaú", "0002"), Ciclo("Itaú", "0003"), Ciclo("Itaú", "0004"),
            Ciclo("Itaú", "0005"), Ciclo("Itaú", "0006"), Ciclo("Nubank", "1000")];
        origem.Cobrancas = [No("Itaú", "0002", 1000), No("Itaú", "0003", 199663), No("Itaú", "0004", 1000), No("Itaú", "0005", 900000),
            No("Itaú", "0006", 800000), No("Nubank", "1000", 700)];
        await Importar();
        var gabi = await Cadastrar("Gabi");
        var ana = await Cadastrar("Ana");
        // O 0006 fica sem responsável. O 0001 é de Você e está vazio. O 0002 e o 0004 têm o mesmo subtotal.
        foreach (var (final, dono) in new[] { ("0001", Você), ("0002", ana), ("0003", Você), ("0004", Você), ("0005", gabi) })
            await Vincular("Itaú", final, dono);

        string[] esperados = ["Itaú · Final 0005", "Itaú · Final 0006", "Itaú · Final 0003", "Itaú · Final 0004", "Itaú · Final 0002", "Itaú · Final 0001", "Nubank · Final 1000", "Águia · Final 9999"];
        var geral = await Ler();
        Assert.Equal(esperados, Nomes(geral));
        Assert.Equal(["Itaú · Final 0003", "Itaú · Final 0004", "Itaú · Final 0001"], Nomes(await Ler("?responsavelId=" + Você)));

        // O filtro e Configurações continuam por banco e final.
        Assert.Equal(["Itaú · Final 0001", "Itaú · Final 0002", "Itaú · Final 0003", "Itaú · Final 0004", "Itaú · Final 0005", "Itaú · Final 0006"],
            geral.GetProperty("cartoesDaVisao").EnumerateArray().Select(cartao => cartao.GetProperty("nome").GetString()!)
                .Where(nome => nome.StartsWith("Itaú")));

        // Atribuir a compra a outra pessoa não muda o dono do cartão.
        var compra = Cartao(geral, "Itaú · Final 0003").GetProperty("lancamentos")[0].GetProperty("id").GetGuid();
        using var atribuida = await cliente.PostAsJsonAsync($"{Geral}/lancamentos/{compra}/atribuicao", new { responsavelId = gabi, versao = 0 });
        Assert.Equal(HttpStatusCode.OK, atribuida.StatusCode);
        Assert.Equal(esperados, Nomes(await Ler()));
    }

    [Fact(DisplayName = "ORG-01 no banco, junta os cartões por responsável, a partir de quem tem o cartão de maior valor")]
    public async Task JuntarCartoesPorResponsavel()
    {
        origem.Ciclos = [Ciclo("Itaú", "0088"), Ciclo("Itaú", "0311"), Ciclo("Itaú", "2026"), Ciclo("Itaú", "3659"), Ciclo("Itaú", "9064")];
        // Sonia soma mais do que Você, mas o maior cartão é de Você.
        origem.Cobrancas = [No("Itaú", "0088", 418771), No("Itaú", "0311", 262637), No("Itaú", "3659", 300000), No("Itaú", "2026", 109919), No("Itaú", "9064", 350000)];
        await Importar();
        var sonia = await Cadastrar("Sonia");
        foreach (var (final, dono) in new[] { ("0088", Você), ("2026", Você), ("0311", sonia), ("3659", sonia) }) await Vincular("Itaú", final, dono);
        Assert.Equal(["0088", "2026", "9064", "3659", "0311"], Nomes(await Ler()).Select(nome => nome[^4..]));
    }

    [Fact(DisplayName = "ORG-01 compara os bancos pela soma dos cartões, e não pelo maior cartão")]
    public async Task OrdenarBancosPelaSoma()
    {
        origem.Ciclos = [Ciclo("Inter", "0001"), Ciclo("Itaú", "0002"), Ciclo("Itaú", "0003")];
        origem.Cobrancas = [No("Inter", "0001", 5000), No("Itaú", "0002", 3000), No("Itaú", "0003", 4000)];
        await Importar();
        Assert.Equal(["Itaú · Final 0003", "Itaú · Final 0002", "Inter · Final 0001"], Nomes(await Ler()));
    }

    [Fact(DisplayName = "ORG-01 a busca mantém a ordem dos cartões, mesmo com outro subtotal visível")]
    public async Task ManterOrdemNaBusca()
    {
        origem.Ciclos = [Ciclo("Itaú", "0001"), Ciclo("Itaú", "0002")];
        origem.Cobrancas = [No("Itaú", "0001", 3000), No("Itaú", "0002", 1000), No("Itaú", "0002", 9000) with { Referencia = "outra", Descricao = "Outra" }];
        await Importar();
        Assert.Equal(["Itaú · Final 0002", "Itaú · Final 0001"], Nomes(await Ler()));
        Assert.Equal(["Itaú · Final 0002", "Itaú · Final 0001"], Nomes(await Ler("?busca=mercado")));
    }

    [Fact(DisplayName = "ORG-01 o cartão que o banco não entregou fica no banco dele, antes dos vazios")]
    public async Task ManterIndisponivelNoBanco()
    {
        origem.Ciclos = [Ciclo("Inter", "0001"), Ciclo("Itaú", "0002") with { Instituicao = "Inter" }, Ciclo("Nubank", "0003")];
        origem.Cobrancas = [No("Nubank", "0003", 1000)];
        origem.Falhar = "Itaú";
        await Importar();
        Assert.Equal(["Nubank · Final 0003", "Inter · Final 0002", "Inter · Final 0001"], Nomes(await Ler()));
    }

    [Theory(DisplayName = "ORG-16 mostra o nome curto do banco e o final por extenso")]
    [InlineData("itau", "Itaú")]
    [InlineData("BANCO INTER", "Inter")]
    [InlineData("Nu Pagamentos S.A. - Instituição de Pagamento", "Nubank")]
    [InlineData("Banco Exemplo", "Banco Exemplo")]
    [InlineData("Nutri Bank", "Nutri Bank")]
    public async Task PadronizarNomeDoBanco(string daOrigem, string exibido)
    {
        origem.Ciclos = [Ciclo(daOrigem, "0088")];
        origem.Cobrancas = [No(daOrigem, "0088", 1000)];
        origem.Falhar = daOrigem;
        await Importar();
        var fatura = await Ler();
        Assert.Equal([$"{exibido} · Final 0088"], Nomes(fatura));
        Assert.Equal(exibido, Assert.Single(Bancos(fatura)).Nome);
        Assert.All(fatura.GetProperty("cobertura").EnumerateArray(), item => Assert.Equal(exibido, item.GetProperty("origem").GetString()));
    }

    [Fact(DisplayName = "ORG-02 ordena as compras do dia mais recente ao mais antigo, com o maior valor primeiro")]
    public async Task OrdenarPorDia()
    {
        origem.Cobrancas = [
            Compra("Estorno", -5000) with { Natureza = Natureza.Estorno }, Compra("Vinte", 2000), Compra("Cem", 10000),
            Compra("Janeiro seguinte", 100) with { Data = new(2027, 1, 2) }, Compra("Janeiro anterior", 9900) with { Data = new(2026, 1, 31) },
        ];
        await Importar();
        var fatura = await Ler();
        Assert.Equal([
            ("compras", 5, "170.00", "2027-01-02 Janeiro seguinte, 2026-12-15 Cem, 2026-12-15 Vinte, 2026-12-15 Estorno, 2026-01-31 Janeiro anterior"),
        ], Partes(fatura));
        Conciliar(fatura);
    }

    [Fact(DisplayName = "ORG-02 desempata valores iguais pelo ID do lançamento")]
    public async Task DesempatarPeloId()
    {
        origem.Cobrancas = [.. Enumerable.Range(1, 8).Select(numero => Compra($"Compra {numero}", 1000))];
        await Importar();
        var ids = Assert.Single((await Ler()).GetProperty("cartoes").EnumerateArray()).GetProperty("partes")[0]
            .GetProperty("lancamentoIds").EnumerateArray().Select(id => id.GetGuid()).ToArray();
        Assert.Equal(8, ids.Length);
        Assert.Equal(ids.Order(), ids);
    }

    [Fact(DisplayName = "ORG-03 ORG-11 a primeira parcela fica em Compras, no dia da compra, e as seguintes em Parcelas")]
    public async Task SepararParcelas()
    {
        origem.Cobrancas = [
            Parcela("Primeira 1/3", 1, 3000) with { DataCompra = new(2026, 12, 8) },
            Parcela("Segunda 2/3", 2, 1000), Parcela("Terceira 3/3", 3, 4000),
            Parcela("Sem total", 2, 500) with { TotalParcelas = null },
            Compra("À vista 1/1", 700) with { Parcela = 1, TotalParcelas = 1 },
        ];
        await Importar();
        var fatura = await Ler();
        Assert.Equal([
            ("compras", 2, "37.00", "2026-12-15 À vista 1/1, 2026-12-08 Primeira 1/3"),
            ("parcelas", 3, "55.00", "2026-10-08 Terceira 3/3, 2026-10-08 Segunda 2/3, 2026-10-08 Sem total"),
        ], Partes(fatura));
        Conciliar(fatura);
    }

    [Fact(DisplayName = "ORG-03 as parcelas seguem a data da compra, da mais recente para a mais antiga, e depois o valor")]
    public async Task OrdenarParcelasPorData()
    {
        origem.Cobrancas = [
            Parcela("Antiga e cara", 3, 9000) with { DataCompra = new(2026, 9, 5) },
            Parcela("Sem data", 2, 8000) with { DataCompra = null },
            Parcela("Outubro menor", 2, 1000), Parcela("Outubro maior", 2, 2000),
            Parcela("Recente e barata", 2, 500) with { DataCompra = new(2026, 11, 20) },
            Compra("Padaria", 100)];
        await Importar();

        Assert.Equal(("parcelas", 5, "205.00",
            "2026-11-20 Recente e barata, 2026-10-08 Outubro maior, 2026-10-08 Outubro menor, 2026-09-05 Antiga e cara,  Sem data"),
            Partes(await Ler())[^1]);
    }

    [Fact(DisplayName = "ORG-04 sem a data da compra, a primeira parcela usa a da transação, e as seguintes ficam sem data")]
    public async Task UsarDataDaTransacao()
    {
        origem.Cobrancas = [Parcela("Primeira 1/3", 1, 3000) with { DataCompra = null }, Parcela("Segunda 2/3", 2, 1000) with { DataCompra = null }];
        await Importar();
        Assert.Equal([
            ("compras", 1, "30.00", "2026-12-15 Primeira 1/3"),
            ("parcelas", 1, "10.00", " Segunda 2/3"),
        ], Partes(await Ler()));
    }

    [Fact(DisplayName = "ORG-05 ORG-06 cada parte soma só o que a busca encontra, e limpar restaura a lista")]
    public async Task SomarVisiveis()
    {
        // Duas parcelas de R$ 20,00 e um crédito de R$ 20,00 formam o grupo Loja, que vale R$ 20,00.
        origem.Cobrancas = [
            Compra("Padaria", 1500), Compra("Farmácia", 2500), Compra("Mercado", 900) with { Data = new(2026, 12, 3) },
            Parcela("Loja 02/03", 2, 2000), Parcela("Loja 03/03", 3, 2000), CreditoDaLoja(2),
        ];
        await Importar();
        var integral = await Ler();
        Assert.Equal(("parcelas", 1, "20.00", "2026-10-08 Loja"), Partes(integral)[^1]);
        Conciliar(integral);

        var farmacia = await Ler("?busca=farm");
        Assert.Equal([("compras", 1, "25.00", "2026-12-15 Farmácia")], Partes(farmacia));
        Conciliar(farmacia);

        // Só o crédito corresponde. O grupo aparece inteiro e soma −R$ 20,00 uma vez.
        foreach (var filtro in new[] { "?busca=-20", "?categoria=estornos-e-encargos", "?busca=est%20pcj" })
        {
            var credito = await Ler(filtro);
            Assert.Equal([("parcelas", 1, "-20.00", "2026-10-08 Loja")], Partes(credito));
            Assert.Equal(3, credito.GetProperty("cartoes")[0].GetProperty("lancamentos")[0].GetProperty("itens").GetArrayLength());
            Conciliar(credito);
        }

        Assert.Empty((await Ler("?busca=inexistente")).GetProperty("cartoes").EnumerateArray());
        Assert.Equal(integral.GetRawText(), (await Ler("?busca=&categoria=todos")).GetRawText());
    }

    [Fact(DisplayName = "ORG-07 confirmar e desfazer o estorno sugerido muda o total de Parcelas uma vez")]
    public async Task ConfirmarEstorno()
    {
        origem.Cobrancas = [Compra("Padaria", 1500), Parcela("Loja 02/03", 2, 2000), Parcela("Loja 03/03", 3, 2000), CreditoDaLoja(2), CreditoDaLoja(3)];
        await Importar();
        var pendente = await Ler();
        Assert.Equal("0.00", Partes(pendente)[^1].Total);
        var sugestao = pendente.GetProperty("cartoes")[0].GetProperty("lancamentos").EnumerateArray().Last().GetProperty("itens").EnumerateArray()
            .Single(item => item.GetProperty("sugestao").GetBoolean()).GetProperty("id").GetGuid();

        using (var resposta = await cliente.PostAsync($"{Geral}/estornos-sugeridos/{sugestao}", null)) Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var confirmada = await Ler();
        Assert.Equal(("parcelas", 1, "-20.00", "2026-10-08 Loja"), Partes(confirmada)[^1]);
        Conciliar(confirmada);

        using (var resposta = await cliente.DeleteAsync($"{Geral}/estornos-sugeridos/{sugestao}")) Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(Partes(pendente), Partes(await Ler()));
    }

    [Fact(DisplayName = "ORG-07 ORG-10 o cartão vazio e o indisponível conservam o estado, e só o indisponível aparece na lista")]
    public async Task PreservarCartaoSemLinhas()
    {
        origem.Ciclos = [Ciclo("Inter", "3456"), Ciclo("Itaú", "2345")];
        origem.Falhar = "Itaú";
        await Importar();
        var fatura = await Ler();
        Assert.All(fatura.GetProperty("cartoes").EnumerateArray(), cartao => Assert.Empty(cartao.GetProperty("partes").EnumerateArray()));
        Assert.Equal("0.00", Decimal(Cartao(fatura, "Inter · Final 3456").GetProperty("subtotal")));
        Assert.Equal(JsonValueKind.Null, Cartao(fatura, "Itaú · Final 2345").GetProperty("subtotal").ValueKind);
        Assert.Equal([("Itaú", null, "0.00", "2345")], Bancos(fatura));
    }

    [Fact(DisplayName = "ORG-09 ORG-13 reúne os cartões por banco, e a busca conserva o total integral ao lado do visível")]
    public async Task ReunirPorBanco()
    {
        origem.Ciclos = [Ciclo("Inter", "0001"), Ciclo("Itaú", "0002"), Ciclo("Itaú", "0003"), Ciclo("Itaú", "0004") with { Instituicao = "ITAÚ" }];
        origem.Cobrancas = [No("Inter", "0001", 5000), No("Itaú", "0002", 3000), No("Itaú", "0003", 4000) with { Descricao = "Padaria" }];
        await Importar();
        await Vincular("Itaú", "0002", Você);
        var fatura = await Ler();
        Assert.Equal([("Itaú", "70.00", "70.00", "0003, 0002"), ("Inter", "50.00", "50.00", "0001")], Bancos(fatura));
        Assert.Equal("Você", Cartao(fatura, "Itaú · Final 0002").GetProperty("dono").GetString());
        Assert.Equal(JsonValueKind.Null, Cartao(fatura, "Itaú · Final 0003").GetProperty("dono").ValueKind);
        Assert.Equal([("Itaú", "70.00", "40.00", "0003")], Bancos(await Ler("?busca=padaria")));
        Assert.Empty(Bancos(await Ler("?busca=inexistente")));
    }

    [Fact(DisplayName = "ORG-10 no mesmo banco, o cartão vazio sai da lista e não vira o total do cartão que não chegou")]
    public async Task EsconderCartaoVazio()
    {
        origem.Ciclos = [Ciclo("Inter", "0001"), Ciclo("Itaú", "0002") with { Instituicao = "Inter" }];
        origem.Falhar = "Itaú";
        await Importar();
        var fatura = await Ler();
        Assert.Equal([("Inter", null, "0.00", "0002")], Bancos(fatura));
        Assert.Equal(2, fatura.GetProperty("cartoesDaVisao").GetArrayLength());
    }

    [Fact(DisplayName = "ORG-10 sem lançamentos em nenhum cartão, a lista fica sem bancos")]
    public async Task ListaSemBancos()
    {
        origem.Ciclos = [Ciclo("Inter", "0001"), Ciclo("Itaú", "0002")];
        await Importar();
        var fatura = await Ler();
        Assert.Empty(Bancos(fatura));
        Assert.Equal("0.00", Decimal(fatura.GetProperty("total")));
    }

    /// <summary>Cada linha está em uma só parte, na ordem da lista, e os totais das partes e dos bancos somam o da revisão.</summary>
    private static void Conciliar(JsonElement fatura)
    {
        var cartoes = fatura.GetProperty("cartoes").EnumerateArray().ToArray();
        foreach (var cartao in cartoes)
        {
            Assert.Equal(cartao.GetProperty("lancamentos").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()),
                cartao.GetProperty("partes").EnumerateArray().SelectMany(parte => parte.GetProperty("lancamentoIds").EnumerateArray()).Select(id => id.GetGuid()));
            Assert.Equal(Centavos(cartao.GetProperty("subtotalVisivel")),
                cartao.GetProperty("partes").EnumerateArray().Sum(parte => Centavos(parte.GetProperty("totalVisivel"))));
        }
        Assert.Equal(Centavos(fatura.GetProperty("revisao").GetProperty("subtotalVisivel")),
            cartoes.Sum(cartao => Centavos(cartao.GetProperty("subtotalVisivel"))));
        Assert.Equal(cartoes.Sum(cartao => Centavos(cartao.GetProperty("subtotalVisivel"))),
            fatura.GetProperty("bancos").EnumerateArray().Sum(banco => Centavos(banco.GetProperty("totalVisivel"))));
    }

    /// <summary>As partes de cada cartão, com o dia em destaque antes da descrição.</summary>
    private static (string Tipo, int Quantidade, string Total, string Linhas)[] Partes(JsonElement fatura) =>
        [.. fatura.GetProperty("cartoes").EnumerateArray().SelectMany(cartao =>
        {
            var linhas = cartao.GetProperty("lancamentos").EnumerateArray().ToDictionary(item => item.GetProperty("id").GetGuid(),
                item => $"{item.GetProperty("dia").GetString()} {item.GetProperty("descricao").GetString()}");
            return cartao.GetProperty("partes").EnumerateArray().Select(parte => (parte.GetProperty("tipo").GetString()!,
                parte.GetProperty("quantidade").GetInt32(), Decimal(parte.GetProperty("totalVisivel")),
                string.Join(", ", parte.GetProperty("lancamentoIds").EnumerateArray().Select(id => linhas[id.GetGuid()]))));
        })];

    private static (string Nome, string? Total, string Visivel, string Finais)[] Bancos(JsonElement fatura)
    {
        var finais = fatura.GetProperty("cartoes").EnumerateArray()
            .ToDictionary(cartao => cartao.GetProperty("id").GetString()!, cartao => cartao.GetProperty("final").GetString());
        return [.. fatura.GetProperty("bancos").EnumerateArray().Select(banco => (banco.GetProperty("nome").GetString()!,
            banco.GetProperty("total") is { ValueKind: not JsonValueKind.Null } total ? Decimal(total) : null, Decimal(banco.GetProperty("totalVisivel")),
            string.Join(", ", banco.GetProperty("cartaoIds").EnumerateArray().Select(id => finais[id.GetString()!]))))];
    }

    private static string Decimal(JsonElement valor) => valor.GetProperty("decimal").GetString()!;
    private static decimal Centavos(JsonElement valor) => decimal.Parse(Decimal(valor), System.Globalization.CultureInfo.InvariantCulture);
    private static string[] Nomes(JsonElement fatura) => [.. fatura.GetProperty("cartoes").EnumerateArray().Select(cartao => cartao.GetProperty("nome").GetString()!)];
    private static JsonElement Cartao(JsonElement fatura, string nome) =>
        fatura.GetProperty("cartoes").EnumerateArray().Single(cartao => cartao.GetProperty("nome").GetString() == nome);

    private Task<JsonElement> Ler(string consulta = "") => cliente.GetFromJsonAsync<JsonElement>(Geral + consulta);

    private async Task Importar()
    {
        using var resposta = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private async Task<Guid> Cadastrar(string nome)
    {
        var id = Guid.NewGuid();
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        // O provedor do SQLite grava os identificadores em maiúsculas.
        comando.CommandText = $"INSERT INTO responsaveis VALUES ('{ContaLocal.ToString().ToUpperInvariant()}', '{id.ToString().ToUpperInvariant()}', '{nome}', '{nome.ToUpperInvariant()}')";
        await comando.ExecuteNonQueryAsync();
        return id;
    }

    private async Task Vincular(string credito, string final, Guid dono)
    {
        using var resposta = await cliente.PostAsJsonAsync("/api/configuracoes/cartoes/vinculo",
            new { cartaoId = $"item/{credito}/{final}", responsavelId = dono, versaoEsperada = 0 });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static CicloBancario Ciclo(string instituicao, string final) => new("item", instituicao, instituicao, final, null, Mes, null);

    private static CobrancaBancaria Compra(string descricao, long centavos) => new(
        "item", "Itaú", descricao, null, "2345", null, descricao, new(2026, 12, 15), centavos, Natureza.Compra, Mes, null, null, null, null);

    private static CobrancaBancaria No(string credito, string final, long centavos) =>
        Compra("Mercado", centavos) with { Credito = credito, Final = final, Referencia = $"{credito}-{final}" };

    private static CobrancaBancaria Parcela(string descricao, int numero, long centavos) =>
        Compra(descricao, centavos) with { Parcela = numero, TotalParcelas = 3, DataCompra = new(2026, 10, 8) };

    private static CobrancaBancaria CreditoDaLoja(int numero) =>
        Parcela($"Est PCJ Loja -0{numero}/03", numero, -2000) with { Natureza = Natureza.Estorno };

    public void Dispose()
    {
        cliente.Dispose();
        host.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var arquivo in new[] { banco, banco + "-wal", banco + "-shm" }) File.Delete(arquivo);
        if (Directory.Exists(banco + "-chaves")) Directory.Delete(banco + "-chaves", recursive: true);
    }

    private sealed class OrigemDeTeste : IOrigemCobrancas
    {
        public CicloBancario[] Ciclos { get; set; } = [Ciclo("Itaú", "2345")];
        public CobrancaBancaria[] Cobrancas { get; set; } = [];
        /// <summary>O banco que informa o cartão, mas não os lançamentos.</summary>
        public string? Falhar { get; set; }

        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) => Task.FromResult(new LeituraBancaria(Ciclos, Cobrancas,
            [.. Ciclos.Select(ciclo => ciclo.Credito).Distinct().Select(credito => new CoberturaBancaria("item", credito, credito,
                credito != Falhar, credito == Falhar ? "Sem resposta." : null))]));
    }
}
