using BenchBoot.Dominio.Discos;
using BenchBoot.Infraestrutura.Discos;

namespace BenchBoot.Infraestrutura.Testes.Discos;

/// <summary>Contra o WMI de verdade do runner Windows: o disco do sistema aparece e é marcado.</summary>
public class DiscosPeloWmiTestes
{
    [Fact]
    public async Task EncontraODiscoDoSistemaENuncaOOferece()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("O WMI só existe no Windows.");
            return;
        }

        var resultado = await new DiscosPeloWmi().ListarAsync(TestContext.Current.CancellationToken);

        resultado.Erro.ShouldBeNull();
        resultado.Valor!.ShouldContain(d => d.EhDiscoDoSistema);
        RegrasDoDisco.FiltrarPendrives(resultado.Valor!).ShouldNotContain(d => d.EhDiscoDoSistema);
    }
}
