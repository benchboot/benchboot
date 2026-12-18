using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Aplicacao.Testes.Catalogo;

/// <summary>Releases em memória: repositório → releases, e o texto de cada arquivo de hash.</summary>
internal sealed class FonteFalsa : IFonteDeReleases
{
    public const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    public const string HashB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    public Dictionary<string, Resultado<IReadOnlyList<ReleasePublicado>>> Repositorios { get; } = [];

    public Dictionary<string, Resultado<string>> Textos { get; } = [];

    public static ArquivoDoRelease Arquivo(string tag, string nome, long bytes = 1024) =>
        new(nome, bytes, new Uri($"https://api.github.com/repos/benchboot/x/releases/assets/{tag}/{nome}"));

    public void Publicar(string repositorio, params ReleasePublicado[] releases) =>
        Repositorios[repositorio] = Resultado.Sucedeu<IReadOnlyList<ReleasePublicado>>(releases);

    public ReleasePublicado Release(string tag, string arquivoDeHash, string textoDoHash, params string[] isos)
    {
        var hash = Arquivo(tag, arquivoDeHash, 100);
        Textos[hash.Endereco.ToString()] = Resultado.Sucedeu(textoDoHash);
        return new ReleasePublicado(tag, [.. isos.Select(i => Arquivo(tag, i)), hash]);
    }

    public Task<Resultado<IReadOnlyList<ReleasePublicado>>> ListarAsync(string repositorio, CancellationToken cancelamento) =>
        Task.FromResult(Repositorios.TryGetValue(repositorio, out var r)
            ? r
            : Resultado.Falhou<IReadOnlyList<ReleasePublicado>>("releases.sem-acesso", "Sem acesso."));

    public Task<Resultado<string>> LerTextoAsync(ArquivoDoRelease arquivo, CancellationToken cancelamento) =>
        Task.FromResult(Textos.TryGetValue(arquivo.Endereco.ToString(), out var t)
            ? t
            : Resultado.Falhou<string>("releases.rede", "Falhou."));
}
