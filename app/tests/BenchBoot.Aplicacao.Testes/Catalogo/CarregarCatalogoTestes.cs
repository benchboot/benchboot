using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using static BenchBoot.Aplicacao.Testes.Catalogo.FonteFalsa;

namespace BenchBoot.Aplicacao.Testes.Catalogo;

public class CarregarCatalogoTestes
{
    private static readonly RepositoriosDoBenchBoot Repos = new("dono/publico", "dono/privado");

    private readonly FonteFalsa _fonte = new();

    private Task<Resultado<CatalogoCarregado>> Carregar() =>
        new CarregarCatalogo(_fonte, Repos).ExecutarAsync(TestContext.Current.CancellationToken);

    private void PublicarPadrao()
    {
        _fonte.Publicar(
            Repos.Publico,
            _fonte.Release("v0.1.0", "BB-Diag-Linux.iso.sha256", $"{HashA}  BB-Diag-Linux.iso", "BB-Diag-Linux.iso"),
            _fonte.Release("v0.2.0-beta.1", "BB-Diag-Linux.iso.sha256", $"{HashB}  BB-Diag-Linux.iso", "BB-Diag-Linux.iso"),
            _fonte.Release("isos-v1.0.2", "SHA256SUMS", $"{HashA}  gparted-live-1.8.0-2-amd64.iso\n{HashB}  rescuezilla-2.6-64bit.iso",
                "gparted-live-1.8.0-2-amd64.iso", "rescuezilla-2.6-64bit.iso"),
            _fonte.Release("isos-v1.0.0", "SHA256SUMS", $"{HashA}  velha.iso", "velha.iso"));
    }

    [Fact]
    public async Task Carregar_UsaAMaiorVersaoEstavelDeCadaFamilia()
    {
        PublicarPadrao();
        _fonte.Publicar(Repos.BbLive, _fonte.Release("v0.1.0", "BB-Live.iso.sha256", $"{HashB}  BB-Live.iso", "BB-Live.iso"));

        var resultado = await Carregar();

        resultado.Sucesso.ShouldBeTrue();
        var carregado = resultado.Valor!;
        carregado.Versao!.Nome.ShouldBe("v0.1.0");
        carregado.Terceiros!.Nome.ShouldBe("isos-v1.0.2");
        carregado.NomeDaVersao.ShouldBe("v0.1.0");
        carregado.Catalogo.Isos.Select(i => i.Arquivo).ShouldBe(
            ["BB-Diag-Linux.iso", "BB-Live.iso", "gparted-live-1.8.0-2-amd64.iso", "rescuezilla-2.6-64bit.iso"]);
        carregado.Avisos.ShouldBeEmpty();
    }

    [Fact]
    public async Task Carregar_MontaCadaIsoComHashGrupoNomeEOrigem()
    {
        PublicarPadrao();
        _fonte.Publicar(Repos.BbLive, _fonte.Release("v0.1.0", "BB-Live.iso.sha256", $"{HashB}  BB-Live.iso", "BB-Live.iso"));

        var carregado = (await Carregar()).Valor!;

        var live = carregado.Catalogo.Buscar("bb-live")!;
        live.Nome.ShouldBe("BB Live: Windows Live (WinPE)");
        live.Sha256.ShouldBe(HashB);
        live.Grupo.ShouldBe(GrupoDeIso.BenchBoot);
        live.Tamanho.ShouldBe(Tamanho.DeBytes(1024));
        carregado.Origem(live).ShouldBe(Arquivo("v0.1.0", "BB-Live.iso").Endereco);
        carregado.Catalogo.Buscar("gparted-live-1.8.0-2-amd64")!.Grupo.ShouldBe(GrupoDeIso.Terceiros);
    }

    [Fact]
    public async Task Carregar_SemAcessoAoBbLive_SegueSemEleEAvisa()
    {
        PublicarPadrao();

        var carregado = (await Carregar()).Valor!;

        carregado.Catalogo.Buscar("bb-live").ShouldBeNull();
        carregado.Avisos.ShouldHaveSingleItem().ShouldContain("entre com uma conta do GitHub");
    }

    [Fact]
    public async Task Carregar_BbLiveComOutroErro_AvisaComAMensagem()
    {
        PublicarPadrao();
        _fonte.Repositorios[Repos.BbLive] = Resultado.Falhou<IReadOnlyList<ReleasePublicado>>("releases.rede", "Sem internet.");

        var carregado = (await Carregar()).Valor!;

        carregado.Avisos.ShouldHaveSingleItem().ShouldContain("Sem internet.");
    }

    [Fact]
    public async Task Carregar_BbLiveSemAMesmaVersao_AvisaQueNaoFoiPublicado()
    {
        PublicarPadrao();
        _fonte.Publicar(Repos.BbLive, _fonte.Release("v0.0.9", "BB-Live.iso.sha256", $"{HashB}  BB-Live.iso", "BB-Live.iso"));

        var carregado = (await Carregar()).Valor!;

        carregado.Catalogo.Buscar("bb-live").ShouldBeNull();
        carregado.Avisos.ShouldHaveSingleItem().ShouldContain("ainda não foi publicado na versão v0.1.0");
    }

    [Fact]
    public async Task Carregar_IsoSemHashPublicado_FicaDeFora()
    {
        _fonte.Publicar(Repos.Publico, _fonte.Release("isos-v1.0.0", "SHA256SUMS", $"{HashA}  a.iso", "a.iso", "sem-hash.iso"));

        var carregado = (await Carregar()).Valor!;

        carregado.Catalogo.Isos.Select(i => i.Arquivo).ShouldBe(["a.iso"]);
        carregado.Avisos.ShouldHaveSingleItem().ShouldContain("sem-hash.iso");
        carregado.Versao.ShouldBeNull();
        carregado.NomeDaVersao.ShouldBe("isos-v1.0.0");
    }

    [Fact]
    public async Task Carregar_ListaDeHashQueNaoAbre_AvisaEDeixaAsIsosDeFora()
    {
        var release = _fonte.Release("isos-v1.0.0", "SHA256SUMS", "x", "a.iso");
        _fonte.Textos.Clear();
        _fonte.Publicar(Repos.Publico, release);

        var carregado = (await Carregar()).Valor!;

        carregado.Catalogo.Isos.ShouldBeEmpty();
        carregado.Avisos.Count.ShouldBe(2);
        carregado.Avisos[0].ShouldContain("Não foi possível ler SHA256SUMS");
    }

    [Fact]
    public async Task Carregar_IsoComTamanhoZero_FicaDeForaComAviso()
    {
        var hash = Arquivo("isos-v1.0.0", "SHA256SUMS", 10);
        _fonte.Textos[hash.Endereco.ToString()] = Resultado.Sucedeu($"{HashA}  vazia.iso");
        _fonte.Publicar(Repos.Publico, new ReleasePublicado("isos-v1.0.0", [Arquivo("isos-v1.0.0", "vazia.iso", 0), hash]));

        var carregado = (await Carregar()).Valor!;

        carregado.Catalogo.Isos.ShouldBeEmpty();
        carregado.Avisos.ShouldHaveSingleItem().ShouldContain("tamanho zero");
    }

    [Fact]
    public async Task Carregar_MesmaIsoEmDoisReleases_Falha()
    {
        _fonte.Publicar(
            Repos.Publico,
            _fonte.Release("v1.0.0", "SHA256SUMS", $"{HashA}  a.iso", "a.iso"),
            _fonte.Release("isos-v1.0.0", "SHA256SUMS", $"{HashA}  a.iso", "a.iso"));
        _fonte.Publicar(Repos.BbLive);

        var resultado = await Carregar();

        resultado.Erro!.Codigo.ShouldBe("catalogo.id-repetido");
    }

    [Fact]
    public async Task Carregar_SemReleaseEstavel_Falha()
    {
        _fonte.Publicar(Repos.Publico, _fonte.Release("v0.1.0-beta.1", "SHA256SUMS", $"{HashA}  a.iso", "a.iso"));

        var resultado = await Carregar();

        resultado.Erro!.Codigo.ShouldBe("catalogo.sem-releases");
    }

    [Fact]
    public async Task Carregar_RepositorioPublicoFalha_RepassaOErro()
    {
        _fonte.Repositorios[Repos.Publico] = Resultado.Falhou<IReadOnlyList<ReleasePublicado>>("releases.rede", "Sem internet.");

        var resultado = await Carregar();

        resultado.Erro.ShouldBe(new Erro("releases.rede", "Sem internet."));
    }

    [Fact]
    public void RepositoriosPadrao_SaoOsDaOrgBenchBoot()
    {
        RepositoriosDoBenchBoot.Padrao.Publico.ShouldBe("benchboot/benchboot");
        RepositoriosDoBenchBoot.Padrao.BbLive.ShouldBe("benchboot/bb-live");
    }
}
