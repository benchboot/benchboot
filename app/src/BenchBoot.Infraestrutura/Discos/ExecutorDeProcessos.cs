using System.Diagnostics;

namespace BenchBoot.Infraestrutura.Discos;

/// <summary>
/// Roda um programa e espera ele terminar. Com <paramref name="comoAdministrador"/>, só esse
/// programa pede elevação ao Windows (UAC); o app continua como usuário comum.
/// </summary>
public sealed class ExecutorDeProcessos(bool comoAdministrador = false) : IExecutorDeProcessos
{
    public async Task<int> ExecutarAsync(string programa, IReadOnlyList<string> argumentos, string pasta)
    {
        var inicio = new ProcessStartInfo(programa)
        {
            UseShellExecute = comoAdministrador,
            CreateNoWindow = true,
            WorkingDirectory = pasta,
        };
        if (comoAdministrador)
        {
            inicio.Verb = "runas";
            inicio.WindowStyle = ProcessWindowStyle.Hidden;
        }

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
