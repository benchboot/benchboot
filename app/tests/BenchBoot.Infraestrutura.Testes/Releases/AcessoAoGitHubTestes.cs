using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Infraestrutura.Releases;

namespace BenchBoot.Infraestrutura.Testes.Releases;

public sealed class AcessoAoGitHubTestes : IDisposable
{
    private readonly ApiFalsa _api = new();
    private readonly AcessoAoGitHub _acesso;
    private readonly HttpClient _cliente;

    public AcessoAoGitHubTestes()
    {
        _acesso = new AcessoAoGitHub(_api);
        _cliente = new HttpClient(_acesso);
    }

    public void Dispose()
    {
        _cliente.Dispose();
        _acesso.Dispose();
    }

    [Fact]
    public async Task ComSessao_ApiDoGitHub_RecebeOToken()
    {
        _acesso.Usar(new SessaoDoGitHub("ghu_exemplo", null, null, null));

        await _cliente.GetAsync(new Uri("https://api.github.com/repos/x/y/releases"), TestContext.Current.CancellationToken);

        _acesso.TemSessao.ShouldBeTrue();
        _api.Pedidos[0].Headers.Authorization!.ToString().ShouldBe("Bearer ghu_exemplo");
        _api.Pedidos[0].Headers.GetValues("X-GitHub-Api-Version").ShouldBe(["2022-11-28"]);
    }

    [Theory]
    [InlineData("https://objects.githubusercontent.com/arquivo")]
    [InlineData("http://api.github.com/repos/x/y")]
    public async Task ComSessao_OutroServidor_NaoRecebeOToken(string endereco)
    {
        _acesso.Usar(new SessaoDoGitHub("ghu_exemplo", null, null, null));

        await _cliente.GetAsync(new Uri(endereco), TestContext.Current.CancellationToken);

        _api.Pedidos[0].Headers.Authorization.ShouldBeNull();
    }

    [Fact]
    public async Task SemSessao_NaoMandaToken()
    {
        _acesso.Usar(new SessaoDoGitHub("ghu_exemplo", null, null, null));
        _acesso.Usar(null);

        await _cliente.GetAsync(new Uri("https://api.github.com/repos/x/y"), TestContext.Current.CancellationToken);

        _acesso.TemSessao.ShouldBeFalse();
        _api.Pedidos[0].Headers.Authorization.ShouldBeNull();
    }

    [Fact]
    public void SemHandlerInterno_PodeSerCriado()
    {
        using var acesso = new AcessoAoGitHub();

        acesso.TemSessao.ShouldBeFalse();
    }
}
