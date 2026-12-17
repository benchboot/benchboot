using NSubstitute;
using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Aplicacao.Testes.Autenticacao;

public class ObterSessaoDoGitHubTestes
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private readonly IServicoDeLoginDoGitHub _servico = Substitute.For<IServicoDeLoginDoGitHub>();
    private readonly ICofreDeCredenciais _cofre = Substitute.For<ICofreDeCredenciais>();
    private readonly SessaoDoGitHub _vencida = new("ghu_velho", Agora.AddMinutes(-1), "ghr_velho", Agora.AddMonths(5));
    private readonly SessaoDoGitHub _nova = new("ghu_novo", Agora.AddHours(8), "ghr_novo", Agora.AddMonths(6));

    private ObterSessaoDoGitHub CasoDeUso => new(_servico, _cofre, new RelogioFalso(Agora));

    private Task<Resultado<SessaoDoGitHub>> Obter() => CasoDeUso.ExecutarAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task SemSessaoSalva_PedeLogin()
    {
        var resultado = await Obter();

        resultado.Erro!.Codigo.ShouldBe("login.necessario");
    }

    [Fact]
    public async Task SessaoValida_UsaSemChamarOGitHub()
    {
        var valida = new SessaoDoGitHub("ghu_x", Agora.AddHours(1), "ghr_y", Agora.AddMonths(1));
        _cofre.Ler().Returns(valida);

        var resultado = await Obter();

        resultado.Valor.ShouldBe(valida);
        await _servico.DidNotReceiveWithAnyArgs().RenovarAsync(default!, default);
    }

    [Fact]
    public async Task AcessoVencido_RenovaESalva()
    {
        _cofre.Ler().Returns(_vencida);
        _servico.RenovarAsync("ghr_velho", Arg.Any<CancellationToken>()).Returns(Resultado.Sucedeu(_nova));

        var resultado = await Obter();

        resultado.Valor.ShouldBe(_nova);
        _cofre.Received(1).Salvar(_nova);
    }

    [Fact]
    public async Task RenovacaoRecusada_ApagaEPedeLogin()
    {
        _cofre.Ler().Returns(_vencida);
        _servico.RenovarAsync("ghr_velho", Arg.Any<CancellationToken>())
            .Returns(Resultado.Falhou<SessaoDoGitHub>("login.renovacao-recusada", "revogado"));

        var resultado = await Obter();

        resultado.Erro!.Codigo.ShouldBe("login.necessario");
        _cofre.Received(1).Apagar();
    }

    [Fact]
    public async Task FalhaDeRedeAoRenovar_MantemASessaoParaTentarDepois()
    {
        _cofre.Ler().Returns(_vencida);
        _servico.RenovarAsync("ghr_velho", Arg.Any<CancellationToken>())
            .Returns(Resultado.Falhou<SessaoDoGitHub>("login.rede", "sem internet"));

        var resultado = await Obter();

        resultado.Erro!.Codigo.ShouldBe("login.rede");
        _cofre.DidNotReceive().Apagar();
    }

    [Fact]
    public async Task RefreshTambemVencido_ApagaEPedeLogin()
    {
        _cofre.Ler().Returns(new SessaoDoGitHub("ghu_x", Agora.AddDays(-200), "ghr_y", Agora.AddDays(-1)));

        var resultado = await Obter();

        resultado.Erro!.Codigo.ShouldBe("login.necessario");
        _cofre.Received(1).Apagar();
    }
}
