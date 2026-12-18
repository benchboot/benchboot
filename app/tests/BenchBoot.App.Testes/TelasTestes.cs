using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Apresentacao.Telas;
using BenchBoot.Apresentacao.Testes;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using NSubstitute;

namespace BenchBoot.App.Testes;

/// <summary>Abre as cinco telas de verdade (XAML + ViewModels com dublês) e confere os bindings.</summary>
public class TelasTestes
{
    [Fact]
    public void CincoTelas_AbremSemErroDeBindingESalvamImagem()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "As telas WPF só abrem no Windows.");
        Exception? falha = null;
        var thread = new Thread(() =>
        {
            try
            {
                PercorrerAsTelas();
            }
            catch (Exception erro)
            {
                falha = erro;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (falha is not null)
        {
            throw new InvalidOperationException("Falha ao abrir as telas.", falha);
        }
    }

    private static void PercorrerAsTelas()
    {
        var erros = new ErrosDeBinding();
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(erros);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;

        var app = new App();
        app.InitializeComponent();
        var pasta = Path.Join(AppContext.BaseDirectory, "telas");
        Directory.CreateDirectory(pasta);

        var ambiente = new Ambiente();
        var copiaLiberada = new TaskCompletionSource<Resultado>();
        ambiente.Arquivos.CopiarAsync(default!, default, default!, default, default).ReturnsForAnyArgs(c =>
        {
            if (c.ArgAt<string>(2) != "memtest.iso")
            {
                c.Arg<IProgress<long>?>()?.Report(300L * 1024 * 1024);
                return Task.FromResult(Resultado.Sucedeu());
            }

            return copiaLiberada.Task;
        });
        var modelo = ambiente.Janela();
        var janela = new JanelaPrincipal
        {
            DataContext = modelo,
            Width = 1440,
            Height = 900,
            Left = -20000,
            Top = 0,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowInTaskbar = false,
        };
        janela.Show();
        modelo.IniciarAsync().GetAwaiter().GetResult();

        Salvar(janela, pasta, "1-inicio");
        modelo.Inicio.PrepararNovoCommand.Execute(null);
        Salvar(janela, pasta, "2-pendrive");
        var pendrive = (PendriveViewModel)modelo.TelaAtual;
        pendrive.Confirmacao = "F";
        ambiente.Estado('F', new EstadoDoPendrive(Tamanho.DeGiB(29), TemVentoy: true, null));
        pendrive.AvancarCommand.Execute(null);
        Salvar(janela, pasta, "3-conteudo");
        ((ConteudoViewModel)modelo.TelaAtual).MontarCommand.Execute(null);
        Salvar(janela, pasta, "4-montagem");
        copiaLiberada.SetResult(Resultado.Sucedeu());
        Processar();
        Salvar(janela, pasta, "5-pronto");

        janela.Close();
        app.Shutdown();
        if (erros.Mensagens.Count > 0)
        {
            throw new InvalidOperationException("Erros de binding no XAML:\n" + string.Join('\n', erros.Mensagens));
        }
    }

    private static void Salvar(Window janela, string pasta, string nome)
    {
        Processar();
        var conteudo = (FrameworkElement)janela.Content;
        var imagem = new RenderTargetBitmap((int)conteudo.ActualWidth, (int)conteudo.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        imagem.Render(conteudo);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(imagem));
        using var arquivo = File.Create(Path.Join(pasta, nome + ".png"));
        png.Save(arquivo);
    }

    // Deixa o WPF aplicar bindings, layout e renderização antes da foto.
    private static void Processar()
    {
        for (var i = 0; i < 5; i++)
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }

    private sealed class ErrosDeBinding : TraceListener
    {
        public List<string> Mensagens { get; } = [];

        public override void Write(string? message)
        {
        }

        public override void WriteLine(string? message)
        {
            if (message is not null)
            {
                Mensagens.Add(message);
            }
        }
    }
}
