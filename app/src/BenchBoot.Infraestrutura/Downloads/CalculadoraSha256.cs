using System.Security.Cryptography;
using BenchBoot.Aplicacao.Downloads;

namespace BenchBoot.Infraestrutura.Downloads;

public sealed class CalculadoraSha256 : ICalculadoraDeHash
{
    public async Task<string> Sha256Async(string caminho, CancellationToken cancelamento)
    {
        await using var arquivo = new FileStream(
            caminho, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, useAsync: true);
        var hash = await SHA256.HashDataAsync(arquivo, cancelamento);
        return Convert.ToHexStringLower(hash);
    }
}
