using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Infraestrutura.Discos;

/// <summary>Lê os discos pelo WMI do Windows (Storage Management API e Win32_DiskDrive).</summary>
[SupportedOSPlatform("windows")]
public sealed class DiscosPeloWmi : IListaDeDiscos
{
    private const string Armazenamento = @"root\Microsoft\Windows\Storage";
    private const string Padrao = @"root\cimv2";

    public Task<Resultado<IReadOnlyList<Disco>>> ListarAsync(CancellationToken cancelamento) =>
        Task.Run(Listar, cancelamento);

    private static Resultado<IReadOnlyList<Disco>> Listar()
    {
        try
        {
            var midias = Consultar(Padrao, "SELECT Index, MediaType FROM Win32_DiskDrive")
                .ToDictionary(d => Convert.ToInt32(d["Index"], CultureInfo.InvariantCulture), d => d["MediaType"] as string);
            var discos = Consultar(Armazenamento, "SELECT Number, FriendlyName, Size, BusType, IsSystem, IsBoot FROM MSFT_Disk")
                .Where(d => d["Number"] is not null)
                .Select(d => LerDisco(d, midias));
            var particoes = Consultar(Armazenamento, "SELECT DiskNumber, DriveLetter FROM MSFT_Partition")
                .Select(p => new ParticaoDoWindows(Convert.ToInt32(p["DiskNumber"], CultureInfo.InvariantCulture), Convert.ToChar(p["DriveLetter"] ?? '\0', CultureInfo.InvariantCulture)));
            return Resultado.Sucedeu(MapeadorDeDiscos.Montar(discos.ToList(), particoes.ToList()));
        }
        catch (Exception erro) when (erro is ManagementException or COMException or UnauthorizedAccessException)
        {
            return Resultado.Falhou<IReadOnlyList<Disco>>("discos.leitura", $"Não foi possível ler os discos: {erro.Message}");
        }
    }

    private static DiscoDoWindows LerDisco(ManagementBaseObject d, Dictionary<int, string?> midias)
    {
        var numero = Convert.ToInt32(d["Number"], CultureInfo.InvariantCulture);
        return new DiscoDoWindows(
            numero,
            d["FriendlyName"] as string ?? string.Empty,
            Convert.ToInt64(d["Size"] ?? 0UL, CultureInfo.InvariantCulture),
            Convert.ToInt32(d["BusType"] ?? 0, CultureInfo.InvariantCulture),
            d["IsSystem"] is true,
            d["IsBoot"] is true,
            midias.GetValueOrDefault(numero));
    }

    private static List<ManagementBaseObject> Consultar(string escopo, string consulta)
    {
        using var buscador = new ManagementObjectSearcher(escopo, consulta);
        using var resultados = buscador.Get();
        return [.. resultados.Cast<ManagementBaseObject>()];
    }
}
