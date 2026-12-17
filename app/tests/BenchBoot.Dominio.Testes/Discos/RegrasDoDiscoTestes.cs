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

    [Fact]
    public void PodeSerUsado_HdExternoUsbNaoRemovivel_Recusa()
    {
        RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive(removivel: false)).Erro!.Codigo.ShouldBe("disco.nao-removivel");
    }

    [Fact]
    public void PodeSerUsado_MenorQue8GiB_Recusa()
    {
        RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive(gib: 4)).Erro!.Codigo.ShouldBe("disco.pequeno-demais");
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
