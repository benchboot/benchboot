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
            new ItemDoMenu(WinPe, "windows"),
            new ItemDoMenu(Linux, "debian"),
            new ItemDoMenu(Windows11),
        };

        var json = MenuDoVentoy.Gerar(itens, new OpcoesDoMenu(TempoEmSegundos: 15)).Valor!;

        var esperado = JsonNode.Parse("""
            {
              "control": [
                { "VTOY_DEFAULT_MENU_MODE": "0" },
                { "VTOY_TREE_VIEW_MENU_STYLE": "0" },
                { "VTOY_MENU_TIMEOUT": "15" },
                { "VTOY_DEFAULT_IMAGE": "/BB-Live.iso" },
                { "VTOY_FILT_DOT_UNDERSCORE_FILE": "1" }
              ],
              "menu_alias": [
                { "image": "/BB-Live.iso", "alias": "1. BB Live: Windows Live (WinPE)" },
                { "image": "/BB-Diag-Linux.iso", "alias": "2. BB Diag (Linux): GPU, bateria e fonte" },
                { "image": "/Windows11-x64-PTBR.iso", "alias": "3. Instalar Windows 11 (ISO oficial Microsoft)" }
              ],
              "menu_class": [
                { "key": "BB-Live", "class": "windows" },
                { "key": "BB-Diag-Linux", "class": "debian" }
              ]
            }
            """);
        JsonNode.DeepEquals(JsonNode.Parse(json), esperado).ShouldBeTrue(json);
    }

    [Fact]
    public void Gerar_OrdenaBenchBootDepoisWindowsDepoisTerceiros()
    {
        var itens = new[] { new ItemDoMenu(Memtest), new ItemDoMenu(Windows11), new ItemDoMenu(WinPe) };

        var json = JsonNode.Parse(MenuDoVentoy.Gerar(itens, new OpcoesDoMenu()).Valor!)!;

        json["menu_alias"]!.AsArray().Select(a => (string?)a!["image"])
            .ShouldBe(["/BB-Live.iso", "/Windows11-x64-PTBR.iso", "/memtest.iso"]);
    }

    [Fact]
    public void Gerar_SemWinPe_OPadraoEhOPrimeiroDoMenu()
    {
        var json = JsonNode.Parse(MenuDoVentoy.Gerar([new ItemDoMenu(Memtest), new ItemDoMenu(Linux)], new OpcoesDoMenu()).Valor!)!;

        ValorDeControle(json, "VTOY_DEFAULT_IMAGE").ShouldBe("/BB-Diag-Linux.iso");
    }

    [Fact]
    public void Gerar_PadraoEscolhido_Respeita()
    {
        var opcoes = new OpcoesDoMenu(ArquivoPadrao: "memtest.iso");

        var json = JsonNode.Parse(MenuDoVentoy.Gerar([new ItemDoMenu(WinPe), new ItemDoMenu(Memtest)], opcoes).Valor!)!;

        ValorDeControle(json, "VTOY_DEFAULT_IMAGE").ShouldBe("/memtest.iso");
    }

    [Fact]
    public void Gerar_PadraoForaDoMenu_Recusa()
    {
        var resultado = MenuDoVentoy.Gerar([new ItemDoMenu(WinPe)], new OpcoesDoMenu(ArquivoPadrao: "outro.iso"));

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
        MenuDoVentoy.Gerar([new ItemDoMenu(WinPe)], new OpcoesDoMenu(TempoEmSegundos: segundos))
            .Erro!.Codigo.ShouldBe("menu.tempo-invalido");
    }

    [Fact]
    public void Gerar_TempoZero_DesligaAContagem()
    {
        var json = JsonNode.Parse(MenuDoVentoy.Gerar([new ItemDoMenu(WinPe)], new OpcoesDoMenu(TempoEmSegundos: 0)).Valor!)!;

        json["control"]!.AsArray().Any(c => c!["VTOY_MENU_TIMEOUT"] is not null).ShouldBeFalse();
    }

    [Fact]
    public void Gerar_RotuloComAspasEQuebraDeLinha_ViraTextoSeguro()
    {
        var iso = IsoDoCatalogo.Criar("x", "Linha \"um\"\ndois", "x.iso", Tamanho.DeMiB(1), Exemplos.HashA, GrupoDeIso.Terceiros).Valor!;

        var json = JsonNode.Parse(MenuDoVentoy.Gerar([new ItemDoMenu(iso)], new OpcoesDoMenu()).Valor!)!;

        ((string?)json["menu_alias"]![0]!["alias"]).ShouldBe("1. Linha \"um\" dois");
    }

    [Fact]
    public void Gerar_AcentosSaemComoTextoLegivel()
    {
        var comAcento = IsoDoCatalogo.Criar("linux", "BB Diag (Linux): diagnóstico de hardware", "BB-Diag-Linux.iso",
            Tamanho.DeMiB(1400), Exemplos.HashA, GrupoDeIso.BenchBoot).Valor!;

        var json = MenuDoVentoy.Gerar([new ItemDoMenu(comAcento)], new OpcoesDoMenu()).Valor!;

        json.ShouldContain("diagnóstico de hardware");
    }

    private static string? ValorDeControle(JsonNode json, string chave) =>
        json["control"]!.AsArray().Select(c => (string?)c![chave]).Single(v => v is not null);
}
