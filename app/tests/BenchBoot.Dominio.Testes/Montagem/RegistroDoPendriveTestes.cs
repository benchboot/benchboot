using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Montagem;

namespace BenchBoot.Dominio.Testes.Montagem;

public class RegistroDoPendriveTestes
{
    private static readonly DateTimeOffset Data = new(2026, 12, 18, 17, 42, 0, TimeSpan.FromHours(-4));

    private static RegistroDoPendrive Exemplo() => new(
        "v0.1.0",
        Data,
        [
            new ArquivoGerenciado("BB-Diag-Linux.iso", Tamanho.DeMiB(1400), Exemplos.HashA),
            new ArquivoGerenciado("gparted.iso", Tamanho.DeMiB(600), Exemplos.HashB),
        ]);

    [Fact]
    public void ParaJsonELer_IdaEVolta_PreservaTudo()
    {
        var original = Exemplo();

        var lido = RegistroDoPendrive.Ler(original.ParaJson());

        lido.Sucesso.ShouldBeTrue();
        lido.Valor!.Versao.ShouldBe("v0.1.0");
        lido.Valor.MontadoEm.ShouldBe(Data);
        lido.Valor.Arquivos.ShouldBe(original.Arquivos);
    }

    [Fact]
    public void ParaJson_TemFormatoEVersao()
    {
        var json = Exemplo().ParaJson();

        json.ShouldContain("\"formato\": 1");
        json.ShouldContain("\"versao\": \"v0.1.0\"");
    }

    [Fact]
    public void Ler_HashEmMaiusculas_GuardaEmMinusculas()
    {
        var json = Exemplo().ParaJson().Replace(Exemplos.HashA, Exemplos.HashA.ToUpperInvariant(), StringComparison.Ordinal);

        RegistroDoPendrive.Ler(json).Valor!.Arquivos[0].Sha256.ShouldBe(Exemplos.HashA);
    }

    public static TheoryData<string> Invalidos => new()
    {
        "",
        "não é json",
        "[]",
        "{\"formato\": 2, \"versao\": \"v1\", \"montadoEm\": \"2026-12-18T00:00:00Z\", \"arquivos\": []}",
        "{\"formato\": 1, \"versao\": \"\", \"montadoEm\": \"2026-12-18T00:00:00Z\", \"arquivos\": []}",
        "{\"formato\": 1, \"versao\": \"v1\", \"arquivos\": []}",
        "{\"formato\": 1, \"versao\": \"v1\", \"montadoEm\": \"ontem\", \"arquivos\": []}",
        "{\"formato\": 1, \"versao\": \"v1\", \"montadoEm\": \"2026-12-18T00:00:00Z\"}",
        "{\"formato\": \"1\", \"versao\": \"v1\", \"montadoEm\": \"2026-12-18T00:00:00Z\", \"arquivos\": []}",
        Arquivo("..\\\\Windows\\\\x.iso", 1, Exemplos.HashA),
        Arquivo("x.iso", -1, Exemplos.HashA),
        Arquivo("x.iso", 1, "abc"),
        Arquivo("x.iso", 1, new string('z', 64)),
        "{\"formato\": 1, \"versao\": \"v1\", \"montadoEm\": \"2026-12-18T00:00:00Z\", \"arquivos\": [null]}",
    };

    [Theory]
    [MemberData(nameof(Invalidos))]
    public void Ler_ForaDoFormato_Recusa(string texto)
    {
        var resultado = RegistroDoPendrive.Ler(texto);

        resultado.Sucesso.ShouldBeFalse();
        resultado.Erro!.Codigo.ShouldBe("registro.invalido");
    }

    private static string Arquivo(string nome, long tamanho, string hash) =>
        "{\"formato\": 1, \"versao\": \"v1\", \"montadoEm\": \"2026-12-18T00:00:00Z\", \"arquivos\": "
        + $"[{{\"nome\": \"{nome}\", \"tamanho\": {tamanho}, \"sha256\": \"{hash}\"}}]}}";
}
