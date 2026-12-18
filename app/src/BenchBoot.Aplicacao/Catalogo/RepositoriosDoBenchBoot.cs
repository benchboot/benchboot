namespace BenchBoot.Aplicacao.Catalogo;

/// <summary>
/// Repositório público (BB Diag e ferramentas de terceiros) e o privado do BB Live, cuja ISO
/// não pode ser redistribuída publicamente.
/// </summary>
public sealed record RepositoriosDoBenchBoot(string Publico, string BbLive)
{
    public static RepositoriosDoBenchBoot Padrao { get; } = new("benchboot/benchboot", "benchboot/bb-live");
}
