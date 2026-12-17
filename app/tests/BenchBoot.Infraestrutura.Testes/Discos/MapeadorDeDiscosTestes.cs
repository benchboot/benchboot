using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Discos;
using BenchBoot.Infraestrutura.Discos;

namespace BenchBoot.Infraestrutura.Testes.Discos;

public class MapeadorDeDiscosTestes
{
    private static readonly long Gib64 = Tamanho.DeGiB(64).Bytes;

    [Fact]
    public void PendriveUsb_ComLetra()
    {
        var discos = MapeadorDeDiscos.Montar(
            [new DiscoDoWindows(2, " SanDisk Ultra ", Gib64, 7, false, false, "Removable Media")],
            [new ParticaoDoWindows(2, 'e')]);

        discos.ShouldBe([new Disco(2, 'E', "SanDisk Ultra", Tamanho.DeGiB(64), Barramento.Usb, true, false)]);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SistemaOuBoot_EhDiscoDoSistema(bool sistema, bool boot)
    {
        var disco = MapeadorDeDiscos.Montar([new DiscoDoWindows(0, "SSD", Gib64, 17, sistema, boot, "Fixed hard disk media")], [])
            .ShouldHaveSingleItem();

        disco.EhDiscoDoSistema.ShouldBeTrue();
        disco.Barramento.ShouldBe(Barramento.Nvme);
        disco.Letra.ShouldBeNull();
    }

    [Theory]
    [InlineData(11, Barramento.Sata)]
    [InlineData(17, Barramento.Nvme)]
    [InlineData(8, Barramento.Outro)]
    [InlineData(0, Barramento.Outro)]
    public void Barramentos(int tipo, Barramento esperado)
    {
        MapeadorDeDiscos.Montar([new DiscoDoWindows(1, "x", Gib64, tipo, false, false, null)], [])
            .ShouldHaveSingleItem().Barramento.ShouldBe(esperado);
    }

    [Theory]
    [InlineData("External hard disk media")]
    [InlineData(null)]
    public void SoRemovableMediaEhRemovivel(string? midia)
    {
        MapeadorDeDiscos.Montar([new DiscoDoWindows(3, "WD", Gib64, 7, false, false, midia)], [])
            .ShouldHaveSingleItem().EhRemovivel.ShouldBeFalse();
    }

    [Fact]
    public void VariasParticoes_FicaComAPrimeiraLetraEIgnoraSemLetra()
    {
        var disco = MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(2, "x", Gib64, 7, false, false, "Removable Media")],
                [new ParticaoDoWindows(2, '\0'), new ParticaoDoWindows(2, 'G'), new ParticaoDoWindows(2, 'F'), new ParticaoDoWindows(5, 'D')])
            .ShouldHaveSingleItem();

        disco.Letra.ShouldBe('F');
    }

    [Fact]
    public void OrdenaPeloNumero()
    {
        MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(2, "b", Gib64, 7, false, false, null), new DiscoDoWindows(0, "a", Gib64, 17, true, true, null)], [])
            .Select(d => d.Numero).ShouldBe([0, 2]);
    }
}
