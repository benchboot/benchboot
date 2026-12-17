using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Infraestrutura.Discos;

/// <summary>Disco como o WMI descreve (MSFT_Disk + MediaType do Win32_DiskDrive).</summary>
internal sealed record DiscoDoWindows(
    int Numero, string Nome, long Bytes, int TipoDeBarramento, bool EhSistema, bool EhBoot, string? TipoDeMidia);

/// <summary>Partição com letra (MSFT_Partition).</summary>
internal sealed record ParticaoDoWindows(int Disco, char Letra);

/// <summary>Traduz o que o WMI devolve para o <see cref="Disco"/> do Domínio.</summary>
internal static class MapeadorDeDiscos
{
    // Valores de BusType do MSFT_Disk (STORAGE_BUS_TYPE).
    private const int Usb = 7;
    private const int Sata = 11;
    private const int Nvme = 17;

    private const string MidiaRemovivel = "Removable Media";

    public static IReadOnlyList<Disco> Montar(IEnumerable<DiscoDoWindows> discos, IEnumerable<ParticaoDoWindows> particoes)
    {
        var letras = particoes
            .Where(p => char.IsAsciiLetter(p.Letra))
            .GroupBy(p => p.Disco)
            .ToDictionary(g => g.Key, g => g.Min(p => char.ToUpperInvariant(p.Letra)));

        return [.. discos
            .OrderBy(d => d.Numero)
            .Select(d => new Disco(
                d.Numero,
                letras.TryGetValue(d.Numero, out var letra) ? letra : null,
                d.Nome.Trim(),
                Tamanho.DeBytes(d.Bytes),
                Barramento(d.TipoDeBarramento),
                string.Equals(d.TipoDeMidia, MidiaRemovivel, StringComparison.OrdinalIgnoreCase),
                d.EhSistema || d.EhBoot))];
    }

    private static Barramento Barramento(int tipo) => tipo switch
    {
        Usb => Dominio.Discos.Barramento.Usb,
        Sata => Dominio.Discos.Barramento.Sata,
        Nvme => Dominio.Discos.Barramento.Nvme,
        _ => Dominio.Discos.Barramento.Outro,
    };
}
