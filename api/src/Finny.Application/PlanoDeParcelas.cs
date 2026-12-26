using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// A quem cabe um lançamento. Na divisão, o responsável é quem recebe o valor de volta ao desfazer. <c>Propria</c> só vale
/// para estornos e encargos, como em <see cref="Atribuicao"/>.
/// </summary>
public sealed record EstadoDaParcela(Guid ResponsavelId, Divisao? Divisao, bool Propria = false);

/// <summary>Uma parcela editável, com o estado que a edição encontra e o que ela propõe.</summary>
public sealed record AlvoDaSerie(Ocorrencia Ocorrencia, EstadoDaParcela Atual, EstadoDaParcela Proposto)
{
    public bool Altera => Atual != Proposto;
}

/// <summary>Uma parcela como a operação a deixou.</summary>
public sealed record AlvoGravado(Guid LancamentoId, string Mes, long Centavos, int Versao);

/// <summary>
/// O que a edição grava na parcela escolhida e em cada parcela aberta da compra, no lugar do ajuste que ela já tiver. <c>Novo</c> é o
/// responsável que ainda precisa de cadastro.
/// </summary>
public sealed record PlanoDeParcelas(IReadOnlyList<AlvoDaSerie> Alvos, Responsavel? Novo)
{
    private const string Atualizando = "Os dados do banco estão sendo atualizados. Espere terminar e tente de novo.";

    public static RespostaDeParcelas<PlanoDeParcelas> Criar(
        LeituraPersistida leitura, Guid ancora, PedidoDeParcelas pedido, bool atualizacaoEmAndamento)
    {
        var edicao = pedido.Edicao;
        if (leitura.Cobrancas.FirstOrDefault(item => item.Id == ancora) is not { } referencia)
            return RespostaDeParcelas<PlanoDeParcelas>.NaoEncontrada;
        var destino = edicao.Acao == EdicaoDeParcelas.Atribuir
            ? AtribuirCompra.Resolver(edicao.Escolha, leitura.Responsaveis) : null;
        if (!PessoasExistem(leitura, edicao, destino)) return RespostaDeParcelas<PlanoDeParcelas>.NaoEncontrada;
        if (LancamentosEditaveis.EmMesIndisponivel(leitura, ancora)) return RespostaDeParcelas<PlanoDeParcelas>.NaoEncontrada;
        if (!AtribuirCompra.PodeEditar(leitura, ancora)) return Recusar("Esta compra não pode mais ser editada.");
        if (Versao(leitura, ancora) != pedido.Versao || !AceitaAcao(Estado(leitura, ancora), edicao))
            return Recusar("Esta parcela mudou. Cancele e escolha de novo.");
        var alcance = AlvosEditaveis(leitura, referencia, atualizacaoEmAndamento);
        if (alcance.Motivo is { } motivo) return Recusar(motivo);
        var editaveis = alcance.Itens!;
        if (edicao.Acao == EdicaoDeParcelas.Dividir && editaveis.FirstOrDefault(item => item.Cobranca.Centavos < 2) is { } minima)
            return Recusar($"A parcela {minima.Cobranca.Parcela}/{minima.Cobranca.TotalParcelas} vale menos de R$ 0,02 e não pode ser dividida.");
        var alvos = editaveis.Select(item =>
        {
            var atual = Estado(leitura, item.Id);
            return new AlvoDaSerie(item, atual, Propor(edicao, destino, atual, item.Cobranca.Centavos));
        }).ToArray();
        return new(ResultadoDaAtribuicao.Salva,
            new(alvos, destino is null || Pessoas(leitura).Contains(destino) ? null : destino));

        static RespostaDeParcelas<PlanoDeParcelas> Recusar(string motivo) => RespostaDeParcelas<PlanoDeParcelas>.Conflito(motivo);
    }

    /// <summary>A parcela escolhida, mesmo com a fatura fechada, e as que estão em faturas abertas. As outras fechadas ficam como estão.</summary>
    internal static (Ocorrencia[]? Itens, string? Motivo) AlvosEditaveis(
        LeituraPersistida leitura, Ocorrencia referencia, bool atualizacaoEmAndamento)
    {
        if (SerieDeParcelas.Resolver(leitura, referencia) is not { } serie)
            return (null, "Faltam dados do banco para reunir as parcelas desta compra.");
        if (serie.TemNumeroRepetido)
            return (null, "Há mais de uma cobrança com o mesmo número de parcela. Não dá para saber quais são desta compra.");
        if (atualizacaoEmAndamento) return (null, Atualizando);
        if (!SerieDeParcelas.TemCoberturaCompleta(leitura, referencia.Cobranca))
            return (null, "A última leitura deste cartão veio incompleta. Atualize os dados do banco e tente de novo.");
        if (serie.Parcelas.Any(item => item.Situacao == SituacaoDaParcela.Conflitante))
            return (null, "O banco informou a mesma fatura como aberta e fechada. Atualize os dados do banco e tente de novo.");

        return (serie.Parcelas.Where(item => item.Situacao == SituacaoDaParcela.Editavel || item.Ocorrencia.Id == referencia.Id)
            .Select(item => item.Ocorrencia).ToArray(), null);
    }

    /// <summary>O motivo para não restaurar o lote ou nulo quando todas as parcelas estão como a operação as deixou.</summary>
    public static string? RecusarDesfazer(LeituraPersistida leitura, IEnumerable<AlvoGravado> alvos, bool atualizacaoEmAndamento)
    {
        if (atualizacaoEmAndamento) return Atualizando;
        var cobrancas = leitura.Cobrancas.ToDictionary(item => item.Id);
        var editaveis = LancamentosEditaveis.De(leitura).Select(item => item.Id).ToHashSet();
        foreach (var alvo in alvos)
        {
            if (!cobrancas.TryGetValue(alvo.LancamentoId, out var item) ||
                (SerieDeParcelas.Situar(leitura, item) != SituacaoDaParcela.Editavel && !editaveis.Contains(item.Id)) ||
                !SerieDeParcelas.TemCoberturaCompleta(leitura, item.Cobranca))
                return "Uma das parcelas não pode mais ser editada.";
            if (item.Cobranca.Mes != alvo.Mes || item.Cobranca.Centavos != alvo.Centavos ||
                Versao(leitura, item.Id) != alvo.Versao)
                return "Uma das parcelas mudou depois desta edição.";
        }
        return null;
    }

    /// <summary>
    /// As parcelas em que <b>Desfazer divisão</b> vale: as que a operação dividiu e continuam como ela as deixou.
    /// A parcela que mudou ou fechou depois fica como está.
    /// </summary>
    public static IEnumerable<Guid> ComADivisaoDaOperacao(LeituraPersistida leitura, IEnumerable<AlvoGravado> alvos)
    {
        var cobrancas = leitura.Cobrancas.ToDictionary(item => item.Id);
        return alvos.Where(alvo => leitura.Divisoes.ContainsKey(alvo.LancamentoId) &&
                Versao(leitura, alvo.LancamentoId) == alvo.Versao &&
                cobrancas.TryGetValue(alvo.LancamentoId, out var item) &&
                SerieDeParcelas.Situar(leitura, item) == SituacaoDaParcela.Editavel)
            .Select(alvo => alvo.LancamentoId);
    }

    private static EstadoDaParcela Propor(EdicaoDeParcelas edicao, Responsavel? destino, EstadoDaParcela atual, long centavos) =>
        edicao.Acao == EdicaoDeParcelas.Atribuir ? new(destino!.Id, null)
            // Metade do valor de cada parcela. O centavo ímpar fica com a primeira pessoa.
            : atual with
            {
                Divisao = new(edicao.PrimeiroResponsavelId!.Value, edicao.SegundoResponsavelId!.Value,
                    centavos - centavos / 2, centavos / 2),
            };

    /// <summary>A parcela em que a ADM abriu o menu precisa permitir a ação, como na edição individual.</summary>
    private static bool AceitaAcao(EstadoDaParcela ancora, EdicaoDeParcelas edicao) => ancora.Divisao is null &&
        (edicao.Acao == EdicaoDeParcelas.Atribuir || ancora.ResponsavelId == edicao.PrimeiroResponsavelId);

    private static bool PessoasExistem(LeituraPersistida leitura, EdicaoDeParcelas edicao, Responsavel? destino)
    {
        if (edicao.Acao == EdicaoDeParcelas.Atribuir) return destino is not null;
        var pessoas = Pessoas(leitura).Select(item => (Guid?)item.Id).ToHashSet();
        return pessoas.Contains(edicao.PrimeiroResponsavelId) && pessoas.Contains(edicao.SegundoResponsavelId);
    }

    private static IEnumerable<Responsavel> Pessoas(LeituraPersistida leitura) => leitura.Responsaveis.Append(Responsavel.Voce);

    private static int Versao(LeituraPersistida leitura, Guid lancamento) =>
        leitura.Atribuicoes.GetValueOrDefault(lancamento, Atribuicao.Inicial).Versao;

    private static EstadoDaParcela Estado(LeituraPersistida leitura, Guid lancamento) => new(
        leitura.Atribuicoes.GetValueOrDefault(lancamento, Atribuicao.Inicial).ResponsavelId,
        leitura.Divisoes.GetValueOrDefault(lancamento));
}
