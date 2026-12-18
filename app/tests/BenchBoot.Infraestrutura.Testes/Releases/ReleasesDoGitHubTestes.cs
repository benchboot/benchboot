using System.Net;
using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Infraestrutura.Releases;

namespace BenchBoot.Infraestrutura.Testes.Releases;

public sealed class ReleasesDoGitHubTestes : IDisposable
{
    private const string Lista = "https://api.github.com/repos/benchboot/benchboot/releases?per_page=100";
    private const string Asset = "https://api.github.com/repos/benchboot/benchboot/releases/assets/22";

    private const string Json = """
        [
          {"tag_name": "v0.1.0", "draft": false, "assets": [
            {"name": "BB-Diag-Linux.iso", "size": 1500000000, "url": "https://api.github.com/repos/benchboot/benchboot/releases/assets/21"},
            {"name": "BB-Diag-Linux.iso.sha256", "size": 84, "url": "https://api.github.com/repos/benchboot/benchboot/releases/assets/22"}
          ]},
          {"tag_name": "v0.2.0", "draft": true, "assets": []},
          {"tag_name": "isos-v1.0.2", "assets": []}
        ]
        """;

    private readonly ApiFalsa _api = new();
    private readonly HttpClient _cliente;

    public ReleasesDoGitHubTestes() => _cliente = new HttpClient(_api);

    private ReleasesDoGitHub Fonte => new(_cliente);

    public void Dispose()
    {
        _cliente.Dispose();
        _api.Dispose();
    }

    [Fact]
    public async Task Listar_LeTagsEArquivosEIgnoraRascunhos()
    {
        _api.Em(Lista, Json);

        var resultado = await Fonte.ListarAsync("benchboot/benchboot", TestContext.Current.CancellationToken);

        resultado.Sucesso.ShouldBeTrue();
        resultado.Valor!.Select(r => r.Tag).ShouldBe(["v0.1.0", "isos-v1.0.2"]);
        resultado.Valor![0].Arquivos[0].ShouldBe(new ArquivoDoRelease(
            "BB-Diag-Linux.iso", 1500000000, new Uri("https://api.github.com/repos/benchboot/benchboot/releases/assets/21")));
        _api.Pedidos[0].Headers.Accept.ToString().ShouldBe("application/vnd.github+json");
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "releases.sem-acesso")]
    [InlineData(HttpStatusCode.Unauthorized, "releases.sem-acesso")]
    [InlineData(HttpStatusCode.Forbidden, "releases.limite")]
    [InlineData(HttpStatusCode.TooManyRequests, "releases.limite")]
    [InlineData(HttpStatusCode.BadGateway, "releases.servidor")]
    public async Task Listar_RespostaDeErro_ViraCodigo(HttpStatusCode status, string codigo)
    {
        _api.Em(Lista, "{}", status);

        var resultado = await Fonte.ListarAsync("benchboot/benchboot", TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe(codigo);
    }

    [Theory]
    [InlineData("não é json")]
    [InlineData("{}")]
    [InlineData("[{\"tag_name\": \"v1\"}]")]
    public async Task Listar_JsonInesperado_Falha(string corpo)
    {
        _api.Em(Lista, corpo);

        var resultado = await Fonte.ListarAsync("benchboot/benchboot", TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("releases.invalido");
    }

    [Fact]
    public async Task Listar_SemRede_Falha()
    {
        _api.Lancar = new HttpRequestException("sem rede");

        var resultado = await Fonte.ListarAsync("benchboot/benchboot", TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("releases.rede");
    }

    [Fact]
    public async Task Listar_TempoEsgotado_Falha()
    {
        _api.Lancar = new TaskCanceledException();

        var resultado = await Fonte.ListarAsync("benchboot/benchboot", TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("releases.rede");
    }

    [Fact]
    public async Task Listar_RespostaGigante_Falha()
    {
        _api.Em(Lista, new byte[(8 * ReleasesDoGitHub.TamanhoMaximoDoTexto) + 1]);

        var resultado = await Fonte.ListarAsync("benchboot/benchboot", TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("releases.texto-grande");
    }

    [Fact]
    public async Task LerTexto_PedeOArquivoBinario()
    {
        _api.Em(Asset, "abc  BB-Diag-Linux.iso\n");

        var resultado = await Fonte.LerTextoAsync(
            new ArquivoDoRelease("BB-Diag-Linux.iso.sha256", 84, new Uri(Asset)), TestContext.Current.CancellationToken);

        resultado.Valor.ShouldBe("abc  BB-Diag-Linux.iso\n");
        _api.Pedidos[0].Headers.Accept.ToString().ShouldBe("application/octet-stream");
    }

    [Fact]
    public async Task LerTexto_ArquivoGrande_NemPede()
    {
        var resultado = await Fonte.LerTextoAsync(
            new ArquivoDoRelease("SHA256SUMS", ReleasesDoGitHub.TamanhoMaximoDoTexto + 1, new Uri(Asset)), TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("releases.texto-grande");
        _api.Pedidos.ShouldBeEmpty();
    }

    [Fact]
    public async Task LerTexto_ErroDoServidor_Falha()
    {
        var resultado = await Fonte.LerTextoAsync(
            new ArquivoDoRelease("SHA256SUMS", 10, new Uri(Asset)), TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("releases.sem-acesso");
    }

    [Theory]
    [InlineData("http://api.github.com/repos/x/releases/assets/1")]
    [InlineData("https://exemplo.com/SHA256SUMS")]
    public async Task LerTexto_ForaDaApiDoGitHub_Recusa(string endereco)
    {
        var resultado = await Fonte.LerTextoAsync(
            new ArquivoDoRelease("SHA256SUMS", 10, new Uri(endereco)), TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("releases.endereco");
        _api.Pedidos.ShouldBeEmpty();
    }
}
