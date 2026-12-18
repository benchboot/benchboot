namespace BenchBoot.Dominio.Catalogo;

/// <summary>
/// Lê os hashes publicados nos Releases, no formato do <c>sha256sum</c>
/// (<c>SHA256SUMS</c> e <c>arquivo.iso.sha256</c>): uma linha "hash  nome" por arquivo.
/// </summary>
public static class ListaDeHashes
{
    private const int TamanhoDoHash = 64;

    /// <summary>Hash em minúsculas por nome de arquivo. Linhas fora do formato são ignoradas.</summary>
    public static IReadOnlyDictionary<string, string> Ler(string texto)
    {
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var validas = texto.Split('\n').Select(linha => LerLinha(linha.TrimEnd('\r'))).Where(lida => lida.HasValue);
        foreach (var (nome, hash) in validas.Select(lida => lida!.Value))
        {
            hashes[nome] = hash;
        }

        return hashes;
    }

    private static (string Nome, string Hash)? LerLinha(string linha)
    {
        if (linha.Length <= TamanhoDoHash || !char.IsWhiteSpace(linha[TamanhoDoHash]))
        {
            return null;
        }

        var hash = linha[..TamanhoDoHash];
        // O asterisco antes do nome é o modo binário do sha256sum; "./" aparece quando o nome veio com pasta.
        var nome = linha[TamanhoDoHash..].TrimStart().TrimStart('*');
        nome = (nome.StartsWith("./", StringComparison.Ordinal) ? nome[2..] : nome).Trim();
        return hash.All(char.IsAsciiHexDigit) && nome.Length > 0 ? (nome, hash.ToLowerInvariant()) : null;
    }
}
