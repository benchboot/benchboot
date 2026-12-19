using System.Windows;

namespace BenchBoot.App;

public partial class JanelaPrincipal : Window
{
    public JanelaPrincipal()
    {
        InitializeComponent();
        // Em telas pequenas (ex.: 1280×800 a 125%) o tamanho do XAML não cabe e a barra de título
        // ficava acima da tela. Enquadra na área útil antes de mostrar.
        var (janela, minimo) = EnquadramentoDaJanela.Enquadrar(
            SystemParameters.WorkArea, new Size(Width, Height), new Size(MinWidth, MinHeight));
        MinWidth = minimo.Width;
        MinHeight = minimo.Height;
        Width = janela.Width;
        Height = janela.Height;
        Left = janela.Left;
        Top = janela.Top;
    }
}
