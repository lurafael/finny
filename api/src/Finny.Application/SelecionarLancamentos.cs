using Finny.Domain;

namespace Finny.Application;

/// <summary><c>EhCompra</c> separa as compras dos estornos e encargos na barra e no alcance das parcelas.</summary>
public sealed record EstadoNaSelecao(int Versao, int VersaoTipo, long Centavos, bool EhCompra, bool OcultaDoTotal);
public sealed record ItemSelecionado(Guid Id, EstadoNaSelecao Estado);
/// <summary>O que a lista mostrava. Sem mês, é o inicial.</summary>
public sealed record FiltrosDoLote(Guid? ResponsavelId, string[]? Cartoes, string? Busca, string? Categoria, string? Origem, string? Mes = null)
{
    /// <summary>A convidada nunca seleciona na Geral. Sem aba no pedido, vale a que ela abre primeiro.</summary>
    public ConsultaDoRecorte Consultar(QuemEdita quem, LeituraPersistida leitura) => ConsultarFaturas.Projetar(leitura,
        new(AbaDe(quem), Cartoes, string.IsNullOrEmpty(Mes) ? null : Mes), CriteriosDaRevisao.Ler(Busca, Categoria, Origem));

    public Guid? AbaDe(QuemEdita quem) => quem.Alcancados is { } alcancados ? FaturaDaConvidada.Aba(alcancados, ResponsavelId) : ResponsavelId;
}

public sealed record PedidoDePrevia(ItemSelecionado[] Itens, string Acao, FiltrosDoLote Filtros,
    Guid? ResponsavelId = null, string? Nome = null)
{
    public const string Atribuir = "atribuir";
    public const string Ocultar = "ocultar";
    public const string Mostrar = "mostrar";

    public EscolhaDeResponsavel Escolha => new(0, ResponsavelId, Nome);

    public (string Campo, string Motivo)? Recusar()
    {
        if (Itens is not { Length: > 0 } || Itens.Any(item => item?.Estado is null || item.Id == Guid.Empty) ||
            Itens.Select(item => item.Id).Distinct().Count() != Itens.Length)
            return ("itens", "Informe lançamentos distintos da lista.");
        if (Filtros is null) return ("filtros", "Informe os filtros da lista.");
        return MesesDaFatura.Recusar(Filtros.Mes) ?? CriteriosDaRevisao.Recusar(Filtros.Categoria, Filtros.Origem, Filtros.ResponsavelId)
            ?? (Acao switch
            {
                Atribuir => AtribuirCompra.Recusar(Escolha),
                Ocultar or Mostrar when ResponsavelId is null && Nome is null => null,
                _ => ("acao", "Escolha uma ação da lista."),
            });
    }
}

public sealed record AlvoDoLote(Guid Id, DateOnly Data, string? Mes, long Centavos, int Versao, int VersaoTipo,
    EstadoDaParcela Estado, Guid? RecorrenciaId, bool OcultaDoTotal);
public sealed record ProximosDoLote(Guid Id, EstadoDaParcela Estado, string Frequencia, string? UltimoMes, int Versao);
public sealed record PlanoDoLote(AlvoDoLote[] Alvos, ProximosDoLote[] Proximos, bool ExigeConfirmacao, string Acao = PedidoDePrevia.Atribuir);
public sealed record OpcaoDoLote(string Referencia, AlvoDoLote[] Alvos, int Recorrencias);
public sealed record PreviaDoLote(OpcaoDoLote NesteMes, OpcaoDoLote? Completa, bool ExigeConfirmacao, string? MotivoDoAlcance);
public sealed record ConfirmacaoDoLote(Guid OperacaoId, string Referencia, bool Confirmada);
public sealed record DesfazimentoDoLote(string? Comprovante = null);
public sealed record PreviaProtegida(Guid Conta, PedidoDePrevia Pedido, bool Completa, PlanoDoLote Plano);

/// <summary>Usa as mesmas ocorrências filtradas da revisão para validar a seleção e planejar cada alcance.</summary>
public static class SelecionarLancamentos
{
    public static EstadoNaSelecao? Exibir(Ocorrencia item, int versao) =>
        item is { Sugestao: false, MotivoPendente: null } && item.Cobranca.Natureza != Natureza.Pagamento
            ? new(versao, item.Classificacao.Versao, item.Cobranca.Centavos, AtribuirCompra.Aceita(item), item.OcultaDoTotal) : null;

    public static RespostaDeParcelas<PlanoDoLote> Planejar(QuemEdita quem, LeituraPersistida leitura, PedidoDePrevia pedido,
        bool completa, bool atualizando)
    {
        var ocorrencias = leitura.Cobrancas.ToDictionary(item => item.Id);
        if (!quem.EhAdm && (!quem.Alcanca(pedido.Filtros.AbaDe(quem)) || pedido.Itens.Any(item =>
            !ocorrencias.TryGetValue(item.Id, out var ocorrencia) || !AlcanceDaEdicao.Alcanca(quem, leitura, ocorrencia))))
            return RespostaDeParcelas<PlanoDoLote>.NaoEncontrada;
        if (atualizando) return Conflito("Espere a atualização do banco terminar.");
        var fatura = pedido.Filtros.Consultar(quem, leitura).Fatura;
        LancamentoExibido[] exibidas = fatura is null ? [] : [.. fatura.Cartoes.SelectMany(cartao => cartao.Lancamentos),
            .. fatura.PixEOutros?.Lancamentos ?? []];
        var linhas = exibidas.SelectMany(linha => linha.Itens ?? [linha])
            .Where(linha => linha.Selecao is not null).ToDictionary(linha => linha.Id);
        var alvos = new Dictionary<Guid, Ocorrencia>();
        foreach (var item in pedido.Itens)
        {
            if (!linhas.TryGetValue(item.Id, out var linha) || linha.Selecao != item.Estado || !Aceita(pedido.Acao, item.Estado))
                return Conflito("Um lançamento mudou ou saiu da lista. Confira a seleção e tente de novo.");
            alvos.Add(item.Id, ocorrencias[item.Id]);
        }
        if (exibidas.Any(linha => EstaPelaMetade(linha, pedido.Acao, alvos)))
            return Conflito("Uma compra com estorno precisa ser selecionada inteira. Confira a seleção e tente de novo.");
        if (pedido.Acao != PedidoDePrevia.Atribuir)
            return new(ResultadoDaAtribuicao.Salva, new(OrdenarAlvos(leitura, alvos.Values), [], false, pedido.Acao));

        if (AtribuirCompra.Resolver(pedido.Escolha, leitura.Responsaveis) is null)
            return RespostaDeParcelas<PlanoDoLote>.NaoEncontrada;

        var selecionadas = alvos.Values.ToArray();
        // O estorno de uma parcela muda sozinho. As outras parcelas só entram pela compra.
        var parceladas = selecionadas.Where(item => AtribuirCompra.Aceita(item) && ConsultarFaturas.EParcelada(item.Cobranca)).ToArray();
        var recorrentes = selecionadas.Select(item => PixEOutros.Repeticao(leitura, item.Id)).OfType<Recorrencia>()
            .DistinctBy(item => item.Id).OrderBy(item => item.Id).ToArray();
        if (completa)
        {
            var planejadas = new HashSet<Guid>();
            foreach (var parcela in parceladas.Where(item => !planejadas.Contains(item.Id)))
            {
                var alcance = PlanoDeParcelas.AlvosEditaveis(leitura, parcela, atualizando);
                if (alcance.Motivo is { } motivo) return Conflito(motivo);
                foreach (var alvo in alcance.Itens!)
                {
                    planejadas.Add(alvo.Id);
                    alvos.TryAdd(alvo.Id, alvo);
                }
            }

            foreach (var repeticao in recorrentes)
            {
                var desde = selecionadas.Where(item => item.RecorrenciaId == repeticao.Id).Min(item => item.Cobranca.Data);
                var criados = leitura.Cobrancas.Where(item => item.RecorrenciaId == repeticao.Id && item.Cobranca.Data > desde).ToArray();
                if (!AlcanceDaEdicao.AlcancaProximos(quem, leitura, repeticao, criados.Select(item => item.Id)))
                    return Conflito(AlcanceDaEdicao.ProximosDeOutraPessoa);
                foreach (var item in criados)
                    alvos.TryAdd(item.Id, item);
            }
        }
        var alvosDoLote = OrdenarAlvos(leitura, alvos.Values);
        return new(ResultadoDaAtribuicao.Salva, new(alvosDoLote,
            completa ? recorrentes.Select(Retratar).ToArray() : [],
            parceladas.Length > 0 || recorrentes.Length > 0 || alvosDoLote.Any(item => item.Estado.Divisao is not null)));
    }

    /// <summary>A compra com estorno é uma só. O lote leva todas as parcelas e estornos dela que aceitam a ação ou nenhum.</summary>
    private static bool EstaPelaMetade(LancamentoExibido linha, string acao, Dictionary<Guid, Ocorrencia> alvos)
    {
        var itens = linha.Itens?.Where(item => item.Selecao is { } estado && Aceita(acao, estado)).ToArray() ?? [];
        return itens.Any(item => alvos.ContainsKey(item.Id)) && !itens.All(item => alvos.ContainsKey(item.Id));
    }

    private static bool Aceita(string acao, EstadoNaSelecao item) => acao switch
    {
        PedidoDePrevia.Atribuir or PedidoDePrevia.Ocultar => !item.OcultaDoTotal,
        PedidoDePrevia.Mostrar => item.OcultaDoTotal,
        _ => false,
    };

    private static AlvoDoLote[] OrdenarAlvos(LeituraPersistida leitura, IEnumerable<Ocorrencia> itens) =>
        itens.OrderBy(item => item.Id).Select(item => Retratar(leitura, item)).ToArray();

    public static AlvoDoLote Retratar(LeituraPersistida leitura, Ocorrencia item)
    {
        var atribuicao = leitura.Atribuicoes.GetValueOrDefault(item.Id, Atribuicao.Inicial);
        return new(item.Id, item.Cobranca.Data, item.Cobranca.Mes, item.Cobranca.Centavos, atribuicao.Versao,
            item.Classificacao.Versao, new(atribuicao.ResponsavelId, leitura.Divisoes.GetValueOrDefault(item.Id), atribuicao.Propria),
            item.RecorrenciaId, item.OcultaDoTotal);
    }

    public static ProximosDoLote Retratar(Recorrencia item) => new(item.Id, item.Proximos, item.Frequencia, item.UltimoMes, item.VersaoDosProximos);

    private static RespostaDeParcelas<PlanoDoLote> Conflito(string motivo) => RespostaDeParcelas<PlanoDoLote>.Conflito(motivo);
}
