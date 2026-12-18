using BenchBoot.Dominio.Catalogo;
using BenchBoot.Infraestrutura.Downloads;

namespace BenchBoot.Infraestrutura.Testes.Downloads;

public sealed class CacheEmPastaTestes : IDisposable
{
    private const string Hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private readonly PastaTemporaria _pasta = new();
    private readonly IsoDoCatalogo _iso =
        IsoDoCatalogo.Criar("m", "M", "memtest.iso", Tamanho.DeMiB(1), Hash, GrupoDeIso.Terceiros).Valor!;

    [Fact]
    public void Caminhos_FicamDentroDaPastaDoCache()
    {
        var cache = new CacheEmPasta(_pasta.Caminho);

        cache.CaminhoFinal(_iso).ShouldBe(Path.GetFullPath(_pasta.Arquivo("memtest.iso")));
        cache.CaminhoParcial(_iso).ShouldBe(Path.GetFullPath(_pasta.Arquivo("memtest.iso.parcial")));
    }

    [Fact]
    public void Ocupado_SomaSoAsIsosProntas()
    {
        var cache = new CacheEmPasta(_pasta.Caminho);
        File.WriteAllBytes(_pasta.Arquivo("a.iso"), new byte[10]);
        File.WriteAllBytes(_pasta.Arquivo("b.iso"), new byte[5]);
        File.WriteAllBytes(_pasta.Arquivo("c.iso.parcial"), new byte[100]);

        cache.Ocupado().ShouldBe(Tamanho.DeBytes(15));
        cache.Pasta.ShouldBe(Path.GetFullPath(_pasta.Caminho));
    }

    [Fact]
    public void Construtor_CriaAPastaSeNaoExistir()
    {
        var subpasta = _pasta.Arquivo("novo");

        _ = new CacheEmPasta(subpasta);

        Directory.Exists(subpasta).ShouldBeTrue();
    }

    [Fact]
    public void Promover_SubstituiOFinalEApagaOParcial()
    {
        var cache = new CacheEmPasta(_pasta.Caminho);
        var parcial = cache.CaminhoParcial(_iso);
        var final = cache.CaminhoFinal(_iso);
        File.WriteAllText(parcial, "novo");
        File.WriteAllText(final, "velho");

        cache.Promover(parcial, final);

        File.ReadAllText(final).ShouldBe("novo");
        cache.Existe(parcial).ShouldBeFalse();
    }

    [Fact]
    public void Apagar_ArquivoQueNaoExiste_NaoFalha()
    {
        var cache = new CacheEmPasta(_pasta.Caminho);

        Should.NotThrow(() => cache.Apagar(cache.CaminhoFinal(_iso)));
    }

    [Fact]
    public void Operacoes_ForaDaPastaDoCache_SaoRecusadas()
    {
        var cache = new CacheEmPasta(_pasta.Caminho);
        var fora = Path.Join(Path.GetTempPath(), "fora-do-cache.iso");

        Should.Throw<InvalidOperationException>(() => cache.Apagar(fora));
        Should.Throw<InvalidOperationException>(() => cache.Promover(fora, cache.CaminhoFinal(_iso)));
    }

    public void Dispose() => _pasta.Dispose();
}
