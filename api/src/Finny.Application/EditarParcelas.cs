using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>A ação da ADM sobre a série. Atribuir usa um responsável já disponível ou o nome de um novo.</summary>
public sealed record EdicaoDeParcelas(
    [property: JsonRequired] string Acao, Guid? ResponsavelId = null, string? Nome = null)
{
    public const string Atribuir = "atribuir";

    /// <summary>O campo e o motivo da recusa ou nulo quando a edição pode ser planejada.</summary>
    public (string Campo, string Motivo)? Recusar() =>
        Acao == Atribuir ? AtribuirCompra.Recusar(Escolha) : ("acao", "Escolha uma ação da lista.");

    /// <summary>A escolha nas regras da edição individual. A versão de cada parcela vai no retrato.</summary>
    internal EscolhaDeResponsavel Escolha => new(0, ResponsavelId, Nome);
}

/// <summary>O pedido da ADM depois de conferir a prévia. Repetir o mesmo pedido não grava de novo.</summary>
public sealed record ConfirmacaoDeParcelas(
    [property: JsonRequired] Guid OperacaoId, [property: JsonRequired] EdicaoDeParcelas Edicao,
    [property: JsonRequired] bool MesmaCompra, [property: JsonRequired] string Retrato)
{
    public (string Campo, string Motivo)? Recusar() =>
        OperacaoId == Guid.Empty ? ("operacaoId", "Informe o identificador da operação.")
        : !MesmaCompra ? ("mesmaCompra", "Confirme que as parcelas são da mesma compra.")
        : Edicao.Recusar();

    /// <summary>O conteúdo que identifica o pedido quando o mesmo identificador chega de novo.</summary>
    public string Conteudo(Guid ancora) => JsonSerializer.Serialize(new { ancora, Edicao, Retrato });
}

public sealed record ParcelaDaPrevia(Guid Id, int Numero, string Ciclo, string Vencimento, ValorExibido Valor,
    int Versao, string ResponsavelAtual, string ResponsavelProposto, bool Altera);
/// <summary><c>Situacao</c> é <c>fechada</c>, <c>pendente</c> ou <c>ausente</c>.</summary>
public sealed record ParcelaForaDaEdicao(int Numero, string Situacao, string? Vencimento, string Motivo);
/// <summary>As parcelas que a ADM confere. O retrato muda quando qualquer dado conferido muda.</summary>
public sealed record PreviaDeParcelas(string Cartao, string Loja, string DataCompra, int TotalParcelas,
    IReadOnlyList<ParcelaDaPrevia> Parcelas, IReadOnlyList<ParcelaForaDaEdicao> Excluidas,
    int QuantidadeAAlterar, string Retrato);
public sealed record OperacaoDeParcelas(Guid OperacaoId, string Estado, int QuantidadeAlterada, FaturaAberta Fatura);

/// <summary>O desfecho da edição em série. O motivo explica um conflito para a ADM.</summary>
public sealed record RespostaDeParcelas<T>(ResultadoDaAtribuicao Resultado, T? Valor = null, string? Motivo = null) where T : class
{
    public static readonly RespostaDeParcelas<T> NaoEncontrada = new(ResultadoDaAtribuicao.NaoEncontrada);
    public static RespostaDeParcelas<T> Conflito(string motivo) => new(ResultadoDaAtribuicao.Conflito, Motivo: motivo);
}

public sealed record GravacaoDeParcelas(string Estado, int QuantidadeAlterada);

/// <summary>Mostra e confirma a edição de todas as parcelas de uma compra.</summary>
public sealed class EditarParcelas(ILeiturasFatura leituras, AtualizacoesEmAndamento atualizacoes, ConsultarFaturas consultar)
{
    public async Task<RespostaDeParcelas<PreviaDeParcelas>> PreverAsync(
        ContaId conta, Guid ancora, EdicaoDeParcelas edicao, CancellationToken cancelamento)
    {
        var leitura = await leituras.ConsultarAsync(conta, cancelamento);
        if (leitura is null) return RespostaDeParcelas<PreviaDeParcelas>.NaoEncontrada;
        var plano = PlanoDeParcelas.Criar(leitura, ancora, edicao, atualizacoes.EmAndamento(conta));
        return new(plano.Resultado, plano.Valor?.Exibir(), plano.Motivo);
    }

    public async Task<RespostaDeParcelas<OperacaoDeParcelas>> ConfirmarAsync(
        ContaId conta, Guid ancora, ConfirmacaoDeParcelas pedido, CancellationToken cancelamento)
    {
        var gravacao = await leituras.EditarParcelasAsync(
            conta, ancora, pedido, atualizacoes.EmAndamento(conta), cancelamento);
        return gravacao.Valor is not { } salva ? new(gravacao.Resultado, Motivo: gravacao.Motivo)
            : new(gravacao.Resultado, new(pedido.OperacaoId, salva.Estado, salva.QuantidadeAlterada,
                await consultar.ExecutarAsync(conta, cancelamento)));
    }
}

/// <summary>Uma parcela editável, com o estado que a edição encontra.</summary>
public sealed record AlvoDaSerie(Ocorrencia Ocorrencia, Atribuicao Atribuicao, bool Altera);

/// <summary>
/// As parcelas que a edição alcança. A prévia e a gravação criam o plano pelas mesmas regras, e o retrato mostra
/// se os dados mudaram entre as duas.
/// </summary>
public sealed class PlanoDeParcelas
{
    private readonly LeituraPersistida leitura;
    private readonly SerieDeParcelas serie;

    private PlanoDeParcelas(LeituraPersistida leitura, SerieDeParcelas serie, Responsavel responsavel, AlvoDaSerie[] alvos)
    {
        (this.leitura, this.serie, Responsavel, Alvos) = (leitura, serie, responsavel, alvos);
        Retrato = Retratar();
    }

    /// <summary>O responsável proposto, que pode ainda não ter cadastro.</summary>
    public Responsavel Responsavel { get; }
    public IReadOnlyList<AlvoDaSerie> Alvos { get; }
    public string Retrato { get; }

    public static RespostaDeParcelas<PlanoDeParcelas> Criar(
        LeituraPersistida leitura, Guid ancora, EdicaoDeParcelas edicao, bool atualizacaoEmAndamento)
    {
        if (leitura.Cobrancas.FirstOrDefault(item => item.Id == ancora) is not { } referencia ||
            AtribuirCompra.Resolver(edicao.Escolha, leitura.Responsaveis) is not { } responsavel)
            return RespostaDeParcelas<PlanoDeParcelas>.NaoEncontrada;
        if (!AtribuirCompra.EstaNoRecorte(leitura, ancora))
            return Recusar("Esta compra não pode mais ser editada na fatura em aberto.");
        if (SerieDeParcelas.Resolver(leitura, referencia) is not { } serie)
            return Recusar("Faltam dados do cartão, da loja, da data da compra ou do número da parcela para reunir as outras.");
        if (serie.TemNumeroRepetido)
            return Recusar("Há mais de uma cobrança com o mesmo número de parcela. Não dá para saber quais são desta compra.");
        if (atualizacaoEmAndamento)
            return Recusar("Os dados do banco estão sendo atualizados. Espere terminar e tente de novo.");
        if (!TemCoberturaCompleta(leitura, serie.Identidade))
            return Recusar("A última leitura deste cartão veio incompleta. Atualize os dados do banco e tente de novo.");
        if (serie.Parcelas.Any(item => item.Situacao == SituacaoDaParcela.Conflitante))
            return Recusar("O banco informou a mesma fatura como aberta e fechada. Atualize os dados do banco e tente de novo.");

        var editaveis = serie.Parcelas.Where(item => item.Situacao == SituacaoDaParcela.Editavel).ToArray();
        if (editaveis.Length == 1)
            return Recusar($"Só a parcela {serie.Rotular(referencia)} pode ser editada agora. " +
                "As outras estão em fatura fechada, pendentes ou ainda não chegaram do banco.");

        var origem = leitura.Atribuicoes.GetValueOrDefault(ancora, Atribuicao.Inicial).ResponsavelId;
        var alvos = new List<AlvoDaSerie>(editaveis.Length);
        foreach (var (item, _) in editaveis)
        {
            if (leitura.Divisoes.ContainsKey(item.Id))
                return Recusar($"A parcela {serie.Rotular(item)} está dividida. Desfaça a divisão antes de atribuir todas.");
            var atual = leitura.Atribuicoes.GetValueOrDefault(item.Id, Atribuicao.Inicial);
            if (atual.Versao > 0 && atual.ResponsavelId != origem && atual.ResponsavelId != responsavel.Id)
                return Recusar($"A parcela {serie.Rotular(item)} já foi atribuída a {Nome(leitura, atual)}. " +
                    "Revise essa parcela antes de atribuir todas.");
            alvos.Add(new(item, atual, atual.ResponsavelId != responsavel.Id));
        }
        return new(ResultadoDaAtribuicao.Salva, new(leitura, serie, responsavel, [.. alvos]));

        static RespostaDeParcelas<PlanoDeParcelas> Recusar(string motivo) => RespostaDeParcelas<PlanoDeParcelas>.Conflito(motivo);
    }

    public PreviaDeParcelas Exibir()
    {
        var identidade = serie.Identidade;
        var ciclo = leitura.Ciclos.First(item => item.Aberto && item.Conexao == identidade.Conexao &&
            item.Credito == identidade.Credito && item.Final == identidade.Final);
        return new(ConsultarFaturas.NomeDoCartao(ciclo), ConsultarFaturas.NomeDaLoja(serie.Ancora.Cobranca),
            identidade.DataCompra.ToString("dd/MM/yyyy", ConsultarFaturas.Portugues), identidade.TotalParcelas,
            [.. Alvos.Select(alvo => new ParcelaDaPrevia(alvo.Ocorrencia.Id, alvo.Ocorrencia.Cobranca.Parcela!.Value,
                alvo.Ocorrencia.Cobranca.Mes!, ConsultarFaturas.ExibirMes(alvo.Ocorrencia.Cobranca.Mes!),
                ConsultarFaturas.Dinheiro(alvo.Ocorrencia.Cobranca.Centavos), alvo.Atribuicao.Versao,
                Nome(leitura, alvo.Atribuicao), Responsavel.Nome, alvo.Altera))],
            [.. serie.ForaDaEdicao()], Alvos.Count(alvo => alvo.Altera), Retrato);
    }

    private static bool TemCoberturaCompleta(LeituraPersistida leitura, SerieDeParcelas.Chave chave)
    {
        var origens = leitura.Cobertura.Where(item => item.Conexao == chave.Conexao &&
            (item.Credito is null || item.Credito == chave.Credito)).ToArray();
        return origens.Any(item => item.Credito is not null) && origens.All(item => item.Completa);
    }

    private static string Nome(LeituraPersistida leitura, Atribuicao atribuicao) =>
        leitura.Responsaveis.Append(Responsavel.Voce).First(item => item.Id == atribuicao.ResponsavelId).Nome;

    /// <summary>Resume tudo o que a ADM conferiu, inclusive as parcelas que ficam de fora.</summary>
    private string Retratar()
    {
        var conferido = JsonSerializer.Serialize(new
        {
            Ancora = serie.Ancora.Id, serie.Identidade,
            Destino = leitura.Responsaveis.Append(Responsavel.Voce).Contains(Responsavel)
                ? Responsavel.Id.ToString() : "novo:" + Responsavel.Chave(Responsavel.Nome),
            Parcelas = serie.Parcelas.Select(item => new
            {
                item.Ocorrencia.Id, item.Ocorrencia.Cobranca.Parcela, item.Ocorrencia.Cobranca.Mes,
                item.Ocorrencia.Cobranca.Centavos, Situacao = item.Situacao.ToString(),
                Atribuicao = leitura.Atribuicoes.GetValueOrDefault(item.Ocorrencia.Id, Atribuicao.Inicial),
            }),
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(conferido)));
    }
}
