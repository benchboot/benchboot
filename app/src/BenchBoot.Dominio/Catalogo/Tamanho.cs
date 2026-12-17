namespace BenchBoot.Dominio.Catalogo;

/// <summary>Tamanho em bytes, nunca negativo. Unidades binárias (1 MiB = 1024 × 1024 bytes).</summary>
public readonly record struct Tamanho : IComparable<Tamanho>
{
    private const long BytesPorMiB = 1024L * 1024;

    private Tamanho(long bytes) => Bytes = bytes;

    public static Tamanho Zero { get; } = new(0);

    public long Bytes { get; }

    public static Tamanho DeBytes(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        return new Tamanho(bytes);
    }

    public static Tamanho DeMiB(long mib) => DeBytes(checked(mib * BytesPorMiB));

    public static Tamanho DeGiB(long gib) => DeBytes(checked(gib * BytesPorMiB * 1024));

    public static Tamanho Somar(IEnumerable<Tamanho> tamanhos) =>
        tamanhos.Aggregate(Zero, (total, t) => total + t);

    /// <summary>Subtrai sem deixar negativo (o que falta vira zero).</summary>
    public Tamanho SubtrairAteZero(Tamanho outro) => new(Math.Max(0, Bytes - outro.Bytes));

    public int CompareTo(Tamanho other) => Bytes.CompareTo(other.Bytes);

    public static Tamanho operator +(Tamanho a, Tamanho b) => new(checked(a.Bytes + b.Bytes));

    public static Tamanho operator -(Tamanho a, Tamanho b) => DeBytes(a.Bytes - b.Bytes);

    public static bool operator <(Tamanho a, Tamanho b) => a.Bytes < b.Bytes;

    public static bool operator <=(Tamanho a, Tamanho b) => a.Bytes <= b.Bytes;

    public static bool operator >(Tamanho a, Tamanho b) => a.Bytes > b.Bytes;

    public static bool operator >=(Tamanho a, Tamanho b) => a.Bytes >= b.Bytes;
}
