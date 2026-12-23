using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Application;
using Finny.Domain;
using Finny.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Finny.Tests;

/// <summary>Dois cartões da mesma conexão e Gabi cadastrada: Itaú · Final 1234 com R$ 100,00 e Nubank · Final 6120 com R$ 72,00.</summary>
public sealed class VincularCartaoTests : IDisposable
{
    private const string Dezembro = "2026-12";
    private const string Itau = "item/itau/1234";
    private const string Nubank = "item/nubank/6120";
    private const string Catalogo = "/api/configuracoes/cartoes";
    private const string Vinculo = "/api/configuracoes/cartoes/vinculo";
    private static readonly Guid ContaLocal = Guid.Parse("8adfc530-38ad-408a-bd09-a936722277d2");
    private static readonly Guid Você = Guid.Empty;
    private static readonly Guid Gabi = Guid.Parse("a0000000-38ad-408a-bd09-a936722277d2");
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-vincular-{Guid.NewGuid():N}.db");
    private readonly OrigemDeTeste origem = new();
    private readonly RelogioDeTeste relogio = new();

    [Fact(DisplayName = "RESP-01 sem sessão ADM responde 401 no catálogo, no vínculo e na aba")]
    public async Task ExigirSessao()
    {
        await Preparar();
        await using var fechado = Host(_ => { });
        using var visitante = Seguro(fechado);
        foreach (var rota in new[] { Catalogo, Aba(Gabi) })
        {
            using var leitura = await visitante.GetAsync(rota);
            Assert.Equal(HttpStatusCode.Unauthorized, leitura.StatusCode);
            Assert.Empty(await leitura.Content.ReadAsByteArrayAsync());
        }
        using var escrita = await Enviar(visitante, await Token(visitante));
        Assert.Equal(HttpStatusCode.Unauthorized, escrita.StatusCode);
        Assert.Equal(0, await Contar("vinculos_cartao"));
    }

    [Fact(DisplayName = "RESP-01 token ausente responde 400 e outra origem responde 403 sem gravar o vínculo")]
    public async Task ProtegerEscrita()
    {
        await Preparar();
        await using var host = Host(SessaoDeTeste.EntrarComTokenReal);
        using var adm = Seguro(host);
        using var semToken = await Enviar(adm, token: null);
        using var outraOrigem = await Enviar(adm, await Token(adm), "https://outro.exemplo");
        Assert.Equal(HttpStatusCode.BadRequest, semToken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, outraOrigem.StatusCode);
        Assert.Equal(0, await Contar("vinculos_cartao"));

        using var valida = await Enviar(adm, await Token(adm), "https://localhost");
        Assert.Equal(HttpStatusCode.OK, valida.StatusCode);
    }

    [Fact(DisplayName = "RESP-02 o catálogo traz os cartões sem responsável e as colunas de Você e de Gabi")]
    public async Task MostrarCatalogo()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        var catalogo = await Ler(cliente, Catalogo);
        Assert.Equal([(Itau, "Itaú · Final 1234", 1, "100.00", 0), (Nubank, "Nubank · Final 6120", 1, "72.00", 0)],
            catalogo.GetProperty("semResponsavel").EnumerateArray().Select(cartao => (cartao.GetProperty("id").GetString()!,
                cartao.GetProperty("nome").GetString()!, cartao.GetProperty("quantidade").GetInt32(),
                Decimal(cartao.GetProperty("subtotal"))!, cartao.GetProperty("versao").GetInt32())));
        Assert.Equal([("Você", "0.00", 0), ("Gabi", "0.00", 0)], Colunas(catalogo));
    }

    [Fact(DisplayName = "RESP-03 RESP-05 o cartão movido abre a aba de Gabi e continua nela após reiniciar o servidor")]
    public async Task VincularEReiniciar()
    {
        await Preparar();
        await using (var host = Host())
        {
            using var cliente = host.CreateClient();
            Assert.Empty(Abas(await Ler(cliente, Geral)));
            var confirmado = await Vincular(cliente, Itau, Gabi);
            Assert.Equal((Itau, Gabi, 1), (confirmado.GetProperty("cartaoId").GetString(),
                confirmado.GetProperty("responsavelId").GetGuid(), confirmado.GetProperty("versao").GetInt32()));
        }

        await using var reiniciado = Host();
        using var navegador = reiniciado.CreateClient();
        var catalogo = await Ler(navegador, Catalogo);
        Assert.Equal([("Você", "0.00", 0), ("Gabi", "100.00", 1)], Colunas(catalogo));
        Assert.Equal([Nubank], Ids(catalogo.GetProperty("semResponsavel")));

        var geral = await Ler(navegador, Geral);
        Assert.Equal(["Gabi"], Abas(geral));
        Assert.Equal(JsonValueKind.Null, geral.GetProperty("abaAtiva").ValueKind);
        Assert.Equal([(Itau, false), (Nubank, true)], geral.GetProperty("cartoes").EnumerateArray()
            .Select(cartao => (cartao.GetProperty("id").GetString()!, cartao.GetProperty("semResponsavel").GetBoolean())));

        var gabi = await Ler(navegador, Aba(Gabi));
        Assert.Equal(Gabi, gabi.GetProperty("abaAtiva").GetGuid());
        Assert.Equal([Itau], Ids(gabi.GetProperty("cartoes")));
        Assert.Equal(("completa", "100.00"), Resumo(gabi));
        Assert.Equal("1 lançamento em 1 de 1 cartão", gabi.GetProperty("coberturaExibicao").GetString());
    }

    [Fact(DisplayName = "RESP-04 vincular conserva a divisão de R$ 60,00 e R$ 40,00, as versões e Totais na Geral")]
    public async Task PreservarAtribuicoes()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        var compra = (await Ler(cliente, Geral)).GetProperty("cartoes")[0].GetProperty("lancamentos")[0].GetProperty("id").GetGuid();
        using (var divisao = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{compra}/divisao", new
        {
            versao = 0, valorDoLancamentoCentavos = 10000, primeiroResponsavelId = Você, segundoResponsavelId = Gabi, primeiraParteCentavos = 6000,
        })) Assert.Equal(HttpStatusCode.OK, divisao.StatusCode);
        var antes = await Ler(cliente, Geral);
        Assert.Equal([("Você", "132.00"), ("Gabi", "40.00")], Totais(antes));

        await Vincular(cliente, Itau, Gabi);
        var depois = await Ler(cliente, Geral);
        foreach (var campo in new[] { "total", "totaisPorResponsavel", "categorias", "situacao" })
            Assert.Equal(antes.GetProperty(campo).GetRawText(), depois.GetProperty(campo).GetRawText());
        Assert.Equal(antes.GetProperty("cartoes")[0].GetProperty("lancamentos").GetRawText(),
            depois.GetProperty("cartoes")[0].GetProperty("lancamentos").GetRawText());
        Assert.Equal((1, 1), (await Contar("atribuicoes_lancamento"), await Contar("divisoes_lancamento")));

        var gabi = await Ler(cliente, Aba(Gabi));
        Assert.Equal(("completa", "100.00"), Resumo(gabi));
        Assert.Equal([("Você", "60.00"), ("Gabi", "40.00")], Totais(gabi));
    }

    [Fact(DisplayName = "RESP-05 ter uma compra em cartão de outra pessoa não cria aba")]
    public async Task NaoCriarAbaPorAtribuicao()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        var compra = (await Ler(cliente, Geral)).GetProperty("cartoes")[0].GetProperty("lancamentos")[0].GetProperty("id").GetGuid();
        using (var atribuicao = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{compra}/atribuicao",
            new { versao = 0, responsavelId = Gabi })) Assert.Equal(HttpStatusCode.OK, atribuicao.StatusCode);
        await Vincular(cliente, Itau, Você);

        var geral = await Ler(cliente, Geral);
        Assert.Equal(["Você"], Abas(geral));
        Assert.Equal([("Você", "72.00"), ("Gabi", "100.00")], Totais(geral));
        using var semAba = await cliente.GetAsync(Aba(Gabi));
        Assert.Equal(HttpStatusCode.NotFound, semAba.StatusCode);
        using var invalida = await cliente.GetAsync(Geral + "?responsavelId=gabi");
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
    }

    [Fact(DisplayName = "RESP-05 a busca na aba procura só nos cartões dela")]
    public async Task BuscarNaAba()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Vincular(cliente, Itau, Gabi);
        var fora = await Ler(cliente, Aba(Gabi) + "&busca=papelaria");
        Assert.Empty(fora.GetProperty("cartoes").EnumerateArray());
        Assert.Equal(1, fora.GetProperty("revisao").GetProperty("quantidadeTotal").GetInt32());
        Assert.Equal(("completa", "100.00"), Resumo(fora));
    }

    [Fact(DisplayName = "RESP-06 o banco da Spec 06 abre com os cartões sem responsável, sem nova importação nem data emprestada")]
    public async Task MigrarBancoAnterior()
    {
        await Preparar();
        await Executar("""
            DROP TABLE vinculos_cartao;
            ALTER TABLE ciclos_cartao DROP COLUMN ultima_leitura_util;
            ALTER TABLE ciclos_cartao DROP COLUMN ultima_leitura_confirmada;
            DELETE FROM __EFMigrationsHistory WHERE MigrationId = '202612220012_VinculosDeCartao';
            """);
        var leituras = origem.Leituras;

        await using var host = Host();
        using var cliente = host.CreateClient();
        Assert.Equal([Itau, Nubank], Ids((await Ler(cliente, Catalogo)).GetProperty("semResponsavel")));
        Assert.Equal(leituras, origem.Leituras);
        Assert.Equal(("completa", "172.00"), Resumo(await Ler(cliente, Geral)));

        await Vincular(cliente, Itau, Gabi);
        var legado = await Ler(cliente, Aba(Gabi));
        Assert.Equal(("parcial", "100.00"), Resumo(legado));
        Assert.Equal(JsonValueKind.Null, legado.GetProperty("ultimaLeituraExibicao").ValueKind);
        await Importar(cliente);
        Assert.Equal(("completa", "100.00"), Resumo(await Ler(cliente, Aba(Gabi))));
    }

    [Fact(DisplayName = "RESP-06 sem cartão importado, o catálogo abre vazio sem consultar o banco")]
    public async Task AbrirCatalogoVazio()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        var catalogo = await Ler(cliente, Catalogo);
        Assert.Empty(catalogo.GetProperty("semResponsavel").EnumerateArray());
        Assert.Equal([("Você", "0.00", 0)], Colunas(catalogo));
        Assert.Equal(0, origem.Leituras);
        using var aba = await cliente.GetAsync(Aba(Você));
        Assert.Equal(HttpStatusCode.NotFound, aba.StatusCode);
    }

    [Fact(DisplayName = "RESP-03 um cartão omitido na atualização conserva os valores e a data dele na aba")]
    public async Task ConservarCartaoOmitido()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Vincular(cliente, Itau, Gabi);
        await Vincular(cliente, Nubank, Você);
        relogio.Agora = relogio.Agora.AddDays(1);
        origem.Omitir = "itau";
        await Importar(cliente);

        var gabi = await Ler(cliente, Aba(Gabi));
        Assert.Equal(("falhaComDados", "100.00"), Resumo(gabi));
        Assert.Equal("21/12/2026 às 14:02", gabi.GetProperty("ultimaLeituraExibicao").GetString());
        var você = await Ler(cliente, Aba(Você));
        Assert.Equal(("completa", "72.00"), Resumo(você));
        Assert.Equal("22/12/2026 às 14:02", você.GetProperty("ultimaLeituraExibicao").GetString());
    }

    [Fact(DisplayName = "RESP-03 um cartão sem leitura útil fica indisponível na aba e no catálogo, sem mostrar zero")]
    public async Task NaoMostrarZeroSemLeitura()
    {
        origem.Falhar = "itau";
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Vincular(cliente, Itau, Gabi);
        await Vincular(cliente, Nubank, Você);
        Assert.Equal(("indisponivel", null), Resumo(await Ler(cliente, Aba(Gabi))));
        Assert.Equal(("completa", "72.00"), Resumo(await Ler(cliente, Aba(Você))));
        Assert.Equal([("Você", "72.00", 1), ("Gabi", null, 1)], Colunas(await Ler(cliente, Catalogo)));
    }

    [Fact(DisplayName = "RESP-03 um vínculo de versão antiga responde 409 e repetir o mesmo destino não grava outra linha")]
    public async Task ProtegerVersao()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Vincular(cliente, Itau, Gabi);
        var repetido = await Vincular(cliente, Itau, Gabi);
        Assert.Equal(1, repetido.GetProperty("versao").GetInt32());
        using var antigo = await cliente.PostAsJsonAsync(Vinculo, new { cartaoId = Itau, responsavelId = Você, versaoEsperada = 0 });
        Assert.Equal(HttpStatusCode.Conflict, antigo.StatusCode);
        Assert.Equal([("Você", "0.00", 0), ("Gabi", "100.00", 1)], Colunas(await Ler(cliente, Catalogo)));
        Assert.Equal(1, await Contar("vinculos_cartao"));
    }

    [Fact(DisplayName = "RESP-03 duas telas que partem da mesma versão gravam só um destino")]
    public async Task DisputarVinculo()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        var respostas = await Task.WhenAll(new[] { Gabi, Você }.Select(destino =>
            cliente.PostAsJsonAsync(Vinculo, new { cartaoId = Itau, responsavelId = destino, versaoEsperada = 0 })));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respostas.Select(item => item.StatusCode).Order());
        Assert.Equal(1, await Contar("vinculos_cartao"));
    }

    [Fact(DisplayName = "RESP-01 cartão ou responsável desconhecido ou de outra conta responde 404 e corpo incompleto, 400")]
    public async Task IsolarConta()
    {
        await Preparar();
        var outraConta = Guid.Parse("9adfc530-38ad-408a-bd09-a936722277d2");
        var bia = Guid.Parse("b0000000-38ad-408a-bd09-a936722277d2");
        await using (var outro = Host(conta: outraConta))
        {
            using var alheio = outro.CreateClient();
            origem.Final = "9999";
            await Importar(alheio);
            await Cadastrar(bia, "Bia", outraConta);
            await Vincular(alheio, "item/itau/9999", bia);
        }

        await using var host = Host();
        using var cliente = host.CreateClient();
        foreach (var pedido in new object[]
        {
            new { cartaoId = "item/itau/9999", responsavelId = Gabi, versaoEsperada = 0 },
            new { cartaoId = Itau, responsavelId = bia, versaoEsperada = 0 },
            new { cartaoId = Itau, responsavelId = Guid.NewGuid(), versaoEsperada = 0 },
        })
        {
            using var resposta = await cliente.PostAsJsonAsync(Vinculo, pedido);
            Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        }
        foreach (var pedido in new object[] { new { cartaoId = Itau, versaoEsperada = 0 }, new { cartaoId = Itau, responsavelId = Gabi } })
        {
            using var resposta = await cliente.PostAsJsonAsync(Vinculo, pedido);
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        }
        Assert.Equal(1, await Contar("vinculos_cartao"));
        Assert.DoesNotContain("Bia", (await Ler(cliente, Catalogo)).GetRawText());
    }

    [Fact(DisplayName = "RESP-03 o vínculo continua no próximo vencimento do mesmo cartão")]
    public async Task ManterNoProximoCiclo()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Vincular(cliente, Itau, Gabi);
        origem.VirarParaJaneiro = true;
        await Importar(cliente);
        var geral = await Ler(cliente, Geral);
        Assert.Equal("2027-01", geral.GetProperty("vencimento").GetString());
        Assert.Equal(["Gabi"], Abas(geral));
    }

    [Fact(DisplayName = "RESP-15 trocar o responsável leva o cartão de Gabi para Você e soltar na própria coluna não grava")]
    public async Task TrocarResponsavel()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Vincular(cliente, Itau, Gabi);
        Assert.Equal(2, (await Vincular(cliente, Itau, Você, versao: 1)).GetProperty("versao").GetInt32());
        Assert.Equal(2, (await Vincular(cliente, Itau, Você, versao: 2)).GetProperty("versao").GetInt32());
        Assert.Equal([("Você", "100.00", 1), ("Gabi", "0.00", 0)], Colunas(await Ler(cliente, Catalogo)));
        Assert.Equal(["Você"], Abas(await Ler(cliente, Geral)));
        Assert.Equal(1, await Contar("vinculos_cartao"));
    }

    [Fact(DisplayName = "RESP-16 remover o vínculo fecha a aba, mantém o cartão na Geral e conserva a divisão")]
    public async Task RemoverVinculo()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        var compra = (await Ler(cliente, Geral)).GetProperty("cartoes")[0].GetProperty("lancamentos")[0].GetProperty("id").GetGuid();
        using (var divisao = await cliente.PostAsJsonAsync($"/api/faturas/aberta/lancamentos/{compra}/divisao", new
        {
            versao = 0, valorDoLancamentoCentavos = 10000, primeiroResponsavelId = Você, segundoResponsavelId = Gabi, primeiraParteCentavos = 6000,
        })) Assert.Equal(HttpStatusCode.OK, divisao.StatusCode);
        var semVinculo = await Ler(cliente, Geral);
        await Vincular(cliente, Itau, Gabi);
        await Vincular(cliente, Nubank, Gabi);

        await Vincular(cliente, Itau, null, versao: 1);
        Assert.Equal([Nubank], Ids((await Ler(cliente, Aba(Gabi))).GetProperty("cartoes")));
        await Vincular(cliente, Nubank, null, versao: 1);
        using (var aba = await cliente.GetAsync(Aba(Gabi))) Assert.Equal(HttpStatusCode.NotFound, aba.StatusCode);
        // Sem nenhum vínculo, a Geral volta a ser a mesma de antes, com a divisão e a versão dela.
        Assert.Equal(semVinculo.GetRawText(), (await Ler(cliente, Geral)).GetRawText());
        var catalogo = await Ler(cliente, Catalogo);
        Assert.Equal([Itau, Nubank], Ids(catalogo.GetProperty("semResponsavel")));
        Assert.All(catalogo.GetProperty("semResponsavel").EnumerateArray(), cartao => Assert.Equal(2, cartao.GetProperty("versao").GetInt32()));
    }

    [Fact(DisplayName = "RESP-17 cartões de conexões diferentes com o mesmo final têm vínculos próprios")]
    public async Task SepararConexoes()
    {
        origem.RepetirEmOutraConexao = true;
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        const string outro = "outro/itau/1234";
        Assert.Equal(new[] { Itau, outro, Nubank }.Order(), Ids((await Ler(cliente, Catalogo)).GetProperty("semResponsavel")).Order());
        await Vincular(cliente, Itau, Gabi);
        await Vincular(cliente, outro, Você);
        await Vincular(cliente, Itau, null, versao: 1);
        Assert.Equal(["Você"], Abas(await Ler(cliente, Geral)));
        Assert.Equal([outro], Ids((await Ler(cliente, Aba(Você))).GetProperty("cartoes")));
    }

    [Fact(DisplayName = "RESP-17 trocar ou remover com token ausente, outra origem ou destino desconhecido mantém o vínculo")]
    public async Task ProtegerTroca()
    {
        await Preparar();
        await using (var aberto = Host())
        {
            using var cliente = aberto.CreateClient();
            await Vincular(cliente, Itau, Gabi);
        }
        await using var host = Host(SessaoDeTeste.EntrarComTokenReal);
        using var adm = Seguro(host);
        var remocao = new { cartaoId = Itau, responsavelId = (Guid?)null, versaoEsperada = 1 };
        using var semToken = await Enviar(adm, token: null, vinculo: remocao);
        using var outraOrigem = await Enviar(adm, await Token(adm), "https://outro.exemplo", remocao);
        using var desconhecido = await Enviar(adm, await Token(adm),
            vinculo: new { cartaoId = Itau, responsavelId = Guid.NewGuid(), versaoEsperada = 1 });
        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.Forbidden, HttpStatusCode.NotFound],
            [semToken.StatusCode, outraOrigem.StatusCode, desconhecido.StatusCode]);
        Assert.Equal([("Você", "0.00", 0), ("Gabi", "100.00", 1)], Colunas(await Ler(adm, Catalogo)));
        using var valida = await Enviar(adm, await Token(adm), vinculo: remocao);
        Assert.Equal(HttpStatusCode.OK, valida.StatusCode);
    }

    [Fact(DisplayName = "RESP-18 duas telas que trocam o mesmo vínculo gravam um destino, e a versão antiga não desfaz a remoção")]
    public async Task DisputarTroca()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Vincular(cliente, Itau, Gabi);
        var respostas = await Task.WhenAll(new Guid?[] { null, Você }.Select(destino =>
            cliente.PostAsJsonAsync(Vinculo, new { cartaoId = Itau, responsavelId = destino, versaoEsperada = 1 })));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respostas.Select(item => item.StatusCode).Order());

        await Vincular(cliente, Itau, Gabi, versao: 2);
        await Vincular(cliente, Itau, null, versao: 3);
        // Repetir a remoção recupera o resultado. A versão guardada recusa uma tela que ainda via o cartão com Gabi.
        Assert.Equal(4, (await Vincular(cliente, Itau, null, versao: 3)).GetProperty("versao").GetInt32());
        using var antiga = await cliente.PostAsJsonAsync(Vinculo, new { cartaoId = Itau, responsavelId = Você, versaoEsperada = 3 });
        Assert.Equal(HttpStatusCode.Conflict, antiga.StatusCode);
        Assert.Equal([Itau, Nubank], Ids((await Ler(cliente, Catalogo)).GetProperty("semResponsavel")));
        Assert.Equal(1, await Contar("vinculos_cartao"));
    }

    [Fact(DisplayName = "RESP-18 a falha ao gravar mantém o vínculo confirmado")]
    public async Task ManterAposFalha()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Vincular(cliente, Itau, Gabi);
        await Executar("CREATE TRIGGER falhar BEFORE UPDATE ON vinculos_cartao BEGIN SELECT RAISE(ABORT, 'falha de teste'); END");
        using var falha = await cliente.PostAsJsonAsync(Vinculo, new { cartaoId = Itau, responsavelId = Você, versaoEsperada = 1 });
        Assert.Equal(HttpStatusCode.InternalServerError, falha.StatusCode);
        Assert.Equal([("Você", "0.00", 0), ("Gabi", "100.00", 1)], Colunas(await Ler(cliente, Catalogo)));
        await Executar("DROP TRIGGER falhar");
        await Vincular(cliente, Itau, Você, versao: 1);
    }

    [Fact(DisplayName = "RESP-19 repetir a leitura e virar o vencimento conservam a troca e a remoção")]
    public async Task ConservarNasLeituras()
    {
        await Preparar();
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Vincular(cliente, Itau, Gabi);
        await Vincular(cliente, Itau, Você, versao: 1);
        await Vincular(cliente, Nubank, Gabi);
        await Vincular(cliente, Nubank, null, versao: 1);
        foreach (var virar in new[] { false, true })
        {
            origem.VirarParaJaneiro = virar;
            await Importar(cliente);
            var geral = await Ler(cliente, Geral);
            Assert.Equal(virar ? "2027-01" : Dezembro, geral.GetProperty("vencimento").GetString());
            Assert.Equal(["Você"], Abas(geral));
            Assert.Equal([Itau], Ids((await Ler(cliente, Aba(Você))).GetProperty("cartoes")));
            Assert.Equal([Nubank], Ids((await Ler(cliente, Catalogo)).GetProperty("semResponsavel")));
        }
    }

    private const string Geral = "/api/faturas/aberta";
    private static string Aba(Guid responsavel) => $"{Geral}?responsavelId={responsavel}";

    private static CobrancaBancaria Compra(string credito, string final, string descricao, long centavos, string mes) => new(
        "item", credito, descricao + mes, null, final, null, descricao, new(2026, 12, 10), centavos, Natureza.Compra,
        mes, null, null, null, null);

    private async Task Preparar()
    {
        await using var host = Host();
        using var cliente = host.CreateClient();
        await Importar(cliente);
        await Cadastrar(Gabi, "Gabi", ContaLocal);
    }

    private static async Task Importar(HttpClient cliente)
    {
        using var resposta = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    private static async Task<JsonElement> Vincular(HttpClient cliente, string cartao, Guid? responsavel, int versao = 0)
    {
        using var resposta = await cliente.PostAsJsonAsync(Vinculo, new { cartaoId = cartao, responsavelId = responsavel, versaoEsperada = versao });
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await resposta.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<JsonElement> Ler(HttpClient cliente, string rota) => cliente.GetFromJsonAsync<JsonElement>(rota);

    private static HttpClient Seguro(WebApplicationFactory<Program> host) =>
        host.CreateClient(new() { BaseAddress = new("https://localhost") });

    private static async Task<string?> Token(HttpClient cliente) =>
        (await Ler(cliente, "/api/auth/sessao")).GetProperty("antifalsificacao").GetString();

    private static async Task<HttpResponseMessage> Enviar(HttpClient cliente, string? token, string? origemDoPedido = null, object? vinculo = null)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, Vinculo)
        {
            Content = JsonContent.Create(vinculo ?? new { cartaoId = Itau, responsavelId = Gabi, versaoEsperada = 0 }),
        };
        if (token is not null) pedido.Headers.Add("X-Finny-Antifalsificacao", token);
        if (origemDoPedido is not null) pedido.Headers.Add("Origin", origemDoPedido);
        return await cliente.SendAsync(pedido);
    }

    private static string[] Ids(JsonElement cartoes) => [.. cartoes.EnumerateArray().Select(cartao => cartao.GetProperty("id").GetString()!)];
    private static string[] Abas(JsonElement fatura) => [.. fatura.GetProperty("abas").EnumerateArray().Select(aba => aba.GetProperty("nome").GetString()!)];
    private static (string?, string?) Resumo(JsonElement fatura) => (fatura.GetProperty("situacao").GetString(), Decimal(fatura.GetProperty("total")));
    private static (string?, string?)[] Totais(JsonElement fatura) => [.. fatura.GetProperty("totaisPorResponsavel").EnumerateArray()
        .Select(item => (item.GetProperty("responsavel").GetProperty("nome").GetString(), Decimal(item.GetProperty("valor"))))];
    private static (string?, string?, int)[] Colunas(JsonElement catalogo) => [.. catalogo.GetProperty("responsaveis").EnumerateArray()
        .Select(coluna => (coluna.GetProperty("responsavel").GetProperty("nome").GetString(), Decimal(coluna.GetProperty("total")),
            coluna.GetProperty("cartoes").GetArrayLength()))];
    private static string? Decimal(JsonElement valor) =>
        valor.ValueKind == JsonValueKind.Null ? null : valor.GetProperty("decimal").GetString();

    private Task Cadastrar(Guid id, string nome, Guid conta) => Executar(
        $"INSERT INTO responsaveis VALUES ('{Texto(conta)}', '{Texto(id)}', '{nome}', '{nome.ToUpperInvariant()}')");

    // O provedor do SQLite grava os identificadores em maiúsculas.
    private static string Texto(Guid id) => id.ToString().ToUpperInvariant();

    private async Task Executar(string sql)
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = sql;
        await comando.ExecuteNonQueryAsync();
    }

    private async Task<long> Contar(string tabela)
    {
        await using var conexao = new SqliteConnection($"Data Source={banco}");
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = $"SELECT COUNT(*) FROM {tabela}";
        return (long)(await comando.ExecuteScalarAsync())!;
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
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(relogio);
                (configurar ?? SessaoDeTeste.EntrarComoAdm)(services);
            });
        });

    public void Dispose()
    {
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
        public int Leituras { get; private set; }
        /// <summary>O final do cartão Itaú.</summary>
        public string Final { get; set; } = "1234";
        /// <summary>A conta de crédito que a tentativa não traz.</summary>
        public string? Omitir { get; set; }
        /// <summary>A conta de crédito que informa o cartão, mas não os lançamentos.</summary>
        public string? Falhar { get; set; }
        public bool VirarParaJaneiro { get; set; }
        /// <summary>Traz o mesmo cartão Itaú também por outra conexão.</summary>
        public bool RepetirEmOutraConexao { get; set; }

        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento)
        {
            Leituras++;
            var mes = VirarParaJaneiro ? "2027-01" : Dezembro;
            CicloBancario[] ciclos = [new("item", "itau", "Itaú", Final, null, mes, null), new("item", "nubank", "Nubank", "6120", "Mastercard", mes, null)];
            CobrancaBancaria[] cobrancas = [Compra("itau", Final, "Plano de celular", 10000, mes), Compra("nubank", "6120", "Papelaria Aurora", 7200, mes)];
            CoberturaBancaria[] cobertura = [.. ciclos.Select(ciclo => new CoberturaBancaria("item", ciclo.Credito, ciclo.Instituicao,
                ciclo.Credito != Falhar, ciclo.Credito == Falhar ? "Sem resposta." : null))];
            if (RepetirEmOutraConexao)
            {
                ciclos = [.. ciclos, ciclos[0] with { Conexao = "outro" }];
                cobrancas = [.. cobrancas, cobrancas[0] with { Conexao = "outro" }];
                cobertura = [.. cobertura, cobertura[0] with { Conexao = "outro" }];
            }
            var fechados = VirarParaJaneiro ? ciclos.Select(ciclo => ciclo with { Mes = Dezembro, Aberto = false }) : [];
            return Task.FromResult(new LeituraBancaria([.. fechados, .. ciclos.Where(item => item.Credito != Omitir)],
                [.. cobrancas.Where(item => item.Credito != Omitir && item.Credito != Falhar)], [.. cobertura.Where(item => item.Credito != Omitir)]));
        }
    }
}
