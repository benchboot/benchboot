using BenchBoot.Apresentacao.Comum;
using BenchBoot.Apresentacao.Telas;
using BenchBoot.Testes.Comum;

namespace BenchBoot.Apresentacao.Testes;

/// <summary>
/// O app fala o idioma de exibição do Windows (inglês quando não há tradução) e formata números e datas
/// pelo formato regional do Windows. Os demais testes descrevem o app em português.
/// </summary>
public class IdiomaDoWindowsTestes
{
    private readonly Ambiente _ambiente = new();

    [Fact]
    public async Task WindowsEmIngles_AppInteiroEmIngles()
    {
        using var _ = Idioma.Usar("en-US");

        var janela = await _ambiente.JanelaIniciadaAsync();
        var inicio = janela.Inicio;
        janela.TextoDoGitHub.ShouldBe("GitHub: not connected");
        inicio.ItensDaVersao.Select(i => i.Texto).ShouldBe(["BB Diag (Linux): GPU, battery and power supply", "Third-party tools"]);
        inicio.Avisos.ShouldHaveSingleItem().ShouldStartWith("BB Live (WinPE) is left out");
        inicio.Pendrives.Select(p => p.Titulo).ShouldBe(["F: Kingston DataTraveler · 32.0 GB", "E: SanDisk Ultra · 64.0 GB"]);
        inicio.Pendrives.Select(p => p.Selo).ShouldBe(["New USB drive", "Update available: v0.1.0"]);
        inicio.TextoDeAtualizar.ShouldBe("Update E: to v0.1.0");
        inicio.TextoDoCache.ShouldBe("2.0 GB already downloaded in C:\\BenchBootCache");

        inicio.PrepararNovoCommand.Execute(null);
        var pendrive = janela.TelaAtual.ShouldBeOfType<PendriveViewModel>();
        pendrive.TituloDoAviso.ShouldBe("Everything on F: will be erased");
        pendrive.TextoDoBotao.ShouldBe("Type F to continue");
        pendrive.Confirmacao = "F";
        pendrive.TextoDoBotao.ShouldBe("Continue");
        pendrive.AvancarCommand.Execute(null);

        var conteudo = janela.TelaAtual.ShouldBeOfType<ConteudoViewModel>();
        conteudo.Terceiros[0].Descricao.ShouldBe("GPL-2.0 · partitions");
        conteudo.TituloDoEspaco.ShouldBe("Space on USB drive F:");
        conteudo.TextoDoBotao.ShouldBe("Build USB drive");
        conteudo.Selecionadas.ShouldBe("3 ISOs selected");
        conteudo.TextoDaSobra.ShouldStartWith("Leaves ");
        conteudo.Terceiros[0].Marcada = false;
        conteudo.Terceiros[1].Marcada = false;
        conteudo.Selecionadas.ShouldBe("1 ISO selected");
    }

    [Theory]
    [InlineData("es-MX")]
    [InlineData("es-419")]
    [InlineData("es-ES")]
    public async Task WindowsEmEspanhol_AppEmEspanholDaAmericaLatina(string cultura)
    {
        using var _ = Idioma.Usar(cultura);

        var janela = await _ambiente.JanelaIniciadaAsync();
        var inicio = janela.Inicio;
        janela.TextoDoGitHub.ShouldBe("GitHub: no conectado");
        inicio.ItensDaVersao.Select(i => i.Texto).ShouldBe(["BB Diag (Linux): GPU, batería y fuente de poder", "Herramientas de terceros"]);
        inicio.Pendrives[0].Selo.ShouldBe("Memoria USB nueva");

        inicio.PrepararNovoCommand.Execute(null);
        var pendrive = janela.TelaAtual.ShouldBeOfType<PendriveViewModel>();
        pendrive.TituloDoAviso.ShouldBe("Todo lo que hay en F: se borrará");
        pendrive.TextoDoBotao.ShouldBe("Escribe F para continuar");
        pendrive.Confirmacao = "F";
        pendrive.TextoDoBotao.ShouldBe("Continuar");
        pendrive.AvancarCommand.Execute(null);

        var conteudo = janela.TelaAtual.ShouldBeOfType<ConteudoViewModel>();
        conteudo.TextoDoBotao.ShouldBe("Preparar memoria USB");
        conteudo.Selecionadas.ShouldBe("3 ISO seleccionadas");
    }

    [Fact]
    public async Task WindowsEmPortugues_AppEmPortugues()
    {
        using var _ = Idioma.Usar("pt-PT");

        var janela = await _ambiente.JanelaIniciadaAsync();

        janela.TextoDoGitHub.ShouldBe("GitHub: não conectado");
        janela.Inicio.Pendrives[0].Selo.ShouldBe("Pendrive novo");
    }

    [Fact]
    public async Task WindowsEmIdiomaSemTraducao_TextoEmInglesComFormatoDoWindows()
    {
        using var _ = Idioma.Usar("de-DE");

        var janela = await _ambiente.JanelaIniciadaAsync();

        janela.TextoDoGitHub.ShouldBe("GitHub: not connected");
        janela.Inicio.Pendrives[0].Titulo.ShouldBe("F: Kingston DataTraveler · 32,0 GB");
    }

    [Fact]
    public void WindowsEmInglesComFormatoDoBrasil_TextoEmInglesENumerosDoBrasil()
    {
        using var _ = Idioma.Usar("en-US", "pt-BR");

        Formatar.Bytes(3_328_599_655).ShouldBe("3,1 GB");
        new PendriveNaLista(Ambiente.Novo, null, null).Detalhe.ShouldBe("Could not read the contents");
    }

    [Theory]
    [InlineData("pt-BR", "3,1 GB", "9 min 40 s", "45 s")]
    [InlineData("en-US", "3.1 GB", "9 min 40 s", "45 s")]
    public void Formatar_NumerosPeloFormatoRegional(string cultura, string gb, string minutos, string segundos)
    {
        using var _ = Idioma.Usar(cultura);

        Formatar.Bytes(3_328_599_655).ShouldBe(gb);
        Formatar.Bytes(51L * 1024 * 1024).ShouldBe("51 MB");
        Formatar.Duracao(TimeSpan.FromSeconds(580)).ShouldBe(minutos);
        Formatar.Duracao(TimeSpan.FromSeconds(45)).ShouldBe(segundos);
    }

    [Theory]
    [InlineData("pt-BR", "19/12/2026 · 16:52")]
    [InlineData("en-GB", "19/12/2026 · 16:52")]
    [InlineData("en-US", "12/19/2026 · 4:52")]
    public void Formatar_DataPeloFormatoRegional(string cultura, string comeco)
    {
        using var _ = Idioma.Usar(cultura);
        var local = new DateTime(2026, 12, 19, 16, 52, 0, DateTimeKind.Unspecified);
        var quando = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));

        Formatar.Data(quando).ShouldStartWith(comeco);
    }
}
