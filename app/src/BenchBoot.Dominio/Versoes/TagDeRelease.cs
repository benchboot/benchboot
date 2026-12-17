using System.Diagnostics.CodeAnalysis;

namespace BenchBoot.Dominio.Versoes;

/// <summary>Tag de Release no padrão do repositório: <c>v</c>, <c>isos-v</c> ou <c>app-v</c> + SemVer.</summary>
public sealed record TagDeRelease(string Nome, FamiliaDeRelease Familia, VersaoSemantica Versao)
{
    // Do prefixo mais longo para o mais curto, para "isos-v" não ser lido como "v".
    private static readonly (string Prefixo, FamiliaDeRelease Familia)[] Prefixos =
    [
        ("isos-v", FamiliaDeRelease.IsosDeTerceiros),
        ("app-v", FamiliaDeRelease.App),
        ("v", FamiliaDeRelease.SistemaLive),
    ];

    public static bool TentarLer(string nome, [NotNullWhen(true)] out TagDeRelease? tag)
    {
        tag = null;
        foreach (var (prefixo, familia) in Prefixos)
        {
            if (nome.StartsWith(prefixo, StringComparison.Ordinal))
            {
                if (VersaoSemantica.TentarLer(nome[prefixo.Length..], out var versao))
                {
                    tag = new TagDeRelease(nome, familia, versao);
                }

                return tag is not null;
            }
        }

        return false;
    }

    /// <summary>
    /// A maior versão estável da família, por comparação SemVer (nunca pela data do Release).
    /// Pré-lançamentos e tags fora do padrão são ignorados.
    /// </summary>
    public static TagDeRelease? MaisRecenteEstavel(IEnumerable<string> nomes, FamiliaDeRelease familia) =>
        nomes
            .Select(nome => TentarLer(nome, out var tag) ? tag : null)
            .OfType<TagDeRelease>()
            .Where(tag => tag.Familia == familia && tag.Versao.EhEstavel)
            .MaxBy(tag => tag.Versao);
}
