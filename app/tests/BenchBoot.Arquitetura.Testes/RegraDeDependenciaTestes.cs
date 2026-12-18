using NetArchTest.Rules;

namespace BenchBoot.Arquitetura.Testes;

/// <summary>
/// As setas da arquitetura apontam para dentro: App → Apresentação → Aplicação → Domínio,
/// e a Infraestrutura implementa as portas da Aplicação.
/// </summary>
public class RegraDeDependenciaTestes
{
    // Bibliotecas que o Domínio nunca pode usar: disco, rede, processos, WMI e interface.
    private static readonly string[] EfeitosColaterais =
    [
        "System.IO",
        "System.Net",
        "System.Diagnostics.Process",
        "System.Management",
        "System.Windows",
    ];

    public static TheoryData<string, string[]> ReferenciasPermitidas => new()
    {
        { Camadas.Dominio, [] },
        { Camadas.Aplicacao, [Camadas.Dominio] },
        { Camadas.Infraestrutura, [Camadas.Aplicacao] },
        { Camadas.Apresentacao, [Camadas.Aplicacao] },
        { Camadas.App, [Camadas.Aplicacao, Camadas.Apresentacao, Camadas.Infraestrutura] },
    };

    [Theory]
    [MemberData(nameof(ReferenciasPermitidas))]
    public void Camada_ReferenciaSoAsCamadasPermitidas(string camada, string[] permitidas)
    {
        Camadas.ProjetosReferenciados(camada).ShouldBe(permitidas, ignoreOrder: true);
    }

    [Fact]
    public void Dominio_NaoUsaDiscoRedeProcessosNemInterface()
    {
        var resultado = Types.InAssembly(Camadas.Carregar(Camadas.Dominio))
            .ShouldNot()
            .HaveDependencyOnAny(EfeitosColaterais)
            .GetResult();

        resultado.IsSuccessful.ShouldBeTrue(TiposQueFalharam(resultado));
    }

    [Fact]
    public void Aplicacao_NaoUsaRedeWmiNemInterface()
    {
        var resultado = Types.InAssembly(Camadas.Carregar(Camadas.Aplicacao))
            .ShouldNot()
            .HaveDependencyOnAny("System.Net", "System.Management", "System.Windows")
            .GetResult();

        resultado.IsSuccessful.ShouldBeTrue(TiposQueFalharam(resultado));
    }

    [Fact]
    public void Apresentacao_NaoUsaDiscoRedeWmiNemWpf()
    {
        var resultado = Types.InAssembly(Camadas.Carregar(Camadas.Apresentacao))
            .ShouldNot()
            .HaveDependencyOnAny("System.IO", "System.Net", "System.Management", "System.Windows")
            .GetResult();

        resultado.IsSuccessful.ShouldBeTrue(TiposQueFalharam(resultado));
    }

    private static string TiposQueFalharam(NetArchTest.Rules.TestResult resultado) =>
        string.Join(", ", resultado.FailingTypeNames ?? []);
}
