using System.Globalization;
using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Apresentacao.Comum;

/// <summary>
/// Números e datas no formato regional do Windows (CurrentCulture): "3,1 GB" no Brasil, "3.1 GB" nos EUA.
/// O idioma dos textos vem à parte, do idioma de exibição (CurrentUICulture).
/// </summary>
public static class Formatar
{
    private static CultureInfo Regional => CultureInfo.CurrentCulture;

    public static string Tamanho(Tamanho tamanho) => Bytes(tamanho.Bytes);

    /// <summary>Em GB (1024³) com uma casa; abaixo de 1 GB, em MB.</summary>
    public static string Bytes(long bytes)
    {
        const double Gb = 1024d * 1024 * 1024;
        const double Mb = 1024d * 1024;
        return bytes >= Gb / 10
            ? string.Format(Regional, "{0:0.0} GB", bytes / Gb)
            : string.Format(Regional, "{0:0} MB", Math.Ceiling(bytes / Mb));
    }

    public static string Duracao(TimeSpan tempo) => tempo.TotalMinutes >= 1
        ? string.Format(Regional, "{0} min {1} s", (int)tempo.TotalMinutes, tempo.Seconds)
        : string.Format(Regional, "{0} s", Math.Max(0, (int)Math.Round(tempo.TotalSeconds)));

    /// <summary>Data curta e hora do Windows: "19/12/2026 · 16:52" ou "12/19/2026 · 4:52 PM".</summary>
    public static string Data(DateTimeOffset quando)
    {
        var local = quando.ToLocalTime();
        return $"{local.ToString("d", Regional)} · {local.ToString("t", Regional)}";
    }

    /// <summary>Hora com segundos, para o registro da montagem.</summary>
    public static string Hora(DateTimeOffset quando) => quando.ToLocalTime().ToString("T", Regional);
}
