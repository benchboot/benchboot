using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Infraestrutura.Discos;

/// <summary>
/// Lê os discos pelas classes Win32_* do WMI, que um usuário comum consegue ler: o app não
/// precisa rodar como administrador para listar os pendrives.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class DiscosPeloWmi : IListaDeDiscos
{
    private const string Padrao = @"root\cimv2";

    public Task<Resultado<IReadOnlyList<Disco>>> ListarAsync(CancellationToken cancelamento) =>
        Task.Run(Listar, cancelamento);

    private static Resultado<IReadOnlyList<Disco>> Listar()
    {
        try
        {
            var discos = Consultar("SELECT Index, Model, Size, InterfaceType, MediaType FROM Win32_DiskDrive")
                .Where(d => d["Index"] is not null)
                .Select(LerDisco);
            var unidades = Consultar("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition")
                .Select(u => MapeadorDeDiscos.LerUnidade(u["Antecedent"] as string ?? string.Empty, u["Dependent"] as string ?? string.Empty))
                .OfType<ParticaoDoWindows>();
            var boot = Consultar("SELECT DiskIndex FROM Win32_DiskPartition WHERE BootPartition = TRUE")
                .Select(p => new ParticaoDoWindows(Convert.ToInt32(p["DiskIndex"], CultureInfo.InvariantCulture), '\0', EhBoot: true));
            return Resultado.Sucedeu(MapeadorDeDiscos.Montar(discos.ToList(), [.. unidades, .. boot], LetraDoWindows()));
        }
        catch (Exception erro) when (erro is ManagementException or COMException or UnauthorizedAccessException)
        {
            return Resultado.Falhou<IReadOnlyList<Disco>>("discos.leitura", $"Não foi possível ler os discos: {erro.Message}");
        }
    }

    private static char? LetraDoWindows() =>
        Path.GetPathRoot(Environment.SystemDirectory) is [var letra, ':', ..] ? letra : null;

    private static DiscoDoWindows LerDisco(ManagementBaseObject d) => new(
        Convert.ToInt32(d["Index"], CultureInfo.InvariantCulture),
        d["Model"] as string ?? string.Empty,
        Convert.ToInt64(d["Size"] ?? 0UL, CultureInfo.InvariantCulture),
        d["InterfaceType"] as string,
        d["MediaType"] as string);

    private static List<ManagementBaseObject> Consultar(string consulta)
    {
        using var buscador = new ManagementObjectSearcher(Padrao, consulta);
        using var resultados = buscador.Get();
        return [.. resultados.Cast<ManagementBaseObject>()];
    }
}
