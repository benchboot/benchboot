using BenchBoot.Dominio.Comum;

namespace BenchBoot.Aplicacao.Catalogo;

/// <summary>Um arquivo anexado a um Release. <paramref name="Endereco"/> serve para baixar.</summary>
public sealed record ArquivoDoRelease(string Nome, long Bytes, Uri Endereco);

/// <summary>Um Release publicado, com a tag e os arquivos anexados.</summary>
public sealed record ReleasePublicado(string Tag, IReadOnlyList<ArquivoDoRelease> Arquivos);

/// <summary>Onde os Releases estão publicados (GitHub).</summary>
public interface IFonteDeReleases
{
    /// <summary>
    /// Releases do repositório (<c>dono/nome</c>). Falha com <c>releases.sem-acesso</c> quando o
    /// repositório é privado e a conta não tem acesso (ou ninguém entrou).
    /// </summary>
    Task<Resultado<IReadOnlyList<ReleasePublicado>>> ListarAsync(string repositorio, CancellationToken cancelamento);

    /// <summary>Conteúdo de um arquivo pequeno de texto do Release, como o <c>SHA256SUMS</c>.</summary>
    Task<Resultado<string>> LerTextoAsync(ArquivoDoRelease arquivo, CancellationToken cancelamento);
}
