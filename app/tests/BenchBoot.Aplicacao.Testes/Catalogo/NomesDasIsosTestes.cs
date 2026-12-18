using BenchBoot.Aplicacao.Catalogo;

namespace BenchBoot.Aplicacao.Testes.Catalogo;

public class NomesDasIsosTestes
{
    [Theory]
    [InlineData("BB-Live.iso", "BB Live: Windows Live (WinPE)")]
    [InlineData("BB-Diag-Linux.iso", "BB Diag (Linux): GPU, bateria e fonte")]
    [InlineData("rescuezilla-2.6-64bit.iso", "Rescuezilla")]
    [InlineData("mt86plus_9.10_x86_64.iso", "Memtest86+")]
    [InlineData("clonezilla-live-3.3.3-37-amd64.iso", "Clonezilla Live")]
    [InlineData("GParted-live-1.8.0-2-amd64.iso", "GParted Live")]
    [InlineData("outra-ferramenta.iso", "outra-ferramenta")]
    public void Nome_ConhecidaOuPeloArquivo(string arquivo, string nome)
    {
        NomesDasIsos.Nome(arquivo).ShouldBe(nome);
    }

    [Fact]
    public void Descricao_ConhecidaTemLicencaEUso_DesconhecidaFicaVazia()
    {
        NomesDasIsos.Descricao("gparted-live.iso").ShouldBe("GPL-2.0 · partições");
        NomesDasIsos.Descricao("x.iso").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("BB-Live.iso", "bb-live")]
    [InlineData("semextensao", "semextensao")]
    public void Id_SemExtensaoEmMinusculas(string arquivo, string id)
    {
        NomesDasIsos.Id(arquivo).ShouldBe(id);
    }
}
