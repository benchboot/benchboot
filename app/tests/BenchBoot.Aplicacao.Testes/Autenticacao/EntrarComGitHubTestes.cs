using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Dominio.Comum;
using NSubstitute;

namespace BenchBoot.Aplicacao.Testes.Autenticacao;

public class EntrarComGitHubTestes
{
    private const string Dispositivo = "device-123";

    private static readonly DateTimeOffset Inicio = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private readonly IServicoDeLoginDoGitHub _servico = Substitute.For<IServicoDeLoginDoGitHub>();
    private readonly ICofreDeCredenciais _cofre = Substitute.For<ICofreDeCredenciais>();
    private readonly RelogioFalso _relogio = new(Inicio);
    private readonly CodigoDeAcesso _codigo =
        new("ABCD-1234", new Uri("https://github.com/login/device"), Dispositivo, TimeSpan.FromSeconds(5), Inicio.AddMinutes(15));
    private readonly SessaoDoGitHub _sessao = new("ghu_x", Inicio.AddHours(8), "ghr_y", Inicio.AddMonths(6));
    private readonly List<CodigoDeAcesso> _mostrados = [];

    public EntrarComGitHubTestes()
    {
        _servico.IniciarAsync(Arg.Any<CancellationToken>()).Returns(Resultado.Sucedeu(_codigo));
    }

    private EntrarComGitHub CasoDeUso => new(_servico, _cofre, _relogio);

    private Task<Resultado<SessaoDoGitHub>> Entrar() =>
        CasoDeUso.ExecutarAsync(_mostrados.Add, TestContext.Current.CancellationToken);

    private void Respostas(params RespostaDaConsulta[] respostas)
    {
        var fila = new Queue<RespostaDaConsulta>(respostas);
        _servico.ConsultarAsync(Dispositivo, Arg.Any<CancellationToken>())
            .Returns(_ => Resultado.Sucedeu(fila.Dequeue()));
    }

    [Fact]
    public async Task Autorizado_MostraOCodigoESalvaASessao()
    {
        Respostas(RespostaDaConsulta.Pendente, RespostaDaConsulta.Pendente, RespostaDaConsulta.Concedido(_sessao));

        var resultado = await Entrar();

        resultado.Valor.ShouldBe(_sessao);
        _mostrados.ShouldBe([_codigo]);
        _cofre.Received(1).Salvar(_sessao);
        _relogio.Esperas.ShouldBe([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5)]);
    }

    [Fact]
    public async Task Devagar_UsaONovoIntervalo()
    {
        Respostas(RespostaDaConsulta.Devagar(TimeSpan.FromSeconds(10)), RespostaDaConsulta.Concedido(_sessao));

        await Entrar();

        _relogio.Esperas.ShouldBe([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)]);
    }

    [Fact]
    public async Task DevagarSemIntervalo_SomaCincoSegundos()
    {
        Respostas(RespostaDaConsulta.Devagar(null), RespostaDaConsulta.Concedido(_sessao));

        await Entrar();

        _relogio.Esperas.ShouldBe([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)]);
    }

    [Fact]
    public async Task TecnicoRecusou_NaoSalvaNada()
    {
        Respostas(RespostaDaConsulta.Negado);

        var resultado = await Entrar();

        resultado.Erro!.Codigo.ShouldBe("login.negado");
        _cofre.DidNotReceiveWithAnyArgs().Salvar(default!);
    }

    [Fact]
    public async Task GitHubDisseQueExpirou_PedeParaComecarDeNovo()
    {
        Respostas(RespostaDaConsulta.Expirou);

        var resultado = await Entrar();

        resultado.Erro!.Codigo.ShouldBe("login.expirou");
    }

    [Fact]
    public async Task PassouDoPrazoSemResposta_ParaDeConsultar()
    {
        _servico.ConsultarAsync(Dispositivo, Arg.Any<CancellationToken>())
            .Returns(Resultado.Sucedeu(RespostaDaConsulta.Pendente));

        var resultado = await Entrar();

        resultado.Erro!.Codigo.ShouldBe("login.expirou");
        _relogio.Agora.ShouldBeLessThanOrEqualTo(_codigo.ExpiraEm.AddSeconds(5));
    }

    [Fact]
    public async Task FalhaAoIniciar_DevolveOErroSemMostrarCodigo()
    {
        _servico.IniciarAsync(Arg.Any<CancellationToken>())
            .Returns(Resultado.Falhou<CodigoDeAcesso>("login.rede", "sem internet"));

        var resultado = await Entrar();

        resultado.Erro!.Codigo.ShouldBe("login.rede");
        _mostrados.ShouldBeEmpty();
    }

    [Fact]
    public async Task FalhaAoConsultar_DevolveOErro()
    {
        _servico.ConsultarAsync(Dispositivo, Arg.Any<CancellationToken>())
            .Returns(Resultado.Falhou<RespostaDaConsulta>("login.rede", "sem internet"));

        var resultado = await Entrar();

        resultado.Erro!.Codigo.ShouldBe("login.rede");
    }

    [Fact]
    public async Task Cancelado_ParaDeEsperar()
    {
        using var cancelar = new CancellationTokenSource();
        await cancelar.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => CasoDeUso.ExecutarAsync(_ => { }, cancelar.Token));
    }
}
