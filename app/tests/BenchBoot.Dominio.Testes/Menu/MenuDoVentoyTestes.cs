using System.Text.Json.Nodes;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Menu;

namespace BenchBoot.Dominio.Testes.Menu;

public class MenuDoVentoyTestes
{
    private static readonly IsoDoCatalogo WinPe =
        IsoDoCatalogo.Criar("winpe", "BB Live: Windows Live (WinPE)", "BB-Live.iso",
            Tamanho.DeMiB(3000), Exemplos.HashA, GrupoDeIso.BenchBoot).Valor!;

    private static readonly IsoDoCatalogo Linux =
        IsoDoCatalogo.Criar("linux", "BB Diag (Linux): GPU, bateria e fonte", "BB-Diag-Linux.iso",
            Tamanho.DeMiB(1400), Exemplos.HashA, GrupoDeIso.BenchBoot).Valor!;

    private static readonly IsoDoCatalogo Windows11 =
        IsoDoCatalogo.Criar("win11", "Instalar Windows 11 (ISO oficial Microsoft)", "Windows11-x64-PTBR.iso",
            Tamanho.DeMiB(5600), Exemplos.HashA, GrupoDeIso.WindowsOficial).Valor!;

    private static readonly IsoDoCatalogo Memtest = Exemplos.Iso("memtest", 10);

    [Fact]
    public void Gerar_MesmaEstruturaDoVentoyJsonDoRepositorio()
    {
        var itens = new[]
        {
            WinPe,
            Linux,
            Windows11,
        };

        var json = MenuDoVentoy.Gerar(itens, new OpcoesDoMenu(TempoEmSegundos: 15)).Valor!;

        var esperado = JsonNode.Parse("""
            {
              "control": [
                { "VTOY_DEFAULT_MENU_MODE": "0" },
                { "VTOY_TREE_VIEW_MENU_STYLE": "0" },
                { "VTOY_MENU_TIMEOUT": "15" },
                { "VTOY_DEFAULT_IMAGE": "/BB-Live.iso" },
                { "VTOY_FILT_DOT_UNDERSCORE_FILE": "1" },
                { "VTOY_SECONDARY_BOOT_MENU": "0" },
                { "VTOY_MENU_LANGUAGE": "pt_BR" }
              ],
              "theme": {
                "file": "/ventoy/benchboot/theme.txt",
                "gfxmode": "1920x1080,1366x768,1280x720,1024x768,auto",
                "ventoy_left": "8%",
                "ventoy_top": "100%-30",
                "ventoy_color": "#6E6B66",
                "fonts": [ "/ventoy/benchboot/manrope-22.pf2", "/ventoy/benchboot/manrope-14.pf2" ]
              },
              "menu_alias": [
                { "image": "/BB-Diag-Linux.iso", "alias": "BB Diag (Linux): GPU, bateria e fonte" },
                { "image": "/BB-Live.iso", "alias": "BB Live: Windows Live (WinPE)" },
                { "image": "/Windows11-x64-PTBR.iso", "alias": "Instalar Windows 11 (ISO oficial Microsoft)" }
              ],
              "menu_class": [
                { "key": "BB-Diag-Linux", "class": "bb-diag" },
                { "key": "BB-Live", "class": "bb-live" },
                { "key": "Windows11-x64-PTBR", "class": "windows" }
              ]
            }
            """);
        JsonNode.DeepEquals(JsonNode.Parse(json), esperado).ShouldBeTrue(json);
    }

    [Fact]
    public void Gerar_OrdenaPeloNomeDoArquivoComoOVentoy()
    {
        var itens = new[] { Memtest, Windows11, WinPe };

        var json = JsonNode.Parse(MenuDoVentoy.Gerar(itens, new OpcoesDoMenu()).Valor!)!;

        json["menu_alias"]!.AsArray().Select(a => (string?)a!["image"])
            .ShouldBe(["/BB-Live.iso", "/memtest.iso", "/Windows11-x64-PTBR.iso"]);
    }

    [Fact]
    public void Gerar_SemBbLive_OPadraoEhDoBenchBoot()
    {
        var json = JsonNode.Parse(MenuDoVentoy.Gerar([Memtest, Linux], new OpcoesDoMenu()).Valor!)!;

        ValorDeControle(json, "VTOY_DEFAULT_IMAGE").ShouldBe("/BB-Diag-Linux.iso");
    }

    [Fact]
    public void Gerar_PadraoEscolhido_Respeita()
    {
        var opcoes = new OpcoesDoMenu(ArquivoPadrao: "memtest.iso");

        var json = JsonNode.Parse(MenuDoVentoy.Gerar([WinPe, Memtest], opcoes).Valor!)!;

        ValorDeControle(json, "VTOY_DEFAULT_IMAGE").ShouldBe("/memtest.iso");
    }

    [Fact]
    public void Gerar_PadraoForaDoMenu_Recusa()
    {
        var resultado = MenuDoVentoy.Gerar([WinPe], new OpcoesDoMenu(ArquivoPadrao: "outro.iso"));

        resultado.Erro!.Codigo.ShouldBe("menu.padrao-fora-do-menu");
    }

    [Fact]
    public void Gerar_MenuVazio_Recusa()
    {
        MenuDoVentoy.Gerar([], new OpcoesDoMenu()).Erro!.Codigo.ShouldBe("menu.vazio");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3601)]
    public void Gerar_TempoForaDoLimite_Recusa(int segundos)
    {
        MenuDoVentoy.Gerar([WinPe], new OpcoesDoMenu(TempoEmSegundos: segundos))
            .Erro!.Codigo.ShouldBe("menu.tempo-invalido");
    }

    [Fact]
    public void Gerar_TempoZero_DesligaAContagem()
    {
        var json = JsonNode.Parse(MenuDoVentoy.Gerar([WinPe], new OpcoesDoMenu(TempoEmSegundos: 0)).Valor!)!;

        json["control"]!.AsArray().Any(c => c!["VTOY_MENU_TIMEOUT"] is not null).ShouldBeFalse();
    }

    [Fact]
    public void Gerar_RotuloComAspasEQuebraDeLinha_ViraTextoSeguro()
    {
        var iso = IsoDoCatalogo.Criar("x", "Linha \"um\"\ndois", "x.iso", Tamanho.DeMiB(1), Exemplos.HashA, GrupoDeIso.Terceiros).Valor!;

        var json = JsonNode.Parse(MenuDoVentoy.Gerar([iso], new OpcoesDoMenu()).Valor!)!;

        ((string?)json["menu_alias"]![0]!["alias"]).ShouldBe("Linha \"um\" dois");
    }

    [Fact]
    public void Gerar_AcentosSaemComoTextoLegivel()
    {
        var comAcento = IsoDoCatalogo.Criar("linux", "BB Diag (Linux): diagnóstico de hardware", "BB-Diag-Linux.iso",
            Tamanho.DeMiB(1400), Exemplos.HashA, GrupoDeIso.BenchBoot).Valor!;

        var json = MenuDoVentoy.Gerar([comAcento], new OpcoesDoMenu()).Valor!;

        json.ShouldContain("diagnóstico de hardware");
    }

    [Fact]
    public void Gerar_ComBbLive_EleEhOPadraoMesmoNaoSendoOPrimeiro()
    {
        var json = JsonNode.Parse(MenuDoVentoy.Gerar([Memtest, Linux, WinPe], new OpcoesDoMenu()).Valor!)!;

        ValorDeControle(json, "VTOY_DEFAULT_IMAGE").ShouldBe("/BB-Live.iso");
    }

    [Fact]
    public void Gerar_IsoSemIconeProprio_FicaSemClasse()
    {
        var iso = IsoDoCatalogo.Criar("x", "Outra", "outra.iso", Tamanho.DeMiB(1), Exemplos.HashA, GrupoDeIso.Terceiros).Valor!;

        var json = JsonNode.Parse(MenuDoVentoy.Gerar([iso], new OpcoesDoMenu()).Valor!)!;

        json["menu_class"]!.AsArray().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("pt-PT", "pt_BR")]
    [InlineData("es-MX", "es_ES")]
    [InlineData("en-US", "en_US")]
    [InlineData("fr-FR", "en_US")]
    public void Gerar_MenuDoVentoySegueOIdiomaDoApp(string windows, string ventoy)
    {
        using var _ = BenchBoot.Testes.Comum.Idioma.Usar(windows);

        var json = JsonNode.Parse(MenuDoVentoy.Gerar([WinPe], new OpcoesDoMenu()).Valor!)!;

        ValorDeControle(json, "VTOY_MENU_LANGUAGE").ShouldBe(ventoy);
    }

    [Fact]
    public void Gerar_SemEscapeUnicode_QueOVentoyNaoEntende()
    {
        var iso = IsoDoCatalogo.Criar("x", "Memtest86+ d'água & cia", "x.iso", Tamanho.DeMiB(1), Exemplos.HashA, GrupoDeIso.Terceiros).Valor!;

        MenuDoVentoy.Gerar([iso], new OpcoesDoMenu()).Valor!.ShouldContain("Memtest86+ d'água & cia");
    }

    private static string? ValorDeControle(JsonNode json, string chave) =>
        json["control"]!.AsArray().Select(c => (string?)c![chave]).Single(v => v is not null);
}
