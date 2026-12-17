namespace BenchBoot.Dominio.Comum;

/// <summary>Resultado de uma operação que pode falhar de forma esperada, sem usar exceção.</summary>
public sealed class Resultado
{
    private static readonly Resultado Ok = new(null);

    private Resultado(Erro? erro) => Erro = erro;

    public Erro? Erro { get; }

    public bool Sucesso => Erro is null;

    public static Resultado Sucedeu() => Ok;

    public static Resultado Falhou(string codigo, string mensagem) => new(new Erro(codigo, mensagem));

    public static Resultado<T> Sucedeu<T>(T valor) => new(valor, null);

    public static Resultado<T> Falhou<T>(string codigo, string mensagem) => new(default, new Erro(codigo, mensagem));
}

/// <summary>Resultado com valor quando dá certo. Criado por <see cref="Resultado.Sucedeu{T}"/> ou <see cref="Resultado.Falhou{T}"/>.</summary>
public sealed class Resultado<T>
{
    internal Resultado(T? valor, Erro? erro)
    {
        Valor = valor;
        Erro = erro;
    }

    public T? Valor { get; }

    public Erro? Erro { get; }

    public bool Sucesso => Erro is null;
}
