using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Aplicacao.Historico;
using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Apresentacao.Telas;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;
using NSubstitute;

namespace BenchBoot.Apresentacao.Testes;

/// <summary>O app inteiro com as portas trocadas por dublês: Releases, discos, pendrive e GitHub.</summary>
internal sealed class Ambiente
{
    public const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    public static readonly Disco Novo = new(2, 'F', "Kingston DataTraveler", Tamanho.DeGiB(32), Barramento.Usb, true, false);
    public static readonly Disco Antigo = new(3, 'E', "SanDisk Ultra", Tamanho.DeGiB(64), Barramento.Usb, true, false);

    public IFonteDeReleases Fonte { get; } = Substitute.For<IFonteDeReleases>();

    public IListaDeDiscos Lista { get; } = Substitute.For<IListaDeDiscos>();

    public IVentoy Ventoy { get; } = Substitute.For<IVentoy>();

    public IArquivosDoPendrive Arquivos { get; } = Substitute.For<IArquivosDoPendrive>();

    public ICacheDeIsos Cache { get; } = Substitute.For<ICacheDeIsos>();

    public IBaixadorDeArquivos Baixador { get; } = Substitute.For<IBaixadorDeArquivos>();

    public ICalculadoraDeHash Hash { get; } = Substitute.For<ICalculadoraDeHash>();

    public IHistoricoDeMontagens Historico { get; } = Substitute.For<IHistoricoDeMontagens>();

    public IServicoDeLoginDoGitHub Login { get; } = Substitute.For<IServicoDeLoginDoGitHub>();

    public ICofreDeCredenciais Cofre { get; } = Substitute.For<ICofreDeCredenciais>();

    public ISessaoEmUso SessaoEmUso { get; } = Substitute.For<ISessaoEmUso>();

    public INavegadorExterno Navegador { get; } = Substitute.For<INavegadorExterno>();

    public IEjetorDeUnidade Ejetor { get; } = Substitute.For<IEjetorDeUnidade>();

    public IRegistroDoApp Registro { get; } = Substitute.For<IRegistroDoApp>();

    public RelogioFalso Relogio { get; } = new(new DateTimeOffset(2026, 12, 18, 20, 0, 0, TimeSpan.Zero));

    public Ambiente()
    {
        PublicarReleases();
        Discos(Novo, Antigo);
        Estado('F', new EstadoDoPendrive(Tamanho.DeGiB(29), TemVentoy: false, null));
        Estado('E', new EstadoDoPendrive(Tamanho.DeGiB(40), TemVentoy: true, new Dominio.Montagem.RegistroDoPendrive("v0.0.9", Relogio.Agora, [])));
        Ventoy.InstalarAsync(default!, default!, default).ReturnsForAnyArgs(Resultado.Sucedeu());
        Arquivos.CopiarAsync(default!, default, default!, default, default).ReturnsForAnyArgs(Resultado.Sucedeu());
        Arquivos.Apagar(default, default!).ReturnsForAnyArgs(Resultado.Sucedeu());
        Arquivos.GravarTexto(default, default!, default!).ReturnsForAnyArgs(Resultado.Sucedeu());
        Arquivos.GravarTema(default).ReturnsForAnyArgs(Resultado.Sucedeu());
        Arquivos.CriarPasta(default, default!).ReturnsForAnyArgs(Resultado.Sucedeu());
        Cache.Pasta.Returns("C:\\BenchBootCache");
        Cache.Ocupado().Returns(Tamanho.DeGiB(2));
        Cache.CaminhoFinal(default!).ReturnsForAnyArgs(c => "/cache/" + c.Arg<IsoDoCatalogo>().Arquivo);
        Cache.CaminhoParcial(default!).ReturnsForAnyArgs(c => "/cache/" + c.Arg<IsoDoCatalogo>().Arquivo + ".parcial");
        Cache.Existe("/cache/BB-Diag-Linux.iso").Returns(true);
        Baixador.BaixarAsync(default!, default!, default, default).ReturnsForAnyArgs(Resultado.Sucedeu());
        Hash.Sha256Async(default!, default).ReturnsForAnyArgs(HashA);
        Historico.Ler().Returns([]);
        Ejetor.Ejetar(default).ReturnsForAnyArgs(Resultado.Sucedeu());
        SessaoDoGitHub? semSessao = null;
        Cofre.Ler().Returns(semSessao);
    }

    public ServicosDoApp Servicos()
    {
        var lista = Lista;
        return new ServicosDoApp(
            new CarregarCatalogo(Fonte, new RepositoriosDoBenchBoot("benchboot/benchboot", "benchboot/bb-live")),
            new ListarPendrives(lista),
            Arquivos,
            new MontarPendrive(new PrepararPendrive(lista, Ventoy), lista, Arquivos, new ObterIsoVerificada(Cache, Baixador, Hash), Relogio),
            Cache,
            Historico,
            new EntrarComGitHub(Login, Cofre, Relogio),
            new ObterSessaoDoGitHub(Login, Cofre, Relogio),
            Cofre,
            SessaoEmUso,
            Relogio,
            new DespachanteImediato(),
            Navegador,
            Ejetor,
            Registro);
    }

    public JanelaViewModel Janela() => new(Servicos(), "0.1.0");

    public async Task<JanelaViewModel> JanelaIniciadaAsync()
    {
        var janela = Janela();
        await janela.IniciarAsync();
        return janela;
    }

    public void Discos(params Disco[] discos) =>
        Lista.ListarAsync(default).ReturnsForAnyArgs(Resultado.Sucedeu<IReadOnlyList<Disco>>(discos));

    public void Estado(char letra, EstadoDoPendrive estado) =>
        Arquivos.LerAsync(letra, Arg.Any<CancellationToken>()).Returns(Resultado.Sucedeu(estado));

    public void PublicarReleases()
    {
        var publico = new List<ReleasePublicado>
        {
            new("v0.1.0", [Arquivo("BB-Diag-Linux.iso", 1400), Arquivo("BB-Diag-Linux.iso.sha256", 0)]),
            new("isos-v1.0.2", [Arquivo("gparted-live.iso", 600), Arquivo("memtest.iso", 100), Arquivo("SHA256SUMS", 0)]),
        };
        Fonte.ListarAsync("benchboot/benchboot", Arg.Any<CancellationToken>())
            .Returns(Resultado.Sucedeu<IReadOnlyList<ReleasePublicado>>(publico));
        Fonte.ListarAsync("benchboot/bb-live", Arg.Any<CancellationToken>())
            .Returns(Resultado.Falhou<IReadOnlyList<ReleasePublicado>>("releases.sem-acesso", "Sem acesso."));
        Fonte.LerTextoAsync(Arg.Is<ArquivoDoRelease>(a => a.Nome == "BB-Diag-Linux.iso.sha256"), Arg.Any<CancellationToken>())
            .Returns(Resultado.Sucedeu($"{HashA}  BB-Diag-Linux.iso"));
        Fonte.LerTextoAsync(Arg.Is<ArquivoDoRelease>(a => a.Nome == "SHA256SUMS"), Arg.Any<CancellationToken>())
            .Returns(Resultado.Sucedeu($"{HashA}  gparted-live.iso\n{HashA}  memtest.iso"));
    }

    private static ArquivoDoRelease Arquivo(string nome, long mib) =>
        new(nome, Math.Max(1, mib * 1024 * 1024), new Uri("https://api.github.com/repos/benchboot/benchboot/releases/assets/" + nome));

    private sealed class DespachanteImediato : IDespachante
    {
        public void Executar(Action acao) => acao();
    }
}

/// <summary>Relógio que avança na hora em que alguém espera, sem esperar de verdade.</summary>
internal sealed class RelogioFalso(DateTimeOffset inicio) : IRelogio
{
    public DateTimeOffset Agora { get; set; } = inicio;

    public Task AguardarAsync(TimeSpan tempo, CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        Agora += tempo;
        return Task.CompletedTask;
    }
}
