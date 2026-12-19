using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Versoes;

namespace BenchBoot.Aplicacao.Catalogo;

/// <summary>O que está publicado agora: versões escolhidas, ISOs com hash e de onde baixar cada uma.</summary>
/// <param name="Avisos">O que ficou de fora e por quê, para mostrar ao técnico.</param>
public sealed record CatalogoCarregado(
    TagDeRelease? Versao,
    TagDeRelease? Terceiros,
    CatalogoDeIsos Catalogo,
    IReadOnlyDictionary<string, Uri> Origens,
    IReadOnlyList<string> Avisos)
{
    /// <summary>A versão que vai no benchboot.json e no cabeçalho do app.</summary>
    public string NomeDaVersao => Versao?.Nome ?? Terceiros?.Nome ?? Textos.SemVersao;

    public Uri Origem(IsoDoCatalogo iso) => Origens[iso.Id];
}
