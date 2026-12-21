using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

public sealed record EscolhaDeResponsavel([property: JsonRequired] int Versao, Guid? ResponsavelId);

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

    public static bool EstaNoRecorte(LeituraPersistida leitura, Guid lancamento) =>
        ConsultarFaturas.LancamentosDoRecorte(leitura).Any(item => item.Id == lancamento && Aceita(item));
}
