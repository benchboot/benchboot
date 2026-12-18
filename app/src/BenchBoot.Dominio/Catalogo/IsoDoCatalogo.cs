using BenchBoot.Dominio.Comum;

namespace BenchBoot.Dominio.Catalogo;

/// <summary>Uma ISO que pode ir para o pendrive, com o hash publicado no Release.</summary>
public sealed record IsoDoCatalogo
{
    private IsoDoCatalogo(string id, string nome, string arquivo, Tamanho tamanho, string sha256, GrupoDeIso grupo)
    {
        Id = id;
        Nome = nome;
        Arquivo = arquivo;
        Tamanho = tamanho;
        Sha256 = sha256;
        Grupo = grupo;
    }

    public string Id { get; }

    public string Nome { get; }

    /// <summary>Nome do arquivo na raiz do pendrive. Nunca contém pasta.</summary>
    public string Arquivo { get; }

    public Tamanho Tamanho { get; }

    /// <summary>SHA-256 em hexadecimal minúsculo.</summary>
    public string Sha256 { get; }

    public GrupoDeIso Grupo { get; }

    public static Resultado<IsoDoCatalogo> Criar(
        string id, string nome, string arquivo, Tamanho tamanho, string sha256, GrupoDeIso grupo)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(nome))
        {
            return Resultado.Falhou<IsoDoCatalogo>("iso.identificacao-vazia", "A ISO precisa de identificador e nome.");
        }

        if (!NomeDeArquivoSeguro(arquivo))
        {
            return Resultado.Falhou<IsoDoCatalogo>(
                "iso.arquivo-invalido", $"O nome de arquivo \"{arquivo}\" não é uma ISO válida na raiz do pendrive.");
        }

        if (!Sha256Valido(sha256))
        {
            return Resultado.Falhou<IsoDoCatalogo>("iso.hash-invalido", $"A ISO {nome} está sem um SHA-256 válido.");
        }

        if (tamanho == Tamanho.Zero)
        {
            return Resultado.Falhou<IsoDoCatalogo>("iso.tamanho-zero", $"A ISO {nome} está com tamanho zero.");
        }

        return Resultado.Sucedeu<IsoDoCatalogo>(
            new IsoDoCatalogo(id, nome, arquivo, tamanho, sha256.ToLowerInvariant(), grupo));
    }

    /// <summary>
    /// O nome vem de fora (Release ou benchboot.json): sem pastas, sem unidade, sem caracteres
    /// de controle, só .iso. Vale também para o que o app apaga do pendrive.
    /// </summary>
    public static bool NomeDeArquivoSeguro(string arquivo) =>
        arquivo.Length > ".iso".Length
        && arquivo.EndsWith(".iso", StringComparison.OrdinalIgnoreCase)
        && arquivo.All(c => !char.IsControl(c) && c is not ('/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|'))
        && !arquivo.StartsWith('.');

    private static bool Sha256Valido(string sha256) =>
        sha256.Length == 64 && sha256.All(char.IsAsciiHexDigit);
}
