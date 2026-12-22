using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>O tipo escolhido pela ADM para uma compra avulsa ou um gasto fora do cartão. A versão zero indica que ela nunca foi classificada.</summary>
public sealed record ClassificacaoDaCompra(string Tipo, int Versao)
{
    public const string CompraDoMes = "compra-do-mes";
    public const string Recorrente = "recorrente";

    public static readonly ClassificacaoDaCompra Inicial = new(CompraDoMes, 0);
}

/// <summary>O tipo pretendido, com a versão que a ADM estava vendo.</summary>
public sealed record EscolhaDeTipo([property: JsonRequired] string Tipo, [property: JsonRequired] int VersaoEsperada);
public sealed record TipoConfirmado(string Tipo, int Versao);
public sealed record GravacaoDoTipo(ResultadoDaAtribuicao Resultado, TipoConfirmado? Confirmado = null);

/// <summary>
/// A escolha entre Compra do mês e Recorrente. Ela vale para uma ocorrência e não muda valor, responsável nem o dado do
/// banco. No gasto fora do cartão, também liga ou para a repetição dos próximos meses.
/// </summary>
public static class ClassificarCompra
{
    /// <summary>A compra avulsa do banco e o gasto fora do cartão. O banco pode informá-la como 1/1, mas um número sem total ainda é parcela.</summary>
    public static bool Aceita(Ocorrencia item) => AtribuirCompra.Aceita(item) && !ConsultarFaturas.EParcelada(item.Cobranca);

    /// <summary>A escolha guardada só vale enquanto a compra é elegível. Se o banco a transformar em parcela, prevalece o banco.</summary>
    public static bool EhRecorrente(Ocorrencia item) => Aceita(item) && item.Classificacao.Tipo == ClassificacaoDaCompra.Recorrente;

    /// <summary>O campo e o motivo da recusa ou nulo quando a escolha pode ser gravada.</summary>
    public static (string Campo, string Motivo)? Recusar(EscolhaDeTipo escolha) =>
        escolha.Tipo is not (ClassificacaoDaCompra.CompraDoMes or ClassificacaoDaCompra.Recorrente) ? ("tipo", "Escolha Compra do mês ou Recorrente.")
        : escolha.VersaoEsperada < 0 ? ("versaoEsperada", "Informe a versão exibida.")
        : null;

    /// <summary>A compra elegível da fatura em aberto ou o gasto do mês atual, na versão esperada. Nulo quando ela mudou ou não pode ser editada.</summary>
    public static Ocorrencia? Encontrar(LeituraPersistida leitura, Guid lancamento, int versaoEsperada) =>
        ConsultarFaturas.LancamentosDoRecorte(leitura).Concat(PixEOutros.DoMes(leitura)).FirstOrDefault(item =>
            item.Id == lancamento && Aceita(item) && item.Classificacao.Versao == versaoEsperada);
}
