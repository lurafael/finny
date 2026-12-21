using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

/// <summary>Um responsável já disponível ou o nome de um novo, com a versão da edição que a ADM estava vendo.</summary>
public sealed record EscolhaDeResponsavel(
    [property: JsonRequired] int Versao, Guid? ResponsavelId = null, string? Nome = null);

public enum ResultadoDaAtribuicao { Salva, NaoEncontrada, Conflito }

/// <summary>A edição da ADM sobre uma ocorrência. A versão zero indica que ela nunca foi editada.</summary>
public sealed record Atribuicao(Guid ResponsavelId, int Versao)
{
    public static readonly Atribuicao Inicial = new(Responsavel.Voce.Id, 0);
}

public static class AtribuirCompra
{
    /// <summary>Só uma compra do banco com valor positivo recebe atribuição própria.</summary>
    public static bool Aceita(Ocorrencia item) =>
        item is { Manual: false, Sugestao: false, MotivoPendente: null, Cobranca: { Natureza: Natureza.Compra, Centavos: > 0 } };

    /// <summary>O campo e o motivo da recusa ou nulo quando a escolha pode ser gravada.</summary>
    public static (string Campo, string Motivo)? Recusar(EscolhaDeResponsavel escolha)
    {
        if (escolha.ResponsavelId is null == escolha.Nome is null)
            return ("responsavelId", "Informe um responsável ou um nome.");
        return escolha.Nome is { } nome && Responsavel.RecusarNome(nome) is { } motivo ? ("nome", motivo) : null;
    }

    /// <summary>Encontra o responsável escolhido. Um nome sem cadastro gera um responsável ainda não gravado.</summary>
    public static Responsavel? Resolver(EscolhaDeResponsavel escolha, IReadOnlyList<Responsavel> cadastrados) =>
        escolha.Nome is { } nome
            ? cadastrados.FirstOrDefault(item => Responsavel.Chave(item.Nome) == Responsavel.Chave(nome))
                ?? new(Guid.NewGuid(), Responsavel.Aparar(nome))
            : cadastrados.Append(Responsavel.Voce).FirstOrDefault(item => item.Id == escolha.ResponsavelId);

    public static bool EstaNoRecorte(LeituraPersistida leitura, Guid lancamento) =>
        ConsultarFaturas.LancamentosDoRecorte(leitura).Any(item => item.Id == lancamento && Aceita(item));
}
