namespace BenchBoot.Aplicacao.Downloads;

public interface ICalculadoraDeHash
{
    /// <summary>SHA-256 do arquivo, em hexadecimal.</summary>
    Task<string> Sha256Async(string caminho, CancellationToken cancelamento);
}
