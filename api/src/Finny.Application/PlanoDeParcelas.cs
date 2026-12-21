using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Finny.Domain;

namespace Finny.Application;

/// <summary>A quem cabe uma parcela. Na divisão, o responsável é quem recebe o valor de volta ao desfazer.</summary>
public sealed record EstadoDaParcela(Guid ResponsavelId, Divisao? Divisao);

/// <summary>Uma parcela editável, com o estado que a edição encontra e o que ela propõe.</summary>
public sealed record AlvoDaSerie(Ocorrencia Ocorrencia, int Versao, EstadoDaParcela Atual, EstadoDaParcela Proposto)
{
    public bool Altera => Atual != Proposto;
}

/// <summary>Uma parcela como a operação a deixou.</summary>
public sealed record AlvoGravado(Guid LancamentoId, string Mes, long Centavos, int Versao);

/// <summary>
/// As parcelas que a edição alcança. A prévia e a gravação criam o plano pelas mesmas regras, e o retrato mostra
/// se os dados mudaram entre as duas.
/// </summary>
public sealed class PlanoDeParcelas
{
    private const string Atualizando = "Os dados do banco estão sendo atualizados. Espere terminar e tente de novo.";

    private readonly LeituraPersistida leitura;
    private readonly SerieDeParcelas serie;

    private PlanoDeParcelas(LeituraPersistida leitura, SerieDeParcelas serie, Responsavel? novo, AlvoDaSerie[] alvos, string retrato) =>
        (this.leitura, this.serie, Novo, Alvos, Retrato) = (leitura, serie, novo, alvos, retrato);

    /// <summary>O responsável que ainda precisa de cadastro.</summary>
    public Responsavel? Novo { get; }
    public IReadOnlyList<AlvoDaSerie> Alvos { get; }
    public string Retrato { get; }

    public static RespostaDeParcelas<PlanoDeParcelas> Criar(
        LeituraPersistida leitura, Guid ancora, EdicaoDeParcelas edicao, bool atualizacaoEmAndamento)
    {
        if (leitura.Cobrancas.FirstOrDefault(item => item.Id == ancora) is not { } referencia)
            return RespostaDeParcelas<PlanoDeParcelas>.NaoEncontrada;
        var destino = edicao.Acao == EdicaoDeParcelas.Atribuir
            ? AtribuirCompra.Resolver(edicao.Escolha, leitura.Responsaveis) : null;
        if (!PessoasExistem(leitura, edicao, destino)) return RespostaDeParcelas<PlanoDeParcelas>.NaoEncontrada;
        if (!AtribuirCompra.EstaNoRecorte(leitura, ancora))
            return Recusar("Esta compra não pode mais ser editada na fatura em aberto.");
        if (SerieDeParcelas.Resolver(leitura, referencia) is not { } serie)
            return Recusar("Faltam dados do cartão, da loja, da data da compra ou do número da parcela para reunir as outras.");
        if (serie.TemNumeroRepetido)
            return Recusar("Há mais de uma cobrança com o mesmo número de parcela. Não dá para saber quais são desta compra.");
        if (atualizacaoEmAndamento) return Recusar(Atualizando);
        if (!SerieDeParcelas.TemCoberturaCompleta(leitura, referencia.Cobranca))
            return Recusar("A última leitura deste cartão veio incompleta. Atualize os dados do banco e tente de novo.");
        if (serie.Parcelas.Any(item => item.Situacao == SituacaoDaParcela.Conflitante))
            return Recusar("O banco informou a mesma fatura como aberta e fechada. Atualize os dados do banco e tente de novo.");

        var editaveis = serie.Parcelas.Where(item => item.Situacao == SituacaoDaParcela.Editavel)
            .Select(item => item.Ocorrencia).ToArray();
        if (editaveis.Length == 1)
            return Recusar($"Só a parcela {serie.Rotular(referencia)} pode ser editada agora. " +
                "As outras estão em fatura fechada, pendentes ou ainda não chegaram do banco.");

        var regra = new RegraDaEdicao(leitura, serie, edicao, destino);
        if (regra.RecusarAncora() is { } recusaDaAncora) return Recusar(recusaDaAncora);
        var alvos = new List<AlvoDaSerie>(editaveis.Length);
        foreach (var item in editaveis)
        {
            var versao = leitura.Atribuicoes.GetValueOrDefault(item.Id, Atribuicao.Inicial).Versao;
            var (proposto, recusa) = regra.Propor(item, versao);
            if (proposto is null) return Recusar(recusa!);
            alvos.Add(new(item, versao, Estado(leitura, item.Id), proposto));
        }
        var novo = destino is null || Pessoas(leitura).Contains(destino) ? null : destino;
        return new(ResultadoDaAtribuicao.Salva, new(leitura, serie, novo, [.. alvos], Retratar(leitura, serie, edicao, destino, novo)));

        static RespostaDeParcelas<PlanoDeParcelas> Recusar(string motivo) => RespostaDeParcelas<PlanoDeParcelas>.Conflito(motivo);
    }

    /// <summary>O motivo para não restaurar o lote ou nulo quando todas as parcelas estão como a operação as deixou.</summary>
    public static string? RecusarDesfazer(LeituraPersistida leitura, IEnumerable<AlvoGravado> alvos, bool atualizacaoEmAndamento)
    {
        if (atualizacaoEmAndamento) return Atualizando;
        var cobrancas = leitura.Cobrancas.ToDictionary(item => item.Id);
        foreach (var alvo in alvos)
        {
            if (!cobrancas.TryGetValue(alvo.LancamentoId, out var item) ||
                SerieDeParcelas.Situar(leitura, item) != SituacaoDaParcela.Editavel ||
                !SerieDeParcelas.TemCoberturaCompleta(leitura, item.Cobranca))
                return "Uma das parcelas não pode mais ser editada.";
            if (item.Cobranca.Mes != alvo.Mes || item.Cobranca.Centavos != alvo.Centavos ||
                leitura.Atribuicoes.GetValueOrDefault(item.Id, Atribuicao.Inicial).Versao != alvo.Versao)
                return "Uma das parcelas mudou depois desta edição.";
        }
        return null;
    }

    public PreviaDeParcelas Exibir()
    {
        var identidade = serie.Identidade;
        var ciclo = leitura.Ciclos.First(item => item.Aberto && item.Conexao == identidade.Conexao &&
            item.Credito == identidade.Credito && item.Final == identidade.Final);
        return new(ConsultarFaturas.NomeDoCartao(ciclo), ConsultarFaturas.NomeDaLoja(serie.Ancora.Cobranca),
            identidade.DataCompra.ToString("dd/MM/yyyy", ConsultarFaturas.Portugues), identidade.TotalParcelas,
            [.. Alvos.Select(alvo =>
            {
                var cobranca = alvo.Ocorrencia.Cobranca;
                return new ParcelaDaPrevia(alvo.Ocorrencia.Id, cobranca.Parcela!.Value, cobranca.Mes!,
                    ConsultarFaturas.ExibirMes(cobranca.Mes!), ConsultarFaturas.Dinheiro(cobranca.Centavos), alvo.Versao,
                    ExibirPartes(alvo.Atual, cobranca.Centavos), ExibirPartes(alvo.Proposto, cobranca.Centavos), alvo.Altera);
            })],
            [.. serie.ForaDaEdicao()], Alvos.Count(alvo => alvo.Altera), Retrato);
    }

    private ParteExibida[] ExibirPartes(EstadoDaParcela estado, long centavos)
    {
        return estado.Divisao is { } divisao
            ? [Parte(divisao.PrimeiroResponsavelId, divisao.PrimeiraParteCentavos),
                Parte(divisao.SegundoResponsavelId, divisao.SegundaParteCentavos)]
            : [Parte(estado.ResponsavelId, centavos)];

        ParteExibida Parte(Guid pessoa, long valor) => new(pessoa,
            pessoa == Novo?.Id ? Novo.Nome : Pessoas(leitura).First(item => item.Id == pessoa).Nome,
            ConsultarFaturas.Dinheiro(valor));
    }

    internal static IEnumerable<Responsavel> Pessoas(LeituraPersistida leitura) => leitura.Responsaveis.Append(Responsavel.Voce);

    internal static EstadoDaParcela Estado(LeituraPersistida leitura, Guid lancamento) => new(
        leitura.Atribuicoes.GetValueOrDefault(lancamento, Atribuicao.Inicial).ResponsavelId,
        leitura.Divisoes.GetValueOrDefault(lancamento));

    private static bool PessoasExistem(LeituraPersistida leitura, EdicaoDeParcelas edicao, Responsavel? destino)
    {
        if (edicao.Acao == EdicaoDeParcelas.Atribuir) return destino is not null;
        if (edicao.Acao == EdicaoDeParcelas.DesfazerDivisao) return true;
        var pessoas = Pessoas(leitura).Select(item => (Guid?)item.Id).ToHashSet();
        return pessoas.Contains(edicao.PrimeiroResponsavelId) && pessoas.Contains(edicao.SegundoResponsavelId);
    }

    /// <summary>Resume tudo o que a ADM conferiu, inclusive as parcelas que ficam de fora.</summary>
    private static string Retratar(LeituraPersistida leitura, SerieDeParcelas serie, EdicaoDeParcelas edicao,
        Responsavel? destino, Responsavel? novo)
    {
        var conferido = JsonSerializer.Serialize(new
        {
            Ancora = serie.Ancora.Id, serie.Identidade, Edicao = edicao,
            Destino = novo is null ? destino?.Id.ToString() : "novo:" + Responsavel.Chave(novo.Nome),
            Parcelas = serie.Parcelas.Select(item => new
            {
                item.Ocorrencia.Id, item.Ocorrencia.Cobranca.Parcela, item.Ocorrencia.Cobranca.Mes,
                item.Ocorrencia.Cobranca.Centavos, Situacao = item.Situacao.ToString(),
                Atribuicao = leitura.Atribuicoes.GetValueOrDefault(item.Ocorrencia.Id, Atribuicao.Inicial),
                Divisao = leitura.Divisoes.GetValueOrDefault(item.Ocorrencia.Id),
            }),
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(conferido)));
    }
}
