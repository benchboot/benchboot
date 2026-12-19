using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Apresentacao.Telas;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Montagem;
using NSubstitute;

namespace BenchBoot.Apresentacao.Testes;

public class LoginEPendrivesTestes
{
    private static readonly SessaoDoGitHub Sessao = new("ghu_exemplo", null, null, null);
    private static readonly CodigoDeAcesso Codigo = new(
        "ABCD-1234", new Uri("https://github.com/login/device"), "dispositivo", TimeSpan.FromSeconds(5), DateTimeOffset.MaxValue);

    private readonly Ambiente _ambiente = new();

    [Fact]
    public async Task Iniciar_ComSessaoGuardada_UsaAsessao()
    {
        _ambiente.Cofre.Ler().Returns(Sessao);

        var janela = await _ambiente.JanelaIniciadaAsync();

        janela.Conectado.ShouldBeTrue();
        janela.TextoDoGitHub.ShouldBe("GitHub: conectado");
        janela.VersaoDoApp.ShouldBe("0.1.0");
        _ambiente.SessaoEmUso.Received(1).Usar(Sessao);
    }

    [Fact]
    public async Task Entrar_MostraOCodigoAbreONavegadorEConecta()
    {
        _ambiente.Login.IniciarAsync(default).ReturnsForAnyArgs(Resultado.Sucedeu(Codigo));
        _ambiente.Login.ConsultarAsync(default!, default).ReturnsForAnyArgs(Resultado.Sucedeu(RespostaDaConsulta.Concedido(Sessao)));
        var janela = await _ambiente.JanelaIniciadaAsync();
        LoginViewModel? quadro = null;
        janela.PropertyChanged += (_, _) => quadro ??= janela.Login;

        await janela.EntrarCommand.ExecuteAsync(null);

        quadro!.Codigo.ShouldBe("ABCD-1234");
        quadro.Endereco.ShouldBe("github.com/login/device");
        quadro.Mensagem.ShouldContain("Digite o código");
        _ambiente.Navegador.Received(1).Abrir(Codigo.Endereco);
        quadro.AbrirNavegadorCommand.Execute(null);
        _ambiente.Navegador.Received(2).Abrir(Codigo.Endereco);
        janela.Conectado.ShouldBeTrue();
        janela.Login.ShouldBeNull();
        _ambiente.SessaoEmUso.Received(1).Usar(Sessao);
        _ambiente.Cofre.Received(1).Salvar(Sessao);
    }

    [Fact]
    public async Task Entrar_Negado_MostraOErroNoQuadro()
    {
        _ambiente.Login.IniciarAsync(default).ReturnsForAnyArgs(Resultado.Sucedeu(Codigo));
        _ambiente.Login.ConsultarAsync(default!, default).ReturnsForAnyArgs(Resultado.Sucedeu(RespostaDaConsulta.Negado));
        var janela = await _ambiente.JanelaIniciadaAsync();

        await janela.EntrarCommand.ExecuteAsync(null);

        janela.Login!.Falhou.ShouldBeTrue();
        janela.Login.Mensagem.ShouldBe("A autorização foi recusada no navegador.");
        janela.Conectado.ShouldBeFalse();
        janela.FecharLoginCommand.Execute(null);
        janela.Login.ShouldBeNull();
    }

    [Fact]
    public async Task Entrar_CanceladoNoQuadro_FechaSemConectar()
    {
        var espera = new TaskCompletionSource<Resultado<CodigoDeAcesso>>();
        _ambiente.Login.IniciarAsync(default).ReturnsForAnyArgs(c =>
        {
            c.Arg<CancellationToken>().Register(() => espera.TrySetCanceled());
            return espera.Task;
        });
        var janela = await _ambiente.JanelaIniciadaAsync();

        var entrando = janela.EntrarCommand.ExecuteAsync(null);
        janela.Login!.Mensagem.ShouldBe("Pedindo um código ao GitHub…");
        janela.Login.AbrirNavegadorCommand.Execute(null);
        janela.Login.CancelarCommand.Execute(null);
        await entrando;

        janela.Login.ShouldBeNull();
        janela.Conectado.ShouldBeFalse();
        _ambiente.Navegador.DidNotReceiveWithAnyArgs().Abrir(default!);
        janela.Dispose();
    }

    [Fact]
    public async Task Sair_ApagaASessaoEVoltaAoAnonimo()
    {
        _ambiente.Cofre.Ler().Returns(Sessao);
        var janela = await _ambiente.JanelaIniciadaAsync();

        janela.SairCommand.Execute(null);

        janela.Conectado.ShouldBeFalse();
        _ambiente.Cofre.Received(1).Apagar();
        _ambiente.SessaoEmUso.Received(1).Usar(null);
    }

    [Fact]
    public void SemCatalogo_NavegacaoParaOAssistenteNaoAcontece()
    {
        var janela = _ambiente.Janela();

        janela.MostrarEscolhaDoPendrive();
        janela.MostrarConteudo(new PendriveNaLista(Ambiente.Novo, null, null), Aplicacao.Montagem.ModoDeMontagem.DoZero, new(true, true), "F");

        janela.TelaAtual.ShouldBe(janela.Inicio);
    }

    public static TheoryData<EstadoDoPendrive?, string?, string, string, bool> Estados => new()
    {
        { null, "v0.1.0", "Não foi possível ler o conteúdo", "Pendrive novo", false },
        { new(Tamanho.DeGiB(10), false, null), "v0.1.0", "Sem Ventoy · 10,0 GB livres", "Pendrive novo", false },
        { new(Tamanho.DeGiB(10), true, null), "v0.1.0", "Ventoy · 10,0 GB livres", "Pendrive novo", true },
        { new(Tamanho.DeGiB(10), true, null, RegistroDanificado: true), "v0.1.0", "Ventoy · 10,0 GB livres", "Registro danificado", false },
        { new(Tamanho.DeGiB(10), true, new RegistroDoPendrive("v0.0.9", DateTimeOffset.UnixEpoch, [])), "v0.1.0", "Ventoy · BenchBoot v0.0.9 · 10,0 GB livres", "Atualização disponível: v0.1.0", true },
        { new(Tamanho.DeGiB(10), true, new RegistroDoPendrive("v0.1.0", DateTimeOffset.UnixEpoch, [])), "v0.1.0", "Ventoy · BenchBoot v0.1.0 · 10,0 GB livres", "Em dia", true },
        { new(Tamanho.DeGiB(10), true, new RegistroDoPendrive("v0.1.0", DateTimeOffset.UnixEpoch, [])), null, "Ventoy · BenchBoot v0.1.0 · 10,0 GB livres", "Em dia", true },
    };

    [Theory]
    [MemberData(nameof(Estados))]
    public void PendriveNaLista_DetalheESelo(EstadoDoPendrive? estado, string? versao, string detalhe, string selo, bool podeAtualizar)
    {
        var pendrive = new PendriveNaLista(Ambiente.Novo, estado, versao);

        pendrive.Detalhe.ShouldBe(detalhe);
        pendrive.Selo.ShouldBe(selo);
        pendrive.PodeAtualizar.ShouldBe(podeAtualizar);
    }

    [Fact]
    public void PendriveNaLista_SemLetra()
    {
        var pendrive = new PendriveNaLista(Ambiente.Novo with { Letra = null }, new(Tamanho.DeGiB(1), true, null), null);

        pendrive.Letra.ShouldBe("Sem letra");
        pendrive.PodeAtualizar.ShouldBeFalse();
    }

    [Theory]
    [InlineData(0, "0 MB")]
    [InlineData(1, "1 MB")]
    [InlineData(100L * 1024 * 1024, "100 MB")]
    [InlineData(3328599654, "3,1 GB")]
    public void Formatar_Bytes(long bytes, string texto)
    {
        Formatar.Bytes(bytes).ShouldBe(texto);
    }

    [Theory]
    [InlineData(580, "9 min 40 s")]
    [InlineData(42, "42 s")]
    [InlineData(-1, "0 s")]
    public void Formatar_Duracao(int segundos, string texto)
    {
        Formatar.Duracao(TimeSpan.FromSeconds(segundos)).ShouldBe(texto);
    }

    [Fact]
    public void Formatar_DataEHora_NoFusoLocal()
    {
        var quando = new DateTimeOffset(2026, 12, 15, 17, 42, 5, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 15)));

        Formatar.Data(quando).ShouldBe("15/12/2026 · 17:42");
        Formatar.Hora(quando).ShouldBe("17:42:05");
    }
}
