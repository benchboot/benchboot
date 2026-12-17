using System.Diagnostics;

namespace BenchBoot.Infraestrutura.Discos;

/// <summary>Executa sem shell e com a lista de argumentos separada, sem montar linha de comando em texto.</summary>
public sealed class ExecutorDeProcessos : IExecutorDeProcessos
{
    public async Task<int> ExecutarAsync(string programa, IReadOnlyList<string> argumentos, string pasta)
    {
        var inicio = new ProcessStartInfo(programa)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = pasta,
        };
        foreach (var argumento in argumentos)
        {
            inicio.ArgumentList.Add(argumento);
        }

        using var processo = Process.Start(inicio)
            ?? throw new InvalidOperationException($"O Windows não iniciou {Path.GetFileName(programa)}.");
        await processo.WaitForExitAsync();
        return processo.ExitCode;
    }
}
