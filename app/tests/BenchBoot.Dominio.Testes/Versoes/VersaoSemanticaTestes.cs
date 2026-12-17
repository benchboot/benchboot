using BenchBoot.Dominio.Versoes;

namespace BenchBoot.Dominio.Testes.Versoes;

public class VersaoSemanticaTestes
{
    [Theory]
    [InlineData("0.0.0", 0, 0, 0, "")]
    [InlineData("1.2.3", 1, 2, 3, "")]
    [InlineData("10.20.30", 10, 20, 30, "")]
    [InlineData("1.1.0-beta.1", 1, 1, 0, "beta.1")]
    [InlineData("1.0.0-rc.1+build.7", 1, 0, 0, "rc.1")]
    [InlineData("2.0.0+sha.5114f85", 2, 0, 0, "")]
    public void TentarLer_TextoValido_SeparaAsPartes(string texto, int maior, int menor, int correcao, string pre)
    {
        VersaoSemantica.TentarLer(texto, out var versao).ShouldBeTrue();

        versao.ShouldNotBeNull();
        versao.Maior.ShouldBe(maior);
        versao.Menor.ShouldBe(menor);
        versao.Correcao.ShouldBe(correcao);
        versao.PreLancamento.ShouldBe(pre);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("01.2.3")]
    [InlineData("1.02.3")]
    [InlineData("v1.2.3")]
    [InlineData("1.2.3-")]
    [InlineData("1.2.3-beta..1")]
    [InlineData("1.2.3-01")]
    [InlineData("1.2.3+")]
    [InlineData("-1.2.3")]
    [InlineData("1.2.x")]
    [InlineData("99999999999.0.0")]
    public void TentarLer_TextoInvalido_Recusa(string texto)
    {
        VersaoSemantica.TentarLer(texto, out var versao).ShouldBeFalse();
        versao.ShouldBeNull();
    }

    [Theory]
    [InlineData("1.2.3", true)]
    [InlineData("1.2.3+build.1", true)]
    [InlineData("1.2.3-beta.1", false)]
    public void EhEstavel_SoSemPreLancamento(string texto, bool estavel)
    {
        Ler(texto).EhEstavel.ShouldBe(estavel);
    }

    // Ordem oficial do SemVer 2.0.0, item 11 (do menor para o maior).
    [Fact]
    public void CompareTo_SegueAPrecedenciaDoSemVer()
    {
        string[] ordem =
        [
            "1.0.0-alpha", "1.0.0-alpha.1", "1.0.0-alpha.beta", "1.0.0-beta", "1.0.0-beta.2",
            "1.0.0-beta.11", "1.0.0-rc.1", "1.0.0", "1.0.1", "1.1.0", "1.10.0", "2.0.0",
        ];

        var embaralhada = ordem.Reverse().Select(Ler).ToList();
        embaralhada.Sort();

        embaralhada.Select(v => v.ToString()).ShouldBe(ordem);
    }

    [Fact]
    public void CompareTo_IgnoraMetadadosDeBuild()
    {
        Ler("1.0.0+a").CompareTo(Ler("1.0.0+b")).ShouldBe(0);
    }

    [Fact]
    public void ToString_DevolveOTextoSemMetadados()
    {
        Ler("1.1.0-beta.1+build.9").ToString().ShouldBe("1.1.0-beta.1");
    }

    [Fact]
    public void Operadores_ComparamComoCompareTo()
    {
        var antiga = Ler("1.0.0");
        var nova = Ler("1.1.0");
        VersaoSemantica? nenhuma = null;

        (antiga < nova).ShouldBeTrue();
        (antiga <= nova).ShouldBeTrue();
        (nova > antiga).ShouldBeTrue();
        (nova >= antiga).ShouldBeTrue();
        (antiga == Ler("1.0.0+outro.build")).ShouldBeTrue();
        (antiga != nova).ShouldBeTrue();
        (nenhuma < antiga).ShouldBeTrue();
        (nenhuma == null).ShouldBeTrue();
        antiga.CompareTo(null).ShouldBe(1);
        antiga.Equals((object)Ler("1.0.0")).ShouldBeTrue();
        antiga.GetHashCode().ShouldBe(Ler("1.0.0").GetHashCode());
    }

    private static VersaoSemantica Ler(string texto)
    {
        VersaoSemantica.TentarLer(texto, out var versao).ShouldBeTrue(texto);
        return versao!;
    }
}
