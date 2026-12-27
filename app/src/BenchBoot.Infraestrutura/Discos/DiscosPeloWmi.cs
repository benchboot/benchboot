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
            var storage = DiscosPeloStorage();
            var discos = Consultar("SELECT Index, Model, Size, InterfaceType, MediaType, PNPDeviceID FROM Win32_DiskDrive")
                .Where(d => d["Index"] is not null)
                .Select(d => LerDisco(d, storage));
            var unidades = Consultar("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition")
                .Select(u => MapeadorDeDiscos.LerUnidade(u["Antecedent"] as string ?? string.Empty, u["Dependent"] as string ?? string.Empty))
                .OfType<ParticaoDoWindows>();
            var boot = Consultar("SELECT DiskIndex FROM Win32_DiskPartition WHERE BootPartition = TRUE")
                .Select(p => new ParticaoDoWindows(Convert.ToInt32(p["DiskIndex"], CultureInfo.InvariantCulture), '\0', EhBoot: true));
            return Resultado.Sucedeu(MapeadorDeDiscos.Montar(discos.ToList(), [.. unidades, .. boot], LetraDoWindows()));
        }
        catch (Exception erro) when (erro is ManagementException or COMException or UnauthorizedAccessException)
        {
            return Resultado.Falhou<IReadOnlyList<Disco>>("discos.leitura", Textos.DiscosIlegiveis(erro.Message));
        }
    }

    private static char? LetraDoWindows() =>
        Path.GetPathRoot(Environment.SystemDirectory) is [var letra, ':', ..] ? letra : null;

    // BusType 7 = USB no MSFT_Disk (Get-Disk), certo mesmo com UASP. Se o Storage Management não
    // responder, os outros sinais do Win32_DiskDrive e do Win32_DiskPartition seguem valendo.
    private static Dictionary<int, (bool Usb, bool? Sistema)> DiscosPeloStorage()
    {
        try
        {
            using var buscador = new ManagementObjectSearcher(
                @"root\Microsoft\Windows\Storage", "SELECT Number, BusType, IsBoot, IsSystem FROM MSFT_Disk");
            using var resultados = buscador.Get();
            return resultados.Cast<ManagementBaseObject>()
                .Where(d => d["Number"] is not null)
                .ToDictionary(
                    d => Convert.ToInt32(d["Number"], CultureInfo.InvariantCulture),
                    d => (
                        Convert.ToInt32(d["BusType"] ?? 0, CultureInfo.InvariantCulture) == 7,
                        EhDoSistema(d["IsBoot"] as bool?, d["IsSystem"] as bool?)));
        }
        catch (Exception erro) when (erro is ManagementException or COMException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    // Só diz "não é do sistema" com as duas respostas; faltando uma, fica nulo e vale a partição de boot.
    private static bool? EhDoSistema(bool? boot, bool? sistema) => boot | sistema;

    private static DiscoDoWindows LerDisco(ManagementBaseObject d, Dictionary<int, (bool Usb, bool? Sistema)> storage)
    {
        var numero = Convert.ToInt32(d["Index"], CultureInfo.InvariantCulture);
        var (usb, sistema) = storage.TryGetValue(numero, out var lido) ? lido : (false, null);
        return new(
            numero,
            d["Model"] as string ?? string.Empty,
            Convert.ToInt64(d["Size"] ?? 0UL, CultureInfo.InvariantCulture),
            d["InterfaceType"] as string,
            d["MediaType"] as string,
            d["PNPDeviceID"] as string,
            usb,
            sistema);
    }

    private static List<ManagementBaseObject> Consultar(string consulta)
    {
        using var buscador = new ManagementObjectSearcher(Padrao, consulta);
        using var resultados = buscador.Get();
        return [.. resultados.Cast<ManagementBaseObject>()];
    }
}
