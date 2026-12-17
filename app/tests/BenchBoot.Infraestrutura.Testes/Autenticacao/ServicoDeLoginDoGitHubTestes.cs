using System.Net;
using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Infraestrutura.Autenticacao;

namespace BenchBoot.Infraestrutura.Testes.Autenticacao;

public sealed class ServicoDeLoginDoGitHubTestes : IDisposable
{
    private const string ClientId = "Iv23exemplo";

    private static readonly DateTimeOffset Agora = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private readonly GitHubFalso _github = new();
    private readonly HttpClient _cliente;

    public ServicoDeLoginDoGitHubTestes() => _cliente = new HttpClient(_github);

    private ServicoDeLoginDoGitHub Servico => new(_cliente, ClientId, new RelogioFixo(Agora));

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _cliente.Dispose();
        _github.Dispose();
    }

    [Fact]
    public async Task Iniciar_PedeOCodigoComOClientIdELeAResposta()
    {
        _github.Responde("""
            {"device_code":"dev-1","user_code":"ABCD-1234","verification_uri":"https://github.com/login/device",
             "expires_in":900,"interval":5}
            """);

        var resultado = await Servico.IniciarAsync(Cancelamento);

        resultado.Valor.ShouldBe(new CodigoDeAcesso(
            "ABCD-1234", new Uri("https://github.com/login/device"), "dev-1", TimeSpan.FromSeconds(5), Agora.AddSeconds(900)));
        var pedido = _github.Pedidos.ShouldHaveSingleItem();
        pedido.Endereco.ShouldBe(new Uri("https://github.com/login/device/code"));
        pedido.Accept.ShouldBe("application/json");
        pedido.Formulario.ShouldBe(new Dictionary<string, string> { ["client_id"] = ClientId });
    }

    [Theory]
    [InlineData("http://github.com/login/device")]
    [InlineData("https://github.com.golpe.example/login/device")]
    public async Task Iniciar_RecusaEnderecoQueNaoSejaDoGitHub(string endereco)
    {
        _github.Responde($$"""
            {"device_code":"dev-1","user_code":"ABCD-1234","verification_uri":"{{endereco}}","expires_in":900,"interval":5}
            """);

        var resultado = await Servico.IniciarAsync(Cancelamento);

        resultado.Erro!.Codigo.ShouldBe("login.resposta-invalida");
    }

    [Fact]
    public async Task Iniciar_DeviceFlowDesligadoNoApp()
    {
        _github.Responde("""{"error":"device_flow_disabled"}""");

        var resultado = await Servico.IniciarAsync(Cancelamento);

        resultado.Erro!.Codigo.ShouldBe("login.desativado");
    }

    [Fact]
    public async Task Iniciar_RespostaSemCampos()
    {
        _github.Responde("""{"user_code":"ABCD-1234"}""");

        (await Servico.IniciarAsync(Cancelamento)).Erro!.Codigo.ShouldBe("login.resposta-invalida");
    }

    [Fact]
    public async Task Iniciar_RespostaQueNaoEJson()
    {
        _github.Responde("<html>manutenção</html>");

        (await Servico.IniciarAsync(Cancelamento)).Erro!.Codigo.ShouldBe("login.resposta-invalida");
    }

    [Fact]
    public async Task Iniciar_ErroDoServidor()
    {
        _github.Responde("{}", HttpStatusCode.ServiceUnavailable);

        (await Servico.IniciarAsync(Cancelamento)).Erro!.Codigo.ShouldBe("login.servidor");
    }

    [Fact]
    public async Task Iniciar_SemRede()
    {
        using var cliente = new HttpClient(new HttpQueFalha());
        var servico = new ServicoDeLoginDoGitHub(cliente, ClientId, new RelogioFixo(Agora));

        (await servico.IniciarAsync(Cancelamento)).Erro!.Codigo.ShouldBe("login.rede");
    }

    [Fact]
    public async Task Consultar_MandaODeviceCodeComOGrantCerto()
    {
        _github.Responde("""{"error":"authorization_pending"}""");

        var resultado = await Servico.ConsultarAsync("dev-1", Cancelamento);

        resultado.Valor.ShouldBe(RespostaDaConsulta.Pendente);
        var pedido = _github.Pedidos.ShouldHaveSingleItem();
        pedido.Endereco.ShouldBe(new Uri("https://github.com/login/oauth/access_token"));
        pedido.Formulario.ShouldBe(new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["device_code"] = "dev-1",
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code",
        });
    }

    [Theory]
    [InlineData("""{"error":"slow_down","interval":10}""", EstadoDaAutorizacao.Devagar)]
    [InlineData("""{"error":"expired_token"}""", EstadoDaAutorizacao.Expirou)]
    [InlineData("""{"error":"access_denied"}""", EstadoDaAutorizacao.Negado)]
    public async Task Consultar_TraduzOsEstados(string json, EstadoDaAutorizacao estado)
    {
        _github.Responde(json);

        (await Servico.ConsultarAsync("dev-1", Cancelamento)).Valor!.Estado.ShouldBe(estado);
    }

    [Fact]
    public async Task Consultar_DevagarTrazONovoIntervalo()
    {
        _github.Responde("""{"error":"slow_down","interval":10}""");

        (await Servico.ConsultarAsync("dev-1", Cancelamento)).Valor!.NovoIntervalo.ShouldBe(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Consultar_ErroDesconhecido()
    {
        _github.Responde("""{"error":"incorrect_client_credentials"}""");

        (await Servico.ConsultarAsync("dev-1", Cancelamento)).Erro!.Codigo.ShouldBe("login.servidor");
    }

    [Fact]
    public async Task Consultar_ConcedidoComPrazos()
    {
        _github.Responde("""
            {"access_token":"ghu_a","expires_in":28800,"refresh_token":"ghr_b","refresh_token_expires_in":15897600,
             "token_type":"bearer","scope":""}
            """);

        var resposta = (await Servico.ConsultarAsync("dev-1", Cancelamento)).Valor!;

        resposta.Estado.ShouldBe(EstadoDaAutorizacao.Concedido);
        resposta.Sessao.ShouldBe(new SessaoDoGitHub("ghu_a", Agora.AddSeconds(28800), "ghr_b", Agora.AddSeconds(15897600)));
    }

    [Fact]
    public async Task Consultar_ConcedidoSemPrazo()
    {
        _github.Responde("""{"access_token":"ghu_a","token_type":"bearer","scope":""}""");

        (await Servico.ConsultarAsync("dev-1", Cancelamento)).Valor!.Sessao
            .ShouldBe(new SessaoDoGitHub("ghu_a", null, null, null));
    }

    [Fact]
    public async Task Renovar_MandaORefreshSemSegredo()
    {
        _github.Responde("""{"access_token":"ghu_c","expires_in":28800,"refresh_token":"ghr_d","refresh_token_expires_in":15897600}""");

        var resultado = await Servico.RenovarAsync("ghr_b", Cancelamento);

        resultado.Valor!.TokenDeAcesso.ShouldBe("ghu_c");
        _github.Pedidos.ShouldHaveSingleItem().Formulario.ShouldBe(new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = "ghr_b",
        });
    }

    [Fact]
    public async Task Renovar_TokenRecusado()
    {
        _github.Responde("""{"error":"bad_refresh_token"}""");

        (await Servico.RenovarAsync("ghr_b", Cancelamento)).Erro!.Codigo.ShouldBe("login.renovacao-recusada");
    }

    [Fact]
    public async Task Renovar_OutroErro()
    {
        _github.Responde("""{"error":"unsupported_grant_type"}""");

        (await Servico.RenovarAsync("ghr_b", Cancelamento)).Erro!.Codigo.ShouldBe("login.servidor");
    }

    [Fact]
    public async Task MensagemDeErro_NaoRepeteOToken()
    {
        _github.Responde("""{"error":"bad_refresh_token"}""");

        (await Servico.RenovarAsync("ghr_segredo", Cancelamento)).Erro!.Mensagem.ShouldNotContain("ghr_segredo");
    }

    private sealed class HttpQueFalha : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("sem rede");
    }
}
