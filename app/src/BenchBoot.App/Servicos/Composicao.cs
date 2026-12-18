using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Windows.Threading;
using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Infraestrutura.Autenticacao;
using BenchBoot.Infraestrutura.Discos;
using BenchBoot.Infraestrutura.Downloads;
using BenchBoot.Infraestrutura.Gravacao;
using BenchBoot.Infraestrutura.Historico;
using BenchBoot.Infraestrutura.Releases;

namespace BenchBoot.App.Servicos;

/// <summary>Monta as peças do app uma vez, na abertura (composition root).</summary>
internal sealed class Composicao : IDisposable
{
    private readonly AcessoAoGitHub _acesso;
    private readonly HttpClient _api;
    private readonly HttpClient _downloads;
    private readonly HttpClient _login;

    public Composicao(Dispatcher dispatcher)
    {
        Versao = typeof(Composicao).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0] ?? "0.0.0";
        _acesso = new AcessoAoGitHub(new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All });
        _api = Cliente(TimeSpan.FromSeconds(30));
        _downloads = Cliente(Timeout.InfiniteTimeSpan);
        _login = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _login.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("BBMaker", Versao));

        var pastaDoUsuario = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BenchBoot");
        var relogio = new RelogioDoSistema();
        var cofre = CofreProtegido.DoUsuario();
        var hash = new CalculadoraSha256();
        var cache = new CacheEmPasta(Path.Join(pastaDoUsuario, "Cache"));
        var discos = new DiscosPeloWmi();
        var arquivos = ArquivosDoPendrive.DoWindows();
        var ventoy = new VentoyPelaLinhaDeComando(
            new VentoyFixado(Path.Join(AppContext.BaseDirectory, "ventoy"), Sha256DoVentoy()), hash, new ExecutorDeProcessos(comoAdministrador: true));
        var login = new ServicoDeLoginDoGitHub(_login, ConfiguracaoDoGitHub.ClientId, TimeProvider.System);

        Servicos = new ServicosDoApp(
            new CarregarCatalogo(new ReleasesDoGitHub(_api), RepositoriosDoBenchBoot.Padrao),
            new ListarPendrives(discos),
            arquivos,
            new MontarPendrive(
                new PrepararPendrive(discos, ventoy), discos, arquivos,
                new ObterIsoVerificada(cache, new BaixadorHttp(_downloads), hash), relogio),
            cache,
            HistoricoEmArquivo.DoUsuario(),
            new EntrarComGitHub(login, cofre, relogio),
            new ObterSessaoDoGitHub(login, cofre, relogio),
            cofre,
            _acesso,
            relogio,
            new DespachanteDoWpf(dispatcher),
            new NavegadorDoWindows(),
            new EjetorDoWindows(),
            RegistroEmArquivo.DoUsuario());
    }

    public string Versao { get; }

    public ServicosDoApp Servicos { get; }

    public void Dispose()
    {
        _api.Dispose();
        _downloads.Dispose();
        _login.Dispose();
        _acesso.Dispose();
    }

    // Sem o hash embutido (build de desenvolvimento), o Ventoy nunca roda.
    private static string Sha256DoVentoy() =>
        typeof(Composicao).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "Sha256DoVentoy")?.Value ?? new string('0', 64);

    private HttpClient Cliente(TimeSpan limite)
    {
        var cliente = new HttpClient(_acesso, disposeHandler: false) { Timeout = limite };
        cliente.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("BBMaker", Versao));
        return cliente;
    }
}
