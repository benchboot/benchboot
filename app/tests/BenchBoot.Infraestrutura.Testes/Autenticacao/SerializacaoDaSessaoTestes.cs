using System.Text;
using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Infraestrutura.Autenticacao;

namespace BenchBoot.Infraestrutura.Testes.Autenticacao;

public class SerializacaoDaSessaoTestes
{
    [Fact]
    public void IdaEVolta_ComPrazos()
    {
        var sessao = new SessaoDoGitHub(
            "ghu_a", new DateTimeOffset(2026, 12, 17, 20, 0, 0, TimeSpan.Zero), "ghr_b", new DateTimeOffset(2027, 6, 17, 0, 0, 0, TimeSpan.Zero));

        SerializacaoDaSessao.DeBytes(SerializacaoDaSessao.ParaBytes(sessao)).ShouldBe(sessao);
    }

    [Fact]
    public void IdaEVolta_SemPrazos()
    {
        var sessao = new SessaoDoGitHub("ghu_a", null, null, null);

        SerializacaoDaSessao.DeBytes(SerializacaoDaSessao.ParaBytes(sessao)).ShouldBe(sessao);
    }

    [Fact]
    public void CabeNoCofreDoWindows()
    {
        var sessao = new SessaoDoGitHub(new string('a', 100), DateTimeOffset.MaxValue, new string('b', 100), DateTimeOffset.MaxValue);

        SerializacaoDaSessao.ParaBytes(sessao).Length.ShouldBeLessThan(2560);
    }

    [Theory]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("{}")]
    [InlineData("""{"acesso":""}""")]
    public void Corrompido_ViraSemSessao(string conteudo)
    {
        SerializacaoDaSessao.DeBytes(Encoding.UTF8.GetBytes(conteudo)).ShouldBeNull();
    }
}
