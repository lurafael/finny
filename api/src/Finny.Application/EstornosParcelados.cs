using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Finny.Domain;

namespace Finny.Application;

public static class EstornosParcelados
{
    public sealed record Chave(string Conexao, string Credito, string Final, string Mes, string Loja,
        DateOnly DataCompra, int TotalParcelas, decimal Valor);

    /// <summary>Uma linha avulsa ou, quando há compra e estorno da mesma parcela, a compra inteira.</summary>
    public sealed record Bloco(IReadOnlyList<Ocorrencia> Itens, bool Agrupado = false)
    {
        public bool Pendente => Itens.Any(item => item.Sugestao);
        public IEnumerable<Ocorrencia> Contabilizados => Itens.Where(item => !item.Sugestao);
    }

    public static Chave? Identificar(CobrancaBancaria cobranca)
    {
        if (cobranca is not { Final: not null, Mes: not null, DataCompra: { } data,
            Parcela: > 0, TotalParcelas: > 1 and int total } || cobranca.Parcela > total ||
            cobranca is not ({ Natureza: Natureza.Compra, Centavos: > 0 } or { Natureza: Natureza.Estorno, Centavos: < 0 }))
            return null;

        var loja = Loja(cobranca);
        return loja.Length == 0 ? null : new(cobranca.Conexao, cobranca.Credito, cobranca.Final, cobranca.Mes,
            loja, data, total, Math.Abs((decimal)cobranca.Centavos));
    }

    /// <summary>A loja normalizada, sem o prefixo de estorno nem o número da parcela.</summary>
    public static string Loja(CobrancaBancaria cobranca)
    {
        var texto = Regex.Replace(TextoBancario.Normalizar(cobranca.DescricaoOrigem ?? cobranca.Descricao), @"^EST PCJ\s+|^ESTORNO\s+(?:DE\s+)?", "");
        return SemParcela(texto, cobranca);
    }

    /// <summary>O nome da compra como o banco escreve, sem o número da parcela.</summary>
    public static string NomeSemParcela(CobrancaBancaria cobranca) =>
        SemParcela(cobranca.Descricao.Trim(), cobranca) is { Length: > 0 } nome ? nome : cobranca.Descricao;

    private static string SemParcela(string texto, CobrancaBancaria cobranca)
    {
        var loja = Regex.Replace(texto, @"\s+-?\d+/\d+$", "");
        return loja == texto ? SemNumeroGrudado(loja, cobranca) : loja;
    }

    /// <summary>
    /// Alguns bancos escrevem o número sem espaço, como em <c>RAF01/12</c>. Só sai o número que a cobrança informa, porque
    /// os outros dígitos são do nome.
    /// </summary>
    private static string SemNumeroGrudado(string loja, CobrancaBancaria cobranca)
    {
        if (cobranca is not { Parcela: { } parcela, TotalParcelas: { } total }) return loja;
        string[] formas = [$"{parcela:D2}/{total:D2}", $"{parcela:D2}/{total}", $"{parcela}/{total:D2}", $"{parcela}/{total}"];
        return formas.FirstOrDefault(forma => loja.EndsWith(forma, StringComparison.Ordinal)) is { } numero
            ? loja[..^numero.Length].TrimEnd('-', ' ') : loja;
    }

    public static IEnumerable<Bloco> Organizar(IReadOnlyList<Ocorrencia> itens)
    {
        var grupos = itens.Select(item => (Item: item, Chave: Identificar(item.Cobranca)))
            .Where(linha => linha.Chave is not null)
            .GroupBy(linha => linha.Chave!, linha => linha.Item)
            .Where(grupo => grupo.Any(item => item.Cobranca.Natureza == Natureza.Compra) &&
                grupo.Any(item => item.Cobranca.Natureza == Natureza.Estorno) &&
                grupo.GroupBy(item => (item.Cobranca.Natureza, item.Cobranca.Parcela)).All(parcela => parcela.Count() == 1))
            .ToDictionary(grupo => grupo.First(item => item.Cobranca.Natureza == Natureza.Compra).Id);
        var agrupados = grupos.Values.SelectMany(grupo => grupo).Select(item => item.Id).ToHashSet();
        foreach (var item in itens)
        {
            if (grupos.TryGetValue(item.Id, out var grupo))
            {
                IEnumerable<Ocorrencia> linhas = Sugerir(item, grupo.Key, grupo) is { } sugestao ? [.. grupo, sugestao] : grupo;
                yield return new(linhas.OrderBy(linha => linha.Cobranca.Natureza)
                    .ThenBy(linha => linha.Cobranca.Parcela).ToArray(), Agrupado: true);
            }
            else if (!agrupados.Contains(item.Id))
                yield return new([item]);
        }
    }

    private static Ocorrencia? Sugerir(Ocorrencia ancora, Chave chave, IEnumerable<Ocorrencia> grupo)
    {
        var estornos = grupo.Where(item => item.Cobranca.Natureza == Natureza.Estorno)
            .ToDictionary(item => item.Cobranca.Parcela!.Value);
        if (estornos.Count != chave.TotalParcelas - 1 || estornos.Values.Any(item => item.Manual) ||
            !grupo.Any(item => item.Cobranca.Natureza == Natureza.Compra && estornos.ContainsKey(item.Cobranca.Parcela!.Value)))
            return null;

        var parcela = Enumerable.Range(1, chave.TotalParcelas).First(numero => !estornos.ContainsKey(numero));
        var modelo = estornos.Values.First().Cobranca;
        var identidade = FormattableString.Invariant(
            $"{ancora.Id:N}:{chave.DataCompra:yyyyMMdd}:{chave.Mes}:{chave.TotalParcelas}:{chave.Valor}:{parcela}:{chave.Loja}");
        var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(identidade)).AsSpan(0, 16));
        var sufixo = string.Create(CultureInfo.InvariantCulture, $"{parcela:D2}/{chave.TotalParcelas:D2}");
        var cobranca = modelo with
        {
            Referencia = $"manual:{id:N}", IdentificadorInstituicao = null, Parcela = parcela,
            Descricao = $"Estorno {chave.Loja} {sufixo}", DescricaoOrigem = null,
        };
        return new(id, cobranca, Sugestao: true);
    }
}
