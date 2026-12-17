using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace BenchBoot.Dominio.Versoes;

/// <summary>Versão no padrão SemVer 2.0.0 (https://semver.org/lang/pt-BR/).</summary>
public sealed class VersaoSemantica : IComparable<VersaoSemantica>, IEquatable<VersaoSemantica>
{
    private readonly string[] _identificadoresPre;

    private VersaoSemantica(int maior, int menor, int correcao, string preLancamento)
    {
        Maior = maior;
        Menor = menor;
        Correcao = correcao;
        PreLancamento = preLancamento;
        _identificadoresPre = preLancamento.Length == 0 ? [] : preLancamento.Split('.');
    }

    public int Maior { get; }

    public int Menor { get; }

    public int Correcao { get; }

    /// <summary>Parte depois do hífen (ex.: <c>beta.1</c>); vazia numa versão estável.</summary>
    public string PreLancamento { get; }

    public bool EhEstavel => PreLancamento.Length == 0;

    public static bool TentarLer(string texto, [NotNullWhen(true)] out VersaoSemantica? versao)
    {
        versao = null;
        var semBuild = SepararMetadados(texto);
        if (semBuild is null)
        {
            return false;
        }

        var (nucleo, pre) = SepararPreLancamento(semBuild);
        if (pre is not null && !PreLancamentoValido(pre))
        {
            return false;
        }

        var partes = nucleo.Split('.');
        if (partes.Length != 3
            || !TentarLerNumero(partes[0], out var maior)
            || !TentarLerNumero(partes[1], out var menor)
            || !TentarLerNumero(partes[2], out var correcao))
        {
            return false;
        }

        versao = new VersaoSemantica(maior, menor, correcao, pre ?? string.Empty);
        return true;
    }

    public int CompareTo(VersaoSemantica? outra)
    {
        if (outra is null)
        {
            return 1;
        }

        var nucleo = (Maior, Menor, Correcao).CompareTo((outra.Maior, outra.Menor, outra.Correcao));
        return nucleo != 0 ? nucleo : CompararPreLancamento(_identificadoresPre, outra._identificadoresPre);
    }

    public bool Equals(VersaoSemantica? outra) => CompareTo(outra) == 0;

    public override bool Equals(object? obj) => Equals(obj as VersaoSemantica);

    public override int GetHashCode() => HashCode.Combine(Maior, Menor, Correcao, PreLancamento);

    public static bool operator ==(VersaoSemantica? a, VersaoSemantica? b) => a is null ? b is null : a.Equals(b);

    public static bool operator !=(VersaoSemantica? a, VersaoSemantica? b) => !(a == b);

    public static bool operator <(VersaoSemantica? a, VersaoSemantica? b) => Comparar(a, b) < 0;

    public static bool operator <=(VersaoSemantica? a, VersaoSemantica? b) => Comparar(a, b) <= 0;

    public static bool operator >(VersaoSemantica? a, VersaoSemantica? b) => Comparar(a, b) > 0;

    public static bool operator >=(VersaoSemantica? a, VersaoSemantica? b) => Comparar(a, b) >= 0;

    public override string ToString() =>
        EhEstavel ? $"{Maior}.{Menor}.{Correcao}" : $"{Maior}.{Menor}.{Correcao}-{PreLancamento}";

    private static int Comparar(VersaoSemantica? a, VersaoSemantica? b) =>
        a is null ? (b is null ? 0 : -1) : a.CompareTo(b);

    // Metadados de build (depois do +) não contam para a precedência.
    private static string? SepararMetadados(string texto)
    {
        var mais = texto.IndexOf('+', StringComparison.Ordinal);
        if (mais < 0)
        {
            return texto;
        }

        var metadados = texto[(mais + 1)..];
        return IdentificadoresValidos(metadados, exigirNumeroSemZeroAEsquerda: false) ? texto[..mais] : null;
    }

    private static (string Nucleo, string? Pre) SepararPreLancamento(string texto)
    {
        var hifen = texto.IndexOf('-', StringComparison.Ordinal);
        return hifen < 0 ? (texto, null) : (texto[..hifen], texto[(hifen + 1)..]);
    }

    private static bool PreLancamentoValido(string pre) =>
        IdentificadoresValidos(pre, exigirNumeroSemZeroAEsquerda: true);

    private static bool IdentificadoresValidos(string texto, bool exigirNumeroSemZeroAEsquerda) =>
        texto.Length > 0 && texto.Split('.').All(id => IdentificadorValido(id, exigirNumeroSemZeroAEsquerda));

    private static bool IdentificadorValido(string id, bool exigirNumeroSemZeroAEsquerda)
    {
        if (id.Length == 0 || !id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
        {
            return false;
        }

        var numerico = id.All(char.IsAsciiDigit);
        return !(exigirNumeroSemZeroAEsquerda && numerico && id.Length > 1 && id[0] == '0');
    }

    private static bool TentarLerNumero(string texto, out int numero)
    {
        numero = 0;
        var semZeroAEsquerda = texto.Length > 0 && (texto.Length == 1 || texto[0] != '0');
        return semZeroAEsquerda
            && texto.All(char.IsAsciiDigit)
            && int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out numero);
    }

    // SemVer 2.0.0, item 11: sem pré-lançamento vem depois; identificadores comparados um a um.
    private static int CompararPreLancamento(string[] a, string[] b)
    {
        if (a.Length == 0 || b.Length == 0)
        {
            return b.Length.CompareTo(a.Length);
        }

        foreach (var (x, y) in a.Zip(b))
        {
            var comparacao = CompararIdentificador(x, y);
            if (comparacao != 0)
            {
                return comparacao;
            }
        }

        return a.Length.CompareTo(b.Length);
    }

    private static int CompararIdentificador(string x, string y)
    {
        var xNumerico = long.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out var nx);
        var yNumerico = long.TryParse(y, NumberStyles.None, CultureInfo.InvariantCulture, out var ny);
        return (xNumerico, yNumerico) switch
        {
            (true, true) => nx.CompareTo(ny),
            (true, false) => -1,
            (false, true) => 1,
            _ => string.CompareOrdinal(x, y),
        };
    }
}
