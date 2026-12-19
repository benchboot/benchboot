using System.Windows;

namespace BenchBoot.App.Testes;

/// <summary>A janela abre inteira dentro da área útil da tela, mesmo em telas pequenas (Issue #72).</summary>
public class EnquadramentoDaJanelaTestes
{
    private static readonly Size Desejado = new(1180, 780);
    private static readonly Size Minimo = new(980, 660);

    [Fact]
    public void TelaGrande_MantemOTamanhoECentraliza()
    {
        var (janela, minimo) = EnquadramentoDaJanela.Enquadrar(new Rect(0, 0, 1920, 1040), Desejado, Minimo);

        Assert.Equal(new Rect(370, 130, 1180, 780), janela);
        Assert.Equal(Minimo, minimo);
    }

    [Fact]
    public void TelaPequena_EncolheParaCaberSemPassarDoTopo()
    {
        // 1280×800 com escala de 125% e barra de tarefas: 1024×592 em unidades do WPF.
        var area = new Rect(0, 0, 1024, 592);

        var (janela, minimo) = EnquadramentoDaJanela.Enquadrar(area, Desejado, Minimo);

        Assert.Equal(area, janela);
        Assert.Equal(new Size(980, 592), minimo);
    }

    [Fact]
    public void AreaDeslocada_PelaBarraDeTarefas_FicaDentroDela()
    {
        var area = new Rect(48, 0, 1232, 760);

        var (janela, _) = EnquadramentoDaJanela.Enquadrar(area, Desejado, Minimo);

        Assert.Equal(new Rect(74, 0, 1180, 760), janela);
        Assert.True(area.Contains(janela));
    }
}
