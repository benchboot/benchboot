using System.Windows;
using BenchBoot.App.Servicos;
using BenchBoot.Apresentacao.Telas;

namespace BenchBoot.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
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
