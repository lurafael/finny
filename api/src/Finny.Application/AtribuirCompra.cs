using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// Um responsável já disponível ou o nome de um novo, com a versão da edição que a ADM estava vendo. O alcance é
/// obrigatório no gasto que se repete.
/// </summary>
public sealed record EscolhaDeResponsavel(
    [property: JsonRequired] int Versao, Guid? ResponsavelId = null, string? Nome = null, string? Alcance = null);

/// <summary><c>FaltaAlcance</c> só acontece no gasto que se repete.</summary>
public enum ResultadoDaAtribuicao { Salva, NaoEncontrada, Conflito, FaltaAlcance }

/// <summary>
/// A edição da ADM sobre uma ocorrência. A versão zero indica que ela nunca foi editada. <c>Propria</c> indica que a ADM
/// escolheu a pessoa de um estorno ou encargo. Sem ela, vale a regra de <see cref="DistribuicaoPorResponsavel"/>.
/// </summary>
public sealed record Atribuicao(Guid ResponsavelId, int Versao, [property: JsonIgnore] bool Propria = false)
{
    public static readonly Atribuicao Inicial = new(Responsavel.Voce.Id, 0);
}

public static class AtribuirCompra
{
    /// <summary>Uma compra do banco com valor positivo ou um gasto fora do cartão. O ajuste de estorno é manual e fica de fora.</summary>
    public static bool Aceita(Ocorrencia item) => (item.ForaDoCartao || !item.Manual) &&
        item is { Sugestao: false, MotivoPendente: null, Cobranca: { Natureza: Natureza.Compra, Centavos: > 0 } };

    /// <summary>O campo e o motivo da recusa ou nulo quando a escolha pode ser gravada.</summary>
    public static (string Campo, string Motivo)? Recusar(EscolhaDeResponsavel escolha)
    {
        if (escolha.ResponsavelId is null == escolha.Nome is null)
            return ("responsavelId", "Informe um responsável ou um nome.");
        return escolha.Nome is { } nome && Responsavel.RecusarNome(nome) is { } motivo ? ("nome", motivo) : AlcanceDoGasto.Recusar(escolha.Alcance);
    }

    /// <summary>Encontra o responsável escolhido. Um nome sem cadastro gera um responsável ainda não gravado.</summary>
    public static Responsavel? Resolver(EscolhaDeResponsavel escolha, IReadOnlyList<Responsavel> cadastrados) =>
        escolha.Nome is { } nome
            ? cadastrados.FirstOrDefault(item => Responsavel.Chave(item.Nome) == Responsavel.Chave(nome))
                ?? new(Guid.NewGuid(), Responsavel.Aparar(nome))
            : cadastrados.Append(Responsavel.Voce).FirstOrDefault(item => item.Id == escolha.ResponsavelId);

    /// <summary>A compra está na fatura em aberto, ou o gasto é do mês atual.</summary>
    public static bool EstaNoRecorte(LeituraPersistida leitura, Guid lancamento) =>
        ConsultarFaturas.LancamentosDoRecorte(leitura).Concat(PixEOutros.DoMes(leitura)).Any(item => item.Id == lancamento && Aceita(item));
}
