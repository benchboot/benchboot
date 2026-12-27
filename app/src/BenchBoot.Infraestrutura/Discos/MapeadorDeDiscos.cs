using System.Globalization;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Infraestrutura.Discos;

/// <summary>
/// Disco como o Win32_DiskDrive descreve. <paramref name="IdPnp"/> é o PNPDeviceID e
/// <paramref name="UsbPeloStorage"/> diz se o MSFT_Disk (BusType) reportou USB.
/// <paramref name="SistemaPeloStorage"/> diz se o MSFT_Disk (IsBoot, IsSystem) o deu como disco do
/// sistema; é nulo quando ele não respondeu sobre o disco.
/// </summary>
internal sealed record DiscoDoWindows(
    int Numero, string Nome, long Bytes, string? Interface, string? TipoDeMidia,
    string? IdPnp = null, bool UsbPeloStorage = false, bool? SistemaPeloStorage = null);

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
        var comWindows = lista
            .Where(p => windows != '\0' && char.ToUpperInvariant(p.Letra) == windows)
            .Select(p => p.Disco)
            .ToHashSet();
        var comBoot = lista.Where(p => p.EhBoot).Select(p => p.Disco).ToHashSet();

        return [.. discos
            .OrderBy(d => d.Numero)
            .Select(d => new Disco(
                d.Numero,
                letras.TryGetValue(d.Numero, out var letra) ? letra : null,
                d.Nome.Trim(),
                Tamanho.DeBytes(d.Bytes),
                Barramento(d),
                string.Equals(d.TipoDeMidia, MidiaRemovivel, StringComparison.OrdinalIgnoreCase),
                comWindows.Contains(d.Numero) || EhDoSistema(d, comBoot)))];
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

    // O InterfaceType do Win32_DiskDrive sozinho não basta: pendrives e SSDs USB com UASP (comuns em
    // PCs reais, USB 3) aparecem como "SCSI". Por isso também valem o BusType do MSFT_Disk e o prefixo
    // USBSTOR do PNPDeviceID. NVMe e SATA modernos seguem como Outro, o que basta porque só USB vira pendrive.
    private static Barramento Barramento(DiscoDoWindows disco) =>
        EhUsb(disco) ? Dominio.Discos.Barramento.Usb
        : string.Equals(disco.Interface, "IDE", StringComparison.OrdinalIgnoreCase) ? Dominio.Discos.Barramento.Sata
        : Dominio.Discos.Barramento.Outro;

    // No MBR, a "partição de boot" do Win32_DiskPartition é só a partição ativa, e o Ventoy marca a dele:
    // sozinha, ela esconderia todo pendrive já montado. Por isso só vale quando o MSFT_Disk não respondeu.
    private static bool EhDoSistema(DiscoDoWindows disco, HashSet<int> comBoot) =>
        disco.SistemaPeloStorage ?? comBoot.Contains(disco.Numero);

    private static bool EhUsb(DiscoDoWindows disco) =>
        disco.UsbPeloStorage
        || string.Equals(disco.Interface, "USB", StringComparison.OrdinalIgnoreCase)
        || (disco.IdPnp?.StartsWith(@"USBSTOR\", StringComparison.OrdinalIgnoreCase) ?? false);
}
