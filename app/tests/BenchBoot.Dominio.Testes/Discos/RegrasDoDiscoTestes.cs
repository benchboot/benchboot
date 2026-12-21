using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Dominio.Testes.Discos;

public class RegrasDoDiscoTestes
{
    [Fact]
    public void PodeSerUsado_PendriveUsbRemovivel_Aceita()
    {
        RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive()).Sucesso.ShouldBeTrue();
    }

    [Theory]
    [InlineData(Barramento.Sata, "disco.nao-usb")]
    [InlineData(Barramento.Nvme, "disco.nao-usb")]
    [InlineData(Barramento.Outro, "disco.nao-usb")]
    public void PodeSerUsado_DiscoInterno_Recusa(Barramento barramento, string codigo)
    {
        RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive(barramento: barramento)).Erro!.Codigo.ShouldBe(codigo);
    }

    [Fact]
    public void PodeSerUsado_DiscoDoSistema_RecusaMesmoSendoUsb()
    {
        RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive(sistema: true)).Erro!.Codigo.ShouldBe("disco.do-sistema");
    }

    [Theory]
    [InlineData(32)]
    [InlineData(256)] // pendrives rápidos (SanDisk Extreme, Kingston DataTraveler Max) se anunciam como disco fixo
    public void PodeSerUsado_PendriveRapidoQueSeAnunciaComoFixo_Aceita(int gib)
    {
        RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive(removivel: false, gib: gib)).Sucesso.ShouldBeTrue();
    }

    [Theory]
    [InlineData(257)]
    [InlineData(1000)]
    public void PodeSerUsado_HdExternoUsbNaoRemovivelGrande_Recusa(int gib)
    {
        RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive(removivel: false, gib: gib)).Erro!.Codigo.ShouldBe("disco.nao-removivel");
    }

    [Fact]
    public void PodeSerUsado_PendriveRemovivelGrande_Aceita()
    {
        RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive(gib: 1000)).Sucesso.ShouldBeTrue();
    }

    [Fact]
    public void PodeSerUsado_PendriveDe4GB_Recusa()
    {
        RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive(gib: 4)).Erro!.Codigo.ShouldBe("disco.pequeno-demais");
    }

    [Theory]
    [InlineData(8_587_192_320L)] // Tamanho que o Windows informou para um pendrive de 8 GB
    [InlineData(8_000_000_000L)] // 8 GB de fábrica, em bytes
    [InlineData(7_751_073_792L)] // Pendrive de 8 GB comum, cerca de 7,2 GiB
    public void PodeSerUsado_PendriveDe8GBReal_Aceita(long bytes)
    {
        var disco = Exemplos.Pendrive() with { Capacidade = Tamanho.DeBytes(bytes) };

        RegrasDoDisco.PodeSerUsado(disco).Sucesso.ShouldBeTrue();
    }

    [Fact]
    public void PodeSerUsado_UmByteAbaixoDoMinimo_Recusa()
    {
        var disco = Exemplos.Pendrive() with { Capacidade = Tamanho.DeBytes(RegrasDoDisco.CapacidadeMinima.Bytes - 1) };

        RegrasDoDisco.PodeSerUsado(disco).Erro!.Codigo.ShouldBe("disco.pequeno-demais");
    }

    [Fact]
    public void FiltrarPendrives_SoDevolveOsQuePodemSerUsados()
    {
        var discos = new[]
        {
            Exemplos.Pendrive(letra: 'C', sistema: true, barramento: Barramento.Nvme, removivel: false),
            Exemplos.Pendrive(letra: 'E'),
            Exemplos.Pendrive(letra: 'D', barramento: Barramento.Sata, removivel: false),
            Exemplos.Pendrive(letra: 'F'),
        };

        RegrasDoDisco.FiltrarPendrives(discos).Select(d => d.Letra).ShouldBe(['E', 'F']);
    }

    [Theory]
    [InlineData("F", true)]
    [InlineData("f", true)]
    [InlineData(" f ", true)]
    [InlineData("F:", false)]
    [InlineData("E", false)]
    [InlineData("", false)]
    public void ConfirmacaoConfere_SoComALetraDoPendrive(string digitado, bool confere)
    {
        RegrasDoDisco.ConfirmacaoConfere(Exemplos.Pendrive(letra: 'F'), digitado).ShouldBe(confere);
    }
}
