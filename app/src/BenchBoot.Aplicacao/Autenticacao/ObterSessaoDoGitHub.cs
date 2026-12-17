using BenchBoot.Dominio.Comum;

namespace BenchBoot.Aplicacao.Autenticacao;

/// <summary>
/// Entrega uma sessão pronta para usar: a guardada, se ainda vale, ou uma renovada.
/// Falha com <c>login.necessario</c> quando o técnico precisa entrar de novo.
/// </summary>
public sealed class ObterSessaoDoGitHub(IServicoDeLoginDoGitHub servico, ICofreDeCredenciais cofre, IRelogio relogio)
{
    public async Task<Resultado<SessaoDoGitHub>> ExecutarAsync(CancellationToken cancelamento)
    {
        var sessao = cofre.Ler();
        if (sessao is null)
        {
            return LoginNecessario();
        }

        var agora = relogio.Agora;
        if (sessao.AcessoValido(agora))
        {
            return Resultado.Sucedeu(sessao);
        }

        if (!sessao.PodeRenovar(agora))
        {
            cofre.Apagar();
            return LoginNecessario();
        }

        var renovada = await servico.RenovarAsync(sessao.TokenDeRenovacao!, cancelamento);
        if (renovada.Sucesso)
        {
            cofre.Salvar(renovada.Valor!);
            return renovada;
        }

        if (renovada.Erro!.Codigo == "login.renovacao-recusada")
        {
            cofre.Apagar();
            return LoginNecessario();
        }

        return renovada;
    }

    private static Resultado<SessaoDoGitHub> LoginNecessario() =>
        Resultado.Falhou<SessaoDoGitHub>("login.necessario", "Entre com sua conta do GitHub para baixar as ISOs.");
}
