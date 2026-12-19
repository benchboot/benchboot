using System.Windows;

namespace BenchBoot.App;

/// <summary>
/// Calcula onde a janela abre: inteira dentro da área útil da tela (sem a barra de tarefas),
/// centralizada e, se a tela for pequena, encolhida para caber.
/// </summary>
public static class EnquadramentoDaJanela
{
    /// <summary>Devolve o retângulo da janela e o tamanho mínimo já limitado à área útil.</summary>
    public static (Rect Janela, Size Minimo) Enquadrar(Rect areaUtil, Size desejado, Size minimo)
    {
        var largura = Math.Min(desejado.Width, areaUtil.Width);
        var altura = Math.Min(desejado.Height, areaUtil.Height);
        var esquerda = areaUtil.Left + ((areaUtil.Width - largura) / 2);
        var topo = areaUtil.Top + ((areaUtil.Height - altura) / 2);
        var minimoQueCabe = new Size(Math.Min(minimo.Width, areaUtil.Width), Math.Min(minimo.Height, areaUtil.Height));
        return (new Rect(esquerda, topo, largura, altura), minimoQueCabe);
    }
}
