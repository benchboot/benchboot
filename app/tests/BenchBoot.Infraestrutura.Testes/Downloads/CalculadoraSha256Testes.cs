using System.Text;
using BenchBoot.Infraestrutura.Downloads;

namespace BenchBoot.Infraestrutura.Testes.Downloads;

public sealed class CalculadoraSha256Testes : IDisposable
{
    private readonly PastaTemporaria _pasta = new();

    [Fact]
    public async Task Sha256Async_DevolveHexadecimalMinusculo()
    {
        var arquivo = _pasta.Arquivo("abc.txt");
        File.WriteAllText(arquivo, "abc", Encoding.ASCII);

        var hash = await new CalculadoraSha256().Sha256Async(arquivo, TestContext.Current.CancellationToken);

        // Vetor de teste oficial do SHA-256 para "abc" (FIPS 180-2).
        hash.ShouldBe("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
    }

    public void Dispose() => _pasta.Dispose();
}
