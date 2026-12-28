using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Menu;
using BenchBoot.Dominio.Montagem;

namespace BenchBoot.Infraestrutura.Gravacao;

/// <summary>Espaço livre e nome do volume de uma unidade.</summary>
public sealed record VolumeDaUnidade(long BytesLivres, string Rotulo);

/// <summary>
/// Arquivos na raiz do pendrive. Só grava nomes conhecidos (ISOs com nome seguro, o menu, o
/// registro, o tema e a pasta de laudos), e nunca fora da unidade.
/// </summary>
public sealed class ArquivosDoPendrive(Func<char, string> raizDaUnidade, Func<string, VolumeDaUnidade> volume)
    : IArquivosDoPendrive
{
    /// <summary>Rótulo que o Ventoy dá à partição de dados.</summary>
    public const string RotuloDoVentoy = "Ventoy";

    /// <summary>Arquivo vazio que faz o Ventoy ignorar pastas de dados ao procurar imagens.</summary>
    public const string ArquivoIgnorarDoVentoy = ".ventoyignore";

    private const string PrefixoDoTema = "tema/";
    private const string SufixoParcial = ".parcial";
    private const int TamanhoDoBloco = 4 * 1024 * 1024;

    private static readonly HashSet<string> TextosPermitidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "ventoy/ventoy.json",
        RegistroDoPendrive.NomeDoArquivo,
    };

    private static readonly HashSet<string> PastasPermitidas = new(StringComparer.Ordinal)
    {
        "Laudos",
    };

    /// <summary>Unidades do Windows: <c>F:\</c> e o espaço lido pelo <see cref="DriveInfo"/>.</summary>
    public static ArquivosDoPendrive DoWindows() => new(
        letra => $"{char.ToUpperInvariant(letra)}:\\",
        raiz =>
        {
            var unidade = new DriveInfo(raiz);
            return new VolumeDaUnidade(unidade.AvailableFreeSpace, unidade.VolumeLabel);
        });

    public async Task<Resultado<EstadoDoPendrive>> LerAsync(char letra, CancellationToken cancelamento)
    {
        try
        {
            var raiz = raizDaUnidade(letra);
            var info = volume(raiz);
            var registro = await LerRegistroAsync(raiz, cancelamento);
            return Resultado.Sucedeu(new EstadoDoPendrive(
                Tamanho.DeBytes(info.BytesLivres),
                string.Equals(info.Rotulo, RotuloDoVentoy, StringComparison.OrdinalIgnoreCase),
                registro?.Valor,
                registro is { Sucesso: false }));
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Resultado.Falhou<EstadoDoPendrive>("pendrive.leitura", Textos.PendriveIlegivel(letra, erro.Message));
        }
    }

    public async Task<Resultado> CopiarAsync(
        string origem, char letra, string arquivo, IProgress<long>? progresso, CancellationToken cancelamento)
    {
        if (!IsoDoCatalogo.NomeDeArquivoSeguro(arquivo))
        {
            return NomeRecusado(arquivo);
        }

        var final = Path.Join(raizDaUnidade(letra), arquivo);
        var parcial = final + SufixoParcial;
        try
        {
            await CopiarConteudoAsync(origem, parcial, progresso, cancelamento);
            File.Move(parcial, final, overwrite: true);
            return Resultado.Sucedeu();
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
            ApagarSemErro(parcial);
            return Resultado.Falhou("pendrive.gravacao", Textos.PendriveFalhaAoCopiar(arquivo, letra, erro.Message));
        }
        catch (OperationCanceledException)
        {
            ApagarSemErro(parcial);
            throw;
        }
    }

    public Resultado Apagar(char letra, string arquivo)
    {
        if (!IsoDoCatalogo.NomeDeArquivoSeguro(arquivo))
        {
            return NomeRecusado(arquivo);
        }

        return Gravar(letra, arquivo, () => File.Delete(Path.Join(raizDaUnidade(letra), arquivo)));
    }

    public Resultado GravarTexto(char letra, string caminho, string conteudo)
    {
        if (!TextosPermitidos.Contains(caminho))
        {
            return NomeRecusado(caminho);
        }

        return Gravar(letra, caminho, () =>
        {
            var destino = Path.Join(raizDaUnidade(letra), caminho.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            File.WriteAllText(destino, conteudo);
        });
    }

    public Resultado GravarTema(char letra) => Gravar(letra, MenuDoVentoy.PastaDoTema, () =>
    {
        var app = typeof(ArquivosDoPendrive).Assembly;
        var pasta = Path.Join(raizDaUnidade(letra), MenuDoVentoy.PastaDoTema.Replace('/', Path.DirectorySeparatorChar));
        foreach (var nome in app.GetManifestResourceNames().Where(n => n.StartsWith(PrefixoDoTema, StringComparison.Ordinal)))
        {
            var destino = Path.Join(pasta, nome[PrefixoDoTema.Length..].Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            using var origem = app.GetManifestResourceStream(nome)!;
            using var escrita = File.Create(destino);
            origem.CopyTo(escrita);
        }
    });

    public Resultado CriarPasta(char letra, string pasta)
    {
        if (!PastasPermitidas.Contains(pasta))
        {
            return NomeRecusado(pasta);
        }

        return Gravar(letra, pasta, () =>
        {
            var destino = Path.Join(raizDaUnidade(letra), pasta);
            Directory.CreateDirectory(destino);
            var ignorar = Path.Join(destino, ArquivoIgnorarDoVentoy);
            if (!File.Exists(ignorar))
            {
                File.WriteAllBytes(ignorar, []);
            }
        });
    }

    private static async Task<Resultado<RegistroDoPendrive>?> LerRegistroAsync(string raiz, CancellationToken cancelamento)
    {
        var caminho = Path.Join(raiz, RegistroDoPendrive.NomeDoArquivo);
        return File.Exists(caminho) ? RegistroDoPendrive.Ler(await File.ReadAllTextAsync(caminho, cancelamento)) : null;
    }

    private static async Task CopiarConteudoAsync(
        string origem, string destino, IProgress<long>? progresso, CancellationToken cancelamento)
    {
        await using var leitura = new FileStream(origem, FileMode.Open, FileAccess.Read, FileShare.Read, TamanhoDoBloco, useAsync: true);
        await using (var escrita = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None, TamanhoDoBloco, useAsync: true))
        {
            var bloco = new byte[TamanhoDoBloco];
            long total = 0;
            int lidos;
            while ((lidos = await leitura.ReadAsync(bloco, cancelamento)) > 0)
            {
                await escrita.WriteAsync(bloco.AsMemory(0, lidos), cancelamento);
                total += lidos;
                progresso?.Report(total);
            }

            // Garante que está no pendrive (e não só no cache do Windows) antes de dar como copiado.
            escrita.Flush(flushToDisk: true);
        }
    }

    private static Resultado Gravar(char letra, string nome, Action acao)
    {
        try
        {
            acao();
            return Resultado.Sucedeu();
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
            return Resultado.Falhou("pendrive.gravacao", Textos.PendriveFalhaAoGravar(nome, letra, erro.Message));
        }
    }

    private static void ApagarSemErro(string caminho)
    {
        try
        {
            File.Delete(caminho);
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
            // Sobra um .parcial, que o Ventoy não mostra no menu; a próxima cópia sobrescreve.
        }
    }

    private static Resultado NomeRecusado(string nome) =>
        Resultado.Falhou("pendrive.nome-recusado", Textos.PendriveNomeRecusado(nome));
}
