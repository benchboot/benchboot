using BenchBoot.Dominio.Comum;

namespace BenchBoot.Dominio.Catalogo;

/// <summary>As ISOs disponíveis nos Releases, sem identificador nem arquivo repetido.</summary>
public sealed class CatalogoDeIsos
{
    private CatalogoDeIsos(IReadOnlyList<IsoDoCatalogo> isos) => Isos = isos;

    public IReadOnlyList<IsoDoCatalogo> Isos { get; }

    public static Resultado<CatalogoDeIsos> Criar(IEnumerable<IsoDoCatalogo> isos)
    {
        var lista = isos.ToList();

        var idRepetido = Repetido(lista.Select(i => i.Id), StringComparer.Ordinal);
        if (idRepetido is not null)
        {
            return Resultado.Falhou<CatalogoDeIsos>("catalogo.id-repetido", $"A ISO \"{idRepetido}\" aparece duas vezes.");
        }

        var arquivoRepetido = Repetido(lista.Select(i => i.Arquivo), StringComparer.OrdinalIgnoreCase);
        if (arquivoRepetido is not null)
        {
            return Resultado.Falhou<CatalogoDeIsos>(
                "catalogo.arquivo-repetido", $"O arquivo \"{arquivoRepetido}\" aparece duas vezes.");
        }

        return Resultado.Sucedeu<CatalogoDeIsos>(new CatalogoDeIsos(lista));
    }

    public IsoDoCatalogo? Buscar(string id) => Isos.FirstOrDefault(i => i.Id == id);

    private static string? Repetido(IEnumerable<string> valores, StringComparer comparador)
    {
        var vistos = new HashSet<string>(comparador);
        return valores.FirstOrDefault(v => !vistos.Add(v));
    }
}
