using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Dominio.Testes.Catalogo;

public class TamanhoTestes
{
    [Fact]
    public void Unidades_SaoBinarias()
    {
        Tamanho.DeMiB(1).Bytes.ShouldBe(1024L * 1024);
        Tamanho.DeGiB(2).Bytes.ShouldBe(2L * 1024 * 1024 * 1024);
    }

    [Fact]
    public void Operadores_SomamSubtraemEComparam()
    {
        var soma = Tamanho.DeMiB(3) + Tamanho.DeMiB(2);

        soma.ShouldBe(Tamanho.DeMiB(5));
        (soma - Tamanho.DeMiB(5)).ShouldBe(Tamanho.Zero);
        (Tamanho.DeMiB(1) < Tamanho.DeMiB(2)).ShouldBeTrue();
        (Tamanho.DeMiB(2) <= Tamanho.DeMiB(2)).ShouldBeTrue();
        (Tamanho.DeMiB(3) > Tamanho.DeMiB(2)).ShouldBeTrue();
        (Tamanho.DeMiB(3) >= Tamanho.DeMiB(3)).ShouldBeTrue();
        Tamanho.DeMiB(1).CompareTo(Tamanho.DeMiB(2)).ShouldBeLessThan(0);
    }

    [Fact]
    public void Somar_DaListaVazia_EhZero()
    {
        Tamanho.Somar([]).ShouldBe(Tamanho.Zero);
        Tamanho.Somar([Tamanho.DeMiB(1), Tamanho.DeMiB(2)]).ShouldBe(Tamanho.DeMiB(3));
    }

    [Fact]
    public void DeBytes_Negativo_Recusa()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Tamanho.DeBytes(-1));
    }
}
