using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Finny.Tests;

/// <summary>As S3 e S5 da Spec 07.2: o gasto que se repete na mesma data e a troca de tipo, criteria 17 a 21 e 27.</summary>
public sealed partial class PixEOutrosTests
{
    [Theory(DisplayName = "17 o recorrente começa no mês passado ou depois, com uma frequência da lista")]
    [InlineData("2026-12-01", "mes", null)]
    [InlineData("2027-12-22", "ano", null)]
    [InlineData("2026-11-01", "ano", null)]
    [InlineData("2026-10-31", "mes", "data")]
    [InlineData("2026-12-27", null, "frequencia")]
    [InlineData("2026-12-27", "semana", "frequencia")]
    public async Task ValidarRecorrente(string data, string? frequencia, string? campo)
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        using var resposta = await cliente.PostAsJsonAsync(Pix, Recorrente("Aluguel", 100000, data) with { frequencia = frequencia });
        Assert.Equal(campo is null ? HttpStatusCode.OK : HttpStatusCode.BadRequest, resposta.StatusCode);
        if (campo is not null)
            Assert.True((await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty(campo, out _));
        Assert.Equal(campo is null ? 1 : 0, await Contar("recorrencias"));
        Assert.Equal(HttpStatusCode.BadRequest, await Tentar(cliente, Pix, Gasto("Pix", 100, "2026-12-22") with { frequencia = "mes" }));
    }

    [Theory(DisplayName = "18 cada mês da repetição tem um gasto no mesmo dia, ou no último dia do mês mais curto")]
    [InlineData("2026-12-27", "mes", "27/12/2026 27/01/2027 27/02/2027")]
    [InlineData("2027-01-31", "mes", "- 31/01/2027 28/02/2027 31/03/2027")]
    [InlineData("2026-12-27", "ano", "27/12/2026 - - - - - - - - - - - 27/12/2027")]
    public async Task RepetirNaData(string data, string frequencia, string esperadas)
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        await Cadastrar(cliente, Recorrente("Aluguel", 100000, data, Gabi) with { frequencia = frequencia });
        var datas = new List<string>();
        foreach (var mes in Enumerable.Range(0, esperadas.Split(' ').Length))
        {
            relogio.Agora = Local(2026, 12, 22).AddMonths(mes);
            var gastos = Gastos(await LerNoMes(cliente));
            datas.Add(gastos.Length == 0 ? "-" : Texto(Assert.Single(gastos), "data")!);
            Assert.All(gastos, item => Assert.Equal(("Recorrente", "Gabi", "1000.00", frequencia),
                (Texto(item, "tipo"), Texto(item, "responsavel"), Decimal(item.GetProperty("valor")), Texto(item, "repeticao"))));
        }
        Assert.Equal(esperadas, string.Join(' ', datas));
    }

    [Fact(DisplayName = "17 o recorrente que começa no mês passado grava aquele mês e o atual, uma vez cada")]
    public async Task ComecarNoMesPassado()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        await Cadastrar(cliente, Recorrente("Investimentos", 200000, "2026-11-15"));
        for (var leitura = 0; leitura < 2; leitura++)
            Assert.Equal("15/12/2026", Texto(Assert.Single(Gastos(await LerNoMes(cliente))), "data"));
        Assert.Equal(2, (await banco.Ids("recorrencia_mes IN ('2026-11', '2026-12')")).Length);
        Assert.Equal(2, (await banco.Ids("recorrencia_id IS NOT NULL")).Length);
    }

    [Fact(DisplayName = "18 os meses até dezembro do ano atual já aparecem, e remover um deles não muda os outros")]
    public async Task MostrarOAnoInteiro()
    {
        await using var host = Host();
        relogio.Agora = Local(2027, 1, 2);
        using var cliente = await AbrirMeses(host);
        await Cadastrar(cliente, Recorrente("Terapia", 40000, "2027-01-07", Gabi));
        // Cada tela tem o mês do vencimento: 2027-02 é Janeiro, e 2028-01 é Dezembro.
        string[] telas = [.. Enumerable.Range(0, 12).Select(vez => "?mes=" + new DateOnly(2027, 2, 1).AddMonths(vez).ToString("yyyy-MM"))];
        for (var mes = 1; mes <= 12; mes++)
        {
            var gasto = Assert.Single(Gastos(await Ler(cliente, telas[mes - 1])));
            Assert.Equal(($"07/{mes:00}/2027", "Gabi", "400.00"),
                (Texto(gasto, "data"), Texto(gasto, "responsavel"), Decimal(gasto.GetProperty("valor"))));
        }
        Assert.Equal(12, await Contar("lancamentos WHERE fora_do_cartao"));

        var marco = Gastos(await Ler(cliente, telas[2]))[0].GetProperty("id").GetGuid();
        await Enviar(cliente, $"{Pix}/{marco}/remover", new { alcance = "este" });
        Assert.Empty(Gastos(await Ler(cliente, telas[2])));
        Assert.Single(Gastos(await Ler(cliente, telas[3])));

        var outubro = Gastos(await Ler(cliente, telas[9]))[0].GetProperty("id").GetGuid();
        await Enviar(cliente, $"{Pix}/{outubro}/remover", new { alcance = "este-e-proximos" });
        Assert.Single(Gastos(await Ler(cliente, telas[8])));
        Assert.All(telas[9..], tela => Assert.Empty(Gastos(Ler(cliente, tela).GetAwaiter().GetResult())));
    }

    [Fact(DisplayName = "18 meses sem abrir e consultas simultâneas gravam cada mês uma vez, e a data que ainda não chegou já conta")]
    public async Task GravarUmaVez()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var gasto = Recorrente("Aluguel", 100000, "2026-12-27");
        var fatura = await Cadastrar(cliente, gasto);
        Assert.Equal("1000.00", Decimal(fatura.GetProperty("pixEOutros").GetProperty("total")));

        relogio.Agora = Local(2027, 4, 1);
        var leituras = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => LerNoMes(cliente)));
        Assert.All(leituras, leitura => Assert.Equal(["Aluguel"], Nomes(leitura)));
        // Dezembro de 2026 e os doze meses de 2027.
        Assert.Equal(13, await Contar("lancamentos WHERE fora_do_cartao"));
        Assert.Equal(13, await Contar("(SELECT DISTINCT recorrencia_mes FROM lancamentos WHERE fora_do_cartao)"));
        await Importar(cliente);
        await Cadastrar(cliente, gasto);
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, Pix, gasto with { frequencia = "ano" }));
        Assert.Equal(13, await Contar("lancamentos WHERE fora_do_cartao"));
    }

    [Fact(DisplayName = "19 20 remover só este conserva a repetição, e o mês removido não volta")]
    public async Task RemoverSoEste()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var gasto = Recorrente("Aluguel", 100000, "2026-12-27");
        await Cadastrar(cliente, gasto);
        foreach (var corpo in new object?[] { null, new { }, new { alcance = "todos" } })
            Assert.Equal(HttpStatusCode.BadRequest, await Tentar(cliente, $"{Pix}/{gasto.id}/remover", corpo));
        Assert.Equal(["Aluguel"], Nomes(await LerNoMes(cliente)));

        Assert.Empty(Nomes(await Enviar(cliente, $"{Pix}/{gasto.id}/remover{NoMes}", new { alcance = "este" })));
        await Importar(cliente);
        Assert.Empty(Nomes(await LerNoMes(cliente)));
        relogio.Agora = Local(2027, 1, 5);
        Assert.Equal(["Aluguel"], Nomes(await LerNoMes(cliente)));
        // Restaurar um mês removido sozinho não mexe nos outros.
        relogio.Agora = Local(2026, 12, 31);
        Assert.Equal("mes", Texto(Gastos(await Enviar(cliente, $"{Pix}/{gasto.id}/restaurar{NoMes}", null))[0], "repeticao"));
        Assert.Equal(13, await Contar("lancamentos WHERE fora_do_cartao AND desfecho IS NULL"));
    }

    [Fact(DisplayName = "19 remover este e os próximos encerra a repetição sem mudar os meses anteriores, e desfazer a retoma")]
    public async Task RemoverProximos()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-27", Gabi));
        relogio.Agora = Local(2027, 1, 5);
        var janeiro = Gastos(await LerNoMes(cliente))[0].GetProperty("id").GetGuid();
        for (var vez = 0; vez < 2; vez++)
            Assert.Empty(Nomes(await Enviar(cliente, $"{Pix}/{janeiro}/remover{NoMes}", new { alcance = "este-e-proximos" })));
        relogio.Agora = Local(2027, 3, 5);
        Assert.Empty(Nomes(await LerNoMes(cliente)));
        Assert.Equal(1, await Contar("lancamentos WHERE fora_do_cartao AND desfecho IS NULL AND recorrencia_mes = '2026-12'"));

        for (var vez = 0; vez < 2; vez++)
            Assert.Equal(["Aluguel"], Nomes(await Enviar(cliente, $"{Pix}/{janeiro}/restaurar{NoMes}", null)));
        Assert.Equal(13, await Contar("lancamentos WHERE fora_do_cartao AND desfecho IS NULL"));

        // A tela ficou aberta em janeiro, e março já foi gravado. Os meses posteriores saem e voltam junto.
        Assert.Empty(Nomes(await Enviar(cliente, $"{Pix}/{janeiro}/remover{NoMes}", new { alcance = "este-e-proximos" })));
        Assert.Equal(1, await Contar("lancamentos WHERE fora_do_cartao AND desfecho IS NULL"));
        await Enviar(cliente, $"{Pix}/{janeiro}/restaurar{NoMes}", null);
        Assert.Equal(13, await Contar("lancamentos WHERE fora_do_cartao AND desfecho IS NULL"));
    }

    [Theory(DisplayName = "21 dividir pergunta o alcance, e só este e os próximos muda o mês seguinte")]
    [InlineData("este", "Você")]
    [InlineData("este-e-proximos", "Você e Gabi")]
    public async Task DividirComAlcance(string alcance, string emFevereiro)
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-27"));
        relogio.Agora = Local(2027, 1, 5);
        var linha = Gastos(await LerNoMes(cliente))[0];
        Assert.Equal(HttpStatusCode.BadRequest, await Tentar(cliente, Rota(linha, "divisao"), Metade(linha, null)));
        Assert.Equal(HttpStatusCode.BadRequest, await Tentar(cliente, Rota(linha, "divisao"), Metade(linha, "todos")));
        var resposta = await Enviar(cliente, Rota(linha, "divisao") + NoMes, Metade(linha, alcance));
        Assert.Equal(alcance != "este", resposta.GetProperty("comProximos").GetBoolean());
        // A fatura da tela Janeiro ainda não tem nada. O valor de dezembro não aparece junto com os gastos de janeiro.
        Assert.Equal([("Você", null, "500.00"), ("Gabi", null, "500.00")], Totais(resposta.GetProperty("fatura")));

        Assert.Equal(emFevereiro, await ResponsavelEm(cliente, 2027, 2));
        Assert.Equal("Você", await ResponsavelEm(cliente, 2026, 12));
    }

    [Fact(DisplayName = "21 atribuir este e os próximos vale para os próximos, e desfazer devolve o mês e os próximos ao que eram")]
    public async Task AtribuirComAlcance()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var linha = Gastos(await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-27")))[0];
        Assert.Equal(HttpStatusCode.BadRequest, await Tentar(cliente, Rota(linha, "atribuicao"), new { versao = 1, responsavelId = Gabi }));
        // Só este deixa o mês com a Mãe e os próximos com Você. Os dois precisam voltar.
        await Enviar(cliente, Rota(linha, "atribuicao"), new { versao = 1, responsavelId = Mãe, alcance = "este" });
        await Enviar(cliente, Rota(linha, "atribuicao"), new { versao = 2, nome = "Rui", alcance = "este-e-proximos" });
        Assert.Equal("Rui", await ResponsavelEm(cliente, 2026, 12));

        var desfazer = $"{Pix}/{linha.GetProperty("id").GetGuid()}/alcance/desfazer";
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, desfazer, new { versao = 2 }));
        await Enviar(cliente, desfazer, new { versao = 3 });
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, desfazer, new { versao = 3 }));
        Assert.Equal("Mãe", await ResponsavelEm(cliente, 2026, 12));
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 1));

        // O mês já é da Gabi, mas os próximos ainda não.
        linha = Gastos(await LerNoMes(cliente))[0];
        await Enviar(cliente, Rota(linha, "atribuicao"), new { versao = 1, responsavelId = Gabi, alcance = "este" });
        await Enviar(cliente, Rota(linha, "atribuicao"), new { versao = 2, responsavelId = Gabi, alcance = "este-e-proximos" });
        Assert.Equal("Gabi", await ResponsavelEm(cliente, 2027, 2));
        Assert.Equal(HttpStatusCode.NotFound, await Tentar(cliente, $"{Pix}/{Guid.NewGuid()}/alcance/desfazer", new { versao = 1 }));
    }

    [Fact(DisplayName = "21 desfazer a divisão volta os próximos quando foram divididos junto, também no mês que nasceu dividido")]
    public async Task DesfazerDivisaoComProximos()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var dezembro = Gastos(await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-27")))[0];
        await Enviar(cliente, Rota(dezembro, "divisao"), Metade(dezembro, "este-e-proximos"));
        Assert.True((await Enviar(cliente, Rota(dezembro, "divisao/desfazer"), Desfazer(2))).GetProperty("comProximos").GetBoolean());
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 1));

        var janeiro = Gastos(await LerNoMes(cliente))[0];
        await Enviar(cliente, Rota(janeiro, "divisao"), Metade(janeiro, "este-e-proximos"));
        Assert.Equal("Você e Gabi", await ResponsavelEm(cliente, 2027, 2));
        var fevereiro = Gastos(await LerNoMes(cliente))[0];
        await Enviar(cliente, Rota(fevereiro, "divisao/desfazer"), Desfazer(Versao(fevereiro)));
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 3));
        Assert.Equal("Você e Gabi", await ResponsavelEm(cliente, 2027, 1));
    }

    [Fact(DisplayName = "21 desfazer a divisão devolve os próximos a quem eram, mesmo com o mês de outra pessoa")]
    public async Task DesfazerDivisaoDevolveOsProximos()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var dezembro = Gastos(await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-27")))[0];
        // Só este deixa dezembro com a Gabi. Os próximos continuam com Você.
        await Enviar(cliente, Rota(dezembro, "atribuicao"), new { versao = 1, responsavelId = Gabi, alcance = "este" });
        await Enviar(cliente, Rota(dezembro, "divisao"), GabiEMãe(2));
        await Enviar(cliente, Rota(dezembro, "divisao/desfazer"), Desfazer(3));
        Assert.Equal("Gabi", await ResponsavelEm(cliente, 2026, 12));
        await Enviar(cliente, Rota(dezembro, "divisao"), GabiEMãe(4));

        // Janeiro nasce dividido. Desfazer nele também devolve os próximos a Você.
        Assert.Equal("Gabi e Mãe", await ResponsavelEm(cliente, 2027, 1));
        var janeiro = Gastos(await LerNoMes(cliente))[0];
        await Enviar(cliente, Rota(janeiro, "divisao/desfazer"), Desfazer(1));
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 1));
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 2));
    }

    [Fact(DisplayName = "21 desfazer a divisão no mesmo mês devolve aos próximos o dono ou a divisão que tinham")]
    public async Task DesfazerDivisaoDevolveODonoOuADivisao()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var dezembro = Gastos(await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-27")))[0];
        await Enviar(cliente, Rota(dezembro, "atribuicao"), new { versao = 1, responsavelId = Gabi, alcance = "este" });
        await Enviar(cliente, Rota(dezembro, "divisao"), GabiEMãe(2));
        await Enviar(cliente, Rota(dezembro, "divisao/desfazer"), Desfazer(3));
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 1));

        // Fevereiro perde a divisão, e os próximos continuam divididos com a Gabi. É para lá que eles voltam.
        var janeiro = Gastos(await LerNoMes(cliente))[0];
        await Enviar(cliente, Rota(janeiro, "divisao"), Metade(janeiro, "este-e-proximos"));
        Assert.Equal("Você e Gabi", await ResponsavelEm(cliente, 2027, 2));
        var fevereiro = Gastos(await LerNoMes(cliente))[0];
        var versao = Versao(fevereiro);
        await Enviar(cliente, Rota(fevereiro, "divisao"), new { versao, valorDoLancamentoCentavos = 100000, primeiroResponsavelId = Você,
            segundoResponsavelId = Gabi, primeiraParteCentavos = 60000, alcance = "este" });
        await Enviar(cliente, Rota(fevereiro, "divisao/desfazer"), Desfazer(versao + 1));
        await Enviar(cliente, Rota(fevereiro, "divisao"), GabiEMãe(versao + 2));
        await Enviar(cliente, Rota(fevereiro, "divisao/desfazer"), Desfazer(versao + 3));
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 2));
        Assert.Equal("Você e Gabi", await ResponsavelEm(cliente, 2027, 3));
    }

    [Fact(DisplayName = "21 editar a divisão vale só para o mês da tela, e desfazê-la depois disso não muda os próximos")]
    public async Task EditarDivisaoSoDoMes()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var linha = Gastos(await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-27")))[0];
        await Enviar(cliente, Rota(linha, "divisao"), Metade(linha, "este-e-proximos"));
        object Partes(string alcance) => new { versao = 2, valorDoLancamentoCentavos = 100000, primeiroResponsavelId = Você,
            segundoResponsavelId = Gabi, primeiraParteCentavos = 60000, alcance };
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, Rota(linha, "divisao"), Partes("este-e-proximos")));
        await Enviar(cliente, Rota(linha, "divisao"), Partes("este"));
        var desfeita = await Enviar(cliente, Rota(linha, "divisao/desfazer"), Desfazer(3));
        Assert.False(desfeita.GetProperty("comProximos").GetBoolean());
        relogio.Agora = Local(2027, 1, 5);
        Assert.Equal([("Você", null, "500.00"), ("Gabi", null, "500.00")], Totais(await LerNoMes(cliente)));
    }

    [Fact(DisplayName = "21 um gasto que não se repete não tem próximos")]
    public async Task RecusarProximosSemRepeticao()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var linha = Gastos(await Cadastrar(cliente, Gasto("Presente", 9000, "2026-12-22")))[0];
        Assert.Equal(JsonValueKind.Null, linha.GetProperty("repeticao").ValueKind);
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, Rota(linha, "atribuicao"), new { versao = 1, responsavelId = Gabi, alcance = "este-e-proximos" }));
        await Enviar(cliente, Rota(linha, "atribuicao"), new { versao = 1, responsavelId = Gabi, alcance = "este" });
    }

    [Fact(DisplayName = "27 Recorrente repete o gasto todo mês, e Compra do mês para sem mudar o mês da tela nem os anteriores")]
    public async Task TrocarTipo()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var pedido = Gasto("Violão", 12000, "2026-12-22", Gabi);
        var linha = Gastos(await Cadastrar(cliente, pedido))[0];
        await Trocar(cliente, linha, "recorrente", 1);
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, Rota(linha, "tipo"), new { tipo = "compra-do-mes", versaoEsperada = 1 }));
        // Repetir o cadastro depois da troca ainda é o mesmo gasto.
        Assert.Equal(("Recorrente", "mes"), Tipo(Assert.Single(Gastos(await Cadastrar(cliente, pedido)))));

        Assert.Equal("Gabi", await ResponsavelEm(cliente, 2027, 1));
        var janeiro = Assert.Single(Gastos(await LerNoMes(cliente)));
        Assert.Equal("22/01/2027", Texto(janeiro, "data"));
        await Trocar(cliente, janeiro, "compra-do-mes", 1);
        Assert.Equal(("Compra do mês", null), Tipo(Assert.Single(Gastos(await LerNoMes(cliente)))));
        relogio.Agora = Local(2027, 2, 25);
        Assert.Empty(Gastos(await LerNoMes(cliente)));
        relogio.Agora = Local(2026, 12, 31);
        Assert.Equal("Recorrente", Texto(Assert.Single(Gastos(await LerNoMes(cliente))), "tipo"));
    }

    [Fact(DisplayName = "27 desfazer a parada devolve a frequência e os próximos, mesmo com o mês diferente deles")]
    public async Task DesfazerParada()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var linha = Gastos(await Cadastrar(cliente, Recorrente("Seguro", 100000, "2026-12-31") with { frequencia = "ano" }))[0];
        await Enviar(cliente, Rota(linha, "atribuicao"), new { versao = 1, responsavelId = Gabi, alcance = "este" });
        await Trocar(cliente, linha, "compra-do-mes", 1);
        await Trocar(cliente, linha, "recorrente", 2);
        Assert.Equal(("Recorrente", "ano"), Tipo(Gastos(await LerNoMes(cliente))[0]));
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 12));
        Assert.Equal(1, await Contar("recorrencias"));
    }

    [Fact(DisplayName = "27 o que mudou com a repetição parada vale para os próximos quando ela volta")]
    public async Task EditarParada()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var linha = Gastos(await Cadastrar(cliente, Recorrente("Aluguel", 100000, "2026-12-27")))[0];
        await Trocar(cliente, linha, "compra-do-mes", 1);
        await Enviar(cliente, Rota(linha, "atribuicao"), new { versao = 1, responsavelId = Gabi });
        await Trocar(cliente, linha, "recorrente", 2);
        Assert.Equal("Gabi", await ResponsavelEm(cliente, 2027, 1));

        var janeiro = Gastos(await LerNoMes(cliente))[0];
        await Trocar(cliente, janeiro, "compra-do-mes", 1);
        await Enviar(cliente, Rota(janeiro, "divisao"), Metade(janeiro, null));
        await Trocar(cliente, janeiro, "recorrente", 2);
        Assert.Equal("Você e Gabi", await ResponsavelEm(cliente, 2027, 2));

        var fevereiro = Gastos(await LerNoMes(cliente))[0];
        await Trocar(cliente, fevereiro, "compra-do-mes", 1);
        await Enviar(cliente, Rota(fevereiro, "divisao/desfazer"), Desfazer(Versao(fevereiro)));
        await Trocar(cliente, fevereiro, "recorrente", 2);
        Assert.Equal("Gabi", await ResponsavelEm(cliente, 2027, 3));
    }

    [Fact(DisplayName = "27 um gasto dividido que passa a repetir leva a divisão, e desfazê-la volta os próximos")]
    public async Task RepetirDividido()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var linha = Gastos(await Cadastrar(cliente, Gasto("Aluguel", 100000, "2026-12-22")))[0];
        await Enviar(cliente, Rota(linha, "divisao"), Metade(linha, null));
        await Trocar(cliente, linha, "recorrente", 1);
        Assert.Equal("Você e Gabi", await ResponsavelEm(cliente, 2027, 1));
        relogio.Agora = Local(2026, 12, 22);
        Assert.True((await Enviar(cliente, Rota(linha, "divisao/desfazer"), Desfazer(2))).GetProperty("comProximos").GetBoolean());
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 2));
    }

    [Fact(DisplayName = "27 um gasto removido não troca de tipo, e o que virou recorrente pergunta o alcance ao remover")]
    public async Task TrocarTipoERemover()
    {
        await using var host = Host();
        using var cliente = await AbrirMeses(host);
        var linha = Gastos(await Cadastrar(cliente, Gasto("Violão", 12000, "2026-12-22")))[0];
        await Trocar(cliente, linha, "recorrente", 1);
        var gasto = $"{Pix}/{linha.GetProperty("id").GetGuid()}";
        Assert.Equal(HttpStatusCode.BadRequest, await Tentar(cliente, gasto + "/remover", null));
        await Enviar(cliente, gasto + "/remover", new { alcance = "este-e-proximos" });
        Assert.Equal(HttpStatusCode.Conflict, await Tentar(cliente, Rota(linha, "tipo"), new { tipo = "compra-do-mes", versaoEsperada = 2 }));
        await Enviar(cliente, gasto + "/restaurar", null);
        Assert.Equal("Você", await ResponsavelEm(cliente, 2027, 1));
    }

    private static Task Trocar(HttpClient cliente, JsonElement linha, string tipo, int versaoEsperada) =>
        Enviar(cliente, Rota(linha, "tipo"), new { tipo, versaoEsperada });
    private static (string?, string?) Tipo(JsonElement linha) => (Texto(linha, "tipo"), Texto(linha, "repeticao"));

    private static Pedido Recorrente(string descricao, long centavos, string data, Guid? responsavel = null) =>
        Gasto(descricao, centavos, data, responsavel) with { tipo = "recorrente", frequencia = "mes" };

    private static string Rota(JsonElement linha, string acao) => $"{Geral}/lancamentos/{linha.GetProperty("id").GetGuid()}/{acao}";
    private static object Metade(JsonElement linha, string? alcance) => new { versao = Versao(linha), valorDoLancamentoCentavos = 100000,
        primeiroResponsavelId = Você, segundoResponsavelId = Gabi, primeiraParteCentavos = 50000, alcance };
    private static object GabiEMãe(int versao) => new { versao, valorDoLancamentoCentavos = 100000,
        primeiroResponsavelId = Gabi, segundoResponsavelId = Mãe, primeiraParteCentavos = 50000, alcance = "este-e-proximos" };
    private static object Desfazer(int versao) => new { versao, valorDoLancamentoCentavos = 100000 };

    /// <summary>
    /// Outra conta com a primeira fatura aberta em janeiro de 2028 estende os meses que podem ser abertos. O mês inicial
    /// continua dezembro de 2026.
    /// </summary>
    private Task<HttpClient> AbrirMeses(WebApplicationFactory<Program> host)
    {
        origem.OutroCartao = [new("item", "Adiante", "Adiante", "0000", null, "2028-01", null, Aberto: true)];
        return Abrir(host);
    }

    /// <summary>A tela com o nome do mês do relógio, que é onde ficam os gastos dele.</summary>
    private string NoMes => "?mes=" + relogio.Agora.AddDays(1 - relogio.Agora.Day).AddMonths(1).ToString("yyyy-MM");
    private Task<JsonElement> LerNoMes(HttpClient cliente) => Ler(cliente, NoMes);

    /// <summary>De quem é o gasto naquele mês. O relógio fica no mês consultado.</summary>
    private async Task<string?> ResponsavelEm(HttpClient cliente, int ano, int mes)
    {
        relogio.Agora = Local(ano, mes, 5);
        return Texto(Assert.Single(Gastos(await LerNoMes(cliente))), "responsavel");
    }
}
