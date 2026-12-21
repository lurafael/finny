using Finny.Domain;

namespace Finny.Application;

/// <summary>Define um único responsável para cada ocorrência, sem mudar o valor nem o cartão dela.</summary>
public sealed class DistribuicaoPorResponsavel(LeituraPersistida leitura)
{
    private readonly Dictionary<Guid, Responsavel> responsaveis = leitura.Responsaveis.ToDictionary(item => item.Id);

    public Atribuicao Atribuicao(Ocorrencia item) =>
        leitura.Atribuicoes.GetValueOrDefault(item.Id, Application.Atribuicao.Inicial);

    public Responsavel De(Ocorrencia item) => item.Cobranca.Natureza == Natureza.Compra
        ? responsaveis.GetValueOrDefault(Atribuicao(item).ResponsavelId, Responsavel.Voce)
        : Responsavel.Voce;
}
