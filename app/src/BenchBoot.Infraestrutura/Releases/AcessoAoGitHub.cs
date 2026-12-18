using System.Net.Http.Headers;
using BenchBoot.Aplicacao.Autenticacao;

namespace BenchBoot.Infraestrutura.Releases;

/// <summary>
/// Põe o token da sessão nos pedidos à API do GitHub, e só nela: o download de um arquivo
/// redireciona para outro servidor, e o .NET tira o cabeçalho Authorization no redirecionamento.
/// </summary>
public sealed class AcessoAoGitHub : DelegatingHandler, ISessaoEmUso
{
    public const string HostDaApi = "api.github.com";

    private volatile string? _token;

    public AcessoAoGitHub()
    {
    }

    public AcessoAoGitHub(HttpMessageHandler interno)
        : base(interno)
    {
    }

    public bool TemSessao => _token is not null;

    public void Usar(SessaoDoGitHub? sessao) => _token = sessao?.TokenDeAcesso;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is { Scheme: "https", Host: HostDaApi } && _token is { } token)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        return base.SendAsync(request, cancellationToken);
    }
}
