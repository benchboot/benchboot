using NSubstitute;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;
using static BenchBoot.Aplicacao.Testes.Discos.DiscosDeExemplo;

namespace BenchBoot.Aplicacao.Testes.Discos;

public class ListarPendrivesTestes
{
    private readonly IListaDeDiscos _lista = Substitute.For<IListaDeDiscos>();

    [Fact]
    public async Task MostraSoOsPendrivesUsb()
    {
        _lista.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(Resultado.Sucedeu<IReadOnlyList<Disco>>([Sistema, Pendrive, HdExterno]));

        var resultado = await new ListarPendrives(_lista).ExecutarAsync(TestContext.Current.CancellationToken);

        resultado.Valor.ShouldBe([Pendrive]);
    }

    [Fact]
    public async Task FalhaAoLerOsDiscos_DevolveOErro()
    {
        _lista.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(Resultado.Falhou<IReadOnlyList<Disco>>("discos.leitura", "WMI fora do ar"));

        var resultado = await new ListarPendrives(_lista).ExecutarAsync(TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("discos.leitura");
    }
}
