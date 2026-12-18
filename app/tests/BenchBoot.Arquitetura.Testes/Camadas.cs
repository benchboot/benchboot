using System.Reflection;
using System.Xml.Linq;

namespace BenchBoot.Arquitetura.Testes;

/// <summary>Nomes das camadas do app e leitura de quem cada uma referencia.</summary>
internal static class Camadas
{
    public const string Dominio = "BenchBoot.Dominio";
    public const string Aplicacao = "BenchBoot.Aplicacao";
    public const string Infraestrutura = "BenchBoot.Infraestrutura";
    public const string Apresentacao = "BenchBoot.Apresentacao";
    public const string App = "BenchBoot.App";

    public static Assembly Carregar(string camada) => Assembly.Load(camada);

    /// <summary>
    /// Projetos que a camada declara no .csproj. Lê o arquivo, e não o assembly compilado,
    /// porque o compilador omite referências ainda não usadas e porque o App só compila no Windows.
    /// </summary>
    public static IReadOnlyList<string> ProjetosReferenciados(string camada)
    {
        var csproj = Path.Join(PastaSrc(), camada, $"{camada}.csproj");
        return [.. XDocument.Load(csproj)
            .Descendants("ProjectReference")
            .Select(r => NomeDoProjeto((string?)r.Attribute("Include")))];
    }

    // O .csproj usa barra invertida também fora do Windows.
    private static string NomeDoProjeto(string? include) =>
        Path.GetFileNameWithoutExtension((include ?? string.Empty).Replace('\\', '/'));

    private static string PastaSrc()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Join(pasta.FullName, "BenchBoot.slnx")))
        {
            pasta = pasta.Parent;
        }

        return pasta is null
            ? throw new DirectoryNotFoundException("Pasta app/ (com BenchBoot.slnx) não encontrada.")
            : Path.Join(pasta.FullName, "src");
    }
}
