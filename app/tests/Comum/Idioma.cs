using System.Globalization;

namespace BenchBoot.Testes.Comum;

/// <summary>
/// Troca o idioma do Windows simulado durante um teste. Os testes rodam em pt-BR (xunit.runner.json);
/// os que verificam outro idioma usam <c>using var _ = Idioma.Usar("en-US");</c>.
/// </summary>
internal sealed class Idioma : IDisposable
{
    private readonly CultureInfo _interface = CultureInfo.CurrentUICulture;
    private readonly CultureInfo _formatos = CultureInfo.CurrentCulture;

    private Idioma(string interfaceDoWindows, string formatoRegional)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(interfaceDoWindows);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(formatoRegional);
    }

    /// <summary>Idioma de exibição e formato regional iguais.</summary>
    public static Idioma Usar(string cultura) => new(cultura, cultura);

    /// <summary>Idioma de exibição e formato regional diferentes (ex.: Windows em inglês com formato do Brasil).</summary>
    public static Idioma Usar(string interfaceDoWindows, string formatoRegional) => new(interfaceDoWindows, formatoRegional);

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _interface;
        CultureInfo.CurrentCulture = _formatos;
    }
}
