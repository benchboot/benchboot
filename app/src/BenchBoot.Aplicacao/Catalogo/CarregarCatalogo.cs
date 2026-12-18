using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Versoes;

namespace BenchBoot.Aplicacao.Catalogo;

/// <summary>
/// Monta o catálogo a partir dos Releases: a maior versão estável <c>vX.Y.Z</c> (BB Diag no
/// repositório público e BB Live no privado) e a maior <c>isos-vX.Y.Z</c> (ferramentas de
/// terceiros). ISO sem SHA-256 publicado fica de fora, com aviso.
/// </summary>
public sealed class CarregarCatalogo(IFonteDeReleases fonte, RepositoriosDoBenchBoot repositorios)
{
    private const string NomeDaListaDeHashes = "SHA256SUMS";
    private const string ExtensaoDoHash = ".sha256";

    public async Task<Resultado<CatalogoCarregado>> ExecutarAsync(CancellationToken cancelamento)
    {
        var publicos = await fonte.ListarAsync(repositorios.Publico, cancelamento);
        if (!publicos.Sucesso)
        {
            return Resultado.Falhou<CatalogoCarregado>(publicos.Erro!.Codigo, publicos.Erro.Mensagem);
        }

        var releases = publicos.Valor!;
        var tags = releases.Select(r => r.Tag).ToList();
        var versao = TagDeRelease.MaisRecenteEstavel(tags, FamiliaDeRelease.SistemaLive);
        var terceiros = TagDeRelease.MaisRecenteEstavel(tags, FamiliaDeRelease.IsosDeTerceiros);
        if (versao is null && terceiros is null)
        {
            return Resultado.Falhou<CatalogoCarregado>(
                "catalogo.sem-releases", "Ainda não há versão publicada nos Releases do BenchBoot.");
        }

        var montagem = new Montagem();
        if (versao is not null)
        {
            await AdicionarAsync(montagem, Buscar(releases, versao), GrupoDeIso.BenchBoot, cancelamento);
            await AdicionarBbLiveAsync(montagem, versao, cancelamento);
        }

        if (terceiros is not null)
        {
            await AdicionarAsync(montagem, Buscar(releases, terceiros), GrupoDeIso.Terceiros, cancelamento);
        }

        var catalogo = CatalogoDeIsos.Criar(montagem.Isos);
        return catalogo.Sucesso
            ? Resultado.Sucedeu(new CatalogoCarregado(versao, terceiros, catalogo.Valor!, montagem.Origens, montagem.Avisos))
            : Resultado.Falhou<CatalogoCarregado>(catalogo.Erro!.Codigo, catalogo.Erro.Mensagem);
    }

    private static ReleasePublicado Buscar(IEnumerable<ReleasePublicado> releases, TagDeRelease tag) =>
        releases.First(r => r.Tag == tag.Nome);

    private async Task AdicionarBbLiveAsync(Montagem montagem, TagDeRelease versao, CancellationToken cancelamento)
    {
        var privados = await fonte.ListarAsync(repositorios.BbLive, cancelamento);
        if (!privados.Sucesso)
        {
            montagem.Avisos.Add(privados.Erro!.Codigo == "releases.sem-acesso"
                ? "BB Live (WinPE) fica de fora: entre com uma conta do GitHub que tenha acesso a ele."
                : $"BB Live (WinPE) fica de fora: {privados.Erro.Mensagem}");
            return;
        }

        var release = privados.Valor!.FirstOrDefault(r => r.Tag == versao.Nome);
        if (release is null)
        {
            montagem.Avisos.Add($"BB Live (WinPE) ainda não foi publicado na versão {versao.Nome}.");
            return;
        }

        await AdicionarAsync(montagem, release, GrupoDeIso.BenchBoot, cancelamento);
    }

    private async Task AdicionarAsync(
        Montagem montagem, ReleasePublicado release, GrupoDeIso grupo, CancellationToken cancelamento)
    {
        var hashes = await LerHashesAsync(montagem, release, cancelamento);
        foreach (var arquivo in release.Arquivos.Where(a => a.Nome.EndsWith(".iso", StringComparison.OrdinalIgnoreCase)))
        {
            if (!hashes.TryGetValue(arquivo.Nome, out var hash))
            {
                montagem.Avisos.Add($"{arquivo.Nome} ({release.Tag}) fica de fora: não tem SHA-256 publicado.");
                continue;
            }

            var iso = IsoDoCatalogo.Criar(
                NomesDasIsos.Id(arquivo.Nome), NomesDasIsos.Nome(arquivo.Nome), arquivo.Nome,
                Tamanho.DeBytes(arquivo.Bytes), hash, grupo);
            if (!iso.Sucesso)
            {
                montagem.Avisos.Add($"{arquivo.Nome} ({release.Tag}) fica de fora: {iso.Erro!.Mensagem}");
                continue;
            }

            montagem.Isos.Add(iso.Valor!);
            montagem.Origens[iso.Valor!.Id] = arquivo.Endereco;
        }
    }

    private async Task<Dictionary<string, string>> LerHashesAsync(
        Montagem montagem, ReleasePublicado release, CancellationToken cancelamento)
    {
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var listas = release.Arquivos.Where(a =>
            a.Nome.Equals(NomeDaListaDeHashes, StringComparison.OrdinalIgnoreCase)
            || a.Nome.EndsWith(ExtensaoDoHash, StringComparison.OrdinalIgnoreCase));
        foreach (var lista in listas)
        {
            var texto = await fonte.LerTextoAsync(lista, cancelamento);
            if (!texto.Sucesso)
            {
                montagem.Avisos.Add($"Não foi possível ler {lista.Nome} ({release.Tag}): {texto.Erro!.Mensagem}");
                continue;
            }

            foreach (var (nome, hash) in ListaDeHashes.Ler(texto.Valor!))
            {
                hashes[nome] = hash;
            }
        }

        return hashes;
    }

    private sealed class Montagem
    {
        public List<IsoDoCatalogo> Isos { get; } = [];

        public Dictionary<string, Uri> Origens { get; } = new(StringComparer.Ordinal);

        public List<string> Avisos { get; } = [];
    }
}
