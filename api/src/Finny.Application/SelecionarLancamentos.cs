using Finny.Domain;

namespace Finny.Application;

public sealed record EstadoNaSelecao(int Versao, int VersaoTipo, long Centavos, bool PodeAtribuir);
public sealed record ItemSelecionado(Guid Id, EstadoNaSelecao Estado);
public sealed record FiltrosDoLote(Guid? ResponsavelId, string[]? Cartoes, string? Busca, string? Categoria, string? Origem)
{
    public ConsultaDoRecorte Consultar(LeituraPersistida leitura) => ConsultarFaturas.Projetar(leitura,
        new(ResponsavelId, Cartoes), CriteriosDaRevisao.Ler(Busca, Categoria, Origem));
}

public sealed record PedidoDePrevia(ItemSelecionado[] Itens, string Acao, FiltrosDoLote Filtros,
    Guid? ResponsavelId = null, string? Nome = null)
{
    public const string Atribuir = "atribuir";
    public EscolhaDeResponsavel Escolha => new(0, ResponsavelId, Nome);

    public (string Campo, string Motivo)? Recusar()
    {
        if (Itens is not { Length: > 0 } || Itens.Any(item => item?.Estado is null || item.Id == Guid.Empty) ||
            Itens.Select(item => item.Id).Distinct().Count() != Itens.Length)
            return ("itens", "Informe lançamentos distintos da lista.");
        if (Filtros is null) return ("filtros", "Informe os filtros da lista.");
        return CriteriosDaRevisao.Recusar(Filtros.Categoria, Filtros.Origem)
            ?? (Acao == Atribuir ? AtribuirCompra.Recusar(Escolha) : ("acao", "Escolha uma ação da lista."));
    }
}

public sealed record AlvoDoLote(Guid Id, DateOnly Data, string? Mes, long Centavos, int Versao, int VersaoTipo,
    EstadoDaParcela Estado, Guid? RecorrenciaId);
public sealed record ProximosDoLote(Guid Id, EstadoDaParcela Estado, string Frequencia, string? UltimoMes, int Versao);
public sealed record PlanoDoLote(AlvoDoLote[] Alvos, ProximosDoLote[] Proximos, bool ExigeConfirmacao);
public sealed record OpcaoDoLote(string Referencia, AlvoDoLote[] Alvos, int Recorrencias);
public sealed record PreviaDoLote(OpcaoDoLote NesteMes, OpcaoDoLote? Completa, bool ExigeConfirmacao, string? MotivoDoAlcance);
public sealed record ConfirmacaoDoLote(Guid OperacaoId, string Referencia, bool Confirmada);
public sealed record PreviaProtegida(Guid Conta, PedidoDePrevia Pedido, bool Completa, PlanoDoLote Plano);

/// <summary>Usa as mesmas ocorrências filtradas da revisão para validar a seleção e planejar cada alcance.</summary>
public static class SelecionarLancamentos
{
    public static EstadoNaSelecao? Exibir(Ocorrencia item, int versao) =>
        item is { Sugestao: false, MotivoPendente: null } && item.Cobranca.Natureza != Natureza.Pagamento
            ? new(versao, item.Classificacao.Versao, item.Cobranca.Centavos, AtribuirCompra.Aceita(item)) : null;

    public static RespostaDeParcelas<PlanoDoLote> Planejar(LeituraPersistida leitura, PedidoDePrevia pedido,
        bool completa, bool atualizando)
    {
        if (atualizando) return Conflito("Espere a atualização do banco terminar.");
        var fatura = pedido.Filtros.Consultar(leitura).Fatura;
        var linhas = fatura is null ? [] : fatura.Cartoes.SelectMany(cartao => cartao.Lancamentos)
            .Concat(fatura.PixEOutros?.Lancamentos ?? []).SelectMany(linha => linha.Itens ?? [linha])
            .Where(linha => linha.Selecao is not null).ToDictionary(linha => linha.Id);
        var ocorrencias = leitura.Cobrancas.ToDictionary(item => item.Id);
        var alvos = new Dictionary<Guid, Ocorrencia>();
        foreach (var item in pedido.Itens)
        {
            if (!linhas.TryGetValue(item.Id, out var linha) || linha.Selecao != item.Estado || !item.Estado.PodeAtribuir)
                return Conflito("Um lançamento mudou ou saiu da lista. Confira a seleção e tente de novo.");
            alvos.Add(item.Id, ocorrencias[item.Id]);
        }
        if (AtribuirCompra.Resolver(pedido.Escolha, leitura.Responsaveis) is null)
            return RespostaDeParcelas<PlanoDoLote>.NaoEncontrada;

        var selecionadas = alvos.Values.ToArray();
        var parceladas = selecionadas.Where(item => ConsultarFaturas.EParcelada(item.Cobranca)).ToArray();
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
                foreach (var item in leitura.Cobrancas.Where(item => item.RecorrenciaId == repeticao.Id && item.Cobranca.Data > desde))
                    alvos.TryAdd(item.Id, item);
            }
        }
        var alvosDoLote = alvos.Values.OrderBy(item => item.Id).Select(item => Retratar(leitura, item)).ToArray();
        return new(ResultadoDaAtribuicao.Salva, new(alvosDoLote,
            completa ? recorrentes.Select(Retratar).ToArray() : [],
            parceladas.Length > 0 || recorrentes.Length > 0 || alvosDoLote.Any(item => item.Estado.Divisao is not null)));
    }

    public static AlvoDoLote Retratar(LeituraPersistida leitura, Ocorrencia item)
    {
        var atribuicao = leitura.Atribuicoes.GetValueOrDefault(item.Id, Atribuicao.Inicial);
        return new(item.Id, item.Cobranca.Data, item.Cobranca.Mes, item.Cobranca.Centavos, atribuicao.Versao,
            item.Classificacao.Versao, new(atribuicao.ResponsavelId, leitura.Divisoes.GetValueOrDefault(item.Id)), item.RecorrenciaId);
    }

    public static ProximosDoLote Retratar(Recorrencia item) => new(item.Id, item.Proximos, item.Frequencia, item.UltimoMes, item.VersaoDosProximos);

    private static RespostaDeParcelas<PlanoDoLote> Conflito(string motivo) => RespostaDeParcelas<PlanoDoLote>.Conflito(motivo);
}
