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
            [new DiscoDoWindows(2, " SanDisk Ultra ", Gib64, "USB", "Removable Media")],
            [new ParticaoDoWindows(2, 'e')],
            'C');

        discos.ShouldBe([new Disco(2, 'E', "SanDisk Ultra", Tamanho.DeGiB(64), Barramento.Usb, true, false)]);
    }

    [Fact]
    public void DiscoComALetraDoWindows_EhDiscoDoSistema()
    {
        var disco = MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(0, "SSD", Gib64, "SCSI", "Fixed hard disk media")],
                [new ParticaoDoWindows(0, 'c')],
                'C')
            .ShouldHaveSingleItem();

        disco.EhDiscoDoSistema.ShouldBeTrue();
        disco.Letra.ShouldBe('C');
    }

    [Fact]
    public void DiscoComParticaoDeBootSemLetra_EhDiscoDoSistema()
    {
        var disco = MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(1, "HD", Gib64, "IDE", "Fixed hard disk media")],
                [new ParticaoDoWindows(1, '\0', EhBoot: true)],
                'C')
            .ShouldHaveSingleItem();

        disco.EhDiscoDoSistema.ShouldBeTrue();
        disco.Letra.ShouldBeNull();
    }

    [Fact]
    public void SemLetraDoWindowsConhecida_SoOBootMarcaOSistema()
    {
        var discos = MapeadorDeDiscos.Montar(
            [new DiscoDoWindows(0, "SSD", Gib64, "SCSI", null), new DiscoDoWindows(2, "USB", Gib64, "USB", null)],
            [new ParticaoDoWindows(0, 'C', EhBoot: true), new ParticaoDoWindows(2, 'E')],
            null);

        discos.Select(d => d.EhDiscoDoSistema).ShouldBe([true, false]);
    }

    // O Ventoy em MBR marca a primeira partição como ativa, e o Win32_DiskPartition a chama de boot (#107).
    [Fact]
    public void PendriveComParticaoAtivaQueOStorageNaoDizSerDoSistema_ApareceNaLista()
    {
        var discos = MapeadorDeDiscos.Montar(
            [new DiscoDoWindows(1, "SSD USB", Gib64, "SCSI", "External hard disk media", UsbPeloStorage: true, SistemaPeloStorage: false)],
            [new ParticaoDoWindows(1, 'D'), new ParticaoDoWindows(1, '\0', EhBoot: true)],
            'C');

        discos.ShouldHaveSingleItem().EhDiscoDoSistema.ShouldBeFalse();
        RegrasDoDisco.FiltrarPendrives(discos).ShouldHaveSingleItem().Letra.ShouldBe('D');
    }

    // Rufus em MBR (partição ativa) e em GPT (partição EFI): o Win32_DiskPartition chama as duas de boot.
    // Na GPT, a partição EFI não tem letra, e o pendrive pode ter outra partição com letra.
    [Theory]
    [InlineData("Removable Media", 'E')]
    [InlineData("External hard disk media", 'E')]
    [InlineData("Removable Media", null)]
    public void PendriveDeBootDoRufus_ApareceNaLista(string midia, char? letra)
    {
        var discos = MapeadorDeDiscos.Montar(
            [new DiscoDoWindows(2, "x", Gib64, "USB", midia, SistemaPeloStorage: false)],
            [new ParticaoDoWindows(2, '\0', EhBoot: true), new ParticaoDoWindows(2, letra ?? '\0')],
            'C');

        RegrasDoDisco.FiltrarPendrives(discos).ShouldHaveSingleItem().Letra.ShouldBe(letra);
    }

    [Fact]
    public void WindowsEDiscosInternos_ContinuamForaDaLista()
    {
        var discos = MapeadorDeDiscos.Montar(
            [
                new DiscoDoWindows(0, "NVMe do Windows", Gib64, "SCSI", "Fixed hard disk media", SistemaPeloStorage: true),
                new DiscoDoWindows(1, "SATA de dados", Gib64, "IDE", "Fixed hard disk media", SistemaPeloStorage: false),
                new DiscoDoWindows(2, "NVMe com outro Windows", Gib64, "SCSI", "Fixed hard disk media", SistemaPeloStorage: false),
                new DiscoDoWindows(3, "Pendrive", Gib64, "USB", "Removable Media", SistemaPeloStorage: false),
            ],
            [
                new ParticaoDoWindows(0, 'C'), new ParticaoDoWindows(0, '\0', EhBoot: true),
                new ParticaoDoWindows(1, 'D'),
                new ParticaoDoWindows(2, '\0', EhBoot: true),
                new ParticaoDoWindows(3, 'E'), new ParticaoDoWindows(3, '\0', EhBoot: true),
            ],
            'C');

        RegrasDoDisco.FiltrarPendrives(discos).ShouldHaveSingleItem().Numero.ShouldBe(3);
    }

    [Fact]
    public void DiscoUsbQueOStorageDizSerDoSistema_NuncaApareceNaLista()
    {
        var discos = MapeadorDeDiscos.Montar(
            [new DiscoDoWindows(1, "SSD USB", Gib64, "USB", "Removable Media", UsbPeloStorage: true, SistemaPeloStorage: true)],
            [new ParticaoDoWindows(1, 'D')],
            'C');

        discos.ShouldHaveSingleItem().EhDiscoDoSistema.ShouldBeTrue();
        RegrasDoDisco.FiltrarPendrives(discos).ShouldBeEmpty();
    }

    [Fact]
    public void DiscoComALetraDoWindows_EhDoSistemaMesmoQueOStorageDigaQueNao()
    {
        MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(0, "SSD", Gib64, "USB", null, UsbPeloStorage: true, SistemaPeloStorage: false)],
                [new ParticaoDoWindows(0, 'C')],
                'C')
            .ShouldHaveSingleItem().EhDiscoDoSistema.ShouldBeTrue();
    }

    [Fact]
    public void SemRespostaDoStorage_AParticaoDeBootDecide()
    {
        var discos = MapeadorDeDiscos.Montar(
            [new DiscoDoWindows(1, "x", Gib64, "USB", "Removable Media", SistemaPeloStorage: null)],
            [new ParticaoDoWindows(1, 'D'), new ParticaoDoWindows(1, '\0', EhBoot: true)],
            'C');

        RegrasDoDisco.FiltrarPendrives(discos).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("USB", Barramento.Usb)]
    [InlineData("usb", Barramento.Usb)]
    [InlineData("IDE", Barramento.Sata)]
    [InlineData("SCSI", Barramento.Outro)]
    [InlineData(null, Barramento.Outro)]
    public void Barramentos(string? interfaceDoDisco, Barramento esperado)
    {
        MapeadorDeDiscos.Montar([new DiscoDoWindows(1, "x", Gib64, interfaceDoDisco, null)], [], 'C')
            .ShouldHaveSingleItem().Barramento.ShouldBe(esperado);
    }

    [Fact]
    public void PendriveUasp_InterfaceScsiMasBarramentoUsbNoStorage_EhUsb()
    {
        MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(2, "x", Gib64, "SCSI", "Removable Media", UsbPeloStorage: true)], [], 'C')
            .ShouldHaveSingleItem().Barramento.ShouldBe(Barramento.Usb);
    }

    [Theory]
    [InlineData(@"USBSTOR\DISK&VEN_SANDISK&PROD_ULTRA&REV_1.00\0401")]
    [InlineData(@"usbstor\disk&ven_kingston&prod_dt&rev_1.00\0401")]
    public void InterfaceNaoUsbMasIdPnpDoUsbStor_EhUsb(string idPnp)
    {
        MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(2, "x", Gib64, "SCSI", null, idPnp)], [], 'C')
            .ShouldHaveSingleItem().Barramento.ShouldBe(Barramento.Usb);
    }

    [Fact]
    public void DiscoInternoSemSinalDeUsb_ContinuaOutro()
    {
        MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(0, "NVMe", Gib64, "SCSI", "Fixed hard disk media", @"SCSI\DISK&VEN_NVME\4&1", UsbPeloStorage: false)],
                [], 'C')
            .ShouldHaveSingleItem().Barramento.ShouldBe(Barramento.Outro);
    }

    [Theory]
    [InlineData("External hard disk media")]
    [InlineData(null)]
    public void SoRemovableMediaEhRemovivel(string? midia)
    {
        MapeadorDeDiscos.Montar([new DiscoDoWindows(3, "WD", Gib64, "USB", midia)], [], 'C')
            .ShouldHaveSingleItem().EhRemovivel.ShouldBeFalse();
    }

    [Fact]
    public void VariasParticoes_FicaComAPrimeiraLetraEIgnoraSemLetra()
    {
        var disco = MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(2, "x", Gib64, "USB", "Removable Media")],
                [new ParticaoDoWindows(2, '\0'), new ParticaoDoWindows(2, 'G'), new ParticaoDoWindows(2, 'F'), new ParticaoDoWindows(5, 'D')],
                'C')
            .ShouldHaveSingleItem();

        disco.Letra.ShouldBe('F');
    }

    [Fact]
    public void OrdenaPeloNumero()
    {
        MapeadorDeDiscos.Montar(
                [new DiscoDoWindows(2, "b", Gib64, "USB", null), new DiscoDoWindows(0, "a", Gib64, "SCSI", null)], [], 'C')
            .Select(d => d.Numero).ShouldBe([0, 2]);
    }

    [Fact]
    public void LerUnidade_TiraDiscoELetraDaAssociacaoDoWmi()
    {
        var particao = MapeadorDeDiscos.LerUnidade(
            @"\\PC\root\cimv2:Win32_DiskPartition.DeviceID=""Disk #12, Partition #1""",
            @"\\PC\root\cimv2:Win32_LogicalDisk.DeviceID=""E:""");

        particao.ShouldBe(new ParticaoDoWindows(12, 'E'));
    }

    [Theory]
    [InlineData(@"Win32_DiskPartition.DeviceID=""Partition #1""", @"Win32_LogicalDisk.DeviceID=""E:""")]
    [InlineData(@"Win32_DiskPartition.DeviceID=""Disk #x, Partition #1""", @"Win32_LogicalDisk.DeviceID=""E:""")]
    [InlineData(@"Win32_DiskPartition.DeviceID=""Disk #2, Partition #1""", @"Win32_LogicalDisk.DeviceID=""""")]
    [InlineData(@"Win32_DiskPartition.DeviceID=""Disk #2, Partition #1""", "sem aspas")]
    public void LerUnidade_ForaDoFormato_Ignora(string particao, string unidade)
    {
        MapeadorDeDiscos.LerUnidade(particao, unidade).ShouldBeNull();
    }
}
