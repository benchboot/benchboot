using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Dominio.Testes.Catalogo;

public class IsoDoCatalogoTestes
{
    [Fact]
    public void Criar_DadosValidos_GuardaHashEmMinusculas()
    {
        var resultado = IsoDoCatalogo.Criar("clonezilla", "Clonezilla Live", "clonezilla-live-3.3.3-37-amd64.iso",
            Tamanho.DeMiB(500), Exemplos.HashA.ToUpperInvariant(), GrupoDeIso.Terceiros);

        resultado.Sucesso.ShouldBeTrue();
        resultado.Valor!.Sha256.ShouldBe(Exemplos.HashA);
        resultado.Valor.Arquivo.ShouldBe("clonezilla-live-3.3.3-37-amd64.iso");
    }

    // O nome do arquivo vem do Release: nunca pode apontar para fora da raiz do pendrive.
    [Theory]
    [InlineData("../evil.iso")]
    [InlineData("..\\evil.iso")]
    [InlineData("pasta/evil.iso")]
    [InlineData("C:evil.iso")]
    [InlineData("evil.exe")]
    [InlineData(".iso")]
    [InlineData("")]
    [InlineData("nome com\u0000nulo.iso")]
    public void Criar_NomeDeArquivoPerigoso_Recusa(string arquivo)
    {
        var resultado = IsoDoCatalogo.Criar("x", "X", arquivo, Tamanho.DeMiB(1), Exemplos.HashA, GrupoDeIso.Terceiros);

        resultado.Sucesso.ShouldBeFalse();
        resultado.Erro!.Codigo.ShouldBe("iso.arquivo-invalido");
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public void Criar_HashInvalido_Recusa(string hash)
    {
        var resultado = IsoDoCatalogo.Criar("x", "X", "x.iso", Tamanho.DeMiB(1), hash, GrupoDeIso.Terceiros);

        resultado.Erro!.Codigo.ShouldBe("iso.hash-invalido");
    }

    [Theory]
    [InlineData("", "Nome")]
    [InlineData("id", " ")]
    public void Criar_IdOuNomeVazio_Recusa(string id, string nome)
    {
        var resultado = IsoDoCatalogo.Criar(id, nome, "x.iso", Tamanho.DeMiB(1), Exemplos.HashA, GrupoDeIso.Terceiros);

        resultado.Erro!.Codigo.ShouldBe("iso.identificacao-vazia");
    }

    [Fact]
    public void Criar_TamanhoZero_Recusa()
    {
        var resultado = IsoDoCatalogo.Criar("x", "X", "x.iso", Tamanho.Zero, Exemplos.HashA, GrupoDeIso.Terceiros);

        resultado.Erro!.Codigo.ShouldBe("iso.tamanho-zero");
    }
}
