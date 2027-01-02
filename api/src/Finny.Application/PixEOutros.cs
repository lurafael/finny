using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// Um gasto fora do cartão, como a tela o enviou. A tela cria o <c>Id</c> ao abrir a janela, para uma repetição do
/// pedido ser reconhecida. <c>Frequencia</c> só vem no recorrente.
/// </summary>
public sealed record CadastroDeGasto(
    [property: JsonRequired] Guid Id, [property: JsonRequired] string Tipo, [property: JsonRequired] string Descricao,
    [property: JsonRequired] long ValorCentavos, [property: JsonRequired] DateOnly Data, [property: JsonRequired] Guid ResponsavelId,
    string? Frequencia = null);

/// <summary>O desfecho do cadastro. <c>Recusa</c> traz o campo e o motivo quando o gasto é inválido.</summary>
public sealed record GravacaoDoGasto(ResultadoDaAtribuicao Resultado, (string Campo, string Motivo)? Recusa = null,
    MarcasDaEdicao? Marcas = null);

/// <summary>
/// Os gastos do mês da tela que cabem à visão: todos na Geral e, na aba de uma pessoa, aqueles em que ela tem parte.
/// <c>Total</c> soma o que cabe à visão, e a linha mostra o valor inteiro do gasto.
/// </summary>
public sealed record PixEOutrosExibido(
    string Mes, string MesExibicao, ValorExibido Total, ValorExibido TotalVisivel,
    int QuantidadeTotal, int QuantidadeVisivel, IReadOnlyList<LancamentoExibido> Lancamentos);

/// <summary>
/// Os gastos que a ADM cadastra fora do cartão. Cada um aparece na tela que leva o nome do mês da própria data, mesmo que as
/// faturas dela já tenham fechado, e nunca entra no total da fatura.
/// </summary>
public static class PixEOutros
{
    private const int TamanhoDaDescricao = 100;
    private const long ValorMaximoEmCentavos = 99_999_999;

    /// <summary>O dia de hoje em São Paulo.</summary>
    public static DateOnly Hoje(TimeProvider relogio) =>
        DateOnly.FromDateTime(relogio.GetUtcNow().ToOffset(Exibicao.HorarioDeSaoPaulo).DateTime);

    /// <summary>O campo e o motivo da recusa ou nulo quando o gasto pode ser gravado.</summary>
    public static (string Campo, string Motivo)? Recusar(CadastroDeGasto gasto, DateOnly hoje) =>
        gasto.Id == Guid.Empty ? ("id", "Informe a identificação do gasto.")
        : gasto.Tipo is not (ClassificacaoDaCompra.CompraDoMes or ClassificacaoDaCompra.Recorrente) ? ("tipo", "Escolha um tipo da lista.")
        : EhRecorrente(gasto) && gasto.Frequencia is not (Recorrencia.TodoMes or Recorrencia.TodoAno) ? ("frequencia", "Escolha Todo mês ou Todo ano.")
        : !EhRecorrente(gasto) && gasto.Frequencia is not null ? ("frequencia", "Só um gasto recorrente tem frequência.")
        : gasto.Descricao.Any(char.IsControl) ? ("descricao", "Use só letras, números e sinais na descrição.")
        : Aparar(gasto.Descricao).Length == 0 ? ("descricao", "Digite uma descrição.")
        : Aparar(gasto.Descricao).Length > TamanhoDaDescricao ? ("descricao", $"Use até {TamanhoDaDescricao} caracteres.")
        : gasto.ValorCentavos <= 0 ? ("valorCentavos", "Informe um valor maior que zero.")
        : gasto.ValorCentavos > ValorMaximoEmCentavos ? ("valorCentavos", "Informe um valor de até R$ 999.999,99.")
        : gasto.Data < hoje.AddYears(-1) || gasto.Data > hoje.AddYears(1) ? ("data", "Informe uma data até um ano antes ou depois de hoje.")
        : EhRecorrente(gasto) && gasto.Data < PrimeiraDataDoRecorrente(hoje) ? ("data", "Informe uma data a partir do mês passado.")
        : null;

    /// <summary>O mês passado também vale: a tela inicial continua nele até a fatura ser paga.</summary>
    private static DateOnly PrimeiraDataDoRecorrente(DateOnly hoje) => new DateOnly(hoje.Year, hoje.Month, 1).AddMonths(-1);

    public static bool EhRecorrente(CadastroDeGasto gasto) => gasto.Tipo == ClassificacaoDaCompra.Recorrente;

    public static string Aparar(string descricao) => descricao.Trim();

    /// <summary>
    /// O pedido é o mesmo que criou o gasto. O responsável, o tipo e a frequência só são comparados enquanto ninguém os editou,
    /// porque a edição não desfaz o cadastro.
    /// </summary>
    public static bool EhOMesmo(LeituraPersistida leitura, Ocorrencia gravado, CadastroDeGasto pedido)
    {
        var atribuicao = leitura.Atribuicoes.GetValueOrDefault(gravado.Id, Atribuicao.Inicial);
        return gravado.ForaDoCartao && gravado.Cobranca.Descricao == Aparar(pedido.Descricao) &&
            gravado.Cobranca.Centavos == pedido.ValorCentavos && gravado.Cobranca.Data == pedido.Data &&
            (atribuicao.Versao > VersaoDoCadastro || atribuicao.ResponsavelId == pedido.ResponsavelId) &&
            (gravado.Classificacao.Versao > VersaoDoCadastro || (gravado.Classificacao.Tipo == pedido.Tipo &&
                RecorrenciaDe(leitura, gravado)?.Frequencia == pedido.Frequencia));
    }

    /// <summary>O cadastro já grava o responsável e o tipo. Uma versão maior indica que a ADM os editou depois.</summary>
    public const int VersaoDoCadastro = 1;

    /// <summary>A recorrência que gerou o lançamento, mesmo encerrada.</summary>
    private static Recorrencia? RecorrenciaDe(LeituraPersistida leitura, Ocorrencia? item) =>
        item?.RecorrenciaId is { } id ? leitura.Recorrencias.GetValueOrDefault(id) : null;

    /// <summary>A recorrência de um gasto que ainda se repete. Nulo nos outros lançamentos.</summary>
    public static Recorrencia? Repeticao(LeituraPersistida leitura, Guid lancamento) =>
        RecorrenciaDe(leitura, leitura.Cobrancas.FirstOrDefault(item => item.Id == lancamento)) is { Repete: true } repeticao ? repeticao : null;

    /// <summary>
    /// A recorrência que a ADM parou neste gasto, ao trocar o tipo dele para Compra do mês. Ela pode voltar enquanto o mês
    /// do gasto puder ser aberto.
    /// </summary>
    public static Recorrencia? RepeticaoParada(LeituraPersistida leitura, Guid lancamento) =>
        leitura.Cobrancas.FirstOrDefault(item => item.Id == lancamento) is { } gasto && RecorrenciaDe(leitura, gasto) is { } parada &&
        parada.UltimoMes == Recorrencia.MesDe(gasto.Cobranca.Data) ? parada : null;

    /// <summary>Os meses de cada recorrência, até dezembro do ano atual, que ainda não têm lançamento.</summary>
    public static IEnumerable<(Recorrencia Recorrencia, DateOnly Data)> RepeticoesQueFaltam(LeituraPersistida leitura) =>
        leitura.Recorrencias.Values.SelectMany(item => item.Faltam(leitura.Hoje), (item, data) => (item, data));

    /// <summary>Os gastos com data no mês da tela, que se chama <b>Dezembro</b> quando as faturas vencem em janeiro.</summary>
    public static IEnumerable<Ocorrencia> DoMes(LeituraPersistida leitura, string? mes)
    {
        var doGasto = MesDosGastos(leitura, mes);
        return leitura.Cobrancas.Where(item => item.ForaDoCartao && Recorrencia.MesDe(item.Cobranca.Data) == doGasto);
    }

    /// <summary>O gasto está em um mês que a tela abre.</summary>
    public static bool PodeAbrir(LeituraPersistida leitura, Ocorrencia gasto)
    {
        var mes = Recorrencia.MesDe(gasto.Cobranca.Data);
        return MesesDaFatura.Inicial(leitura) is null ? mes == MesDosGastos(leitura, null)
            : MesesDaFatura.PodeAbrir(leitura, MesDaFatura.Somar(mes, 1));
    }

    /// <summary>O mês das datas, um antes do vencimento. Sem nenhuma fatura lida, a tela não tem mês, e vale o de hoje.</summary>
    private static string MesDosGastos(LeituraPersistida leitura, string? mes) =>
        mes is null ? Recorrencia.MesDe(leitura.Hoje) : MesDaFatura.Somar(mes, -1);

    /// <summary>Os gastos do mês que cabem à visão, antes da busca. O filtro de cartões não entra aqui.</summary>
    internal static LinhaDaRevisao[] Linhas(LeituraPersistida leitura, string? mes, Guid? aba, DistribuicaoPorResponsavel distribuicao)
    {
        return ListaPorBanco.OrdenarLinhas(DoMes(leitura, mes).Where(item => aba is null || TemParte(item)).Select(item => new LinhaDaRevisao(
            ConsultarFaturas.ExibirLancamento(item, distribuicao) with
                { Dia = item.Cobranca.Data, Repeticao = Repeticao(leitura, item.Id)?.Frequencia }, [item], item.Cobranca.Data)
            { ParteNaAba = distribuicao.ParteDe(aba) }));

        bool TemParte(Ocorrencia item) => distribuicao.Partes(item).Any(parte => parte.Responsavel.Id == aba);
    }

    /// <summary>O que a visão mostra ou nulo quando o mês não tem gasto de ninguém.</summary>
    internal static PixEOutrosExibido? Projetar(LeituraPersistida leitura, string? mes, Guid? aba, IReadOnlyList<LinhaDaRevisao> linhas,
        CriteriosDaRevisao criterios, DistribuicaoPorResponsavel distribuicao)
    {
        if (!DoMes(leitura, mes).Any()) return null;
        var visiveis = linhas.Where(linha => linha.Correspondentes(criterios).Length > 0).ToArray();
        var doGasto = MesDosGastos(leitura, mes);
        return new(doGasto, MesesDaFatura.Escrever(doGasto, "MMMM"),
            Exibicao.Dinheiro(Somar(linhas, aba, distribuicao)), Exibicao.Dinheiro(Somar(visiveis, aba, distribuicao)), linhas.Count, visiveis.Length, [.. visiveis.Select(linha => linha.Exibir(criterios))]);
    }

    /// <summary>Os centavos que cabem à visão nas linhas informadas.</summary>
    internal static decimal Somar(IEnumerable<LinhaDaRevisao> linhas, Guid? aba, DistribuicaoPorResponsavel distribuicao) =>
        linhas.SelectMany(linha => linha.Itens).SelectMany(distribuicao.PartesNoTotal)
            .Where(parte => aba is null || parte.Responsavel.Id == aba).Sum(parte => (decimal)parte.Centavos);
}
