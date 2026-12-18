using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.App.Servicos;

/// <summary>Leva o trabalho para a thread da janela, mantendo a ordem.</summary>
internal sealed class DespachanteDoWpf(Dispatcher dispatcher) : IDespachante
{
    public void Executar(Action acao)
    {
        if (dispatcher.CheckAccess())
        {
            acao();
        }
        else
        {
            dispatcher.BeginInvoke(acao);
        }
    }
}

/// <summary>Abre só endereços HTTPS, no navegador padrão.</summary>
internal sealed class NavegadorDoWindows : INavegadorExterno
{
    public void Abrir(Uri endereco)
    {
        if (endereco.Scheme == Uri.UriSchemeHttps)
        {
            using var _ = Process.Start(new ProcessStartInfo(endereco.AbsoluteUri) { UseShellExecute = true });
        }
    }
}

/// <summary>Ejeta pela mesma ação do Explorer ("Ejetar"), sem P/Invoke.</summary>
internal sealed class EjetorDoWindows : IEjetorDeUnidade
{
    private const int MeuComputador = 17;

    public Resultado Ejetar(char letra)
    {
        try
        {
            var tipo = Type.GetTypeFromProgID("Shell.Application");
            if (tipo is null)
            {
                return Resultado.Falhou("ejetar.falhou", "O Windows não ofereceu a ação de ejetar. Use \"Remover hardware com segurança\".");
            }

            var shell = Activator.CreateInstance(tipo)!;
            var computador = Chamar(shell, "NameSpace", MeuComputador);
            var unidade = computador is null ? null : Chamar(computador, "ParseName", $"{char.ToUpperInvariant(letra)}:");
            if (unidade is null)
            {
                return Resultado.Falhou("ejetar.nao-encontrado", $"A unidade {letra}: não está mais conectada.");
            }

            Chamar(unidade, "InvokeVerb", "Eject");
            return Resultado.Sucedeu();
        }
        catch (Exception erro) when (erro is COMException or InvalidOperationException or MissingMethodException or TargetInvocationException)
        {
            return Resultado.Falhou("ejetar.falhou", $"Não deu para ejetar {letra}:. Use \"Remover hardware com segurança\". ({erro.Message})");
        }
    }

    // Chamada por IDispatch (late binding) a um objeto COM do Shell.
    private static object? Chamar(object alvo, string metodo, object argumento) =>
        alvo.GetType().InvokeMember(metodo, BindingFlags.InvokeMethod, binder: null, alvo, [argumento], CultureInfo.InvariantCulture);
}

/// <summary>Registro do dia em %LOCALAPPDATA%\BenchBoot\registros.</summary>
internal sealed class RegistroEmArquivo(string pasta) : IRegistroDoApp
{
    private readonly Lock _trava = new();

    private string Arquivo => Path.Join(pasta, $"bbmaker-{DateTime.Now:yyyy-MM-dd}.log");

    public static RegistroEmArquivo DoUsuario() => new(Path.Join(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BenchBoot", "registros"));

    public void Escrever(string linha)
    {
        lock (_trava)
        {
            try
            {
                Directory.CreateDirectory(pasta);
                File.AppendAllText(Arquivo, linha + Environment.NewLine);
            }
            catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
            {
                // O registro é ajuda, não pode parar a montagem.
            }
        }
    }

    public void Abrir()
    {
        if (File.Exists(Arquivo))
        {
            using var _ = Process.Start(new ProcessStartInfo(Arquivo) { UseShellExecute = true });
        }
    }
}
