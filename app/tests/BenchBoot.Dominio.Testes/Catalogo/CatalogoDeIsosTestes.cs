using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Dominio.Testes.Catalogo;

public class CatalogoDeIsosTestes
{
    [Fact]
    public void Criar_IsosDistintas_MantemAOrdem()
    {
        var catalogo = CatalogoDeIsos.Criar([Exemplos.Iso("winpe", 3000, grupo: GrupoDeIso.BenchBoot), Exemplos.Iso("memtest", 10)]);

        catalogo.Sucesso.ShouldBeTrue();
        catalogo.Valor!.Isos.Select(i => i.Id).ShouldBe(["winpe", "memtest"]);
        catalogo.Valor.Buscar("memtest")!.Nome.ShouldBe("Nome de memtest");
        catalogo.Valor.Buscar("nao-existe").ShouldBeNull();
    }

    [Fact]
    public void Criar_IdRepetido_Recusa()
    {
        var catalogo = CatalogoDeIsos.Criar([Exemplos.Iso("a", 1), Exemplos.Iso("a", 2)]);

        catalogo.Erro!.Codigo.ShouldBe("catalogo.id-repetido");
    }

    [Fact]
    public void Criar_ArquivoRepetidoIgnorandoMaiusculas_Recusa()
    {
        var a = Exemplos.Iso("a", 1);
        var b = IsoDoCatalogo.Criar("b", "B", "A.ISO", Tamanho.DeMiB(1), Exemplos.HashA, GrupoDeIso.Terceiros).Valor!;

        CatalogoDeIsos.Criar([a, b]).Erro!.Codigo.ShouldBe("catalogo.arquivo-repetido");
    }
}
