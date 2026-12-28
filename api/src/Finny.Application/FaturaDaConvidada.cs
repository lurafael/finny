using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// A fatura de uma conta que não é a ADM. Ela parte da aba de um responsável liberado e tira o que essa aba ainda traz de
/// outras pessoas. Pedir o que está fora do alcance dá o mesmo resultado de pedir o que não existe.
/// </summary>
public static class FaturaDaConvidada
{
    /// <summary>A aba existe, mas a pessoa não tem cartão no mês. A resposta traz só o mês e as abas.</summary>
    public const string SemCartoesNoMes = "semCartoesNoMes";

    /// <summary>Como a ADM aparece para as outras contas, que a leriam como elas mesmas em Você (AD-104).</summary>
    private const string NomeDaAdm = "Lucas";

    public static string NomeDe(Responsavel responsavel) => responsavel.Id == Responsavel.Voce.Id ? NomeDaAdm : responsavel.Nome;

    /// <summary>
    /// Digitar o nome com que a ADM aparece escolhe a ADM. Sem isto, <c>Lucas</c> viraria uma pessoa nova, porque no cadastro
    /// ela é Você.
    /// </summary>
    public static bool EhNomeDaAdm(string? nome) => nome is not null && Responsavel.Chave(nome) == Responsavel.Chave(NomeDaAdm);

    /// <summary>A aba pedida ou, sem pedido, a primeira liberada. A convidada nunca recebe a Geral.</summary>
    public static Guid Aba(IReadOnlyList<Responsavel> alcancados, Guid? pedida) => pedida ?? alcancados[0].Id;

    public static ConsultaDoRecorte Projetar(
        LeituraPersistida? leitura, IReadOnlyList<Responsavel> alcancados, RecorteDaFatura recorte, CriteriosDaRevisao criterios)
    {
        var aba = Aba(alcancados, recorte.Responsavel);
        if (alcancados.All(item => item.Id != aba)) return new(ResultadoDoRecorte.AbaIndisponivel);
        var nomes = new NomesParaConvidada(leitura);
        var consulta = ConsultarFaturas.Projetar(leitura, recorte with { Responsavel = aba }, criterios);
        return consulta.Resultado switch
        {
            ResultadoDoRecorte.Encontrado => consulta with { Fatura = Recortar(consulta.Fatura!, alcancados, nomes) },
            ResultadoDoRecorte.AbaIndisponivel when recorte.Cartoes is null =>
                new(ResultadoDoRecorte.Encontrado, SemCartoes(leitura, recorte.Mes, aba, alcancados, nomes)),
            // Um cartão de outra pessoa não se distingue de um que não existe.
            ResultadoDoRecorte.SelecaoInvalida => new(ResultadoDoRecorte.AbaIndisponivel),
            _ => consulta,
        };
    }

    private static FaturaAberta SemCartoes(
        LeituraPersistida? leitura, string? pedido, Guid aba, IReadOnlyList<Responsavel> alcancados, NomesParaConvidada nomes)
    {
        var mes = pedido ?? (leitura is null ? null : MesesDaFatura.Inicial(leitura));
        return new(SemCartoesNoMes, mes, mes is null ? null : MesesDaFatura.Exibir(leitura!, mes, CartoesDoMes.De(leitura!, mes)),
            null, null, [], null, [], Abas: nomes.Trocar(alcancados), AbaAtiva: aba);
    }

    /// <summary>
    /// A aba já traz só os cartões, o resumo e os limites da pessoa. Totais por responsável soma o Pix de todos, e Pix e outros
    /// vem vazio quando só outras pessoas têm gasto. Os dois saem daqui.
    /// </summary>
    private static FaturaAberta Recortar(FaturaAberta fatura, IReadOnlyList<Responsavel> alcancados, NomesParaConvidada nomes) => fatura with
    {
        Abas = nomes.Trocar(alcancados),
        TotaisPorResponsavel = null,
        Responsaveis = nomes.Trocar(fatura.Responsaveis ?? []),
        Cartoes = [.. fatura.Cartoes.Select(cartao => cartao with { Dono = nomes.Trocar(cartao.Dono), Lancamentos = nomes.Trocar(cartao.Lancamentos) })],
        ResumoPessoal = fatura.ResumoPessoal is not { } resumo ? null : resumo with
        {
            Distribuicao = nomes.Trocar(resumo.Distribuicao),
            Restante = resumo.Restante is { } restante ? restante with { Pessoas = nomes.Trocar(restante.Pessoas) } : null,
        },
        PixEOutros = fatura.PixEOutros is { QuantidadeTotal: > 0 } pix ? pix with { Lancamentos = nomes.Trocar(pix.Lancamentos) } : null,
        OutrosCartoes = fatura.OutrosCartoes is not { } outros ? null : outros with
        {
            Lancamentos = [.. outros.Lancamentos.Select(parte => parte with { Responsavel = nomes.Trocar(parte.Responsavel) })],
        },
    };

    /// <summary>
    /// Os nomes como a convidada os lê: <c>Lucas</c> no lugar de Você. Os outros, e o dela mesma, não mudam.
    /// </summary>
    private sealed class NomesParaConvidada
    {
        /// <summary>De cada nome, e de cada dupla de uma compra dividida, para o texto que a convidada lê.</summary>
        private readonly Dictionary<string, string> textos = [];

        public NomesParaConvidada(LeituraPersistida? leitura)
        {
            Responsavel[] todos = [Responsavel.Voce, .. leitura?.Responsaveis ?? []];
            foreach (var pessoa in todos) textos.TryAdd(pessoa.Nome, Trocar(pessoa).Nome);
            foreach (var primeira in todos)
                foreach (var segunda in todos)
                    textos.TryAdd($"{primeira.Nome} e {segunda.Nome}", $"{Trocar(primeira).Nome} e {Trocar(segunda).Nome}");
        }

        public string? Trocar(string? texto) => texto is null ? null : textos.GetValueOrDefault(texto, texto);

        public Responsavel[] Trocar(IEnumerable<Responsavel> pessoas) => [.. pessoas.Select(Trocar)];

        public ParteExibida[] Trocar(IEnumerable<ParteExibida> partes) => [.. partes.Select(parte => parte with { Nome = Trocar(parte.Nome)! })];

        public LancamentoExibido[] Trocar(IEnumerable<LancamentoExibido> linhas) => [.. linhas.Select(linha => linha with
        {
            Responsavel = Trocar(linha.Responsavel),
            Itens = linha.Itens is { } itens ? Trocar(itens) : null,
            Divisao = linha.Divisao is { } divisao ? divisao with { Partes = Trocar(divisao.Partes) } : null,
        })];

        private static Responsavel Trocar(Responsavel pessoa) => pessoa with { Nome = NomeDe(pessoa) };
    }
}
