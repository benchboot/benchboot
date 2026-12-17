using BenchBoot.Dominio.Comum;

namespace BenchBoot.Aplicacao.Autenticacao;

/// <summary>
/// Mostra o código para o técnico autorizar no navegador e espera a autorização, no ritmo
/// que o GitHub pede. A sessão só é salva quando o GitHub concede o acesso.
/// </summary>
public sealed class EntrarComGitHub(IServicoDeLoginDoGitHub servico, ICofreDeCredenciais cofre, IRelogio relogio)
{
    /// <summary>Quanto somar ao intervalo quando o GitHub pede para ir mais devagar sem dizer quanto.</summary>
    public static readonly TimeSpan AcrescimoAoIrDevagar = TimeSpan.FromSeconds(5);

    public async Task<Resultado<SessaoDoGitHub>> ExecutarAsync(
        Action<CodigoDeAcesso> mostrarCodigo, CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        var inicio = await servico.IniciarAsync(cancelamento);
        if (!inicio.Sucesso)
        {
            return Resultado.Falhou<SessaoDoGitHub>(inicio.Erro!.Codigo, inicio.Erro.Mensagem);
        }

        var codigo = inicio.Valor!;
        mostrarCodigo(codigo);
        return await AguardarAutorizacaoAsync(codigo, cancelamento);
    }

    private async Task<Resultado<SessaoDoGitHub>> AguardarAutorizacaoAsync(
        CodigoDeAcesso codigo, CancellationToken cancelamento)
    {
        var intervalo = codigo.Intervalo;
        while (true)
        {
            await relogio.AguardarAsync(intervalo, cancelamento);
            if (relogio.Agora >= codigo.ExpiraEm)
            {
                return Expirou();
            }

            var consulta = await servico.ConsultarAsync(codigo.CodigoDoDispositivo, cancelamento);
            if (!consulta.Sucesso)
            {
                return Resultado.Falhou<SessaoDoGitHub>(consulta.Erro!.Codigo, consulta.Erro.Mensagem);
            }

            var resposta = consulta.Valor!;
            switch (resposta.Estado)
            {
                case EstadoDaAutorizacao.Concedido:
                    cofre.Salvar(resposta.Sessao!);
                    return Resultado.Sucedeu(resposta.Sessao!);
                case EstadoDaAutorizacao.Negado:
                    return Resultado.Falhou<SessaoDoGitHub>("login.negado", "A autorização foi recusada no navegador.");
                case EstadoDaAutorizacao.Expirou:
                    return Expirou();
                case EstadoDaAutorizacao.Devagar:
                    intervalo = resposta.NovoIntervalo ?? intervalo + AcrescimoAoIrDevagar;
                    break;
                default:
                    break;
            }
        }
    }

    private static Resultado<SessaoDoGitHub> Expirou() =>
        Resultado.Falhou<SessaoDoGitHub>("login.expirou", "O código venceu antes da autorização. Comece de novo.");
}
