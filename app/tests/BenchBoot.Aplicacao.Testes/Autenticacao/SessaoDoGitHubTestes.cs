using BenchBoot.Aplicacao.Autenticacao;

namespace BenchBoot.Aplicacao.Testes.Autenticacao;

public class SessaoDoGitHubTestes
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TokenSemValidade_ValeSempre()
    {
        var sessao = new SessaoDoGitHub("ghu_x", null, null, null);

        sessao.AcessoValido(Agora).ShouldBeTrue();
        sessao.PodeRenovar(Agora).ShouldBeFalse();
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(5, false)]
    [InlineData(-1, false)]
    public void AcessoValido_DeixaMargemDeCincoMinutos(int minutosAteExpirar, bool valido)
    {
        var sessao = new SessaoDoGitHub("ghu_x", Agora.AddMinutes(minutosAteExpirar), null, null);

        sessao.AcessoValido(Agora).ShouldBe(valido);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void PodeRenovar_EnquantoORefreshNaoExpirou(int diasAteExpirar, bool pode)
    {
        var sessao = new SessaoDoGitHub("ghu_x", Agora.AddHours(-1), "ghr_y", Agora.AddDays(diasAteExpirar));

        sessao.PodeRenovar(Agora).ShouldBe(pode);
    }

    [Fact]
    public void RefreshSemValidade_PodeRenovar()
    {
        new SessaoDoGitHub("ghu_x", Agora.AddHours(-1), "ghr_y", null).PodeRenovar(Agora).ShouldBeTrue();
    }

    [Fact]
    public void ToString_NaoMostraOsTokens()
    {
        var texto = new SessaoDoGitHub("ghu_segredo", Agora, "ghr_segredo", Agora).ToString();

        texto.ShouldNotContain("segredo");
    }
}
