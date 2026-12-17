namespace BenchBoot.Infraestrutura.Autenticacao;

/// <summary>Dados públicos do GitHub App da BenchBoot.</summary>
public static class ConfiguracaoDoGitHub
{
    /// <summary>
    /// Client ID do GitHub App. É público: o login de dispositivo não usa segredo do App, e o
    /// acesso aos repositórios depende da conta do técnico.
    /// </summary>
    public const string ClientId = "Iv23liZJQqf8mpodLOzs";
}
