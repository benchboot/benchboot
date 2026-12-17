namespace BenchBoot.Infraestrutura.Testes;

/// <summary>Pasta apagada no fim de cada teste.</summary>
internal sealed class PastaTemporaria : IDisposable
{
    public PastaTemporaria()
    {
        Caminho = Path.Join(Path.GetTempPath(), "benchboot-testes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Caminho);
    }

    public string Caminho { get; }

    public string Arquivo(string nome) => Path.Join(Caminho, nome);

    public void Dispose() => Directory.Delete(Caminho, recursive: true);
}
