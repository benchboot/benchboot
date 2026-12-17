using NSubstitute;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;
using static BenchBoot.Aplicacao.Testes.Discos.DiscosDeExemplo;

namespace BenchBoot.Aplicacao.Testes.Discos;

public class PrepararPendriveTestes
{
    private static readonly OpcoesDoVentoy Opcoes = new(Gpt: true, SecureBoot: true);

    private readonly IListaDeDiscos _lista = Substitute.For<IListaDeDiscos>();
    private readonly IVentoy _ventoy = Substitute.For<IVentoy>();

    public PrepararPendriveTestes()
    {
        Discos(Sistema, Pendrive, HdExterno);
        _ventoy.InstalarAsync(Arg.Any<Disco>(), Arg.Any<OpcoesDoVentoy>(), Arg.Any<IProgress<int>?>())
            .Returns(Resultado.Sucedeu());
        _ventoy.AtualizarAsync(Arg.Any<Disco>(), Arg.Any<OpcoesDoVentoy>(), Arg.Any<IProgress<int>?>())
            .Returns(Resultado.Sucedeu());
    }

    private PrepararPendrive CasoDeUso => new(_lista, _ventoy);

    private void Discos(params Disco[] discos) =>
        _lista.ListarAsync(Arg.Any<CancellationToken>()).Returns(Resultado.Sucedeu<IReadOnlyList<Disco>>(discos));

    private Task<Resultado> Instalar(Disco disco, string confirmacao) =>
        CasoDeUso.InstalarAsync(new PedidoDeInstalacao(disco, confirmacao, Opcoes), null, TestContext.Current.CancellationToken);

    private Task<Resultado> Atualizar(Disco disco) =>
        CasoDeUso.AtualizarAsync(disco, Opcoes, null, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData("E")]
    [InlineData(" e ")]
    public async Task Instalar_ComALetraCerta_ChamaOVentoy(string confirmacao)
    {
        var resultado = await Instalar(Pendrive, confirmacao);

        resultado.Sucesso.ShouldBeTrue();
        await _ventoy.Received(1).InstalarAsync(Pendrive, Opcoes, null);
    }

    [Theory]
    [InlineData("")]
    [InlineData("F")]
    [InlineData("E:")]
    public async Task Instalar_ConfirmacaoErrada_NaoTocaNoDisco(string confirmacao)
    {
        var resultado = await Instalar(Pendrive, confirmacao);

        resultado.Erro!.Codigo.ShouldBe("disco.confirmacao-errada");
        await _ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
    }

    [Fact]
    public async Task Instalar_DiscoDoSistema_RecusaMesmoComALetraCerta()
    {
        var resultado = await Instalar(Sistema, "C");

        resultado.Erro!.Codigo.ShouldBe("disco.do-sistema");
        await _ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
    }

    [Fact]
    public async Task Instalar_PendriveFoiRetirado_NaoTocaNoDisco()
    {
        Discos(Sistema);

        var resultado = await Instalar(Pendrive, "E");

        resultado.Erro!.Codigo.ShouldBe("disco.nao-encontrado");
        await _ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
    }

    [Fact]
    public async Task Instalar_OutroDiscoAssumiuONumero_NaoTocaNoDisco()
    {
        Discos(Sistema, Pendrive with { Modelo = "Kingston DataTraveler" });

        var resultado = await Instalar(Pendrive, "E");

        resultado.Erro!.Codigo.ShouldBe("disco.mudou");
        await _ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
    }

    [Fact]
    public async Task Instalar_FalhaAoLerOsDiscos_NaoTocaNoDisco()
    {
        _lista.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(Resultado.Falhou<IReadOnlyList<Disco>>("discos.leitura", "WMI fora do ar"));

        var resultado = await Instalar(Pendrive, "E");

        resultado.Erro!.Codigo.ShouldBe("discos.leitura");
    }

    [Fact]
    public async Task Instalar_CanceladoAntes_NaoTocaNoDisco()
    {
        using var cancelar = new CancellationTokenSource();
        await cancelar.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() =>
            CasoDeUso.InstalarAsync(new PedidoDeInstalacao(Pendrive, "E", Opcoes), null, cancelar.Token));
        await _ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
    }

    [Fact]
    public async Task Instalar_ErroDoVentoy_ChegaAoTecnico()
    {
        _ventoy.InstalarAsync(Pendrive, Opcoes, null).Returns(Resultado.Falhou("ventoy.falhou", "deu ruim"));

        (await Instalar(Pendrive, "E")).Erro!.Codigo.ShouldBe("ventoy.falhou");
    }

    [Fact]
    public async Task Atualizar_NaoPedeConfirmacao()
    {
        var resultado = await Atualizar(Pendrive);

        resultado.Sucesso.ShouldBeTrue();
        await _ventoy.Received(1).AtualizarAsync(Pendrive, Opcoes, null);
    }

    [Fact]
    public async Task Atualizar_TambemConfereODisco()
    {
        var resultado = await Atualizar(HdExterno);

        resultado.Erro!.Codigo.ShouldBe("disco.nao-removivel");
        await _ventoy.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default!, default);
    }
}
