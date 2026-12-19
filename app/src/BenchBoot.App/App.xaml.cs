using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using BenchBoot.App.Servicos;
using BenchBoot.Apresentacao.Telas;

namespace BenchBoot.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Os textos seguem o idioma de exibição do Windows (Textos.resx). Os números e datas que o XAML
        // formata seguem o formato regional; sem isto, o WPF usaria en-US em qualquer Windows.
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));
        var composicao = new Composicao(Dispatcher);
        var modelo = new JanelaViewModel(composicao.Servicos, composicao.Versao);
        Exit += (_, _) =>
        {
            modelo.Dispose();
            composicao.Dispose();
        };

        var janela = new JanelaPrincipal { DataContext = modelo };
        MainWindow = janela;
        janela.Show();
        await modelo.IniciarAsync();
    }
}
