using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Finny.Domain;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Finny.Tests;

/// <summary>
/// Spec 09 · S3. A convidada edita só o que é dela. O Itaú, com a Padaria, é da Gabi, e o Nubank, com a Oficina, é da ADM.
/// Os casos levam o número do critério.
/// </summary>
public sealed partial class AcessosApiTests
{
    private const string Lancamentos = "/api/faturas/aberta/lancamentos/";
    private const string Pix = "/api/pix-e-outros";
    private static readonly Guid Lucas = Guid.Empty;

    private static readonly string[] RotasDaConvidada =
    [
        "GET /api/faturas/aberta", "POST /api/pluggy/atualizacoes", "POST /api/responsaveis",
        "GET /api/configuracoes/cartoes", "POST /api/configuracoes/responsaveis/{id:guid}/limites",
        "POST /api/faturas/aberta/estornos-sugeridos/{id:guid}", "DELETE /api/faturas/aberta/estornos-sugeridos/{id:guid}",
        "POST /api/faturas/aberta/sem-vencimento/{id:guid}",
        "POST /api/faturas/aberta/lancamentos/{id:guid}/atribuicao", "POST /api/faturas/aberta/lancamentos/{id:guid}/tipo",
        "POST /api/faturas/aberta/lancamentos/{id:guid}/divisao", "POST /api/faturas/aberta/lancamentos/{id:guid}/divisao/desfazer",
        "POST /api/faturas/aberta/lancamentos/{id:guid}/parcelas", "POST /api/faturas/aberta/operacoes-de-parcelas/{id:guid}/desfazer",
        "POST /api/faturas/aberta/lancamentos/lote/previa", "POST /api/faturas/aberta/lancamentos/lote",
        "POST /api/faturas/aberta/lancamentos/lote/{id:guid}/desfazer",
        "POST /api/pix-e-outros", "POST /api/pix-e-outros/{id:guid}/alcance/desfazer",
        "POST /api/pix-e-outros/{id:guid}/remover", "POST /api/pix-e-outros/{id:guid}/restaurar",
    ];

    [Fact(DisplayName = "18 20 21 no cartão dela a pessoa edita com as funções de hoje, e a compra que passa para Lucas continua na aba")]
    public async Task EditarNoCartaoDela()
    {
        await using var casa = await Preparar();
        var padaria = await Achar(casa.Pessoa, "Padaria");
        var rota = Lancamentos + Id(padaria);

        var paraLucas = await Editar(casa.Pessoa, rota + "/atribuicao", new { versao = 1, nome = "lucas" });
        Assert.Equal("Lucas", Texto(Linha(paraLucas, "Padaria"), "responsavel"));
        Assert.Equal(casa.Gabi, paraLucas.GetProperty("abaAtiva").GetGuid());
        // A compra continua no cartão dela, por isso ela pode editar o que já passou para Lucas.
        await Editar(casa.Pessoa, rota + "/divisao", new { versao = 2, valorDoLancamentoCentavos = 3000,
            primeiroResponsavelId = casa.Gabi, segundoResponsavelId = Lucas, primeiraParteCentavos = 1000 });
        var inteira = (await Editar(casa.Pessoa, rota + "/divisao/desfazer", new { versao = 3, valorDoLancamentoCentavos = 3000 })).GetProperty("fatura");
        Assert.Equal("Lucas", Texto(Linha(inteira, "Padaria"), "responsavel"));
        await Editar(casa.Pessoa, rota + "/tipo", new { tipo = "recorrente", versaoEsperada = 0 });
        var oculta = await AplicarLote(casa.Pessoa, "ocultar", null, await Achar(casa.Pessoa, "Padaria"));
        Assert.True(Linha(oculta.GetProperty("fatura"), "Padaria").GetProperty("ocultaDoTotal").GetBoolean());
        await Editar(casa.Pessoa, "/api/pluggy/atualizacoes");
        // A pessoa não cria outra pessoa com o nome da ADM.
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(casa.Pessoa, "/api/responsaveis", new { nome = " LUCAS " }));
    }

    [Fact(DisplayName = "19 o que é de outra pessoa responde 404 em todas as edições, e nada muda")]
    public async Task RecusarOQueNaoEDela()
    {
        await using var casa = await Preparar();
        var pix = await Cadastrar(casa.Adm, "Aluguel", Lucas);
        var oficina = await Achar(casa.Adm, "Oficina");
        var operacao = (await AplicarLote(casa.Adm, "atribuir", casa.Gabi, oficina)).GetProperty("operacaoId").GetGuid();
        // A Oficina agora é da Gabi, em Outros cartões. Ela continua só para consulta.
        oficina = await Achar(casa.Adm, "Oficina");
        var antes = await casa.Adm.GetStringAsync("/api/faturas/aberta");

        foreach (var id in new[] { Id(oficina), pix, Guid.NewGuid() })
        {
            foreach (var (rota, corpo) in new (string, object?)[]
            {
                ("/atribuicao", new { versao = 1, responsavelId = casa.Gabi }), ("/tipo", new { tipo = "recorrente", versaoEsperada = 0 }),
                ("/divisao", new { versao = 1, valorDoLancamentoCentavos = 77700, primeiroResponsavelId = casa.Gabi, segundoResponsavelId = Lucas, primeiraParteCentavos = 1000 }),
                ("/divisao/desfazer", new { versao = 1, valorDoLancamentoCentavos = 77700 }),
                ("/parcelas", new { operacaoId = Guid.NewGuid(), versao = 1, edicao = new { acao = "atribuir", responsavelId = casa.Gabi } }),
            })
                Assert.Equal((rota, HttpStatusCode.NotFound), (rota, await Tentar(casa.Pessoa, Lancamentos + id + rota, corpo)));
            foreach (var (rota, corpo) in new (string, object?)[]
            {
                ($"{Pix}/{id}/remover", null), ($"{Pix}/{id}/restaurar", null), ($"{Pix}/{id}/alcance/desfazer", new { versao = 1 }),
                ($"/api/faturas/aberta/sem-vencimento/{id}", new { daFatura = true }), ($"/api/faturas/aberta/estornos-sugeridos/{id}", null),
            })
            {
                var resposta = await Tentar(casa.Pessoa, rota, corpo);
                Assert.True(resposta is HttpStatusCode.NotFound || (rota.Contains("sem-vencimento") && resposta == HttpStatusCode.BadRequest), $"{rota}: {resposta}");
            }
        }
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, Lancamentos + $"lote/{operacao}/desfazer"));
        // O lote mistura um lançamento dela com um da ADM.
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, Lancamentos + "lote/previa",
            Previa("ocultar", null, casa.Gabi, await Achar(casa.Pessoa, "Padaria"), oficina)));
        // O identificador do gasto da ADM não serve para cadastrar outro, nem para saber que ele existe.
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, Pix, Gasto("Outro", casa.Gabi) with { Id = pix }));
        Assert.Equal(antes, await casa.Adm.GetStringAsync("/api/faturas/aberta"));
    }

    [Fact(DisplayName = "19 o lote é recusado inteiro quando um lançamento deixa de ser dela depois da prévia")]
    public async Task ConferirOLoteAoGravar()
    {
        await using var casa = await Preparar();
        var dela = await Cadastrar(casa.Pessoa, "Dela", casa.Gabi);
        var outro = await Cadastrar(casa.Pessoa, "Outro", casa.Gabi);
        using var preparada = await Escrever(casa.Pessoa, Lancamentos + "lote/previa",
            Previa("ocultar", null, casa.Gabi, await Achar(casa.Pessoa, "Dela"), await Achar(casa.Pessoa, "Outro")));
        var previa = await preparada.Content.ReadFromJsonAsync<JsonElement>();
        await Editar(casa.Adm, Lancamentos + outro + "/atribuicao", new { versao = 1, responsavelId = Lucas });
        var recusa = await Tentar(casa.Pessoa, Lancamentos + "lote",
            new { operacaoId = Guid.NewGuid(), referencia = previa.GetProperty("nesteMes").GetProperty("referencia").GetString(), confirmada = true });
        Assert.Equal(HttpStatusCode.NotFound, recusa);
        Assert.False((await Achar(casa.Adm, "Dela")).GetProperty("ocultaDoTotal").GetBoolean());
        Assert.Equal(dela, Id(await Achar(casa.Pessoa, "Dela")));
    }

    [Fact(DisplayName = "20 a aba de outra pessoa é recusada antes de gravar, e nenhuma resposta traz o cartão da ADM")]
    public async Task ResponderSoAAbaDela()
    {
        await using var casa = await Preparar();
        var padaria = Id(await Achar(casa.Pessoa, "Padaria"));
        foreach (var rota in new[] { $"{Lancamentos}{padaria}/atribuicao?responsavelId={Lucas}", $"{Lancamentos}{padaria}/atribuicao?responsavelId={Guid.NewGuid()}" })
            Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, rota, new { versao = 1, responsavelId = Lucas }));
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, "/api/pluggy/atualizacoes?responsavelId=" + Lucas));
        Assert.Equal("Gabi", Texto(await Achar(casa.Adm, "Padaria"), "responsavel"));

        foreach (var (rota, corpo) in new (string, object?)[]
        {
            ($"{Lancamentos}{padaria}/atribuicao", new { versao = 1, responsavelId = Lucas }), (Pix, Gasto("Feira", casa.Gabi)), ("/api/pluggy/atualizacoes", null),
        })
        {
            using var resposta = await Escrever(casa.Pessoa, rota, corpo);
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            var texto = await resposta.Content.ReadAsStringAsync();
            Assert.DoesNotContain("Oficina", texto);
            Assert.DoesNotContain("Nubank", texto);
        }
    }

    [Fact(DisplayName = "21 o gasto que ela passa para Lucas sai da aba e volta com o comprovante, que vale uma vez")]
    public async Task DesfazerOQueSaiu()
    {
        await using var casa = await Preparar();
        var pix = await Cadastrar(casa.Pessoa, "Feira", casa.Gabi);
        var rota = Lancamentos + pix + "/atribuicao";
        var saiu = await Editar(casa.Pessoa, rota, new { versao = 1, responsavelId = Lucas });
        Assert.False(Tem(saiu, "Feira"));
        var comprovante = Texto(saiu, "comprovante")!;
        // O comprovante só devolve o gasto. Ele não passa o gasto a outra pessoa nem abre as outras edições.
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, rota, new { versao = 2, nome = "Bia", comprovante }));
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, rota, new { versao = 2, responsavelId = casa.Gabi }));
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, $"{Pix}/{pix}/remover", new { comprovante }));

        Assert.True(Tem(await Editar(casa.Pessoa, rota, new { versao = 2, responsavelId = casa.Gabi, comprovante }), "Feira"));
        await Editar(casa.Adm, rota, new { versao = 3, responsavelId = Lucas });
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(casa.Pessoa, rota, new { versao = 4, responsavelId = casa.Gabi, comprovante }));
        // A ADM alcança tudo e não recebe comprovante.
        Assert.Null(Texto(await casa.Adm.GetFromJsonAsync<JsonElement>("/api/faturas/aberta"), "comprovante"));
    }

    [Fact(DisplayName = "21 Desfazer é recusado se Lucas editou o gasto depois, inclusive só o tipo")]
    public async Task RecusarDesfazerDepoisDeOutraEdicao()
    {
        await using var casa = await Preparar();
        var pix = await Cadastrar(casa.Pessoa, "Feira", casa.Gabi);
        var comprovante = Texto(await Editar(casa.Pessoa, Lancamentos + pix + "/atribuicao", new { versao = 1, responsavelId = Lucas }), "comprovante");
        await Editar(casa.Adm, Lancamentos + pix + "/tipo", new { tipo = "recorrente", versaoEsperada = 1 });
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(casa.Pessoa, Lancamentos + pix + "/atribuicao", new { versao = 2, responsavelId = casa.Gabi, comprovante }));
        Assert.Equal("Lucas", FaturaDaAdm(await Achar(casa.Adm, "Feira")));
    }

    [Fact(DisplayName = "33 o Desfazer entregue por um servidor vale em outro")]
    public async Task DesfazerEmOutroServidor()
    {
        await using var casa = await Preparar();
        var pix = await Cadastrar(casa.Pessoa, "Feira", casa.Gabi);
        var rota = Lancamentos + pix + "/atribuicao";
        var comprovante = Texto(await Editar(casa.Pessoa, rota, new { versao = 1, responsavelId = Lucas }), "comprovante");

        await using var outro = Host(new OrigemComDoisCartoes(), casa.Relogio);
        using var la = await Entrar(outro, casa.Relogio, ContaDaGabi, Email);
        Assert.True(Tem(await Editar(la, rota, new { versao = 2, responsavelId = casa.Gabi, comprovante }), "Feira"));
    }

    [Fact(DisplayName = "21 o comprovante vale 10 minutos e só para a conta do Google que o recebeu")]
    public async Task LimitarOComprovante()
    {
        await using var casa = await Preparar();
        var pix = await Cadastrar(casa.Pessoa, "Feira", casa.Gabi);
        var rota = Lancamentos + pix + "/atribuicao";
        var comprovante = Texto(await Editar(casa.Pessoa, rota, new { versao = 1, responsavelId = Lucas }), "comprovante");
        var volta = new { versao = 2, responsavelId = casa.Gabi, comprovante };

        await Liberar(casa.Adm, casa.Gabi, "outra@exemplo.com");
        using var outra = await Entrar(casa.Host, casa.Relogio, "sub-de-outra", "outra@exemplo.com");
        Assert.Equal("convidada", (await Papel(outra)).Papel);
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(outra, rota, volta));
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, rota, volta with { comprovante = "alterado" }));

        casa.Relogio.Agora += TimeSpan.FromMinutes(10);
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, rota, volta));
        casa.Relogio.Agora -= TimeSpan.FromSeconds(1);
        Assert.Equal(HttpStatusCode.OK, await Tentar(casa.Pessoa, rota, volta));
    }

    [Fact(DisplayName = "21 o gasto novo para Lucas, a divisão, o lote e Este e os próximos também voltam com o comprovante")]
    public async Task DesfazerCadaEdicao()
    {
        await using var casa = await Preparar();
        var novo = Gasto("Presente", Lucas);
        var cadastro = await Editar(casa.Pessoa, Pix, novo);
        Assert.False(Tem(cadastro, "Presente"));
        var comprovante = Texto(cadastro, "comprovante");
        await Editar(casa.Pessoa, $"{Pix}/{novo.Id}/remover", new { comprovante });
        Assert.False(Tem(await casa.Adm.GetFromJsonAsync<JsonElement>("/api/faturas/aberta"), "Presente"));
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, $"{Pix}/{novo.Id}/restaurar"));
        // Se a ADM traz o gasto de volta, o mesmo comprovante não o remove outra vez.
        await Editar(casa.Adm, $"{Pix}/{novo.Id}/restaurar");
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(casa.Pessoa, $"{Pix}/{novo.Id}/remover", new { comprovante }));

        var feira = await Cadastrar(casa.Pessoa, "Feira", casa.Gabi);
        var dividida = await Editar(casa.Pessoa, Lancamentos + feira + "/divisao", new { versao = 1, valorDoLancamentoCentavos = 5000,
            primeiroResponsavelId = casa.Bia, segundoResponsavelId = Lucas, primeiraParteCentavos = 1000 });
        Assert.False(Tem(dividida.GetProperty("fatura"), "Feira"));
        var inteira = await Editar(casa.Pessoa, Lancamentos + feira + "/divisao/desfazer", new { versao = 2, valorDoLancamentoCentavos = 5000,
            comprovante = Texto(dividida.GetProperty("fatura"), "comprovante") });
        Assert.True(Tem(inteira.GetProperty("fatura"), "Feira"));

        var lote = await AplicarLote(casa.Pessoa, "atribuir", Lucas, await Achar(casa.Pessoa, "Feira"));
        Assert.False(Tem(lote.GetProperty("fatura"), "Feira"));
        var desfazer = Lancamentos + $"lote/{Texto(lote, "operacaoId")}/desfazer";
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, desfazer));
        Assert.True(Tem((await Editar(casa.Pessoa, desfazer, new { comprovante = Texto(lote.GetProperty("fatura"), "comprovante") })).GetProperty("fatura"), "Feira"));

        var mensal = Gasto("Academia", casa.Gabi) with { Tipo = "recorrente", Frequencia = "mes" };
        await Editar(casa.Pessoa, Pix, mensal);
        var proximos = await Editar(casa.Pessoa, Lancamentos + mensal.Id + "/atribuicao", new { versao = 1, responsavelId = Lucas, alcance = "este-e-proximos" });
        Assert.False(Tem(proximos, "Academia"));
        Assert.True(Tem(await Editar(casa.Pessoa, $"{Pix}/{mensal.Id}/alcance/desfazer", new { versao = 2, comprovante = Texto(proximos, "comprovante") }), "Academia"));
    }

    [Fact(DisplayName = "19 21 o gasto dividido com ela pode ser editado")]
    public async Task EditarOGastoDividido()
    {
        await using var casa = await Preparar();
        var pix = await Cadastrar(casa.Adm, "Jantar", Lucas);
        await Editar(casa.Adm, Lancamentos + pix + "/divisao", new { versao = 1, valorDoLancamentoCentavos = 5000,
            primeiroResponsavelId = casa.Gabi, segundoResponsavelId = Lucas, primeiraParteCentavos = 2000 });
        var editado = await Editar(casa.Pessoa, Lancamentos + pix + "/divisao", new { versao = 2, valorDoLancamentoCentavos = 5000,
            primeiroResponsavelId = casa.Gabi, segundoResponsavelId = Lucas, primeiraParteCentavos = 3000 });
        Assert.True(Tem(editado.GetProperty("fatura"), "Jantar"));
    }

    [Fact(DisplayName = "22 23 em Configurações ela vê e muda só os próprios limites, e a versão antiga é recusada")]
    public async Task ConfigurarSoOsLimitesDela()
    {
        await using var casa = await Preparar();
        var texto = await casa.Pessoa.GetStringAsync("/api/configuracoes/cartoes");
        Assert.DoesNotContain("Nubank", texto);
        var cartoes = JsonDocument.Parse(texto).RootElement;
        Assert.Equal(casa.Gabi, Assert.Single(cartoes.GetProperty("responsaveis").EnumerateArray()).GetProperty("responsavel").GetProperty("id").GetGuid());
        Assert.Empty(cartoes.GetProperty("semResponsavel").EnumerateArray());
        // Os nomes definem a cor de cada pessoa e não trazem nada além do que os menus já mostram.
        Assert.Equal(["Lucas", "Bia", "Gabi"], cartoes.GetProperty("pessoas").EnumerateArray().Select(pessoa => Texto(pessoa, "nome")));

        var limites = new { parceladosCentavos = 100000, comprasDoMesCentavos = (long?)null, versaoEsperada = 0 };
        Assert.Equal(HttpStatusCode.OK, await Tentar(casa.Pessoa, $"/api/configuracoes/responsaveis/{casa.Gabi}/limites", limites));
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(casa.Adm, $"/api/configuracoes/responsaveis/{casa.Gabi}/limites",
            limites with { parceladosCentavos = 200000 }));
        foreach (var alheio in new[] { Lucas, casa.Bia, Guid.NewGuid() })
            Assert.Equal(HttpStatusCode.NotFound, await Tentar(casa.Pessoa, $"/api/configuracoes/responsaveis/{alheio}/limites", limites));
        Assert.Equal(HttpStatusCode.Forbidden, await Tentar(casa.Pessoa, "/api/configuracoes/cartoes/vinculo",
            new { cartaoId = "item/itau/1234", responsavelId = Lucas, versaoEsperada = 1 }));
    }

    [Fact(DisplayName = "24 ela não muda os próximos meses em que não tem parte, e Só este continua valendo")]
    public async Task PreservarOsProximosDeOutraPessoa()
    {
        await using var casa = await Preparar();
        var aluguel = Gasto("Aluguel", Lucas) with { Tipo = "recorrente", Frequencia = "mes" };
        await Editar(casa.Adm, Pix, aluguel);
        // Só dezembro é da Gabi. Janeiro ainda não foi criado e continua com Lucas.
        await Editar(casa.Adm, Lancamentos + aluguel.Id + "/atribuicao", new { versao = 1, responsavelId = casa.Gabi, alcance = "este" });
        var antes = await casa.Adm.GetStringAsync("/api/faturas/aberta");
        foreach (var (rota, corpo) in new (string, object)[]
        {
            (Lancamentos + aluguel.Id + "/atribuicao", new { versao = 2, responsavelId = casa.Gabi, alcance = "este-e-proximos" }),
            (Lancamentos + aluguel.Id + "/divisao", new { versao = 2, valorDoLancamentoCentavos = 5000, primeiroResponsavelId = casa.Gabi,
                segundoResponsavelId = Lucas, primeiraParteCentavos = 1000, alcance = "este-e-proximos" }),
            ($"{Pix}/{aluguel.Id}/remover", new { alcance = "este-e-proximos" }),
            (Lancamentos + aluguel.Id + "/tipo", new { tipo = "compra-do-mes", versaoEsperada = 1 }),
        })
        {
            using var recusa = await Escrever(casa.Pessoa, rota, corpo);
            Assert.True(recusa.StatusCode == HttpStatusCode.Conflict, $"{rota}: {recusa.StatusCode} {await recusa.Content.ReadAsStringAsync()}");
            Assert.Equal("Os próximos meses são de outra pessoa.", (await recusa.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
        }
        using var preparada = await Escrever(casa.Pessoa, Lancamentos + "lote/previa", Previa("atribuir", casa.Bia, casa.Gabi, await Achar(casa.Pessoa, "Aluguel")));
        var previa = await preparada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((JsonValueKind.Null, "Os próximos meses são de outra pessoa."), (previa.GetProperty("completa").ValueKind, Texto(previa, "motivoDoAlcance")));
        Assert.Equal(antes, await casa.Adm.GetStringAsync("/api/faturas/aberta"));

        await Editar(casa.Pessoa, $"{Pix}/{aluguel.Id}/remover", new { alcance = "este" });
        // A repetição continua ativa e com Lucas.
        await using var conexao = await banco.AbrirAsync();
        await using var consulta = conexao.CreateCommand();
        consulta.CommandText = "SELECT count(*) FROM recorrencias WHERE ultimo_mes IS NULL AND responsavel_id IS NULL";
        Assert.Equal(1L, await consulta.ExecuteScalarAsync());
    }

    [Fact(DisplayName = "24 o gasto mensal todo dela muda e se encerra como hoje")]
    public async Task EncerrarARepeticaoDela()
    {
        await using var casa = await Preparar();
        var academia = Gasto("Academia", casa.Gabi) with { Tipo = "recorrente", Frequencia = "mes" };
        await Editar(casa.Pessoa, Pix, academia);
        await Editar(casa.Pessoa, Lancamentos + academia.Id + "/tipo", new { tipo = "compra-do-mes", versaoEsperada = 1 });
        await Editar(casa.Pessoa, Lancamentos + academia.Id + "/tipo", new { tipo = "recorrente", versaoEsperada = 2 });
        await Editar(casa.Pessoa, $"{Pix}/{academia.Id}/remover", new { alcance = "este-e-proximos" });
        Assert.True(Tem(await Editar(casa.Pessoa, $"{Pix}/{academia.Id}/restaurar"), "Academia"));
    }

    private sealed record Casa(WebApplicationFactory<Program> Host, RelogioQueAnda Relogio, HttpClient Adm, HttpClient Pessoa, Guid Gabi, Guid Bia) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Adm.Dispose();
            Pessoa.Dispose();
            await Host.DisposeAsync();
        }
    }

    private sealed class RelogioQueAnda : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = new(2026, 12, 28, 15, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private sealed record NovoGasto(Guid Id, string Tipo, string Descricao, long ValorCentavos, string Data, Guid ResponsavelId, string? Frequencia = null);

    /// <summary>A Gabi com acesso ao próprio Itaú, e a Bia cadastrada sem cartão.</summary>
    private async Task<Casa> Preparar()
    {
        var relogio = new RelogioQueAnda();
        var host = Host(new OrigemComDoisCartoes(), relogio);
        var adm = await Entrar(host, relogio, Adm, "adm@exemplo.com");
        await Editar(adm, "/api/pluggy/atualizacoes");
        var (gabi, bia) = (await Cadastrar(adm, "Gabi"), await Cadastrar(adm, "Bia"));
        await Vincular(adm, "item/itau/1234", gabi);
        await Vincular(adm, "item/nubank/5530", Lucas);
        await Liberar(adm, gabi, Email);
        // A Padaria chegou antes do vínculo, por isso ainda era da ADM.
        await Editar(adm, Lancamentos + Id(await Achar(adm, "Padaria")) + "/atribuicao", new { versao = 0, responsavelId = gabi });
        return new(host, relogio, adm, await Entrar(host, relogio, ContaDaGabi, Email), gabi, bia);
    }

    /// <summary>O navegador de teste guarda os cookies pelo relógio do computador, que pode estar depois do fixado no teste.</summary>
    private async Task<HttpClient> Entrar(WebApplicationFactory<Program> host, RelogioQueAnda relogio, string sub, string email)
    {
        var fixado = relogio.Agora;
        if (fixado < DateTimeOffset.UtcNow) relogio.Agora = DateTimeOffset.UtcNow;
        var navegador = await Entrar(host, sub, email);
        relogio.Agora = fixado;
        return navegador;
    }

    private static NovoGasto Gasto(string descricao, Guid responsavel) => new(Guid.NewGuid(), "compra-do-mes", descricao, 5000, "2026-12-27", responsavel);

    private static async Task<Guid> Cadastrar(HttpClient navegador, string descricao, Guid responsavel)
    {
        var gasto = Gasto(descricao, responsavel);
        await Editar(navegador, Pix, gasto);
        return gasto.Id;
    }

    private static async Task<JsonElement> Editar(HttpClient navegador, string rota, object? corpo = null)
    {
        using var resposta = await Escrever(navegador, rota, corpo);
        Assert.True(resposta.StatusCode == HttpStatusCode.OK, $"{rota}: {resposta.StatusCode} {await resposta.Content.ReadAsStringAsync()}");
        return await resposta.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<HttpStatusCode> Tentar(HttpClient navegador, string rota, object? corpo = null)
    {
        using var resposta = await Escrever(navegador, rota, corpo);
        return resposta.StatusCode;
    }

    private static object Previa(string acao, Guid? destino, Guid? aba, params JsonElement[] linhas) => new
    {
        itens = linhas.Select(linha => new { id = Id(linha), estado = linha.GetProperty("selecao") }), acao, responsavelId = destino, filtros = new { responsavelId = aba },
    };

    private static async Task<JsonElement> AplicarLote(HttpClient navegador, string acao, Guid? destino, JsonElement linha)
    {
        var previa = await Editar(navegador, Lancamentos + "lote/previa", Previa(acao, destino, null, linha));
        return await Editar(navegador, Lancamentos + "lote",
            new { operacaoId = Guid.NewGuid(), referencia = Texto(previa.GetProperty("nesteMes"), "referencia"), confirmada = true });
    }

    private static async Task<JsonElement> Achar(HttpClient navegador, string descricao) =>
        Linha(await navegador.GetFromJsonAsync<JsonElement>("/api/faturas/aberta"), descricao);

    private static JsonElement Linha(JsonElement fatura, string descricao) => Assert.Single(Linhas(fatura), linha => Texto(linha, "descricao") == descricao);
    private static bool Tem(JsonElement fatura, string descricao) => Linhas(fatura).Any(linha => Texto(linha, "descricao") == descricao);

    private static IEnumerable<JsonElement> Linhas(JsonElement fatura) => fatura.GetProperty("cartoes").EnumerateArray()
        .Concat(fatura.GetProperty("pixEOutros") is { ValueKind: JsonValueKind.Object } gastos ? [gastos] : [])
        .SelectMany(grupo => grupo.GetProperty("lancamentos").EnumerateArray());

    private static Guid Id(JsonElement linha) => linha.GetProperty("id").GetGuid();
    private static string? Texto(JsonElement item, string campo) => item.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

    /// <summary>Na tela da ADM, ela mesma aparece como Você.</summary>
    private static string? FaturaDaAdm(JsonElement linha) => Texto(linha, "responsavel") is var nome && nome == Responsavel.Voce.Nome ? "Lucas" : nome;
}
