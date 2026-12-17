using System.Security.Cryptography;
using System.Text;
using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Infraestrutura.Autenticacao;

namespace BenchBoot.Infraestrutura.Testes.Autenticacao;

public sealed class CofreProtegidoTestes : IDisposable
{
    private readonly PastaTemporaria _pasta = new();
    private readonly SessaoDoGitHub _sessao = new("ghu_a", DateTimeOffset.UnixEpoch, "ghr_b", null);

    public void Dispose() => _pasta.Dispose();

    private string Arquivo => Path.Join(_pasta.Caminho, "sub", "sessao.bin");

    [Fact]
    public void SemArquivo_SemSessao()
    {
        new CofreProtegido(Arquivo, new ProtecaoFalsa()).Ler().ShouldBeNull();
    }

    [Fact]
    public void SalvaLeESubstitui()
    {
        var cofre = new CofreProtegido(Arquivo, new ProtecaoFalsa());

        cofre.Salvar(_sessao);
        cofre.Ler().ShouldBe(_sessao);

        cofre.Salvar(_sessao with { TokenDeAcesso = "ghu_c" });
        cofre.Ler()!.TokenDeAcesso.ShouldBe("ghu_c");
        File.Exists(Arquivo + ".novo").ShouldBeFalse();
    }

    [Fact]
    public void ArquivoNaoGuardaOTokenAberto()
    {
        new CofreProtegido(Arquivo, new ProtecaoFalsa()).Salvar(_sessao);

        Encoding.UTF8.GetString(File.ReadAllBytes(Arquivo)).ShouldNotContain("ghu_a");
    }

    [Fact]
    public void NaoAbre_SemSessao()
    {
        new CofreProtegido(Arquivo, new ProtecaoFalsa()).Salvar(_sessao);

        new CofreProtegido(Arquivo, new ProtecaoFalsa(recusa: true)).Ler().ShouldBeNull();
    }

    [Fact]
    public void Apagar_TiraOArquivoEPodeRepetir()
    {
        var cofre = new CofreProtegido(Arquivo, new ProtecaoFalsa());
        cofre.Salvar(_sessao);

        cofre.Apagar();
        cofre.Apagar();

        cofre.Ler().ShouldBeNull();
    }

    [Fact]
    public void ComDpapiDeVerdade()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("O DPAPI só existe no Windows.");
            return;
        }

        var cofre = new CofreProtegido(Arquivo, new ProtecaoDoWindows());
        cofre.Salvar(_sessao);

        cofre.Ler().ShouldBe(_sessao);
    }

    /// <summary>Inverte os bytes; com <c>recusa</c>, faz de conta que é outro usuário.</summary>
    private sealed class ProtecaoFalsa(bool recusa = false) : IProtecaoDeDados
    {
        public byte[] Proteger(byte[] dados) => dados.Select(b => (byte)~b).ToArray();

        public byte[] Abrir(byte[] protegidos) =>
            recusa ? throw new CryptographicException("outro usuário") : protegidos.Select(b => (byte)~b).ToArray();
    }
}
