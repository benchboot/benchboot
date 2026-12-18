using System.Net;
using System.Text;
using BenchBoot.Infraestrutura.Downloads;

namespace BenchBoot.Infraestrutura.Testes.Downloads;

public sealed class BaixadorHttpTestes : IDisposable
{
    private static readonly Uri Origem = new("https://exemplo.invalid/iso.iso");
    private static readonly byte[] Conteudo = Encoding.ASCII.GetBytes("0123456789ABCDEFGHIJ");
    private readonly PastaTemporaria _pasta = new();

    private string Destino => _pasta.Arquivo("iso.iso.parcial");

    [Fact]
    public async Task SemArquivoParcial_BaixaTudoSemRange()
    {
        var http = new HttpFalso(Conteudo);

        var resultado = await Baixar(http);

        resultado.Sucesso.ShouldBeTrue();
        File.ReadAllBytes(Destino).ShouldBe(Conteudo);
        http.RangesRecebidos.ShouldHaveSingleItem().ShouldBeNull();
        http.AcceptsRecebidos.ShouldBe(["application/octet-stream"]);
    }

    [Fact]
    public async Task ComArquivoParcial_ContinuaDeOndeParou()
    {
        File.WriteAllBytes(Destino, Conteudo[..8]);
        var http = new HttpFalso(Conteudo);
        var progresso = new ProgressoGuardado();

        var resultado = await Baixar(http, progresso);

        resultado.Sucesso.ShouldBeTrue();
        File.ReadAllBytes(Destino).ShouldBe(Conteudo);
        http.RangesRecebidos.Single()!.Ranges.Single().From.ShouldBe(8);
        progresso.Ultimo.ShouldBe(Conteudo.Length);
    }

    [Fact]
    public async Task ServidorIgnoraRange_RecomecaDoZeroSemDuplicar()
    {
        File.WriteAllBytes(Destino, Conteudo[..8]);

        var resultado = await Baixar(new HttpFalso(Conteudo, aceitaRange: false));

        resultado.Sucesso.ShouldBeTrue();
        File.ReadAllBytes(Destino).ShouldBe(Conteudo);
    }

    [Fact]
    public async Task ArquivoParcialJaCompleto_NaoBaixaDeNovo()
    {
        File.WriteAllBytes(Destino, Conteudo);

        var resultado = await Baixar(new HttpFalso(Conteudo));

        resultado.Sucesso.ShouldBeTrue();
        File.ReadAllBytes(Destino).ShouldBe(Conteudo);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "download.nao-encontrado")]
    [InlineData(HttpStatusCode.Unauthorized, "download.sem-permissao")]
    [InlineData(HttpStatusCode.Forbidden, "download.sem-permissao")]
    [InlineData(HttpStatusCode.InternalServerError, "download.servidor")]
    public async Task RespostaDeErro_ViraResultadoComCodigo(HttpStatusCode status, string codigo)
    {
        var resultado = await Baixar(new HttpFalso(Conteudo, statusFixo: status));

        resultado.Erro!.Codigo.ShouldBe(codigo);
    }

    [Fact]
    public async Task SemHttps_Recusa()
    {
        using var cliente = new HttpClient(new HttpFalso(Conteudo));

        var resultado = await new BaixadorHttp(cliente)
            .BaixarAsync(new Uri("http://exemplo.invalid/iso.iso"), Destino, null, TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("download.sem-https");
        File.Exists(Destino).ShouldBeFalse();
    }

    [Fact]
    public async Task FalhaDeRede_ViraResultado()
    {
        using var cliente = new HttpClient(new HttpQueFalha());

        var resultado = await new BaixadorHttp(cliente).BaixarAsync(Origem, Destino, null, TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("download.rede");
    }

    public void Dispose() => _pasta.Dispose();

    private async Task<Dominio.Comum.Resultado> Baixar(HttpFalso http, IProgress<long>? progresso = null)
    {
        using var cliente = new HttpClient(http);
        return await new BaixadorHttp(cliente).BaixarAsync(Origem, Destino, progresso, TestContext.Current.CancellationToken);
    }

    private sealed class ProgressoGuardado : IProgress<long>
    {
        public long Ultimo { get; private set; }

        public void Report(long value) => Ultimo = value;
    }

    private sealed class HttpQueFalha : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("sem rede");
    }
}
