using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Montagem;

namespace BenchBoot.Dominio.Testes.Montagem;

public class PlanoDeMontagemTestes
{
    [Fact]
    public void ParaPendriveNovo_CopiaTudoEDescontaAReservaDoVentoy()
    {
        var pendrive = Exemplos.Pendrive(gib: 16);
        var isos = new[] { Exemplos.Iso("a", 1000), Exemplos.Iso("b", 500) };

        var plano = PlanoDeMontagem.ParaPendriveNovo(pendrive, isos);

        plano.Copiar.ShouldBe(isos);
        plano.Remover.ShouldBeEmpty();
        plano.Manter.ShouldBeEmpty();
        plano.EspacoNecessario.ShouldBe(Tamanho.DeMiB(1500));
        plano.EspacoDisponivel.ShouldBe(Tamanho.DeGiB(16) - PlanoDeMontagem.ReservaDoVentoy - PlanoDeMontagem.Margem);
        plano.Cabe.ShouldBeTrue();
    }

    [Fact]
    public void ParaPendriveNovo_PassandoDoEspaco_NaoCabe()
    {
        var plano = PlanoDeMontagem.ParaPendriveNovo(Exemplos.Pendrive(gib: 8), [Exemplos.Iso("grande", 8 * 1024)]);

        plano.Cabe.ShouldBeFalse();
        plano.Falta.ShouldBe(Tamanho.DeMiB(8 * 1024) - plano.EspacoDisponivel);
    }

    [Fact]
    public void ParaPendriveNovo_CabendoExatamente_Cabe()
    {
        var disponivel = Tamanho.DeGiB(8) - PlanoDeMontagem.ReservaDoVentoy - PlanoDeMontagem.Margem;
        var iso = IsoDoCatalogo.Criar("x", "X", "x.iso", disponivel, Exemplos.HashA, GrupoDeIso.Terceiros).Valor!;

        var plano = PlanoDeMontagem.ParaPendriveNovo(Exemplos.Pendrive(gib: 8), [iso]);

        plano.Cabe.ShouldBeTrue();
        plano.Falta.ShouldBe(Tamanho.Zero);
    }

    [Fact]
    public void ParaAtualizar_SeparaNovasAtualizadasMantidasERemovidas()
    {
        var atuais = new[]
        {
            new ArquivoGerenciado("mantida.iso", Tamanho.DeMiB(100), Exemplos.HashA),
            new ArquivoGerenciado("atualizada.iso", Tamanho.DeMiB(300), Exemplos.HashA),
            new ArquivoGerenciado("removida.iso", Tamanho.DeMiB(200), Exemplos.HashA),
        };
        var mantida = Exemplos.Iso("mantida", 100);
        var atualizada = Exemplos.Iso("atualizada", 350, Exemplos.HashB);
        var nova = Exemplos.Iso("nova", 50);

        var plano = PlanoDeMontagem.ParaAtualizar(Tamanho.DeMiB(1000), atuais, [mantida, atualizada, nova]);

        plano.Manter.ShouldBe([mantida]);
        plano.Copiar.ShouldBe([atualizada, nova]);
        plano.Remover.Select(a => a.Nome).ShouldBe(["atualizada.iso", "removida.iso"], ignoreOrder: true);
        plano.EspacoNecessario.ShouldBe(Tamanho.DeMiB(400));
        // Livre + o que sai (300 + 200), menos a margem.
        plano.EspacoDisponivel.ShouldBe(Tamanho.DeMiB(1500) - PlanoDeMontagem.Margem);
        plano.Cabe.ShouldBeTrue();
    }

    [Fact]
    public void ParaAtualizar_ComparaArquivoIgnorandoMaiusculasEHashEmQualquerCaixa()
    {
        var atuais = new[] { new ArquivoGerenciado("A.ISO", Tamanho.DeMiB(10), Exemplos.HashA.ToUpperInvariant()) };

        var plano = PlanoDeMontagem.ParaAtualizar(Tamanho.DeMiB(100), atuais, [Exemplos.Iso("a", 10)]);

        plano.Manter.Count.ShouldBe(1);
        plano.Copiar.ShouldBeEmpty();
        plano.Remover.ShouldBeEmpty();
    }

    [Fact]
    public void ParaAtualizar_SemEspacoSuficiente_NaoCabe()
    {
        var plano = PlanoDeMontagem.ParaAtualizar(Tamanho.DeMiB(10), [], [Exemplos.Iso("nova", 500)]);

        plano.Cabe.ShouldBeFalse();
    }

    [Fact]
    public void ParaAtualizar_PoucoEspacoLivre_DisponivelNuncaFicaNegativo()
    {
        var plano = PlanoDeMontagem.ParaAtualizar(Tamanho.DeMiB(1), [], []);

        plano.EspacoDisponivel.ShouldBe(Tamanho.Zero);
        plano.Cabe.ShouldBeTrue();
    }
}
