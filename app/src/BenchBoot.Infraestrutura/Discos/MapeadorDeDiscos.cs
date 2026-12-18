using System.Globalization;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Infraestrutura.Discos;

/// <summary>Disco como o Win32_DiskDrive descreve.</summary>
internal sealed record DiscoDoWindows(int Numero, string Nome, long Bytes, string? Interface, string? TipoDeMidia);

/// <summary>Partição de um disco: letra (ou '\0' sem letra) e se é a partição de boot.</summary>
internal sealed record ParticaoDoWindows(int Disco, char Letra, bool EhBoot = false);

/// <summary>
/// Traduz o que o WMI (classes Win32_*, legíveis sem administrador) devolve para o
/// <see cref="Disco"/> do Domínio.
/// </summary>
internal static class MapeadorDeDiscos
{
    private const string MidiaRemovivel = "Removable Media";
    private const string MarcaDoDisco = "Disk #";

    public static IReadOnlyList<Disco> Montar(
        IEnumerable<DiscoDoWindows> discos, IEnumerable<ParticaoDoWindows> particoes, char? letraDoWindows)
    {
        var lista = particoes.ToList();
        var letras = lista
            .Where(p => char.IsAsciiLetter(p.Letra))
            .GroupBy(p => p.Disco)
            .ToDictionary(g => g.Key, g => g.Min(p => char.ToUpperInvariant(p.Letra)));
        var windows = letraDoWindows is { } letraDoSistema ? char.ToUpperInvariant(letraDoSistema) : '\0';
        var doSistema = lista
            .Where(p => p.EhBoot || (windows != '\0' && char.ToUpperInvariant(p.Letra) == windows))
            .Select(p => p.Disco)
            .ToHashSet();

        return [.. discos
            .OrderBy(d => d.Numero)
            .Select(d => new Disco(
                d.Numero,
                letras.TryGetValue(d.Numero, out var letra) ? letra : null,
                d.Nome.Trim(),
                Tamanho.DeBytes(d.Bytes),
                Barramento(d.Interface),
                string.Equals(d.TipoDeMidia, MidiaRemovivel, StringComparison.OrdinalIgnoreCase),
                doSistema.Contains(d.Numero)))];
    }

    /// <summary>
    /// Lê uma linha do Win32_LogicalDiskToPartition: a partição traz "Disk #N, Partition #M"
    /// e a unidade traz "X:".
    /// </summary>
    public static ParticaoDoWindows? LerUnidade(string particao, string unidade)
    {
        var inicio = particao.IndexOf(MarcaDoDisco, StringComparison.Ordinal);
        var fim = inicio < 0 ? -1 : particao.IndexOf(',', inicio);
        if (fim < 0 || !int.TryParse(
                particao.AsSpan(inicio + MarcaDoDisco.Length, fim - inicio - MarcaDoDisco.Length),
                NumberStyles.None, CultureInfo.InvariantCulture, out var disco))
        {
            return null;
        }

        var aspas = unidade.IndexOf('"', StringComparison.Ordinal);
        return aspas >= 0 && aspas + 1 < unidade.Length && char.IsAsciiLetter(unidade[aspas + 1])
            ? new ParticaoDoWindows(disco, char.ToUpperInvariant(unidade[aspas + 1]))
            : null;
    }

    // InterfaceType do Win32_DiskDrive. NVMe e SATA modernos aparecem como "SCSI": ficam como Outro,
    // o que basta porque só USB pode virar pendrive.
    private static Barramento Barramento(string? interfaceDoDisco) => interfaceDoDisco?.ToUpperInvariant() switch
    {
        "USB" => Dominio.Discos.Barramento.Usb,
        "IDE" => Dominio.Discos.Barramento.Sata,
        _ => Dominio.Discos.Barramento.Outro,
    };
}
