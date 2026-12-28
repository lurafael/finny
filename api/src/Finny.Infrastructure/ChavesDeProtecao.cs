using Microsoft.EntityFrameworkCore;

namespace Finny.Infrastructure;

/// <summary>As chaves que protegem os cookies e o Desfazer. Elas chegam aqui já cifradas.</summary>
public sealed class ChavesDeProtecao(BancoFinny banco)
{
    public IReadOnlyList<string> Listar() => [.. banco.Chaves.AsNoTracking().OrderBy(item => item.Id).Select(item => item.Xml)];

    public void Guardar(string xml)
    {
        banco.Chaves.Add(new() { Id = Guid.CreateVersion7(), Xml = xml });
        banco.SaveChanges();
    }
}

internal sealed class ChavePersistida
{
    public Guid Id { get; set; }
    public string Xml { get; set; } = "";
}
