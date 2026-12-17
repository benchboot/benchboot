using BenchBoot.Dominio.Comum;

namespace BenchBoot.Aplicacao.Autenticacao;

/// <summary>Login de dispositivo do GitHub App (device flow): sem senha dentro do app.</summary>
public interface IServicoDeLoginDoGitHub
{
    /// <summary>Pede ao GitHub um código para o técnico digitar no navegador.</summary>
    Task<Resultado<CodigoDeAcesso>> IniciarAsync(CancellationToken cancelamento);

    /// <summary>Pergunta se o técnico já autorizou o código.</summary>
    Task<Resultado<RespostaDaConsulta>> ConsultarAsync(string codigoDoDispositivo, CancellationToken cancelamento);

    /// <summary>
    /// Troca o token de renovação por uma sessão nova. Falha com <c>login.renovacao-recusada</c>
    /// quando o GitHub não aceita mais o token.
    /// </summary>
    Task<Resultado<SessaoDoGitHub>> RenovarAsync(string tokenDeRenovacao, CancellationToken cancelamento);
}
