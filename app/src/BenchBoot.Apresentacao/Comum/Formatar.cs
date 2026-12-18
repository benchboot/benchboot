using System.Globalization;
using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Apresentacao.Comum;

/// <summary>Números como o técnico lê: "3,1 GB", "9 min 40 s".</summary>
public static class Formatar
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static string Tamanho(Tamanho tamanho) => Bytes(tamanho.Bytes);

    /// <summary>Em GB (1024³) com uma casa; abaixo de 1 GB, em MB.</summary>
    public static string Bytes(long bytes)
    {
        const double Gb = 1024d * 1024 * 1024;
        const double Mb = 1024d * 1024;
        return bytes >= Gb / 10
            ? string.Format(PtBr, "{0:0.0} GB", bytes / Gb)
            : string.Format(PtBr, "{0:0} MB", Math.Ceiling(bytes / Mb));
    }

    public static string Duracao(TimeSpan tempo) => tempo.TotalMinutes >= 1
        ? string.Format(PtBr, "{0} min {1} s", (int)tempo.TotalMinutes, tempo.Seconds)
        : string.Format(PtBr, "{0} s", Math.Max(0, (int)Math.Round(tempo.TotalSeconds)));

    public static string Data(DateTimeOffset quando) => quando.ToLocalTime().ToString("dd/MM · HH:mm", PtBr);

    public static string Hora(DateTimeOffset quando) => quando.ToLocalTime().ToString("HH:mm:ss", PtBr);
}
