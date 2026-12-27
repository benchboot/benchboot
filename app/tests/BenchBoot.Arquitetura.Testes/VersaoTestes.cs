using System.Reflection;

namespace BenchBoot.Arquitetura.Testes;

/// <summary>
/// A versão publicada vem só do workflow de Release (<c>-p:Version</c>). Qualquer outro build se
/// identifica como de desenvolvimento, para ninguém confundi-lo com uma versão publicada (#109).
/// </summary>
public class VersaoTestes
{
    [Fact]
    public void BuildForaDoRelease_SeIdentificaComoDeDesenvolvimento()
    {
        var versao = typeof(Dominio.Catalogo.Tamanho).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

        versao.ShouldBe("0.0.0-dev");
    }
}
