using System.Text.Json.Serialization;
using Finny.Domain;

namespace Finny.Application;

public sealed record PedidoDeResponsavel([property: JsonRequired] string Nome);

/// <summary>O responsável só vem quando o cadastro foi salvo. O conflito indica um nome que já existe.</summary>
public sealed record GravacaoDoResponsavel(ResultadoDaAtribuicao Resultado, Responsavel? Responsavel = null);

public interface ICadastroDeResponsaveis
{
    /// <summary>Grava uma pessoa sem atribuir nada a ela. O nome já passou por <see cref="Responsavel.RecusarNome"/>.</summary>
    Task<GravacaoDoResponsavel> CadastrarAsync(ContaId conta, string nome, CancellationToken cancelamento);
}

public static class CadastrarResponsavel
{
    /// <summary>
    /// Neste cadastro, a falta de um acento ou uma maiúscula não cria outra pessoa, como na busca do menu de responsável.
    /// </summary>
    public static bool JaExiste(string nome, IEnumerable<string> cadastrados) => cadastrados.Append(Responsavel.Voce.Nome)
        .Any(existente => TextoBancario.Normalizar(existente) == TextoBancario.Normalizar(nome));
}
