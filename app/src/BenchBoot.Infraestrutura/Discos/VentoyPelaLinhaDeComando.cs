using System.ComponentModel;
using System.Globalization;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Infraestrutura.Discos;

/// <summary>Pasta do Ventoy que acompanha o app e o SHA-256 esperado do Ventoy2Disk.exe dela.</summary>
public sealed record VentoyFixado(string Pasta, string Sha256DoExecutavel)
{
    public string Executavel => Path.Join(Pasta, "Ventoy2Disk.exe");
}

/// <summary>
/// Chama o modo VTOYCLI do Ventoy2Disk.exe, só depois de conferir o hash do executável.
/// O resultado vem do cli_done.txt (0 = sucesso) e o progresso do cli_percent.txt.
/// </summary>
public sealed class VentoyPelaLinhaDeComando(
    VentoyFixado ventoy, ICalculadoraDeHash hash, IExecutorDeProcessos executor, TimeSpan intervaloDoProgresso)
    : IVentoy
{
    private const string ArquivoDeConclusao = "cli_done.txt";
    private const string ArquivoDeProgresso = "cli_percent.txt";
    private const string ArquivoDeLog = "cli_log.txt";

    /// <summary>O Windows recusou abrir o disco (ERROR_ACCESS_DENIED): o Ventoy rodou sem administrador.</summary>
    private const string AcessoNegado = "status:5";

    // ERROR_CANCELLED: o técnico clicou em "Não" no pedido de elevação do Windows.
    private const int ElevacaoCancelada = 1223;

    public VentoyPelaLinhaDeComando(VentoyFixado ventoy, ICalculadoraDeHash hash, IExecutorDeProcessos executor)
        : this(ventoy, hash, executor, TimeSpan.FromMilliseconds(500))
    {
    }

    public Task<Resultado> InstalarAsync(Disco disco, OpcoesDoVentoy opcoes, IProgress<int>? progresso) =>
        RodarAsync(ArgumentosDoVentoy.Instalar(disco, opcoes), progresso);

    public Task<Resultado> AtualizarAsync(Disco disco, OpcoesDoVentoy opcoes, IProgress<int>? progresso) =>
        RodarAsync(ArgumentosDoVentoy.Atualizar(disco, opcoes), progresso);

    private async Task<Resultado> RodarAsync(IReadOnlyList<string> argumentos, IProgress<int>? progresso)
    {
        if (!File.Exists(ventoy.Executavel))
        {
            return Resultado.Falhou("ventoy.ausente", "O Ventoy2Disk.exe não está na pasta do app. Reinstale o app.");
        }

        // O executável fica travado contra escrita desde a conferência do hash até o Ventoy
        // terminar: ninguém troca o arquivo entre a conferência e a elevação.
        using var trava = new FileStream(ventoy.Executavel, FileMode.Open, FileAccess.Read, FileShare.Read);
        var conferencia = await ConferirExecutavelAsync();
        if (!conferencia.Sucesso)
        {
            return conferencia;
        }

        ApagarResultadosAntigos();
        try
        {
            var execucao = executor.ExecutarAsync(ventoy.Executavel, argumentos, ventoy.Pasta);
            while (!execucao.IsCompleted)
            {
                try
                {
                    await execucao.WaitAsync(intervaloDoProgresso);
                }
                catch (TimeoutException)
                {
                    InformarProgresso(progresso);
                }
            }

            await execucao;
        }
        catch (Win32Exception erro) when (erro.NativeErrorCode == ElevacaoCancelada)
        {
            return Resultado.Falhou("ventoy.cancelado", "A gravação precisa da permissão de administrador, e ela foi recusada. Tente de novo e clique em Sim.");
        }
        catch (Win32Exception erro)
        {
            return Resultado.Falhou("ventoy.nao-abriu", $"O Windows não abriu o Ventoy: {erro.Message}");
        }

        InformarProgresso(progresso);
        return LerConclusao();
    }

    private async Task<Resultado> ConferirExecutavelAsync()
    {
        var atual = await hash.Sha256Async(ventoy.Executavel, CancellationToken.None);
        return string.Equals(atual, ventoy.Sha256DoExecutavel, StringComparison.OrdinalIgnoreCase)
            ? Resultado.Sucedeu()
            : Resultado.Falhou("ventoy.adulterado", "O Ventoy2Disk.exe foi alterado e não será usado. Reinstale o app.");
    }

    private void ApagarResultadosAntigos()
    {
        File.Delete(Path.Join(ventoy.Pasta, ArquivoDeConclusao));
        File.Delete(Path.Join(ventoy.Pasta, ArquivoDeProgresso));
    }

    private void InformarProgresso(IProgress<int>? progresso)
    {
        if (progresso is not null && LerTexto(ArquivoDeProgresso) is { } texto
            && int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out var porcento))
        {
            progresso.Report(Math.Clamp(porcento, 0, 100));
        }
    }

    private Resultado LerConclusao() => LerTexto(ArquivoDeConclusao) switch
    {
        "0" => Resultado.Sucedeu(),
        null => Resultado.Falhou("ventoy.sem-resultado", "O Ventoy fechou sem dizer se terminou. Veja o registro."),
        _ => MotivoDaFalha(),
    };

    /// <summary>Explica a falha pelo log desta execução (o Ventoy acrescenta ao mesmo cli_log.txt a cada vez).</summary>
    private Resultado MotivoDaFalha()
    {
        var linhas = LinhasDaUltimaExecucao();
        if (linhas.Any(l => l.EndsWith(AcessoNegado, StringComparison.Ordinal) || l.Contains(AcessoNegado + " ", StringComparison.Ordinal)))
        {
            return Resultado.Falhou("ventoy.sem-admin",
                "O Ventoy rodou sem permissão de administrador e não conseguiu abrir o pendrive. "
                + "Se o Controle de Conta de Usuário (UAC) estiver desligado neste PC, feche o BB Maker e abra com \"Executar como administrador\".");
        }

        var motivo = linhas.FirstOrDefault(l => l.Contains("[ERROR]", StringComparison.Ordinal) && !l.Contains("CLI FAILED", StringComparison.Ordinal))
            ?? linhas.LastOrDefault() ?? string.Empty;
        return Resultado.Falhou("ventoy.falhou", $"O Ventoy não conseguiu gravar o pendrive. {motivo}".TrimEnd());
    }

    private List<string> LinhasDaUltimaExecucao()
    {
        var linhas = LerTexto(ArquivoDeLog)?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        var inicio = Array.FindLastIndex(linhas, l => l.Contains("] Ventoy CLI install", StringComparison.Ordinal)
            || l.Contains("] Ventoy CLI update", StringComparison.Ordinal));
        return [.. linhas.Skip(Math.Max(0, inicio))];
    }

    private string? LerTexto(string arquivo)
    {
        var caminho = Path.Join(ventoy.Pasta, arquivo);
        try
        {
            return File.Exists(caminho) ? File.ReadAllText(caminho).Trim() : null;
        }
        catch (IOException)
        {
            // O Ventoy pode estar escrevendo o arquivo nesse instante; a próxima leitura pega.
            return null;
        }
    }
}

/// <summary>Argumentos do VTOYCLI. Sem /NOUSBCheck: o próprio Ventoy também recusa disco que não seja USB.</summary>
internal static class ArgumentosDoVentoy
{
    public static IReadOnlyList<string> Instalar(Disco disco, OpcoesDoVentoy opcoes) => Montar("/I", disco, opcoes);

    public static IReadOnlyList<string> Atualizar(Disco disco, OpcoesDoVentoy opcoes) => Montar("/U", disco, opcoes);

    private static List<string> Montar(string comando, Disco disco, OpcoesDoVentoy opcoes)
    {
        List<string> argumentos = ["VTOYCLI", comando, string.Create(CultureInfo.InvariantCulture, $"/PhyDrive:{disco.Numero}")];
        if (opcoes.Gpt && comando == "/I")
        {
            argumentos.Add("/GPT");
        }

        if (!opcoes.SecureBoot)
        {
            argumentos.Add("/NOSB");
        }

        return argumentos;
    }
}
