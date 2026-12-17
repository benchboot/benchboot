namespace BenchBoot.Aplicacao.Autenticacao;

/// <summary>Onde a sessão fica guardada entre uma abertura do app e outra.</summary>
public interface ICofreDeCredenciais
{
    SessaoDoGitHub? Ler();

    void Salvar(SessaoDoGitHub sessao);

    void Apagar();
}
