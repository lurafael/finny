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

public sealed partial class FaturaApiTests : IDisposable
{
    private static readonly ContaId ContaLocal = new(Guid.Parse("8adfc530-38ad-408a-bd09-a936722277d2"));
    private static readonly ContaId OutraConta = new(Guid.Parse("9adfc530-38ad-408a-bd09-a936722277d2"));
    private readonly string banco = Path.Combine(Path.GetTempPath(), $"finny-teste-{Guid.NewGuid():N}.db");

    [Fact(DisplayName = "AUTH-03 aplicar a migração de sessões preserva a fatura gravada antes do login")]
    public async Task PreservarFaturaNaMigracaoDeSessoes()
    {
        Guid compra;
        string? total;
        await using (var host = Host(ContaLocal))
        {
            using var cliente = host.CreateClient();
            using var fatura = await AtualizarEConsultar(cliente);
            compra = IdDoLancamento(fatura, "Livraria Central");
            total = fatura.RootElement.GetProperty("total").GetProperty("decimal").GetString();
        }

        // Reproduz, no banco temporário do teste, o esquema da main com os ajustes e antes do login.
        await using (var conexao = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = banco }.ToString()))
        {
            await conexao.OpenAsync();
            await using var comando = conexao.CreateCommand();
            comando.CommandText = """
                DROP TABLE sessoes;
                DELETE FROM __EFMigrationsHistory WHERE MigrationId = '202612210006_SessoesPersistidas';
                """;
            await comando.ExecuteNonQueryAsync();
        }

        await using var aposMigracao = Host(ContaLocal, origem: new OrigemInterrompida());
        using var navegador = aposMigracao.CreateClient();
        using var preservada = await Consultar(navegador);
        Assert.Equal(compra, IdDoLancamento(preservada, "Livraria Central"));
        Assert.Equal(total, preservada.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        await using var escopo = aposMigracao.Services.CreateAsyncScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<BancoFinny>();
        Assert.Empty(await contexto.Database.GetPendingMigrationsAsync());
    }

    [Fact(DisplayName = "FAT-21 consulta e grava apenas na conta do servidor")]
    public async Task ObterContaNoServidor()
    {
        await using var outroHost = Host(OutraConta, "Compra de outra conta");
        using var outroCliente = outroHost.CreateClient();
        using var outra = await outroCliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, outra.StatusCode);

        await using var host = Host(ContaLocal);
        using var cliente = host.CreateClient();
        using var vazia = await Consultar(cliente, $"?contaId={OutraConta.Valor}");
        Assert.Equal("primeiraLeitura", vazia.RootElement.GetProperty("situacao").GetString());
        using var importada = await cliente.PostAsync($"/api/pluggy/atualizacoes?contaId={OutraConta.Valor}", null);
        Assert.Equal(HttpStatusCode.OK, importada.StatusCode);
        using var fatura = await Consultar(cliente, $"?contaId={OutraConta.Valor}");
        Assert.Contains("Livraria Central", fatura.RootElement.GetRawText());
        Assert.DoesNotContain("Compra de outra conta", fatura.RootElement.GetRawText());
    }

    [Fact(DisplayName = "FAT-22 API devolve cobertura e valores do mesmo recorte persistido")]
    public async Task ConsultarLeituraDaApi()
    {
        await using var host = Host(ContaLocal);
        using var cliente = host.CreateClient();
        using var antes = await Consultar(cliente);
        Assert.Equal(JsonValueKind.Null, antes.RootElement.GetProperty("total").ValueKind);

        using var resultado = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, resultado.StatusCode);
        using var consulta = await Consultar(cliente);
        var dados = consulta.RootElement;
        Assert.Equal("completa", dados.GetProperty("situacao").GetString());
        Assert.Equal("2026-12", dados.GetProperty("vencimento").GetString());
        Assert.NotEqual(default, dados.GetProperty("ultimaLeituraUtil").GetDateTimeOffset());
        var cobertura = Assert.Single(dados.GetProperty("cobertura").EnumerateArray());
        Assert.Equal("completa", cobertura.GetProperty("situacao").GetString());
        var cartao = Assert.Single(dados.GetProperty("cartoes").EnumerateArray());
        Assert.Equal("Banco Exemplo · Final 2345", cartao.GetProperty("nome").GetString());
        var compra = Assert.Single(cartao.GetProperty("lancamentos").EnumerateArray());
        Assert.Equal("Livraria Central", compra.GetProperty("descricao").GetString());
        Assert.Equal("64.50", dados.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Equal("R$ 64,50", dados.GetProperty("total").GetProperty("formatado").GetString());
    }


    [Fact(DisplayName = "FAT-02 seleciona o vencimento aberto mais antigo")]
    public async Task SelecionarVencimento()
    {
        using var consulta = await ImportarCartoes();
        var dados = consulta.RootElement;
        Assert.Equal("2026-12", dados.GetProperty("vencimento").GetString());
        Assert.Contains("Compra de novembro", dados.GetRawText());
        Assert.DoesNotContain("Fatura seguinte", dados.GetRawText());
        Assert.DoesNotContain("Fatura fechada", dados.GetRawText());
    }

    [Fact(DisplayName = "FAT-05 apresenta cartão adicional e agrupamento Sem final")]
    public async Task AgruparPorCartao()
    {
        using var consulta = await ImportarCartoes();
        var cartoes = consulta.RootElement.GetProperty("cartoes").EnumerateArray().ToArray();
        Assert.Equal(3, cartoes.Length);
        var adicional = Assert.Single(cartoes, cartao => cartao.GetProperty("nome").GetString() == "Banco Exemplo · Final 5555");
        Assert.Equal("Compra adicional", Assert.Single(adicional.GetProperty("lancamentos").EnumerateArray()).GetProperty("descricao").GetString());
        var semFinal = Assert.Single(cartoes, cartao => cartao.GetProperty("nome").GetString() == "Outro Banco · Sem final");
        Assert.Equal("Sem final", Assert.Single(semFinal.GetProperty("lancamentos").EnumerateArray()).GetProperty("descricao").GetString());
    }

    [Fact(DisplayName = "FAT-06 totaliza centavos, desconta estorno e exclui o pagamento")]
    public async Task TotalizarMesmoRecorte()
    {
        using var consulta = await ImportarCartoes();
        var dados = consulta.RootElement;
        Assert.Equal("85.50", dados.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Equal(["10.00", "20.00", "55.50"], dados.GetProperty("cartoes").EnumerateArray()
            .Select(cartao => cartao.GetProperty("subtotal").GetProperty("decimal").GetString()).Order());
        Assert.DoesNotContain("Pagamento recebido", dados.GetRawText());
    }

    [Theory(DisplayName = "EST-01 agrupa parcelas e estornos do mesmo ciclo quando a compra é identificável")]
    [InlineData(false, true, false, 1)]
    [InlineData(false, true, false, 2)]
    [InlineData(true, true, false, 0)]
    [InlineData(false, false, false, 0)]
    [InlineData(false, true, true, 0)]
    public async Task AgruparParcelasEEstornos(bool ambigua, bool temDataCompra, bool todosEstornosNoCiclo, int creditosRecebidos)
    {
        var leitura = LeituraComCartoes();
        var avulsa = leitura.Cobrancas[0] with { Data = new(2026, 12, 4) };
        var compra = avulsa with
        {
            Referencia = "compra-3", Descricao = "Loja Teste 03/04", Data = new(2026, 12, 1),
            Centavos = 1000, Parcela = 3, TotalParcelas = 4,
            DataCompra = temDataCompra ? new DateOnly(2026, 10, 8) : null,
        };
        var quarta = compra with { Referencia = "compra-4", Descricao = "Loja Teste 04/04", Parcela = 4, Data = new(2026, 12, 2) };
        var estornos = Enumerable.Range(1, 4).Select(numero => compra with
        {
            Referencia = $"estorno-{numero}", Descricao = $"Est PCJ Loja Teste -0{numero}/04",
            Parcela = numero, Data = new(2026, 12, 4 + numero), Natureza = Natureza.Estorno, Centavos = -1000,
            Mes = numero == 1 && !todosEstornosNoCiclo ? "2026-11" : compra.Mes,
            FaturaOficial = numero == 1 && !todosEstornosNoCiclo ? "fatura-anterior" : null,
        });
        List<CobrancaBancaria> cobrancas = [avulsa, compra, quarta, .. estornos];
        if (ambigua)
            cobrancas.Add(compra with { Referencia = "outra-compra-3", Descricao = "Loja Teste 03/04", Data = new(2026, 11, 30) });
        var origem = new OrigemVariavel(leitura with { Cobrancas = cobrancas });
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var fatura = await AtualizarEConsultar(cliente);

        var cartao = Assert.Single(fatura.RootElement.GetProperty("cartoes").EnumerateArray(),
            item => item.GetProperty("nome").GetString() == "Banco Exemplo · Final 2345");
        var linhas = LinhasDoCartao(cartao)
            .Where(item => !item.GetProperty("sugestao").GetBoolean()).ToArray();
        string?[] agrupadas = ["Compra de novembro", "Loja Teste 03/04", "Loja Teste 04/04",
            "Est PCJ Loja Teste -02/04", "Est PCJ Loja Teste -03/04", "Est PCJ Loja Teste -04/04"];
        if (todosEstornosNoCiclo)
            agrupadas = [.. agrupadas[..3], "Est PCJ Loja Teste -01/04", .. agrupadas[3..]];
        var descricoes = linhas.Select(item => item.GetProperty("descricao").GetString()).ToArray();
        if (!ambigua && temDataCompra) Assert.Equal(agrupadas, descricoes);
        else
        {
            // Sem grupo, as linhas ficam em Parcelas, dos maiores valores aos menores. O ID desempata valores iguais.
            string?[] parcelas = ambigua ? ["Loja Teste 03/04", "Loja Teste 03/04", "Loja Teste 04/04"] : ["Loja Teste 03/04", "Loja Teste 04/04"];
            Assert.Equal("Compra de novembro", descricoes[0]);
            Assert.Equal(parcelas, descricoes[1..(1 + parcelas.Length)].Order());
            Assert.Equal(["Est PCJ Loja Teste -02/04", "Est PCJ Loja Teste -03/04", "Est PCJ Loja Teste -04/04"], descricoes[(1 + parcelas.Length)..].Order());
        }
        Assert.All(linhas.Where(item => item.GetProperty("descricao").GetString()!.StartsWith("Est PCJ")),
            item => Assert.StartsWith("Estorno ", item.GetProperty("tipo").GetString()));
        Assert.Equal(ambigua ? "60.00" : todosEstornosNoCiclo ? "40.00" : "50.00",
            fatura.RootElement.GetProperty("total").GetProperty("decimal").GetString());

        var sugestoes = LinhasDoCartao(cartao)
            .Where(item => item.GetProperty("sugestao").GetBoolean());
        if (creditosRecebidos == 0)
        {
            Assert.Empty(sugestoes);
            return;
        }

        var sugestao = Assert.Single(sugestoes);
        var id = sugestao.GetProperty("id").GetGuid();
        Assert.Equal("Estorno 1/4", sugestao.GetProperty("tipo").GetString());
        var caminho = $"/api/faturas/aberta/estornos-sugeridos/{id}";
        using var confirmada = await cliente.PostAsync(caminho, null);
        using var repetida = await cliente.PostAsync(caminho, null);
        Assert.Equal(HttpStatusCode.OK, confirmada.StatusCode);
        Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);
        using var aposConfirmacao = await Consultar(cliente);
        var manual = Assert.Single(Lancamentos(aposConfirmacao), item => item.GetProperty("manual").GetBoolean());
        Assert.Equal(id, manual.GetProperty("id").GetGuid());
        Assert.DoesNotContain(Lancamentos(aposConfirmacao), item => item.GetProperty("sugestao").GetBoolean());
        Assert.Equal("40.00", aposConfirmacao.RootElement.GetProperty("total").GetProperty("decimal").GetString());

        using var semCreditoNovo = await AtualizarEConsultar(cliente);
        Assert.Single(Lancamentos(semCreditoNovo), item => item.GetProperty("manual").GetBoolean());
        var credito = estornos.First() with { Mes = compra.Mes, FaturaOficial = null };
        origem.Leitura = leitura with
        {
            Cobrancas = [.. cobrancas, .. Enumerable.Range(1, creditosRecebidos)
                .Select(numero => credito with { Referencia = $"credito-recebido-{numero}" })],
        };
        using var comCreditoNovo = await AtualizarEConsultar(cliente);
        Assert.DoesNotContain(Lancamentos(comCreditoNovo), item => item.GetProperty("manual").GetBoolean() &&
            !item.GetProperty("emConferencia").GetBoolean());
        Assert.Equal(creditosRecebidos, Lancamentos(comCreditoNovo)
            .Count(item => item.GetProperty("tipo").GetString() == "Estorno 1/4" &&
                !item.GetProperty("manual").GetBoolean()));
        Assert.Equal(creditosRecebidos == 1 ? "40.00" : "30.00",
            comCreditoNovo.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Equal(creditosRecebidos == 1 ? 0 : 1, await ContarPendencias("identidade"));
        if (creditosRecebidos == 1)
        {
            using var desatualizada = await cliente.PostAsync(caminho, null);
            Assert.Equal(HttpStatusCode.Conflict, desatualizada.StatusCode);
        }

        static IEnumerable<JsonElement> Lancamentos(JsonDocument consulta) =>
            consulta.RootElement.GetProperty("cartoes").EnumerateArray()
                .SelectMany(item => LinhasDoCartao(item));
    }

    private static IEnumerable<JsonElement> LinhasDoCartao(JsonElement cartao) =>
        cartao.GetProperty("lancamentos").EnumerateArray().SelectMany<JsonElement, JsonElement>(item =>
            item.GetProperty("itens") is { ValueKind: JsonValueKind.Array } itens ? itens.EnumerateArray() : [item]);

    [Fact(DisplayName = "FAT-07 reabre a última leitura mesmo quando a origem se torna indisponível")]
    public async Task ReabrirSemConsultarOrigem()
    {
        await using (var host = Host(ContaLocal))
        {
            using var cliente = host.CreateClient();
            using var importada = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
            Assert.Equal(HttpStatusCode.OK, importada.StatusCode);
        }
        await using var reaberto = Host(ContaLocal, origem: new OrigemInterrompida());
        using var leitor = reaberto.CreateClient();
        using var consulta = await Consultar(leitor);
        Assert.Equal("64.50", consulta.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Contains("Livraria Central", consulta.RootElement.GetRawText());
    }

    private async Task<JsonDocument> ImportarCartoes()
    {
        await using var host = Host(ContaLocal, origem: new OrigemFixa(LeituraComCartoes()));
        using var cliente = host.CreateClient();
        using var importada = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, importada.StatusCode);
        return await Consultar(cliente);
    }

    [Fact(DisplayName = "FAT-09 reimporta a mesma ocorrência e mantém sua identidade")]
    public async Task ReimportarReferenciaConhecida()
    {
        var leitura = LeituraComCartoes();
        var origem = new OrigemVariavel(leitura);
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, antes.StatusCode);
        using var inicial = await Consultar(cliente);
        var id = IdDoLancamento(inicial, "Compra de novembro");
        origem.Leitura = leitura with
        {
            Cobrancas = leitura.Cobrancas.Select(item => item.Referencia == "1" ? item with { Centavos = 6100 } : item).ToArray(),
        };
        using var depois = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, depois.StatusCode);
        using var atual = await Consultar(cliente);
        Assert.Equal(id, IdDoLancamento(atual, "Compra de novembro"));
        Assert.Equal("86.50", atual.RootElement.GetProperty("total").GetProperty("decimal").GetString());
    }

    [Fact(DisplayName = "FAT-06 e FAT-09 recuperam uma compra classificada como pagamento sem trocar o ID")]
    public async Task ReclassificarCompraPersistida()
    {
        var leitura = LeituraComCartoes();
        var compra = leitura.Cobrancas[0];
        var pagamento = Assert.Single(leitura.Cobrancas, item => item.Natureza == Natureza.Pagamento);
        var origem = new OrigemVariavel(leitura with
        {
            Cobrancas = [compra with { Natureza = Natureza.Pagamento, Centavos = -compra.Centavos }, pagamento],
        });
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var escopo = host.Services.CreateScope();
        var leituras = escopo.ServiceProvider.GetRequiredService<ILeiturasFatura>();

        using var antes = await AtualizarEConsultar(cliente);
        Assert.DoesNotContain(compra.Descricao, antes.RootElement.GetRawText());
        var inicial = await leituras.ConsultarAsync(ContaLocal, CancellationToken.None);
        Assert.NotNull(inicial);
        var registrada = Assert.Single(inicial.Cobrancas, item => item.Cobranca.Referencia == compra.Referencia);
        Assert.Equal(Natureza.Pagamento, registrada.Cobranca.Natureza);
        Assert.Equal(-compra.Centavos, registrada.Cobranca.Centavos);

        origem.Leitura = leitura with { Cobrancas = [compra, pagamento] };
        using var depois = await AtualizarEConsultar(cliente);
        using var repetida = await AtualizarEConsultar(cliente);
        Assert.Equal(registrada.Id, IdDoLancamento(depois, compra.Descricao));
        Assert.Equal(registrada.Id, IdDoLancamento(repetida, compra.Descricao));
        Assert.Equal("60.00", repetida.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        Assert.DoesNotContain(pagamento.Descricao, repetida.RootElement.GetRawText());

        var atual = await leituras.ConsultarAsync(ContaLocal, CancellationToken.None);
        Assert.NotNull(atual);
        Assert.Equal(2, atual.Cobrancas.Count);
        var reclassificada = Assert.Single(atual.Cobrancas, item => item.Cobranca.Referencia == compra.Referencia);
        Assert.Equal(registrada.Id, reclassificada.Id);
        Assert.Equal(Natureza.Compra, reclassificada.Cobranca.Natureza);
        Assert.Equal(compra.Centavos, reclassificada.Cobranca.Centavos);
    }

    [Fact(DisplayName = "FAT-13 requisições sobrepostas recebem a mesma atualização consolidada")]
    public async Task CompartilharImportacaoEmAndamento()
    {
        var origem = new OrigemBloqueada(LeituraComCartoes());
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        var primeira = cliente.PostAsync("/api/pluggy/atualizacoes", null);
        await origem.Iniciou.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var segunda = cliente.PostAsync("/api/pluggy/atualizacoes", null);
        try
        {
            await Task.Delay(150);
            Assert.False(segunda.IsCompleted);
        }
        finally
        {
            origem.Liberar.TrySetResult();
        }
        using var resultado = await primeira;
        using var compartilhado = await segunda;
        Assert.Equal(HttpStatusCode.OK, resultado.StatusCode);
        Assert.Equal(HttpStatusCode.OK, compartilhado.StatusCode);
        Assert.Equal(await resultado.Content.ReadAsStringAsync(), await compartilhado.Content.ReadAsStringAsync());
        Assert.Equal(1, origem.Leituras);
    }

    private static Guid IdDoLancamento(JsonDocument consulta, string descricao) =>
        Assert.Single(consulta.RootElement.GetProperty("cartoes").EnumerateArray()
            .SelectMany(cartao => cartao.GetProperty("lancamentos").EnumerateArray()),
            item => item.GetProperty("descricao").GetString() == descricao).GetProperty("id").GetGuid();

    [Fact(DisplayName = "FAT-03 mantém cobrança sem ciclo pendente e a inclui uma vez ao resolver o vínculo")]
    public async Task AguardarVencimento()
    {
        var dados = LeituraComCartoes();
        var compra = dados.Cobrancas[0];
        var origem = new OrigemVariavel(dados with { Cobrancas = [compra with { Mes = null }] });
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var pendente = await AtualizarEConsultar(cliente);
        Assert.DoesNotContain(compra.Descricao, pendente.RootElement.GetProperty("cartoes").GetRawText());
        Assert.Equal(1, await ContarPendencias("vencimento"));
        origem.Leitura = dados with { Cobrancas = [compra] };
        using var resolvida = await AtualizarEConsultar(cliente);
        Assert.NotEqual(Guid.Empty, IdDoLancamento(resolvida, compra.Descricao));
        Assert.Equal("60.00", resolvida.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Equal(0, await ContarPendencias("vencimento"));
    }

    [Fact(DisplayName = "FAT-10 reconhece o ID da instituição e os IDs alternativos")]
    public async Task ConciliarPorIdentificadorDaInstituicao()
    {
        var dados = LeituraComCartoes();
        var compra = dados.Cobrancas[0] with { IdentificadorInstituicao = "banco-1" };
        var origem = new OrigemVariavel(dados with { Cobrancas = [compra] });
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var inicial = await AtualizarEConsultar(cliente);
        var id = IdDoLancamento(inicial, compra.Descricao);
        var atualizada = compra with { Referencia = "id-novo", Descricao = "Descrição confirmada", Centavos = 6200 };
        origem.Leitura = dados with { Cobrancas = [atualizada] };
        using var atual = await AtualizarEConsultar(cliente);
        Assert.Equal(id, IdDoLancamento(atual, atualizada.Descricao));
        Assert.Equal("62.00", atual.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        origem.Leitura = dados with { Cobrancas = [atualizada with { IdentificadorInstituicao = null }] };
        using var pelaReferencia = await AtualizarEConsultar(cliente);
        Assert.Equal(id, IdDoLancamento(pelaReferencia, atualizada.Descricao));
    }

    [Fact(DisplayName = "FAT-11 só concilia por atributos quando a origem confirma a ausência anterior")]
    public async Task ConciliarPorAtributosApenasComListaCompleta()
    {
        var dados = LeituraComCartoes();
        var compra = dados.Cobrancas[0];
        var origem = new OrigemVariavel(dados with { Cobrancas = [compra] });
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var inicial = await AtualizarEConsultar(cliente);
        var id = IdDoLancamento(inicial, compra.Descricao);
        var nova = compra with { Referencia = "id-alternativo", Descricao = "COMPRA DE NOVEMBRO" };
        origem.Leitura = dados with
        {
            Cobrancas = [nova], Cobertura = [new("item", "c1", "Banco Exemplo", false, "Página ausente.")],
        };
        using var parcial = await AtualizarEConsultar(cliente);
        Assert.Equal(id, IdDoLancamento(parcial, compra.Descricao));
        Assert.DoesNotContain(nova.Descricao, parcial.RootElement.GetRawText());
        origem.Leitura = dados with { Cobrancas = [nova] };
        using var completa = await AtualizarEConsultar(cliente);
        Assert.Equal(id, IdDoLancamento(completa, nova.Descricao));
        Assert.Equal("60.00", completa.RootElement.GetProperty("total").GetProperty("decimal").GetString());
    }

    [Fact(DisplayName = "FAT-12 conserva a leitura ambígua fora da soma e resolve depois")]
    public async Task PreservarPendenciaAmbigua()
    {
        var dados = LeituraComCartoes();
        var compra = dados.Cobrancas[0];
        var segunda = compra with { Referencia = "outra", IdentificadorInstituicao = "instituicao-2" };
        var origem = new OrigemVariavel(dados with { Cobrancas = [compra, segunda] });
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var inicial = await AtualizarEConsultar(cliente);
        Assert.Equal("120.00", inicial.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        var nova = compra with { Referencia = "novo-id" };
        origem.Leitura = dados with { Cobrancas = [nova] };
        using var ambigua = await AtualizarEConsultar(cliente);
        Assert.Equal("120.00", ambigua.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Equal(1, await ContarPendencias("identidade"));
        origem.Leitura = dados with { Cobrancas = [nova with { IdentificadorInstituicao = "instituicao-2" }] };
        using var resolvida = await AtualizarEConsultar(cliente);
        Assert.Equal("120.00", resolvida.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Equal(0, await ContarPendencias("identidade"));
    }

    private static async Task<JsonDocument> AtualizarEConsultar(HttpClient cliente)
    {
        using var leitura = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.OK, leitura.StatusCode);
        return await Consultar(cliente);
    }

    [Fact(DisplayName = "FAT-18 falha sem leitura útil devolve total ausente")]
    public async Task IndisponivelSemLeituraAnterior()
    {
        await using var host = Host(ContaLocal, origem: new OrigemFixa(OrigemIndisponivel()));
        using var cliente = host.CreateClient();
        using var consulta = await AtualizarEConsultar(cliente);
        var dados = consulta.RootElement;
        Assert.Equal("indisponivel", dados.GetProperty("situacao").GetString());
        Assert.Equal(JsonValueKind.Null, dados.GetProperty("total").ValueKind);
        Assert.Equal(JsonValueKind.Null, dados.GetProperty("ultimaLeituraUtil").ValueKind);
    }

    [Fact(DisplayName = "FAT-19 falha total mantém valores, lançamentos e data da última leitura útil")]
    public async Task PreservarUltimaLeituraUtil()
    {
        var origem = new OrigemVariavel(LeituraComCartoes());
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var antes = await AtualizarEConsultar(cliente);
        origem.Leitura = OrigemIndisponivel();
        using var depois = await AtualizarEConsultar(cliente);
        var anterior = antes.RootElement;
        var atual = depois.RootElement;
        Assert.Equal("falhaComDados", atual.GetProperty("situacao").GetString());
        Assert.Equal(anterior.GetProperty("ultimaLeituraUtil").GetString(),
            atual.GetProperty("ultimaLeituraUtil").GetString());
        Assert.Equal(anterior.GetProperty("total").GetRawText(), atual.GetProperty("total").GetRawText());
        Assert.Equal(IdDoLancamento(antes, "Compra de novembro"), IdDoLancamento(depois, "Compra de novembro"));
    }

    [Fact(DisplayName = "FAT-23 distingue falha prevista de erro interno sem expor o diagnóstico")]
    public async Task ContratoDaAtualizacao()
    {
        await using (var host = Host(ContaLocal, origem: new OrigemFixa(OrigemIndisponivel())))
        {
            using var cliente = host.CreateClient();
            using var falhaDeOrigem = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
            Assert.Equal(HttpStatusCode.OK, falhaDeOrigem.StatusCode);
            using var resultado = await falhaDeOrigem.Content.ReadFromJsonAsync<JsonDocument>();
            Assert.Equal("indisponivel", resultado!.RootElement.GetProperty("situacao").GetString());
        }
        await using var outroHost = Host(ContaLocal, origem: new OrigemInterrompida());
        using var outroCliente = outroHost.CreateClient();
        using var erro = await outroCliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.InternalServerError, erro.StatusCode);
        Assert.Equal("application/problem+json", erro.Content.Headers.ContentType?.MediaType);
        var corpo = await erro.Content.ReadAsStringAsync();
        using var problema = JsonDocument.Parse(corpo);
        Assert.False(string.IsNullOrWhiteSpace(problema.RootElement.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("A consulta deveria usar", corpo);
    }

    private static LeituraBancaria OrigemIndisponivel() =>
        new([], [], [new("item", null, "Pluggy", false, "A Pluggy não respondeu no prazo.")]);

    private async Task<long> ContarPendencias(string tipo)
    {
        await using var conexao = new Microsoft.Data.Sqlite.SqliteConnection(
            new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = banco }.ToString());
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = "SELECT COUNT(*) FROM lancamentos WHERE MotivoPendente = $tipo";
        comando.Parameters.AddWithValue("$tipo", tipo);
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    [Fact(DisplayName = "FAT-14 grava a página válida e preserva o cartão omitido")]
    public async Task PreservarDadosDuranteLeituraParcial()
    {
        var dados = LeituraComCartoes();
        var origem = new OrigemVariavel(dados);
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var inicial = await AtualizarEConsultar(cliente);
        var idOmitido = IdDoLancamento(inicial, "Sem final");
        origem.Leitura = new(
            [dados.Ciclos[0]],
            [dados.Cobrancas[0] with { Centavos = 6300 }],
            [new("item", "c1", "Banco Exemplo", true, null), new("item", "c2", "Outro Banco", false, "Página ausente.")]);

        using var parcial = await AtualizarEConsultar(cliente);
        Assert.Equal(idOmitido, IdDoLancamento(parcial, "Sem final"));
        Assert.Equal("88.50", parcial.RootElement.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Equal("parcial", parcial.RootElement.GetProperty("situacao").GetString());
        Assert.Contains("Página ausente.", parcial.RootElement.GetRawText());
    }

    [Fact(DisplayName = "FAT-15 subtotal parcial identifica a origem de pendências que afetam a fatura")]
    public async Task IndicarPendenciaNoSubtotal()
    {
        var dados = LeituraComCartoes();
        var pendente = dados.Cobrancas[2] with { Mes = null };
        await using var host = Host(ContaLocal, origem: new OrigemFixa(dados with { Cobrancas = [dados.Cobrancas[0], pendente] }));
        using var cliente = host.CreateClient();
        using var consulta = await AtualizarEConsultar(cliente);
        var resultado = consulta.RootElement;
        Assert.Equal("parcial", resultado.GetProperty("situacao").GetString());
        Assert.Equal("60.00", resultado.GetProperty("total").GetProperty("decimal").GetString());
        Assert.Contains(resultado.GetProperty("cobertura").EnumerateArray(), origem =>
            origem.GetProperty("origem").GetString() == "Outro Banco" &&
            origem.GetProperty("motivo").GetString()?.Contains("vencimento") == true);
    }

    [Fact(DisplayName = "FAT-16 ciclo confirmado sem gastos é zero e tem lista vazia")]
    public async Task ExibirCicloZeradoConfirmado()
    {
        var dados = LeituraComCartoes();
        var origem = new OrigemFixa(new([dados.Ciclos[0]], [dados.Cobrancas[5]], [dados.Cobertura[0]]));
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var consulta = await AtualizarEConsultar(cliente);
        var resultado = consulta.RootElement;
        Assert.Equal("completa", resultado.GetProperty("situacao").GetString());
        Assert.Equal("R$ 0,00", resultado.GetProperty("total").GetProperty("formatado").GetString());
        Assert.Empty(Assert.Single(resultado.GetProperty("cartoes").EnumerateArray()).GetProperty("lancamentos").EnumerateArray());
    }

    [Fact(DisplayName = "FAT-17 falha de gravação preserva a leitura completa e seu instante")]
    public async Task ReverterFalhaDeGravacao()
    {
        var dados = LeituraComCartoes();
        var origem = new OrigemVariavel(dados);
        await using var host = Host(ContaLocal, origem: origem);
        using var cliente = host.CreateClient();
        using var anterior = await AtualizarEConsultar(cliente);

        await using var conexao = new Microsoft.Data.Sqlite.SqliteConnection(
            new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = banco }.ToString());
        await conexao.OpenAsync();
        await using var comando = conexao.CreateCommand();
        comando.CommandText = """
            CREATE TRIGGER falha_teste BEFORE UPDATE ON lancamentos
            BEGIN SELECT RAISE(ABORT, 'falha de gravação simulada'); END;
            """;
        await comando.ExecuteNonQueryAsync();
        origem.Leitura = dados with
        {
            Cobrancas = [dados.Cobrancas[0] with { Centavos = 9500 }],
            Cobertura = [new("item", "c1", "Banco Exemplo", false, "Página ausente.")],
        };

        using var falha = await cliente.PostAsync("/api/pluggy/atualizacoes", null);
        Assert.Equal(HttpStatusCode.InternalServerError, falha.StatusCode);
        using var depois = await Consultar(cliente);
        Assert.Equal(anterior.RootElement.GetRawText(), depois.RootElement.GetRawText());
    }

    private sealed class OrigemVariavel(LeituraBancaria leitura) : IOrigemCobrancas
    {
        public LeituraBancaria Leitura { get; set; } = leitura;
        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) => Task.FromResult(Leitura);
    }

    private sealed class OrigemBloqueada(LeituraBancaria leitura) : IOrigemCobrancas
    {
        public TaskCompletionSource Iniciou { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Liberar { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Leituras;

        public async Task<LeituraBancaria> LerAsync(CancellationToken cancelamento)
        {
            Interlocked.Increment(ref Leituras);
            Iniciou.TrySetResult();
            await Liberar.Task.WaitAsync(cancelamento);
            return leitura;
        }
    }

    private static LeituraBancaria LeituraComCartoes()
    {
        static CobrancaBancaria Compra(string id, string descricao, long centavos, string? final = "2345",
            string credito = "c1", string mes = "2026-12", Natureza natureza = Natureza.Compra, string? oficial = null)
            => new("item", credito, id, null, final, null, descricao, new DateOnly(2026, 11, 20), centavos,
                natureza, mes, oficial, null, null, null);

        return new(
            [
                new("item", "c1", "Banco Exemplo", "2345", null, "2026-12", null),
                new("item", "c1", "Banco Exemplo", "5555", null, "2026-12", null),
                new("item", "c2", "Outro Banco", null, null, "2026-12", null),
                new("item", "c1", "Banco Exemplo", "2345", null, "2027-01", null),
            ],
            [
                Compra("1", "Compra de novembro", 6000),
                Compra("2", "Compra adicional", 2000, final: "5555"),
                Compra("3", "Sem final", 1000, final: null, credito: "c2"),
                Compra("4", "Encargo da fatura", 550, natureza: Natureza.Encargo),
                Compra("5", "Estorno da loja", -1000, natureza: Natureza.Estorno),
                Compra("6", "Pagamento recebido", -5000, natureza: Natureza.Pagamento),
                Compra("7", "Fatura seguinte", 4000, mes: "2027-01"),
                Compra("8", "Fatura fechada", 7000, mes: "2026-11", oficial: "fatura-fechada"),
            ],
            [new("item", "c1", "Banco Exemplo", true, null), new("item", "c2", "Outro Banco", true, null)]);
    }

    private sealed class OrigemFixa(LeituraBancaria leitura) : IOrigemCobrancas
    {
        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) => Task.FromResult(leitura);
    }

    private sealed class OrigemInterrompida : IOrigemCobrancas
    {
        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) =>
            throw new InvalidOperationException("A consulta deveria usar somente a leitura persistida.");
    }

    private WebApplicationFactory<Program> Host(ContaId conta, string descricao = "Livraria Central", IOrigemCobrancas? origem = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Finny:Banco", banco);
            builder.UseSetting("Finny:Conta", conta.Valor.ToString());
            builder.UseSetting("Finny:Chaves", banco + "-chaves");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IOrigemCobrancas>();
                services.AddSingleton<IOrigemCobrancas>(new OrigemComPrevisao(origem ?? new OrigemFicticia(descricao)));
                services.EntrarComoAdm();
            });
        });

    private static async Task<JsonDocument> Consultar(HttpClient cliente, string query = "")
    {
        using var resposta = await cliente.GetAsync("/api/faturas/aberta" + query);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<JsonDocument>())!;
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(banco);
        File.Delete(banco + "-wal");
        File.Delete(banco + "-shm");
        if (Directory.Exists(banco + "-chaves")) Directory.Delete(banco + "-chaves", recursive: true);
    }

    private sealed class OrigemFicticia(string descricao) : IOrigemCobrancas
    {
        public Task<LeituraBancaria> LerAsync(CancellationToken cancelamento) =>
            Task.FromResult(new LeituraBancaria(
                [new("conexao-ficticia", "credito-1", "Banco Exemplo", "2345", "VISA", "2026-12", null)],
                [new("conexao-ficticia", "credito-1", "tx-1", null, "2345", "VISA", descricao,
                    new DateOnly(2026, 12, 18), 6450, Natureza.Compra, "2026-12", null, null, null, null)],
                [new("conexao-ficticia", "credito-1", "Banco Exemplo", true, null)]));
    }
}
