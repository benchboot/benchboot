using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Infraestrutura.Downloads;

/// <summary>Cache de ISOs numa pasta local. Recusa qualquer caminho fora dela.</summary>
public sealed class CacheEmPasta : ICacheDeIsos
{
    private const string SufixoParcial = ".parcial";
    private readonly string _raiz;

    public CacheEmPasta(string pasta)
    {
        _raiz = Path.GetFullPath(pasta);
        Directory.CreateDirectory(_raiz);
    }

    public string Pasta => _raiz;

    public Tamanho Ocupado() => Tamanho.DeBytes(new DirectoryInfo(_raiz).EnumerateFiles("*.iso").Sum(f => f.Length));

    public string CaminhoFinal(IsoDoCatalogo iso) => DentroDoCache(Path.Join(_raiz, iso.Arquivo));

    public string CaminhoParcial(IsoDoCatalogo iso) => CaminhoFinal(iso) + SufixoParcial;

    public bool Existe(string caminho) => File.Exists(DentroDoCache(caminho));

    public void Promover(string parcial, string final) =>
        File.Move(DentroDoCache(parcial), DentroDoCache(final), overwrite: true);

    public void Apagar(string caminho) => File.Delete(DentroDoCache(caminho));

    private string DentroDoCache(string caminho)
    {
        var completo = Path.GetFullPath(caminho);
        var pasta = Path.GetDirectoryName(completo);
        return string.Equals(pasta, _raiz, StringComparison.OrdinalIgnoreCase)
            ? completo
            : throw new InvalidOperationException($"Caminho fora do cache: {caminho}");
    }
}
