using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using NSubstitute;

namespace BenchBoot.Aplicacao.Testes.Downloads;

public class ObterIsoVerificadaTestes
{
    private const string HashCerto = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HashErrado = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string Final = "/cache/memtest.iso";
    private const string Parcial = "/cache/memtest.iso.parcial";

    private static readonly Uri Origem = new("https://github.com/benchboot/exemplo/releases/download/isos-v1.0.0/memtest.iso");

    private readonly ICacheDeIsos _cache = Substitute.For<ICacheDeIsos>();
    private readonly IBaixadorDeArquivos _baixador = Substitute.For<IBaixadorDeArquivos>();
    private readonly ICalculadoraDeHash _hash = Substitute.For<ICalculadoraDeHash>();
    private readonly IsoDoCatalogo _iso =
        IsoDoCatalogo.Criar("memtest", "Memtest86+", "memtest.iso", Tamanho.DeMiB(10), HashCerto, GrupoDeIso.Terceiros).Valor!;

    public ObterIsoVerificadaTestes()
    {
        _cache.CaminhoFinal(_iso).Returns(Final);
        _cache.CaminhoParcial(_iso).Returns(Parcial);
        _baixador.BaixarAsync(Origem, Parcial, Arg.Any<IProgress<long>?>(), Arg.Any<CancellationToken>())
            .Returns(Resultado.Sucedeu());
    }

    private ObterIsoVerificada CasoDeUso => new(_cache, _baixador, _hash);

    [Fact]
    public async Task JaNoCacheComHashCerto_NaoBaixa()
    {
        _cache.Existe(Final).Returns(true);
        _hash.Sha256Async(Final, Arg.Any<CancellationToken>()).Returns(HashCerto);

        var resultado = await CasoDeUso.ExecutarAsync(_iso, Origem, null, TestContext.Current.CancellationToken);

        resultado.Valor.ShouldBe(Final);
        await _baixador.DidNotReceiveWithAnyArgs().BaixarAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task NoCacheComHashErrado_ApagaEBaixaDeNovo()
    {
        _cache.Existe(Final).Returns(true);
        _hash.Sha256Async(Final, Arg.Any<CancellationToken>()).Returns(HashErrado);
        _hash.Sha256Async(Parcial, Arg.Any<CancellationToken>()).Returns(HashCerto);

        var resultado = await CasoDeUso.ExecutarAsync(_iso, Origem, null, TestContext.Current.CancellationToken);

        resultado.Valor.ShouldBe(Final);
        Received.InOrder(() =>
        {
            _cache.Apagar(Final);
            _cache.Promover(Parcial, Final);
        });
    }

    [Fact]
    public async Task ForaDoCache_BaixaConfereEPromove()
    {
        _hash.Sha256Async(Parcial, Arg.Any<CancellationToken>()).Returns(HashCerto.ToUpperInvariant());

        var resultado = await CasoDeUso.ExecutarAsync(_iso, Origem, null, TestContext.Current.CancellationToken);

        resultado.Sucesso.ShouldBeTrue();
        resultado.Valor.ShouldBe(Final);
        _cache.Received(1).Promover(Parcial, Final);
    }

    [Fact]
    public async Task HashDoDownloadDiverge_DescartaENaoPromove()
    {
        _hash.Sha256Async(Parcial, Arg.Any<CancellationToken>()).Returns(HashErrado);

        var resultado = await CasoDeUso.ExecutarAsync(_iso, Origem, null, TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("download.hash-divergente");
        _cache.Received(1).Apagar(Parcial);
        _cache.DidNotReceiveWithAnyArgs().Promover(default!, default!);
    }

    [Fact]
    public async Task DownloadFalha_DevolveOErroSemConferirHash()
    {
        _baixador.BaixarAsync(Origem, Parcial, Arg.Any<IProgress<long>?>(), Arg.Any<CancellationToken>())
            .Returns(Resultado.Falhou("download.rede", "Sem internet."));

        var resultado = await CasoDeUso.ExecutarAsync(_iso, Origem, null, TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("download.rede");
        await _hash.DidNotReceive().Sha256Async(Parcial, Arg.Any<CancellationToken>());
        _cache.DidNotReceiveWithAnyArgs().Promover(default!, default!);
    }

    [Fact]
    public async Task OrigemSemHttps_RecusaSemBaixar()
    {
        var resultado = await CasoDeUso.ExecutarAsync(_iso, new Uri("http://exemplo.com/memtest.iso"), null, TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("download.sem-https");
        await _baixador.DidNotReceiveWithAnyArgs().BaixarAsync(default!, default!, default, default);
    }
}
