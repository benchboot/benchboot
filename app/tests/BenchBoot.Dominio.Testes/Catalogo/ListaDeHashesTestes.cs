using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Dominio.Testes.Catalogo;

public class ListaDeHashesTestes
{
    [Fact]
    public void Ler_FormatoDoSha256sum_DevolveHashPorArquivo()
    {
        var texto = $"{Exemplos.HashA}  rescuezilla.iso\n{Exemplos.HashB.ToUpperInvariant()} *gparted.iso\r\n";

        var hashes = ListaDeHashes.Ler(texto);

        hashes.Count.ShouldBe(2);
        hashes["rescuezilla.iso"].ShouldBe(Exemplos.HashA);
        hashes["GPARTED.ISO"].ShouldBe(Exemplos.HashB);
    }

    [Fact]
    public void Ler_NomeComPontoBarra_TiraOPrefixo()
    {
        ListaDeHashes.Ler($"{Exemplos.HashA}  ./BB-Diag-Linux.iso").Keys.ShouldBe(["BB-Diag-Linux.iso"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("# comentário")]
    [InlineData("abc  arquivo.iso")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("gggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggg  x.iso")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa  x.iso")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa   ")]
    public void Ler_LinhaForaDoFormato_EhIgnorada(string linha)
    {
        ListaDeHashes.Ler(linha).ShouldBeEmpty();
    }
}
