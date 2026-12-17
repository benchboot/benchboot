namespace BenchBoot.Aplicacao.Autenticacao;

/// <summary>
/// Token de usuário do GitHub App (ghu_) e o token que o renova (ghr_). As validades são nulas
/// quando o App não usa tokens com prazo.
/// </summary>
public sealed record SessaoDoGitHub(
    string TokenDeAcesso,
    DateTimeOffset? AcessoExpiraEm,
    string? TokenDeRenovacao,
    DateTimeOffset? RenovacaoExpiraEm)
{
    /// <summary>Margem para o token não vencer no meio de um download.</summary>
    public static readonly TimeSpan Margem = TimeSpan.FromMinutes(5);

    public bool AcessoValido(DateTimeOffset agora) => AcessoExpiraEm is not { } fim || agora + Margem < fim;

    public bool PodeRenovar(DateTimeOffset agora) =>
        TokenDeRenovacao is not null && (RenovacaoExpiraEm is not { } fim || agora < fim);

    /// <summary>Nunca mostra os tokens, nem em log nem em mensagem de erro.</summary>
    public override string ToString() => $"SessaoDoGitHub {{ AcessoExpiraEm = {AcessoExpiraEm:O} }}";
}
