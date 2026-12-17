using BenchBoot.Dominio.Versoes;

namespace BenchBoot.Dominio.Testes.Versoes;

public class TagDeReleaseTestes
{
    [Theory]
    [InlineData("v0.4.0", FamiliaDeRelease.SistemaLive, "0.4.0")]
    [InlineData("isos-v1.2.0", FamiliaDeRelease.IsosDeTerceiros, "1.2.0")]
    [InlineData("app-v1.1.0-beta.1", FamiliaDeRelease.App, "1.1.0-beta.1")]
    public void TentarLer_TagDoPadrao_IdentificaFamiliaEVersao(string tag, FamiliaDeRelease familia, string versao)
    {
        TagDeRelease.TentarLer(tag, out var lida).ShouldBeTrue();

        lida!.Familia.ShouldBe(familia);
        lida.Versao.ToString().ShouldBe(versao);
        lida.Nome.ShouldBe(tag);
    }

    [Theory]
    [InlineData("isos-terceiros-2026.12.16")]
    [InlineData("1.0.0")]
    [InlineData("V1.0.0")]
    [InlineData("linux-v1.0.0")]
    [InlineData("v1.0")]
    [InlineData("")]
    public void TentarLer_ForaDoPadrao_Ignora(string tag)
    {
        TagDeRelease.TentarLer(tag, out var lida).ShouldBeFalse();
        lida.ShouldBeNull();
    }

    [Fact]
    public void MaisRecenteEstavel_EscolhePelaVersaoNaoPelaOrdemDaLista()
    {
        string[] tags = ["v0.10.0", "v0.9.0", "v0.4.0", "isos-v3.0.0", "app-v9.0.0"];

        var escolhida = TagDeRelease.MaisRecenteEstavel(tags, FamiliaDeRelease.SistemaLive);

        escolhida!.Nome.ShouldBe("v0.10.0");
    }

    [Fact]
    public void MaisRecenteEstavel_IgnoraPreLancamentoETagsForaDoPadrao()
    {
        string[] tags = ["isos-v1.2.0", "isos-v1.3.0-rc.1", "isos-terceiros-2026.12.16", "isos-v1.1.9"];

        var escolhida = TagDeRelease.MaisRecenteEstavel(tags, FamiliaDeRelease.IsosDeTerceiros);

        escolhida!.Nome.ShouldBe("isos-v1.2.0");
    }

    [Fact]
    public void MaisRecenteEstavel_SemNenhumaEstavel_DevolveNulo()
    {
        string[] tags = ["v1.0.0-beta.1", "isos-v1.0.0"];

        TagDeRelease.MaisRecenteEstavel(tags, FamiliaDeRelease.SistemaLive).ShouldBeNull();
    }
}
