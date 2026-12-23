using BenchBoot.Dominio.Discos;

namespace BenchBoot.Dominio.Testes.Idioma;

/// <summary>As mensagens das regras saem no idioma de exibição do Windows; o código do erro não muda.</summary>
public class MensagensNoIdiomaDoWindowsTestes
{
    [Theory]
    [InlineData("pt-BR", "O pendrive precisa ter pelo menos 8 GB.")]
    [InlineData("pt-PT", "O pendrive precisa ter pelo menos 8 GB.")]
    [InlineData("en-US", "The USB drive must have at least 8 GB.")]
    [InlineData("en-GB", "The USB drive must have at least 8 GB.")]
    [InlineData("es-MX", "La memoria USB debe tener al menos 8 GB.")]
    [InlineData("es-AR", "La memoria USB debe tener al menos 8 GB.")]
    [InlineData("es-ES", "La memoria USB debe tener al menos 8 GB.")]
    [InlineData("de-DE", "The USB drive must have at least 8 GB.")]
    [InlineData("ja-JP", "The USB drive must have at least 8 GB.")]
    public void Mensagem_SegueOIdiomaDoWindows_ComInglesQuandoNaoHaTraducao(string idioma, string esperada)
    {
        using var _ = BenchBoot.Testes.Comum.Idioma.Usar(idioma);

        var erro = RegrasDoDisco.PodeSerUsado(Exemplos.Pendrive(gib: 4)).Erro!;

        erro.Codigo.ShouldBe("disco.pequeno-demais");
        erro.Mensagem.ShouldBe(esperada);
    }

    [Fact]
    public void TestesRodamEmPortuguesDoBrasil()
    {
        System.Globalization.CultureInfo.CurrentUICulture.Name.ShouldBe("pt-BR");
        System.Globalization.CultureInfo.CurrentCulture.Name.ShouldBe("pt-BR");
    }
}
