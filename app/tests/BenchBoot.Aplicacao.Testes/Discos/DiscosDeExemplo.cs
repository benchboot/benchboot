using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Aplicacao.Testes.Discos;

internal static class DiscosDeExemplo
{
    public static readonly Disco Sistema = new(0, 'C', "Samsung SSD", Tamanho.DeGiB(500), Barramento.Nvme, false, true);
    public static readonly Disco Pendrive = new(2, 'E', "SanDisk Ultra", Tamanho.DeGiB(64), Barramento.Usb, true, false);
    public static readonly Disco HdExterno = new(3, 'F', "WD Elements", Tamanho.DeGiB(1000), Barramento.Usb, false, false);
}
