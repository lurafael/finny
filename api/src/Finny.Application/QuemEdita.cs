using Finny.Domain;

namespace Finny.Application;

/// <summary>
/// De quem é a edição e até onde ela pode ir. Sem <c>Alcancados</c>, é a ADM, que edita tudo. A convidada edita só o que é
/// das pessoas liberadas para ela, e a resposta traz a <c>Aba</c> em que ela está.
/// </summary>
public sealed record QuemEdita(ContaId Conta, IReadOnlyList<Responsavel>? Alcancados = null, Guid? Aba = null,
    ComprovanteDoDesfazer? Comprovante = null)
{
    public bool EhAdm => Alcancados is null;

    public bool Alcanca(Guid? responsavel) => Alcancados is not { } pessoas || pessoas.Any(pessoa => pessoa.Id == responsavel);

    /// <summary>A pessoa tem o valor inteiro ou uma das partes.</summary>
    public bool TemParte(EstadoDaParcela estado) => estado.Divisao is { } divisao
        ? Alcanca(divisao.PrimeiroResponsavelId) || Alcanca(divisao.SegundoResponsavelId) : Alcanca(estado.ResponsavelId);
}

/// <summary>O que foi gravado e pode ser desfeito com um <see cref="ComprovanteDoDesfazer"/>.</summary>
public enum EdicaoComDesfazer { Atribuicao, Divisao, FimDaDivisao, Cadastro, Lote }

public sealed record MarcaDoGasto(Guid Id, int Versao, int VersaoTipo);
public sealed record MarcaDaRepeticao(Guid Id, int Versao);
/// <summary>Os lançamentos e as repetições que uma gravação mudou, com as versões que ela deixou.</summary>
public sealed record MarcasDaEdicao(MarcaDoGasto[] Gastos, MarcaDaRepeticao[] Repeticoes);

/// <summary>
/// Permite à convidada desfazer a edição que tirou um gasto do alcance dela. <c>Id</c> é o do lançamento editado ou o da
/// operação do lote. Ele deixa de valer quando qualquer versão muda, inclusive pelo próprio desfazimento.
/// </summary>
public sealed record ComprovanteDoDesfazer(EdicaoComDesfazer Edicao, Guid Id, MarcasDaEdicao Marcas);

/// <summary><c>PorComprovante</c> autoriza só voltar ao que era. <c>Mudou</c> indica que o gasto recebeu outra edição depois.</summary>
public enum Permissao { Alcanca, PorComprovante, Mudou, Fora }

/// <summary>
/// O que a convidada pode editar: tudo que está nos cartões dela e os gastos de Pix e outros em que ela tem parte. A parte
/// dela no cartão de outra pessoa é só para consulta.
/// </summary>
public static class AlcanceDaEdicao
{
    public const string ProximosDeOutraPessoa = "Os próximos meses são de outra pessoa.";

    public static Permissao Conferir(QuemEdita quem, LeituraPersistida leitura, Guid lancamento, params EdicaoComDesfazer[] desfaz) =>
        Conferir(quem, leitura, Encontrar(leitura, lancamento), lancamento, desfaz);

    /// <summary>Recebe a ocorrência quando ela pode não estar na leitura, como um gasto removido.</summary>
    public static Permissao Conferir(
        QuemEdita quem, LeituraPersistida leitura, Ocorrencia? item, Guid lancamento, params EdicaoComDesfazer[] desfaz) =>
        quem.EhAdm || (item is not null && Alcanca(quem, leitura, item)) ? Permissao.Alcanca : ConferirComprovante(quem, leitura, lancamento, desfaz);

    public static bool Alcanca(QuemEdita quem, LeituraPersistida leitura, Ocorrencia item) => quem.EhAdm || (item.ForaDoCartao
        ? TemParte(quem, leitura, item.Id) : quem.Alcanca(leitura.Vinculos.GetValueOrDefault(ChaveDoCartao.De(item.Cobranca))?.ResponsavelId));

    /// <summary>A repetição e todos os meses que a edição mudaria junto têm parte da pessoa.</summary>
    public static bool AlcancaProximos(QuemEdita quem, LeituraPersistida leitura, Recorrencia repeticao, IEnumerable<Guid> criados) =>
        quem.EhAdm || (quem.TemParte(repeticao.Proximos) && criados.All(id => TemParte(quem, leitura, id)));

    /// <summary>O comprovante só vale para a edição dele, e enquanto tudo que ela gravou continua igual.</summary>
    public static Permissao ConferirComprovante(QuemEdita quem, LeituraPersistida leitura, Guid id, params EdicaoComDesfazer[] desfaz)
    {
        if (quem.Comprovante is not { } comprovante || comprovante.Id != id || !desfaz.Contains(comprovante.Edicao)) return Permissao.Fora;
        var atuais = leitura.Cobrancas.ToDictionary(item => item.Id);
        var iguais = comprovante.Marcas.Gastos.All(marca => atuais.TryGetValue(marca.Id, out var item) &&
                item.Classificacao.Versao == marca.VersaoTipo &&
                leitura.Atribuicoes.GetValueOrDefault(marca.Id, Atribuicao.Inicial).Versao == marca.Versao) &&
            comprovante.Marcas.Repeticoes.All(marca => leitura.Recorrencias.GetValueOrDefault(marca.Id)?.VersaoDosProximos == marca.Versao);
        return iguais ? Permissao.PorComprovante : Permissao.Mudou;
    }

    private static bool TemParte(QuemEdita quem, LeituraPersistida leitura, Guid gasto) => quem.TemParte(new(
        leitura.Atribuicoes.GetValueOrDefault(gasto, Atribuicao.Inicial).ResponsavelId, leitura.Divisoes.GetValueOrDefault(gasto)));

    /// <summary>Um estorno a confirmar ainda não está gravado. Ele vem da compra a que pertence.</summary>
    private static Ocorrencia? Encontrar(LeituraPersistida leitura, Guid id) => leitura.Cobrancas.FirstOrDefault(item => item.Id == id) ??
        LancamentosEditaveis.ComprasComSugestao(leitura).SelectMany(compra => compra.Itens).FirstOrDefault(item => item.Id == id);
}
