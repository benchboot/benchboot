namespace BenchBoot.Aplicacao.Autenticacao;

/// <summary>A sessão que os acessos ao GitHub (Releases e downloads) usam a partir de agora.</summary>
public interface ISessaoEmUso
{
    /// <summary>Passa a usar a sessão; nula volta ao acesso anônimo.</summary>
    void Usar(SessaoDoGitHub? sessao);
}
